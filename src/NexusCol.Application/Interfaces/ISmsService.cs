namespace NexusCol.Application.Interfaces;

public interface ISmsService
{
    Task EnviarAsync(string numeroDestino, string mensaje, CancellationToken ct = default);
}
