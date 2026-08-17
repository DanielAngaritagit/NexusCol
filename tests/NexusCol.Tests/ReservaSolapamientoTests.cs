using NexusCol.Domain.Entities;
using Xunit;

namespace NexusCol.Tests;

public class ReservaSolapamientoTests
{
    private static Reserva CrearReserva(string inicioIso, string finIso) => new()
    {
        FechaInicioUtc = DateTime.Parse(inicioIso).ToUniversalTime(),
        FechaFinUtc = DateTime.Parse(finIso).ToUniversalTime()
    };

    private static DateTime Utc(string iso) => DateTime.Parse(iso).ToUniversalTime();

    [Fact]
    public void Rangos_identicos_se_solapan()
    {
        var reserva = CrearReserva("2026-08-15T08:00:00Z", "2026-08-15T08:30:00Z");
        Assert.True(reserva.SeSolapaCon(reserva.FechaInicioUtc, reserva.FechaFinUtc));
    }

    [Fact]
    public void Nuevo_rango_que_empieza_dentro_del_existente_se_solapa()
    {
        var reserva = CrearReserva("2026-08-15T08:00:00Z", "2026-08-15T08:30:00Z");
        // La nueva reserva empieza a las 08:15, en medio de la existente.
        Assert.True(reserva.SeSolapaCon(Utc("2026-08-15T08:15:00Z"), Utc("2026-08-15T08:45:00Z")));
    }

    [Fact]
    public void Nuevo_rango_que_termina_dentro_del_existente_se_solapa()
    {
        var reserva = CrearReserva("2026-08-15T08:00:00Z", "2026-08-15T08:30:00Z");
        Assert.True(reserva.SeSolapaCon(Utc("2026-08-15T07:45:00Z"), Utc("2026-08-15T08:15:00Z")));
    }

    [Fact]
    public void Rango_que_contiene_completamente_al_existente_se_solapa()
    {
        var reserva = CrearReserva("2026-08-15T08:00:00Z", "2026-08-15T08:30:00Z");
        Assert.True(reserva.SeSolapaCon(Utc("2026-08-15T07:00:00Z"), Utc("2026-08-15T09:00:00Z")));
    }

    [Fact]
    public void Rango_consecutivo_que_empieza_justo_cuando_termina_el_existente_NO_se_solapa()
    {
        var reserva = CrearReserva("2026-08-15T08:00:00Z", "2026-08-15T08:30:00Z");
        // Back-to-back: la siguiente cita arranca exactamente cuando termina la anterior.
        Assert.False(reserva.SeSolapaCon(Utc("2026-08-15T08:30:00Z"), Utc("2026-08-15T09:00:00Z")));
    }

    [Fact]
    public void Rango_completamente_antes_NO_se_solapa()
    {
        var reserva = CrearReserva("2026-08-15T08:00:00Z", "2026-08-15T08:30:00Z");
        Assert.False(reserva.SeSolapaCon(Utc("2026-08-15T06:00:00Z"), Utc("2026-08-15T07:00:00Z")));
    }

    [Fact]
    public void Rango_completamente_despues_NO_se_solapa()
    {
        var reserva = CrearReserva("2026-08-15T08:00:00Z", "2026-08-15T08:30:00Z");
        Assert.False(reserva.SeSolapaCon(Utc("2026-08-15T10:00:00Z"), Utc("2026-08-15T10:30:00Z")));
    }
}
