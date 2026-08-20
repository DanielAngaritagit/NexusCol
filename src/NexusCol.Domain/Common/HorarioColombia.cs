namespace NexusCol.Domain.Common;

/// <summary>
/// Colombia no observa horario de verano: UTC-5 fijo todo el año. Usar esto en vez de
/// DateTime.ToLocalTime(), que depende de la zona horaria del SERVIDOR (los contenedores
/// corren en UTC por defecto, así que ToLocalTime() no convierte nada y termina mostrando
/// la hora UTC como si fuera la hora de Colombia).
/// </summary>
public static class HorarioColombia
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(-5);

    public static DateTime AHoraColombia(this DateTime utc) => utc.Add(Offset);
}
