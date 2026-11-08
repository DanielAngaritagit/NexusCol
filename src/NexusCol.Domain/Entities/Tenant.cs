using NexusCol.Domain.Common;

namespace NexusCol.Domain.Entities;

/// <summary>Representa un negocio (empresa) que usa NexusCol para gestionar sus reservas. Raíz del aislamiento multi-tenant.</summary>
public class Tenant : BaseEntity
{
    public string Nombre { get; set; } = string.Empty;
    public string Nit { get; set; } = string.Empty;

    /// <summary>Identificador corto usado en la URL pública de reservas, ej: /reservar/clinica-vitalis.</summary>
    public string Slug { get; set; } = string.Empty;

    public string EmailContacto { get; set; } = string.Empty;
    public string? TelefonoContacto { get; set; }
    public string ZonaHoraria { get; set; } = "America/Bogota";

    /// <summary>Color primario de marca del tenant, en hex (#RRGGBB), usado para theming del calendario y checkout.</summary>
    public string ColorPrimarioHex { get; set; } = "#2563EB";

    /// <summary>
    /// 0 por defecto: en Colombia la mayoría de servicios de salud están excluidos de IVA. Si la institución
    /// presta servicios gravados (p. ej. estéticos), lo ajusta en su configuración o por servicio.
    /// </summary>
    public decimal IvaPorcentajeDefecto { get; set; } = 0m;
    public bool PermitePropina { get; set; } = false;
    /// <summary>
    /// Si es true, el paciente puede agendar su propia cita desde la página pública (/reservar/{slug}).
    /// Apagado por defecto: cada institución decide si abre la agenda o la sigue manejando solo su personal.
    /// </summary>
    public bool PermiteAutoagendamiento { get; set; }

    public bool Activo { get; set; } = true;

    /// <summary>Horario comercial (hora local del tenant) usado para calcular franjas disponibles. Por defecto 8:00-18:00.</summary>
    public TimeOnly HoraAperturaLocal { get; set; } = new(8, 0);
    public TimeOnly HoraCierreLocal { get; set; } = new(18, 0);

    /// <summary>Días laborales como lista de NexusCol.Domain.Enums.DayOfWeek (int) separados por coma. Por defecto lunes a sábado.</summary>
    public string DiasLaborales { get; set; } = "1,2,3,4,5,6";

    public ICollection<ServicioReservable> Servicios { get; set; } = [];
    public ICollection<Reserva> Reservas { get; set; } = [];

    public bool EsDiaLaboral(DayOfWeek dia) =>
        DiasLaborales.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(int.Parse)
            .Contains((int)dia);
}
