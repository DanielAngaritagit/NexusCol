namespace NexusCol.Infrastructure.Services;

/// <summary>
/// Credenciales de Twilio (SMS + WhatsApp). Igual criterio que EmailSettings: el AccountSid/AuthToken
/// nunca van en appsettings.json, solo en user-secrets (dev) o variables de entorno (producción).
/// Mientras falten, TwilioSmsService/TwilioWhatsAppService simplemente omiten el envío (no rompen nada).
/// </summary>
public class TwilioSettings
{
    public string AccountSid { get; set; } = string.Empty;
    public string AuthToken { get; set; } = string.Empty;

    /// <summary>Número Twilio propio para SMS, en formato E.164 (ej: "+15017122661").</summary>
    public string SmsFromNumber { get; set; } = string.Empty;

    /// <summary>
    /// Número de WhatsApp habilitado en Twilio, SIN el prefijo "whatsapp:" (se agrega solo). En modo
    /// sandbox de desarrollo es el número compartido que da Twilio (+14155238886 al momento de escribir
    /// esto) — cada paciente debe unirse al sandbox una vez mandando el código que Twilio le indique.
    /// </summary>
    public string WhatsAppFromNumber { get; set; } = string.Empty;

    public bool EstaConfigurado => !string.IsNullOrWhiteSpace(AccountSid) && !string.IsNullOrWhiteSpace(AuthToken);
}
