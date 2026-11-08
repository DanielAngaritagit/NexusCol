using System.Globalization;
using NexusCol.Domain.Common;
using NexusCol.Domain.Entities;

namespace NexusCol.Infrastructure.Services;

/// <summary>Plantillas HTML simples (inline styles, sin CSS externo) para las notificaciones por correo.</summary>
public static class PlantillasCorreo
{
    private static readonly CultureInfo CulturaCo = new("es-CO");

    public static (string Asunto, string Html) CitaAgendada(Tenant tenant, string pacienteNombre, ServicioReservable servicio, DateTime fechaInicioUtc)
    {
        var fechaLocal = fechaInicioUtc.AHoraColombia();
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
                        Inicia sesión en NexusCol para ver el detalle de tu cita o realizar el pago si corresponde.
                    </p>
                    <p style="font-size: 12px; color: #9ca3af; margin-bottom: 0;">
                        Si no reconoces esta cita, comunícate con {tenant.Nombre} al {tenant.TelefonoContacto}.
                    </p>
                </div>
            </div>
            """;

        return (asunto, html);
    }

    public static (string Asunto, string Html) CitaReprogramada(Tenant tenant, string pacienteNombre, ServicioReservable servicio, DateTime fechaAnteriorUtc, DateTime fechaNuevaUtc)
    {
        var fechaAnteriorTexto = fechaAnteriorUtc.AHoraColombia().ToString("dddd dd 'de' MMMM 'de' yyyy, h:mm tt", CulturaCo);
        var fechaNuevaLocal = fechaNuevaUtc.AHoraColombia();
        var fechaNuevaTexto = fechaNuevaLocal.ToString("dddd dd 'de' MMMM 'de' yyyy, h:mm tt", CulturaCo);

        var asunto = $"Tu cita en {tenant.Nombre} fue reprogramada — {fechaNuevaLocal:dd/MM/yyyy HH:mm}";

        var html = $"""
            <div style="font-family: Arial, sans-serif; max-width: 480px; margin: 0 auto; color: #111827;">
                <div style="background-color: {tenant.ColorPrimarioHex}; padding: 20px 24px; border-radius: 8px 8px 0 0;">
                    <h1 style="color: #ffffff; font-size: 18px; margin: 0;">{tenant.Nombre}</h1>
                </div>
                <div style="border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 8px 8px; padding: 24px;">
                    <p style="margin-top: 0;">Hola {pacienteNombre},</p>
                    <p>Tu cita de <strong>{servicio.Nombre}</strong> fue reprogramada:</p>
                    <table style="width: 100%; border-collapse: collapse; margin: 16px 0;">
                        <tr>
                            <td style="padding: 8px 0; color: #6b7280; font-size: 14px;">Fecha anterior</td>
                            <td style="padding: 8px 0; text-align: right; text-decoration: line-through; color: #9ca3af;">{fechaAnteriorTexto}</td>
                        </tr>
                        <tr style="border-top: 1px solid #e5e7eb;">
                            <td style="padding: 8px 0; color: #6b7280; font-size: 14px;">Nueva fecha y hora</td>
                            <td style="padding: 8px 0; text-align: right; font-weight: 600;">{fechaNuevaTexto}</td>
                        </tr>
                    </table>
                    <p style="font-size: 14px; color: #6b7280;">
                        Inicia sesión en NexusCol para ver el detalle de tu cita.
                    </p>
                    <p style="font-size: 12px; color: #9ca3af; margin-bottom: 0;">
                        Si no reconoces este cambio, comunícate con {tenant.Nombre} al {tenant.TelefonoContacto}.
                    </p>
                </div>
            </div>
            """;

        return (asunto, html);
    }

    public static (string Asunto, string Html) RecordatorioCita(Tenant tenant, string pacienteNombre, ServicioReservable servicio, DateTime fechaInicioUtc)
    {
        var fechaLocal = fechaInicioUtc.AHoraColombia();
        var fechaTexto = fechaLocal.ToString("dddd dd 'de' MMMM 'de' yyyy, h:mm tt", CulturaCo);

        var asunto = $"Recordatorio: tu cita en {tenant.Nombre} es el {fechaLocal:dd/MM/yyyy} a las {fechaLocal:HH:mm}";

        var html = $"""
            <div style="font-family: Arial, sans-serif; max-width: 480px; margin: 0 auto; color: #111827;">
                <div style="background-color: {tenant.ColorPrimarioHex}; padding: 20px 24px; border-radius: 8px 8px 0 0;">
                    <h1 style="color: #ffffff; font-size: 18px; margin: 0;">{tenant.Nombre}</h1>
                </div>
                <div style="border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 8px 8px; padding: 24px;">
                    <p style="margin-top: 0;">Hola {pacienteNombre},</p>
                    <p>Te recordamos tu próxima cita:</p>
                    <table style="width: 100%; border-collapse: collapse; margin: 16px 0;">
                        <tr>
                            <td style="padding: 8px 0; color: #6b7280; font-size: 14px;">Servicio</td>
                            <td style="padding: 8px 0; text-align: right; font-weight: 600;">{servicio.Nombre}</td>
                        </tr>
                        <tr style="border-top: 1px solid #e5e7eb;">
                            <td style="padding: 8px 0; color: #6b7280; font-size: 14px;">Fecha y hora</td>
                            <td style="padding: 8px 0; text-align: right; font-weight: 600;">{fechaTexto}</td>
                        </tr>
                    </table>
                    <p style="font-size: 12px; color: #9ca3af; margin-bottom: 0;">
                        Si no puedes asistir, cancela o reprograma tu cita desde NexusCol, o comunícate con {tenant.Nombre} al {tenant.TelefonoContacto}.
                    </p>
                </div>
            </div>
            """;

        return (asunto, html);
    }

    /// <summary>Mensaje corto para SMS/WhatsApp (sin HTML, con límite de longitud razonable para SMS).</summary>
    public static string RecordatorioTexto(Tenant tenant, ServicioReservable servicio, DateTime fechaInicioUtc)
    {
        var fechaLocal = fechaInicioUtc.AHoraColombia();
        return $"{tenant.Nombre}: recordatorio de tu cita de {servicio.Nombre} el " +
               $"{fechaLocal.ToString("dd/MM 'a las' HH:mm", CulturaCo)}. Si no puedes asistir, cancélala o reprográmala desde NexusCol.";
    }

    public static (string Asunto, string Html) CupoListaEsperaDisponible(Tenant tenant, string pacienteNombre, ServicioReservable servicio)
    {
        var asunto = $"¡Se liberó un cupo de {servicio.Nombre} en {tenant.Nombre}!";

        var html = $"""
            <div style="font-family: Arial, sans-serif; max-width: 480px; margin: 0 auto; color: #111827;">
                <div style="background-color: {tenant.ColorPrimarioHex}; padding: 20px 24px; border-radius: 8px 8px 0 0;">
                    <h1 style="color: #ffffff; font-size: 18px; margin: 0;">{tenant.Nombre}</h1>
                </div>
                <div style="border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 8px 8px; padding: 24px;">
                    <p style="margin-top: 0;">Hola {pacienteNombre},</p>
                    <p>Estabas en la lista de espera de <strong>{servicio.Nombre}</strong> y se acaba de liberar un cupo.</p>
                    <p>Los cupos se asignan por orden de llegada — comunícate cuanto antes con {tenant.Nombre}
                       al {tenant.TelefonoContacto ?? tenant.EmailContacto} para agendarlo.</p>
                    <p style="font-size: 12px; color: #9ca3af; margin-bottom: 0;">
                        Si ya no te interesa, puedes ignorarlo o avisarnos para sacarte de la lista.
                    </p>
                </div>
            </div>
            """;

        return (asunto, html);
    }

    public static string CupoListaEsperaTexto(Tenant tenant, ServicioReservable servicio) =>
        $"{tenant.Nombre}: se liberó un cupo de {servicio.Nombre}. Los cupos se asignan por orden de llegada — " +
        $"comunícate ya al {tenant.TelefonoContacto ?? tenant.EmailContacto} para agendarlo.";
}
