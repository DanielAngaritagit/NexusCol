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

    public decimal IvaPorcentajeDefecto { get; set; } = 19m;
    public bool PermitePropina { get; set; } = true;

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
