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

    /// <summary>NoShow / (Completada + NoShow) — de las citas que llegaron a su hora, cuántas fueron inasistencia. 0 si ninguna cita del mes llegó a esa instancia todavía.</summary>
    public decimal TasaInasistenciaPorcentaje { get; set; }

    public List<ServicioMasReservadoDto> ServiciosMasReservados { get; set; } = [];
    public List<IngresoPorDiaDto> IngresosPorDia { get; set; } = [];
    public List<OperadorMetricaDto> MetricasPorOperador { get; set; } = [];
}

public record ServicioMasReservadoDto(string Nombre, int CantidadReservas, decimal IngresosGenerados);

public record IngresoPorDiaDto(DateOnly Fecha, decimal Total);

/// <summary>Desglose por médico/operador: carga de citas, resultado (completadas/no-show/canceladas) e ingresos que generó.</summary>
public record OperadorMetricaDto(string Nombre, int TotalReservas, int Completadas, int NoShow, int Canceladas, decimal IngresosGenerados);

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
