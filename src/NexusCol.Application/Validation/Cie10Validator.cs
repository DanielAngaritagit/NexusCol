using System.Text.RegularExpressions;

namespace NexusCol.Application.Validation;

/// <summary>
/// Validación de FORMATO de un código CIE-10 (ej: "J00", "E11.9", "S72.0X"), no de un catálogo completo —
/// importar las ~14.000 categorías del CIE-10 está fuera de alcance para esta versión. Un campo de texto
/// libre acompaña al código (DiagnosticoDescripcion) para que quede legible aunque el código no esté en
/// ningún catálogo cargado en el sistema.
/// </summary>
public static partial class Cie10Validator
{
    [GeneratedRegex(@"^[A-TV-Z][0-9]{2}(\.[0-9A-Z]{1,2})?$", RegexOptions.IgnoreCase)]
    private static partial Regex Cie10Regex();

    public static bool EsValido(string codigo) =>
        !string.IsNullOrWhiteSpace(codigo) && Cie10Regex().IsMatch(codigo.Trim());
}
