namespace NexusCol.Application.Interfaces;

public interface IWhatsAppService
{
    Task EnviarAsync(string numeroDestino, string mensaje, CancellationToken ct = default);
}
