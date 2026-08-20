using NexusCol.Application.Common;
using NexusCol.Application.DTOs;

namespace NexusCol.Application.Interfaces;

public interface IListaEsperaService
{
    Task<Result<Guid>> AgregarAsync(Guid tenantId, AgregarAListaEsperaRequest request, CancellationToken ct = default);

    Task<List<ListaEsperaItemDto>> ObtenerActivasAsync(Guid tenantId, CancellationToken ct = default);

    Task<Result> CancelarAsync(Guid tenantId, Guid id, CancellationToken ct = default);

    /// <summary>
    /// Se llama al cancelar una reserva: busca los primeros en espera (FIFO) para ese servicio —y, si tenían
    /// una fecha deseada puntual, que coincida con la fecha que se liberó— y les avisa por correo/SMS/WhatsApp
    /// que hay un cupo. No agenda nada solo: el personal sigue siendo quien llama y agenda desde Reservas/Agendar.
    /// </summary>
    Task NotificarCupoLiberadoAsync(Guid tenantId, Guid servicioId, DateTime fechaLiberadaUtc, CancellationToken ct = default);
}
