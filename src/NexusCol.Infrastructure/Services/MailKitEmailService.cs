using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using NexusCol.Application.Interfaces;

namespace NexusCol.Infrastructure.Services;

public class MailKitEmailService(IOptions<EmailSettings> settings, ILogger<MailKitEmailService> logger) : IEmailService
{
    public async Task EnviarAsync(string destinatarioEmail, string destinatarioNombre, string asunto, string cuerpoHtml, CancellationToken ct = default)
    {
        var config = settings.Value;

        var mensaje = new MimeMessage();
        mensaje.From.Add(new MailboxAddress(config.FromName, config.Username));
        mensaje.To.Add(new MailboxAddress(destinatarioNombre, destinatarioEmail));
        mensaje.Subject = asunto;
        mensaje.Body = new BodyBuilder { HtmlBody = cuerpoHtml }.ToMessageBody();

        using var cliente = new SmtpClient();
        try
        {
            await cliente.ConnectAsync(config.Host, config.Port, SecureSocketOptions.StartTls, ct);
            await cliente.AuthenticateAsync(config.Username, config.Password, ct);
            await cliente.SendAsync(mensaje, ct);
        }
        finally
        {
            if (cliente.IsConnected)
                await cliente.DisconnectAsync(true, ct);
        }

        logger.LogInformation("Correo '{Asunto}' enviado a {Destinatario}.", asunto, destinatarioEmail);
    }
}
