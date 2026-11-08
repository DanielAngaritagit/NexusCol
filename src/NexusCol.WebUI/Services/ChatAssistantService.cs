using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NexusCol.Application.Interfaces;
using NexusCol.Domain.Common;
using NexusCol.Domain.Entities;
using NexusCol.Infrastructure.Persistence;
using NexusCol.WebUI.Models;

namespace NexusCol.WebUI.Services;

/// <summary>
/// Asistente virtual de la institución (Claude + tool use), con acceso SOLO a información general:
/// servicios ofrecidos, disponibilidad de horarios y datos de contacto. Nunca toca datos de pacientes
/// ni de citas. El bot nunca agenda: según la institución, remite al paciente a la agenda en línea
/// (Tenant.PermiteAutoagendamiento) o al personal.
/// </summary>
public class ChatAssistantService(
    IOptions<AnthropicSettings> settings,
    ITenantProvider tenantProvider,
    IReservaService reservaService,
    ApplicationDbContext db,
    ILogger<ChatAssistantService> logger)
{
    private const int MaxIteracionesHerramientas = 4;
    private const int MaxTurnosHistorial = 12;

    public async Task<string> ObtenerRespuestaAsync(ChatMensajeRequest request, CancellationToken ct = default)
    {
        if (!settings.Value.EstaConfigurado)
            return "El asistente todavía no está configurado. Mientras tanto, puedes llamarnos o escribirnos directamente.";

        if (tenantProvider.TenantIdActual is not { } tenantId)
            return "No pude identificar la institución para responderte. Entra desde el enlace de reservas de tu clínica/consultorio.";

        var tenant = await db.Tenants.SingleAsync(t => t.Id == tenantId, ct);

        AnthropicClient client = new() { ApiKey = settings.Value.ApiKey };

        var messages = ConstruirHistorial(request);
        var tools = ConstruirHerramientas();
        var systemPrompt = ConstruirSystemPrompt(tenant.Nombre, tenant.PermiteAutoagendamiento);

        for (var iteracion = 0; iteracion < MaxIteracionesHerramientas; iteracion++)
        {
            Message response;
            try
            {
                response = await client.Messages.Create(new MessageCreateParams
                {
                    Model = "claude-opus-5",
                    MaxTokens = 1024,
                    System = new List<TextBlockParam> { new() { Text = systemPrompt, CacheControl = new CacheControlEphemeral() } },
                    Tools = tools,
                    Messages = messages,
                }, cancellationToken: ct);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Fallo al llamar a la API de Claude para el asistente virtual.");
                return "Tuve un problema para responder justo ahora. Prueba de nuevo en un momento, o comunícate directamente con nosotros.";
            }

            if (response.StopReason != "tool_use")
            {
                return string.Join("\n", response.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text)).Trim();
            }

            List<ContentBlockParam> assistantContent = [];
            List<ContentBlockParam> toolResults = [];

            foreach (var block in response.Content)
            {
                if (block.Value is TextBlock text)
                {
                    assistantContent.Add(new TextBlockParam { Text = text.Text });
                }
                else if (block.Value is ToolUseBlock toolUse)
                {
                    assistantContent.Add(new ToolUseBlockParam { ID = toolUse.ID, Name = toolUse.Name, Input = toolUse.Input });

                    var (resultado, esError) = await EjecutarHerramientaAsync(toolUse.Name, toolUse.Input, tenantId, tenant, ct);
                    toolResults.Add(new ToolResultBlockParam { ToolUseID = toolUse.ID, Content = resultado, IsError = esError });
                }
            }

            messages.Add(new MessageParam { Role = Role.Assistant, Content = assistantContent });
            messages.Add(new MessageParam { Role = Role.User, Content = toolResults });
        }

        return "Tu pregunta necesita varios pasos y no alcancé a resolverla del todo. Prueba reformularla o comunícate directamente con nosotros.";
    }

    private static string ConstruirSystemPrompt(string nombreInstitucion, bool permiteAutoagendamiento)
    {
        // El bot nunca agenda por sí mismo. Lo que cambia según la institución es a dónde manda al paciente:
        // al botón de agenda en línea (si la institución lo activó) o a comunicarse con el personal.
        var reglaAgendamiento = permiteAutoagendamiento
            ? """
              - Tú NO agendas citas. Esta institución tiene agenda en línea: cuando el paciente quiera agendar,
                dile que lo puede hacer él mismo en la página de la institución, con el botón "Agendar mi cita",
                eligiendo servicio, día y hora libre. También puede comunicarse con el personal si lo prefiere.
                Nunca digas "listo, tu cita quedó agendada" ni nada que implique que tú la agendaste.
              """
            : """
              - Tú NO agendas citas: en esta institución las agenda únicamente el personal. Puedes informar qué
                servicios hay y si hay horarios libres, pero SIEMPRE termina indicando que para agendar debe
                comunicarse con la institución (o visitarla). Nunca digas "listo, tu cita quedó agendada" ni
                nada que implique que tú la agendaste.
              """;

        return $"""
            Eres el asistente virtual de {nombreInstitucion}, una institución de salud que usa NexusCol para
            gestionar sus citas. Hablas español de Colombia, tuteando, cercano pero profesional, en frases cortas
            (2-4 oraciones). Sin markdown pesado: texto plano, con saltos de línea si hace falta una lista.

            Reglas estrictas:
            {reglaAgendamiento}
            - No tienes acceso a datos de ningún paciente ni cita: si preguntan por "mi cita" o datos
              personales, explica que eso lo debe consultar en "Mis citas" (con su sesión) o con el personal.
            - Para servicios, precios, duración o disponibilidad de horarios, SIEMPRE usa las herramientas
              buscar_servicios / consultar_horarios_disponibles. Nunca inventes ni asumas un precio, duración
              o disponibilidad.
            - No des diagnósticos, consejos médicos ni recomendaciones de tratamiento: para eso está el
              personal médico de la institución. Como mucho, puedes explicar en qué consiste un servicio si la
              descripción lo dice.
            - Si no sabes algo o no aplica ninguna herramienta, dilo con honestidad; no inventes.
            """;
    }

    private List<MessageParam> ConstruirHistorial(ChatMensajeRequest request)
    {
        var historialAcotado = request.Historial.TakeLast(MaxTurnosHistorial);

        var messages = historialAcotado
            .Select(t => new MessageParam
            {
                Role = t.Rol == "assistant" ? Role.Assistant : Role.User,
                Content = t.Texto,
            })
            .ToList();

        messages.Add(new MessageParam { Role = Role.User, Content = request.Mensaje.Length > 2000 ? request.Mensaje[..2000] : request.Mensaje });

        return messages;
    }

    private static List<ToolUnion> ConstruirHerramientas() =>
    [
        new Tool
        {
            Name = "buscar_servicios",
            Description = "Lista los servicios que ofrece esta institución (nombre, descripción, duración y precio). " +
                "Úsala cuando pregunten qué servicios hay, cuánto cuestan o cuánto duran — nunca inventes esta información.",
            InputSchema = new() { Properties = new Dictionary<string, JsonElement>(), Required = [] },
        },
        new Tool
        {
            Name = "consultar_horarios_disponibles",
            Description = "Consulta las franjas horarias libres de un servicio en una fecha puntual. El servicio_id se " +
                "obtiene primero con buscar_servicios. Esto NO agenda nada — solo informa disponibilidad.",
            InputSchema = new()
            {
                Properties = new Dictionary<string, JsonElement>
                {
                    ["servicio_id"] = JsonSerializer.SerializeToElement(new { type = "string", description = "ID del servicio, obtenido de buscar_servicios." }),
                    ["fecha"] = JsonSerializer.SerializeToElement(new { type = "string", description = "Fecha a consultar, formato YYYY-MM-DD." }),
                },
                Required = ["servicio_id", "fecha"],
            },
        },
        new Tool
        {
            Name = "informacion_institucion",
            Description = "Datos de contacto y horario comercial de la institución (teléfono, correo, días y horario de atención). " +
                "Úsala cuando pregunten cómo contactar, dirección, horario de atención, etc.",
            InputSchema = new() { Properties = new Dictionary<string, JsonElement>(), Required = [] },
        },
    ];

    private async Task<(string resultado, bool esError)> EjecutarHerramientaAsync(
        string nombre, IReadOnlyDictionary<string, JsonElement> input, Guid tenantId, Tenant tenant, CancellationToken ct)
    {
        try
        {
            switch (nombre)
            {
                case "buscar_servicios":
                {
                    var servicios = await db.Servicios
                        .Where(s => s.TenantId == tenantId && s.Activo)
                        .OrderBy(s => s.Nombre)
                        .Select(s => new { s.Id, s.Nombre, s.Descripcion, s.DuracionMinutos, s.Precio })
                        .ToListAsync(ct);

                    if (servicios.Count == 0) return ("Esta institución todavía no tiene servicios activos configurados.", false);
                    return (JsonSerializer.Serialize(servicios), false);
                }
                case "consultar_horarios_disponibles":
                {
                    if (!input.TryGetValue("servicio_id", out var idEl) || !Guid.TryParse(idEl.GetString(), out var servicioId))
                        return ("Falta o es inválido el servicio_id — primero llama a buscar_servicios para conseguirlo.", true);

                    if (!input.TryGetValue("fecha", out var fechaEl) || !DateOnly.TryParse(fechaEl.GetString(), out var fecha))
                        return ("Falta o es inválida la fecha (formato esperado YYYY-MM-DD).", true);

                    var horarios = await reservaService.ObtenerHorariosDisponiblesAsync(tenantId, servicioId, fecha, ct: ct);
                    if (horarios.Count == 0) return ("No hay horarios libres para ese servicio en esa fecha.", false);

                    var horariosLocales = horarios.Select(h => h.AHoraColombia().ToString("HH:mm"));
                    return (JsonSerializer.Serialize(new { fecha = fecha.ToString("yyyy-MM-dd"), horariosDisponibles = horariosLocales }), false);
                }
                case "informacion_institucion":
                {
                    return (JsonSerializer.Serialize(new
                    {
                        tenant.Nombre,
                        Telefono = tenant.TelefonoContacto,
                        Correo = tenant.EmailContacto,
                        HorarioApertura = tenant.HoraAperturaLocal.ToString("HH:mm"),
                        HorarioCierre = tenant.HoraCierreLocal.ToString("HH:mm"),
                        EnlaceReserva = $"/reservar/{tenant.Slug}",
                    }), false);
                }
                default:
                    return ($"Herramienta desconocida: {nombre}", true);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Fallo ejecutando la herramienta {Herramienta} del asistente virtual.", nombre);
            return ("Ocurrió un error consultando esa información.", true);
        }
    }
}
