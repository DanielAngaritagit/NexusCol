namespace NexusCol.Application.Interfaces;

public interface IEmailService
{
    Task EnviarAsync(string destinatarioEmail, string destinatarioNombre, string asunto, string cuerpoHtml, CancellationToken ct = default);
}
