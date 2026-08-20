namespace NexusCol.Domain.Common;

/// <summary>
/// Normaliza números de teléfono colombianos al formato E.164 que exigen las APIs de SMS/WhatsApp
/// (ej: "+573001234567"). Los números se capturan en formularios sin un formato forzado (ver
/// DbSeeder: "+57 300 456 7890"), así que hay que limpiarlos antes de mandarlos a Twilio.
/// </summary>
public static class NumeroTelefonoColombia
{
    public static string? AE164(string? numero)
    {
        if (string.IsNullOrWhiteSpace(numero)) return null;

        var soloDigitos = new string(numero.Where(char.IsDigit).ToArray());
        if (soloDigitos.Length == 0) return null;

        // Ya trae el "+" (indicativo de país explícito): se respeta tal cual.
        if (numero.TrimStart().StartsWith('+')) return $"+{soloDigitos}";

        // Celular colombiano típico: 10 dígitos sin indicativo (ej: 3001234567) -> se le antepone +57.
        return soloDigitos.Length == 10 ? $"+57{soloDigitos}" : $"+{soloDigitos}";
    }
}
