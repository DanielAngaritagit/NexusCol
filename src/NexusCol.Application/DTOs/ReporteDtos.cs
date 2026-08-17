namespace NexusCol.Application.DTOs;

public class DashboardMetricasDto
{
    public int TotalReservasMes { get; set; }
    public int ReservasConfirmadasMes { get; set; }
    public int ReservasCanceladasMes { get; set; }
    public int ReservasNoShowMes { get; set; }
    public decimal IngresosMes { get; set; }
    public decimal TasaOcupacionPorcentaje { get; set; }
    public decimal TasaCancelacionPorcentaje { get; set; }
    public List<ServicioMasReservadoDto> ServiciosMasReservados { get; set; } = [];
    public List<IngresoPorDiaDto> IngresosPorDia { get; set; } = [];
}

public record ServicioMasReservadoDto(string Nombre, int CantidadReservas, decimal IngresosGenerados);

public record IngresoPorDiaDto(DateOnly Fecha, decimal Total);

public class ReporteFiltroDto
{
    public DateOnly FechaDesde { get; set; }
    public DateOnly FechaHasta { get; set; }
}

public class FilaReporteReservaDto
{
    public DateTime FechaInicio { get; set; }
    public string Servicio { get; set; } = string.Empty;
    public string Cliente { get; set; } = string.Empty;
    public string? Operador { get; set; }
    public string Estado { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public string EstadoPago { get; set; } = string.Empty;
}
