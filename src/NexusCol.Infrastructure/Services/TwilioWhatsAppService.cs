using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NexusCol.Application.Interfaces;
using NexusCol.Domain.Common;
using Twilio.Clients;
using Twilio.Rest.Api.V2010.Account;
using Twilio.Types;

namespace NexusCol.Infrastructure.Services;

public class TwilioWhatsAppService(IOptions<TwilioSettings> settings, ILogger<TwilioWhatsAppService> logger) : IWhatsAppService
{
    public async Task EnviarAsync(string numeroDestino, string mensaje, CancellationToken ct = default)
    {
        var config = settings.Value;

        if (!config.EstaConfigurado || string.IsNullOrWhiteSpace(config.WhatsAppFromNumber))
        {
            logger.LogWarning("Twilio no está configurado — se omite el WhatsApp a {Numero}.", numeroDestino);
            return;
        }

        var numeroE164 = NumeroTelefonoColombia.AE164(numeroDestino);
        if (numeroE164 is null)
        {
            logger.LogWarning("El paciente no tiene un número de teléfono válido — se omite el WhatsApp.");
            return;
        }

        ITwilioRestClient client = new TwilioRestClient(config.AccountSid, config.AuthToken);
        await MessageResource.CreateAsync(
            body: mensaje,
            from: new PhoneNumber($"whatsapp:{config.WhatsAppFromNumber}"),
            to: new PhoneNumber($"whatsapp:{numeroE164}"),
            client: client);

        logger.LogInformation("WhatsApp de recordatorio enviado a {Numero}.", numeroE164);
    }
}
