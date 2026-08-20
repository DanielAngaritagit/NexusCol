namespace NexusCol.Domain.Enums;

public enum EstadoListaEspera
{
    /// <summary>Esperando que se libere un cupo.</summary>
    Activa = 1,

    /// <summary>Se le avisó que hay un cupo libre; el personal todavía tiene que llamarlo y agendarlo a mano.</summary>
    Notificada = 2,

    /// <summary>Se le agendó una cita (se marca sola al crear una reserva para ese mismo paciente/servicio).</summary>
    Atendida = 3,

    /// <summary>El personal lo sacó de la lista (ej: el paciente ya no quiere esperar).</summary>
    Cancelada = 4
}
