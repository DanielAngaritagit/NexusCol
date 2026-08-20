using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NexusCol.Application.Interfaces;
using NexusCol.Domain.Common;
using Twilio.Clients;
using Twilio.Rest.Api.V2010.Account;
using Twilio.Types;

namespace NexusCol.Infrastructure.Services;

public class TwilioSmsService(IOptions<TwilioSettings> settings, ILogger<TwilioSmsService> logger) : ISmsService
{
    public async Task EnviarAsync(string numeroDestino, string mensaje, CancellationToken ct = default)
    {
        var config = settings.Value;

        if (!config.EstaConfigurado || string.IsNullOrWhiteSpace(config.SmsFromNumber))
        {
            logger.LogWarning("Twilio no está configurado — se omite el SMS a {Numero}.", numeroDestino);
            return;
        }

        var numeroE164 = NumeroTelefonoColombia.AE164(numeroDestino);
        if (numeroE164 is null)
        {
            logger.LogWarning("El paciente no tiene un número de teléfono válido — se omite el SMS.");
            return;
        }

        ITwilioRestClient client = new TwilioRestClient(config.AccountSid, config.AuthToken);
        await MessageResource.CreateAsync(
            body: mensaje,
            from: new PhoneNumber(config.SmsFromNumber),
            to: new PhoneNumber(numeroE164),
            client: client);

        logger.LogInformation("SMS de recordatorio enviado a {Numero}.", numeroE164);
    }
}
