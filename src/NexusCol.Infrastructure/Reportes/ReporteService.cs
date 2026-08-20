using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using NexusCol.Application.DTOs;
using NexusCol.Application.Interfaces;
using NexusCol.Domain.Common;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Persistence;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace NexusCol.Infrastructure.Reportes;

public class ReporteService(ApplicationDbContext db) : IReporteService
{
    public async Task<DashboardMetricasDto> ObtenerMetricasAsync(Guid tenantId, CancellationToken ct = default)
    {
        var hoy = DateTime.UtcNow;
        var inicioMes = new DateTime(hoy.Year, hoy.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var inicioMesSiguiente = inicioMes.AddMonths(1);

        var reservasDelMes = await db.Reservas
            .Include(r => r.Servicio)
            .Include(r => r.Pago)
            .Where(r => r.TenantId == tenantId && r.FechaInicioUtc >= inicioMes && r.FechaInicioUtc < inicioMesSiguiente)
            .ToListAsync(ct);

        var total = reservasDelMes.Count;
        var confirmadas = reservasDelMes.Count(r => r.Estado == EstadoReserva.Confirmada || r.Estado == EstadoReserva.Completada);
        var canceladas = reservasDelMes.Count(r => r.Estado == EstadoReserva.Cancelada);
        var noShow = reservasDelMes.Count(r => r.Estado == EstadoReserva.NoShow);
        var ingresos = reservasDelMes
            .Where(r => r.Pago is { Estado: EstadoPago.Aprobado })
            .Sum(r => r.Pago!.Total);

        var serviciosMasReservados = reservasDelMes
            .GroupBy(r => r.Servicio.Nombre)
            .Select(g => new ServicioMasReservadoDto(
                g.Key,
                g.Count(),
                g.Where(r => r.Pago is { Estado: EstadoPago.Aprobado }).Sum(r => r.Pago!.Total)))
            .OrderByDescending(s => s.CantidadReservas)
            .Take(5)
            .ToList();

        var ingresosPorDia = reservasDelMes
            .Where(r => r.Pago is { Estado: EstadoPago.Aprobado })
            .GroupBy(r => DateOnly.FromDateTime(r.FechaInicioUtc))
            .Select(g => new IngresoPorDiaDto(g.Key, g.Sum(r => r.Pago!.Total)))
            .OrderBy(i => i.Fecha)
            .ToList();

        // Universo de inasistencia: solo citas que ya llegaron a su hora (Completada o NoShow) — una
        // Pendiente/Confirmada futura, o una Cancelada a tiempo, no cuenta como "no se presentó".
        var completadas = reservasDelMes.Count(r => r.Estado == EstadoReserva.Completada);
        var universoInasistencia = completadas + noShow;

        var operadorIds = reservasDelMes.Where(r => r.OperadorId.HasValue).Select(r => r.OperadorId!.Value).Distinct().ToList();
        var nombresOperadores = await db.Users.Where(u => operadorIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.NombreCompleto, ct);

        var metricasPorOperador = reservasDelMes
            .Where(r => r.OperadorId.HasValue)
            .GroupBy(r => r.OperadorId!.Value)
            .Select(g => new OperadorMetricaDto(
                nombresOperadores.GetValueOrDefault(g.Key, "(operador eliminado)"),
                g.Count(),
                g.Count(r => r.Estado == EstadoReserva.Completada),
                g.Count(r => r.Estado == EstadoReserva.NoShow),
                g.Count(r => r.Estado == EstadoReserva.Cancelada),
                g.Where(r => r.Pago is { Estado: EstadoPago.Aprobado }).Sum(r => r.Pago!.Total)))
            .OrderByDescending(o => o.IngresosGenerados)
            .ToList();

        return new DashboardMetricasDto
        {
            TotalReservasMes = total,
            ReservasConfirmadasMes = confirmadas,
            ReservasCanceladasMes = canceladas,
            ReservasNoShowMes = noShow,
            IngresosMes = ingresos,
            TasaOcupacionPorcentaje = total == 0 ? 0 : Math.Round(confirmadas * 100m / total, 1),
            TasaCancelacionPorcentaje = total == 0 ? 0 : Math.Round(canceladas * 100m / total, 1),
            TasaInasistenciaPorcentaje = universoInasistencia == 0 ? 0 : Math.Round(noShow * 100m / universoInasistencia, 1),
            ServiciosMasReservados = serviciosMasReservados,
            IngresosPorDia = ingresosPorDia,
            MetricasPorOperador = metricasPorOperador
        };
    }

    private async Task<(NexusCol.Domain.Entities.Tenant tenant, List<FilaReporteReservaDto> filas)> ObtenerFilasAsync(Guid tenantId, ReporteFiltroDto filtro, CancellationToken ct)
    {
        var tenant = await db.Tenants.SingleAsync(t => t.Id == tenantId, ct);

        var desdeUtc = filtro.FechaDesde.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var hastaUtc = filtro.FechaHasta.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);

        var reservas = await db.Reservas
            .Include(r => r.Servicio)
            .Include(r => r.Pago)
            .Where(r => r.TenantId == tenantId && r.FechaInicioUtc >= desdeUtc && r.FechaInicioUtc <= hastaUtc)
            .OrderBy(r => r.FechaInicioUtc)
            .ToListAsync(ct);

        var clienteIds = reservas.Select(r => r.ClienteId)
            .Concat(reservas.Where(r => r.OperadorId.HasValue).Select(r => r.OperadorId!.Value))
            .Distinct()
            .ToList();

        var usuarios = await db.Users.Where(u => clienteIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.NombreCompleto, ct);

        var filas = reservas.Select(r => new FilaReporteReservaDto
        {
            FechaInicio = r.FechaInicioUtc,
            Servicio = r.Servicio.Nombre,
            Cliente = usuarios.GetValueOrDefault(r.ClienteId, "(desconocido)"),
            Operador = r.OperadorId.HasValue ? usuarios.GetValueOrDefault(r.OperadorId.Value) : null,
            Estado = r.Estado.ToString(),
            Total = r.Pago?.Total ?? 0,
            EstadoPago = r.Pago?.Estado.ToString() ?? "Sin pago"
        }).ToList();

        return (tenant, filas);
    }

