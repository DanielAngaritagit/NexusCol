using System.ComponentModel.DataAnnotations;

namespace NexusCol.Application.DTOs;

public record ServicioDto(
    Guid Id,
    string Nombre,
    string? Descripcion,
    int DuracionMinutos,
    decimal Precio,
    decimal IvaPorcentaje,
    bool Activo);

public class CrearServicioRequest
{
    [Required(ErrorMessage = "Ingresa el nombre del servicio.")]
    [StringLength(200, MinimumLength = 3)]
    [Display(Name = "Nombre del servicio")]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(1000)]
    [Display(Name = "Descripción")]
    public string? Descripcion { get; set; }

    [Range(5, 480, ErrorMessage = "La duración debe estar entre 5 y 480 minutos.")]
    [Display(Name = "Duración (minutos)")]
    public int DuracionMinutos { get; set; } = 30;

    [Range(0, 100_000_000, ErrorMessage = "El precio no puede ser negativo.")]
    [Display(Name = "Precio (COP)")]
    public decimal Precio { get; set; }

    [Range(0, 100)]
    [Display(Name = "IVA %")]
    public decimal? IvaPorcentaje { get; set; }
}

public class EditarServicioRequest : CrearServicioRequest
{
    public Guid Id { get; set; }
    public bool Activo { get; set; } = true;
}
