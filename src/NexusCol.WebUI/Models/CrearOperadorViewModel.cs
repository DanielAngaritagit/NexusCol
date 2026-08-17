using System.ComponentModel.DataAnnotations;
using NexusCol.Domain.Enums;

namespace NexusCol.WebUI.Models;

public class CrearOperadorViewModel
{
    [Required(ErrorMessage = "Ingresa el nombre completo.")]
    [Display(Name = "Nombre completo")]
    [StringLength(200, MinimumLength = 3)]
    public string NombreCompleto { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresa el correo electrónico.")]
    [EmailAddress(ErrorMessage = "El correo electrónico no es válido.")]
    [Display(Name = "Correo electrónico")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresa una contraseña temporal.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña temporal")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña debe tener al menos {2} caracteres.")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Tipo de documento")]
    public TipoDocumento TipoDocumento { get; set; } = TipoDocumento.CC;

    [Required(ErrorMessage = "Ingresa el número de documento.")]
    [Display(Name = "Número de documento")]
    public string NumeroDocumento { get; set; } = string.Empty;

    [Display(Name = "Teléfono (opcional)")]
    [Phone(ErrorMessage = "El teléfono no es válido.")]
    public string? Telefono { get; set; }
}
