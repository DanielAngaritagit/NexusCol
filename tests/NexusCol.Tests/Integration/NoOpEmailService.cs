using NexusCol.Application.Interfaces;

namespace NexusCol.Tests.Integration;

/// <summary>Evita que las pruebas de integración intenten mandar correos reales por SMTP.</summary>
public class NoOpEmailService : IEmailService
{
    public List<(string Destinatario, string Asunto)> Enviados { get; } = [];

    public Task EnviarAsync(string destinatarioEmail, string destinatarioNombre, string asunto, string cuerpoHtml, CancellationToken ct = default)
    {
        Enviados.Add((destinatarioEmail, asunto));
        return Task.CompletedTask;
    }
}