    public async Task<byte[]> GenerarReservasPdfAsync(Guid tenantId, ReporteFiltroDto filtro, CancellationToken ct = default)
    {
        var (tenant, filas) = await ObtenerFilasAsync(tenantId, filtro, ct);

        QuestPDF.Settings.License = LicenseType.Community;

        var documento = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(30);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Column(col =>
                {
                    col.Item().Text(tenant.Nombre).FontSize(18).Bold();
                    col.Item().Text($"Reporte de reservas — {filtro.FechaDesde:dd/MM/yyyy} a {filtro.FechaHasta:dd/MM/yyyy}").FontSize(11);
                    col.Item().PaddingTop(5).LineHorizontal(1);
                });

                page.Content().PaddingTop(10).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(2);
                    });

                    table.Header(header =>
                    {
                        foreach (var titulo in new[] { "Fecha", "Servicio", "Cliente", "Operador", "Estado", "Total" })
                        {
                            header.Cell().Border(1).Background(Colors.Grey.Lighten3).Padding(4).Text(titulo).Bold();
                        }
                    });

                    foreach (var fila in filas)
                    {
                        table.Cell().Border(1).Padding(4).Text(fila.FechaInicio.AHoraColombia().ToString("dd/MM/yyyy HH:mm"));
                        table.Cell().Border(1).Padding(4).Text(fila.Servicio);
                        table.Cell().Border(1).Padding(4).Text(fila.Cliente);
                        table.Cell().Border(1).Padding(4).Text(fila.Operador ?? "-");
                        table.Cell().Border(1).Padding(4).Text(fila.Estado);
                        table.Cell().Border(1).Padding(4).Text(fila.Total.ToString("C0", new System.Globalization.CultureInfo("es-CO")));
                    }
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Generado por NexusCol — ").FontSize(8);
                    x.Span(DateTime.Now.ToString("dd/MM/yyyy HH:mm")).FontSize(8);
                });
            });
        });

        return documento.GeneratePdf();
    }

    public async Task<byte[]> GenerarReservasExcelAsync(Guid tenantId, ReporteFiltroDto filtro, CancellationToken ct = default)
    {
        var (tenant, filas) = await ObtenerFilasAsync(tenantId, filtro, ct);

        using var workbook = new XLWorkbook();
        var hoja = workbook.Worksheets.Add("Reservas");

        hoja.Cell(1, 1).Value = $"{tenant.Nombre} — Reporte de reservas ({filtro.FechaDesde:dd/MM/yyyy} a {filtro.FechaHasta:dd/MM/yyyy})";
        hoja.Range(1, 1, 1, 6).Merge().Style.Font.SetBold().Font.SetFontSize(14);

        string[] encabezados = ["Fecha", "Servicio", "Cliente", "Operador", "Estado", "Total", "Estado de pago"];
        for (var i = 0; i < encabezados.Length; i++)
        {
            var celda = hoja.Cell(3, i + 1);
            celda.Value = encabezados[i];
            celda.Style.Font.SetBold();
            celda.Style.Fill.SetBackgroundColor(XLColor.FromHtml("#E5E7EB"));
        }

        var fila = 4;
        foreach (var f in filas)
        {
            hoja.Cell(fila, 1).Value = f.FechaInicio.AHoraColombia();
            hoja.Cell(fila, 1).Style.DateFormat.Format = "dd/mm/yyyy hh:mm";
            hoja.Cell(fila, 2).Value = f.Servicio;
            hoja.Cell(fila, 3).Value = f.Cliente;
            hoja.Cell(fila, 4).Value = f.Operador ?? "-";
            hoja.Cell(fila, 5).Value = f.Estado;
            hoja.Cell(fila, 6).Value = f.Total;
            hoja.Cell(fila, 6).Style.NumberFormat.Format = "$ #,##0";
            hoja.Cell(fila, 7).Value = f.EstadoPago;
            fila++;
        }

        hoja.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
