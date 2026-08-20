using NexusCol.Application.Interfaces;

namespace NexusCol.Tests.Integration;

/// <summary>Evita que las pruebas de integración intenten mandar SMS reales vía Twilio.</summary>
public class NoOpSmsService : ISmsService
{
    public List<(string Numero, string Mensaje)> Enviados { get; } = [];

    public Task EnviarAsync(string numeroDestino, string mensaje, CancellationToken ct = default)
    {
        Enviados.Add((numeroDestino, mensaje));
        return Task.CompletedTask;
    }
}
