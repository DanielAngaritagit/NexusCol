namespace NexusCol.Application.Interfaces;

public interface IRecordatorioService
{
    /// <summary>
    /// Busca reservas Pendientes/Confirmadas cuya cita cae dentro de la ventana de recordatorio y que
    /// todavía no lo recibieron, y les manda el aviso por correo, SMS y WhatsApp (best-effort por canal:
    /// que uno falle no bloquea los otros). Devuelve cuántas reservas se procesaron.
    /// </summary>
    Task<int> EnviarRecordatoriosPendientesAsync(CancellationToken ct = default);
}
