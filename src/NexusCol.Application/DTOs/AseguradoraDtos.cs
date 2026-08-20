using System.ComponentModel.DataAnnotations;

namespace NexusCol.Application.DTOs;

public record AseguradoraDto(Guid Id, string Nombre, string Nit, decimal PorcentajeCobertura, bool Activa);

public class CrearAseguradoraRequest
{
    [Required(ErrorMessage = "Ingresa el nombre de la aseguradora.")]
    [StringLength(200, MinimumLength = 3)]
    [Display(Name = "Nombre (EPS/aseguradora)")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresa el NIT.")]
    [StringLength(20, MinimumLength = 3)]
    [Display(Name = "NIT")]
    public string Nit { get; set; } = string.Empty;

    [Range(0, 100, ErrorMessage = "El porcentaje de cobertura debe estar entre 0 y 100.")]
    [Display(Name = "% que cubre la aseguradora")]
    public decimal PorcentajeCobertura { get; set; } = 100m;
}

public class EditarAseguradoraRequest : CrearAseguradoraRequest
{
    public Guid Id { get; set; }
    public bool Activa { get; set; } = true;
}
