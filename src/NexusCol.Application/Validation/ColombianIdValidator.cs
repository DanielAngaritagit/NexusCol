using System.Text.RegularExpressions;
using NexusCol.Domain.Enums;

namespace NexusCol.Application.Validation;

/// <summary>
/// Validación de documentos de identidad colombianos. El caso relevante es el NIT, que usa el algoritmo
/// oficial de dígito de verificación (DV) de la DIAN (módulo 11 con pesos primos).
/// </summary>
public static partial class ColombianIdValidator
{
    // Pesos primos oficiales DIAN, posición 0 = dígito menos significativo (unidades) del NIT sin DV.
    private static readonly int[] PesosNit = [3, 7, 13, 17, 19, 23, 29, 37, 41, 43, 47, 53, 59, 67, 71];

    [GeneratedRegex(@"^\d{6,10}$")]
    private static partial Regex CedulaRegex();

    [GeneratedRegex(@"^\d{6,9}$")]
    private static partial Regex NitBaseRegex();

    [GeneratedRegex(@"^[A-Za-z0-9]{6,10}$")]
    private static partial Regex CedulaExtranjeriaRegex();

    /// <summary>Valida el número de documento según su tipo. Para NIT, "numero" puede incluir el DV separado por guion (ej: "900123456-7").</summary>
    public static bool EsValido(TipoDocumento tipo, string numero)
    {
        if (string.IsNullOrWhiteSpace(numero)) return false;
        numero = numero.Trim();

        return tipo switch
        {
            TipoDocumento.CC => CedulaRegex().IsMatch(numero),
            TipoDocumento.CE => CedulaExtranjeriaRegex().IsMatch(numero),
            TipoDocumento.PAS => numero.Length is >= 6 and <= 12,
            TipoDocumento.NIT => EsNitValido(numero),
            _ => false
        };
    }

    private static bool EsNitValido(string nitCompleto)
    {
        var partes = nitCompleto.Split('-');
        var nitBase = partes[0];

        if (!NitBaseRegex().IsMatch(nitBase)) return false;

        // Si el usuario incluyó el DV (ej: "900123456-7"), lo verificamos contra el calculado.
        if (partes.Length == 2)
        {
            if (!int.TryParse(partes[1], out var dvIngresado)) return false;
            return CalcularDigitoVerificacion(nitBase) == dvIngresado;
        }

        // Sin DV explícito: solo validamos que el formato del número base sea correcto.
        return true;
    }

    /// <summary>Calcula el dígito de verificación de un NIT según el algoritmo oficial de la DIAN (módulo 11).</summary>
    public static int CalcularDigitoVerificacion(string nitSinDv)
    {
        nitSinDv = nitSinDv.Trim();
        if (!NitBaseRegex().IsMatch(nitSinDv))
            throw new ArgumentException("El NIT base debe tener entre 6 y 9 dígitos numéricos.", nameof(nitSinDv));

        var total = 0;
        var digitos = nitSinDv.Reverse().ToArray();
        for (var i = 0; i < digitos.Length; i++)
        {
            total += (digitos[i] - '0') * PesosNit[i];
        }

        var resto = total % 11;
        return resto > 1 ? 11 - resto : resto;
    }
}
