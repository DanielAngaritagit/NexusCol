using NexusCol.Application.DTOs;

namespace NexusCol.Application.Interfaces;

public interface IReporteService
{
    Task<DashboardMetricasDto> ObtenerMetricasAsync(Guid tenantId, CancellationToken ct = default);

    Task<byte[]> GenerarReservasPdfAsync(Guid tenantId, ReporteFiltroDto filtro, CancellationToken ct = default);

    Task<byte[]> GenerarReservasExcelAsync(Guid tenantId, ReporteFiltroDto filtro, CancellationToken ct = default);
}
