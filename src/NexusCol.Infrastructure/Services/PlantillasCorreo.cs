using System.Globalization;
using NexusCol.Domain.Entities;

namespace NexusCol.Infrastructure.Services;

/// <summary>Plantillas HTML simples (inline styles, sin CSS externo) para las notificaciones por correo.</summary>
public static class PlantillasCorreo
{
    private static readonly CultureInfo CulturaCo = new("es-CO");

    public static (string Asunto, string Html) CitaAgendada(Tenant tenant, string pacienteNombre, ServicioReservable servicio, DateTime fechaInicioUtc)
    {
        var fechaLocal = fechaInicioUtc.AddHours(-5); // Colombia: UTC-5 todo el año, sin horario de verano.
        var fechaTexto = fechaLocal.ToString("dddd dd 'de' MMMM 'de' yyyy, h:mm tt", CulturaCo);

        var asunto = $"Cita agendada en {tenant.Nombre} — {fechaLocal:dd/MM/yyyy HH:mm}";

        var html = $"""
            <div style="font-family: Arial, sans-serif; max-width: 480px; margin: 0 auto; color: #111827;">
                <div style="background-color: {tenant.ColorPrimarioHex}; padding: 20px 24px; border-radius: 8px 8px 0 0;">
                    <h1 style="color: #ffffff; font-size: 18px; margin: 0;">{tenant.Nombre}</h1>
                </div>
                <div style="border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 8px 8px; padding: 24px;">
                    <p style="margin-top: 0;">Hola {pacienteNombre},</p>
                    <p>Te confirmamos que tu cita fue agendada correctamente:</p>
                    <table style="width: 100%; border-collapse: collapse; margin: 16px 0;">
                        <tr>
                            <td style="padding: 8px 0; color: #6b7280; font-size: 14px;">Servicio</td>
                            <td style="padding: 8px 0; text-align: right; font-weight: 600;">{servicio.Nombre}</td>
                        </tr>
                        <tr style="border-top: 1px solid #e5e7eb;">
                            <td style="padding: 8px 0; color: #6b7280; font-size: 14px;">Fecha y hora</td>
                            <td style="padding: 8px 0; text-align: right; font-weight: 600;">{fechaTexto}</td>
                        </tr>
                        <tr style="border-top: 1px solid #e5e7eb;">
                            <td style="padding: 8px 0; color: #6b7280; font-size: 14px;">Duración</td>
                            <td style="padding: 8px 0; text-align: right;">{servicio.DuracionMinutos} minutos</td>
                        </tr>
                    </table>
                    <p style="font-size: 14px; color: #6b7280;">
                        Iniciá sesión en NexusCol para ver el detalle de tu cita o realizar el pago si corresponde.
                    </p>
                    <p style="font-size: 12px; color: #9ca3af; margin-bottom: 0;">
                        Si no reconocés esta cita, comunicate con {tenant.Nombre} al {tenant.TelefonoContacto}.
                    </p>
                </div>
            </div>
            """;

        return (asunto, html);
    }
}
