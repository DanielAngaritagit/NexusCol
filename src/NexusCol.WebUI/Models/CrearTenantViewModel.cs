using System.ComponentModel.DataAnnotations;
using NexusCol.Domain.Enums;

namespace NexusCol.WebUI.Models;

public class CrearTenantViewModel
{
    [Required(ErrorMessage = "Ingresa el nombre del negocio.")]
    [Display(Name = "Nombre del negocio")]
    [StringLength(200, MinimumLength = 3)]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresa el NIT.")]
    [Display(Name = "NIT (con dígito de verificación, ej: 900123456-8)")]
    public string Nit { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresa el identificador de URL.")]
    [RegularExpression("^[a-z0-9-]+$", ErrorMessage = "Solo minúsculas, números y guiones (sin espacios ni acentos).")]
    [Display(Name = "Slug (URL pública: /reservar/tu-slug)")]
    public string Slug { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresa el correo de contacto del negocio.")]
    [EmailAddress]
    [Display(Name = "Correo de contacto del negocio")]
    public string EmailContacto { get; set; } = string.Empty;

    [Display(Name = "Teléfono de contacto")]
    public string? TelefonoContacto { get; set; }

    [Display(Name = "Color de marca")]
    public string ColorPrimarioHex { get; set; } = "#2563EB";

    // --- Cuenta del primer administrador del negocio ---

    [Required(ErrorMessage = "Ingresa el nombre del administrador.")]
    [Display(Name = "Nombre completo del administrador")]
    public string AdminNombreCompleto { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresa el correo del administrador.")]
    [EmailAddress]
    [Display(Name = "Correo del administrador")]
    public string AdminEmail { get; set; } = string.Empty;

    [Display(Name = "Tipo de documento")]
    public TipoDocumento AdminTipoDocumento { get; set; } = TipoDocumento.CC;

    [Required(ErrorMessage = "Ingresa el número de documento del administrador.")]
    [Display(Name = "Número de documento")]
    public string AdminNumeroDocumento { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresa una contraseña temporal.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña temporal del administrador")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña debe tener al menos {2} caracteres.")]
    public string AdminPassword { get; set; } = string.Empty;
}
