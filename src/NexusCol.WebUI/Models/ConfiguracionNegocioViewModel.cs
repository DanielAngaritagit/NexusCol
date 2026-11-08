using System.ComponentModel.DataAnnotations;

namespace NexusCol.WebUI.Models;

public class ConfiguracionNegocioViewModel
{
    [Display(Name = "Hora de apertura")]
    public TimeOnly HoraAperturaLocal { get; set; }

    [Display(Name = "Hora de cierre")]
    public TimeOnly HoraCierreLocal { get; set; }

    [Display(Name = "Días laborales")]
    public List<int> DiasLaborales { get; set; } = [];

    [Range(0, 100)]
    [Display(Name = "IVA por defecto (%)")]
    public decimal IvaPorcentajeDefecto { get; set; }

    [Display(Name = "Permitir propina opcional")]
    public bool PermitePropina { get; set; }

    [Display(Name = "Permitir que los pacientes agenden su cita en línea")]
    public bool PermiteAutoagendamiento { get; set; }

    /// <summary>Solo lectura: se usa para mostrar el enlace público de la institución.</summary>
    public string Slug { get; set; } = string.Empty;

    [Display(Name = "Color de marca")]
    public string ColorPrimarioHex { get; set; } = "#2563EB";
}
