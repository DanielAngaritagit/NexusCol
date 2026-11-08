using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NexusCol.Application.Interfaces;
using NexusCol.Domain.Common;
using NexusCol.Domain.Entities;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Identity;
using NexusCol.Infrastructure.Persistence;
using NexusCol.Infrastructure.Services;
using Xunit;

namespace NexusCol.Tests.Integration;

/// <summary>
/// Agenda en línea del paciente contra Postgres real: el horario aceptado debe ser uno que el sistema ofrecería
/// (horario de atención, alineado a la duración y libre), con tope de citas y solo si la institución la activó.
/// </summary>
public class AutoagendamientoServiceIntegrationTests(PostgresContainerFixture fixture) : IClassFixture<PostgresContainerFixture>
{
    private static AutoagendamientoService CrearServicio(ApplicationDbContext db)
    {
        var listaEspera = new ListaEsperaService(db, new NoOpEmailService(), new NoOpSmsService(), new NoOpWhatsAppService(), NullLogger<ListaEsperaService>.Instance);
        var reservas = new ReservaService(db, new NoOpEmailService(), listaEspera, NullLogger<ReservaService>.Instance);
        return new AutoagendamientoService(db, reservas);
    }

    private static DateOnly HoyEnColombia() => DateOnly.FromDateTime(DateTime.UtcNow.AHoraColombia());

    /// <summary>Hora local de Colombia (UTC-5) expresada en UTC, como la maneja el sistema.</summary>
    private static DateTime HoraLocalEnUtc(DateOnly fecha, int hora, int minuto) =>
        fecha.ToDateTime(new TimeOnly(hora, minuto), DateTimeKind.Utc) - HorarioColombia.Offset;

    private static async Task<(Tenant tenant, ServicioReservable servicio, ApplicationUser paciente)> SembrarAsync(
        ApplicationDbContext db, bool agendaEnLinea = true, string diasLaborales = "0,1,2,3,4,5,6")
    {
        var tenant = new Tenant
        {
            Nombre = "Consultorio de Prueba",
            Nit = $"9{Random.Shared.Next(10000000, 99999999)}-1",
            Slug = $"consultorio-{Guid.NewGuid():N}",
            EmailContacto = "contacto@pruebas.co",
            DiasLaborales = diasLaborales, // por defecto todos los días, para no depender del día en que corra el test
            HoraAperturaLocal = new TimeOnly(8, 0),
            HoraCierreLocal = new TimeOnly(18, 0),
            PermiteAutoagendamiento = agendaEnLinea
        };

        var servicio = new ServicioReservable
        {
            TenantId = tenant.Id,
            Nombre = "Consulta odontológica",
            DuracionMinutos = 30,
            Precio = 85000m,
            Activo = true
        };

        var paciente = CrearPaciente(tenant.Id);

        db.Tenants.Add(tenant);
        db.Servicios.Add(servicio);
        db.Users.Add(paciente);
        await db.SaveChangesAsync();
        return (tenant, servicio, paciente);
    }

    private static ApplicationUser CrearPaciente(Guid tenantId)
    {
        var email = $"paciente-{Guid.NewGuid():N}@pruebas.co";
        return new ApplicationUser
        {
            UserName = email,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            NormalizedUserName = email.ToUpperInvariant(),
            NombreCompleto = "Paciente de Prueba",
            TipoDocumento = TipoDocumento.CC,
            NumeroDocumento = Random.Shared.Next(10000000, 99999999).ToString(), // índice único por institución
            TenantId = tenantId
        };
    }

    [Fact]
    public async Task AgendarAsync_EnHorarioLibre_CreaLaCitaPendienteDelPaciente()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente) = await SembrarAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;

        var manana = HoyEnColombia().AddDays(1);
        var resultado = await CrearServicio(db).AgendarAsync(tenant.Id, paciente.Id, servicio.Id, HoraLocalEnUtc(manana, 9, 0), "  primera consulta  ");

        Assert.True(resultado.EsExitoso, string.Join(" ", resultado.Errores));
        var reserva = await db.Reservas.SingleAsync(r => r.Id == resultado.Valor);
        Assert.Equal(paciente.Id, reserva.ClienteId);
        Assert.Equal(EstadoReserva.Pendiente, reserva.Estado);
        Assert.Equal(HoraLocalEnUtc(manana, 9, 0), reserva.FechaInicioUtc);
        Assert.Equal("primera consulta", reserva.Notas);
    }

    [Fact]
    public async Task AgendarAsync_ConAgendaEnLineaApagada_FallaYNoMuestraHorarios()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente) = await SembrarAsync(db, agendaEnLinea: false);
        tenantProvider.TenantIdActual = tenant.Id;
        var servicioAuto = CrearServicio(db);
        var manana = HoyEnColombia().AddDays(1);

        var resultado = await servicioAuto.AgendarAsync(tenant.Id, paciente.Id, servicio.Id, HoraLocalEnUtc(manana, 9, 0), null);
        var horarios = await servicioAuto.ObtenerHorariosAsync(tenant.Id, servicio.Id, manana);

        Assert.False(resultado.EsExitoso);
        Assert.Empty(horarios);
        Assert.False(await db.Reservas.AnyAsync(r => r.TenantId == tenant.Id));
    }

    [Theory]
    [InlineData(3, 0)]   // madrugada, fuera del horario de atención
    [InlineData(19, 0)]  // después del cierre
    [InlineData(9, 7)]   // dentro del horario pero desalineado con la duración del servicio
    public async Task AgendarAsync_ConHoraQueElSistemaNoOfreceria_Falla(int hora, int minuto)
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente) = await SembrarAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;

        var resultado = await CrearServicio(db).AgendarAsync(tenant.Id, paciente.Id, servicio.Id, HoraLocalEnUtc(HoyEnColombia().AddDays(1), hora, minuto), null);

        Assert.False(resultado.EsExitoso);
        Assert.False(await db.Reservas.AnyAsync(r => r.TenantId == tenant.Id));
    }

    [Fact]
    public async Task AgendarAsync_HorarioYaOcupado_FallaYDesapareceDeLosHorarios()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente) = await SembrarAsync(db);
        var otroPaciente = CrearPaciente(tenant.Id);
        db.Users.Add(otroPaciente);
        await db.SaveChangesAsync();
        tenantProvider.TenantIdActual = tenant.Id;
        var servicioAuto = CrearServicio(db);
        var manana = HoyEnColombia().AddDays(1);
        var nueveAm = HoraLocalEnUtc(manana, 9, 0);

        var primero = await servicioAuto.AgendarAsync(tenant.Id, paciente.Id, servicio.Id, nueveAm, null);
        var segundo = await servicioAuto.AgendarAsync(tenant.Id, otroPaciente.Id, servicio.Id, nueveAm, null);
        var horarios = await servicioAuto.ObtenerHorariosAsync(tenant.Id, servicio.Id, manana);

        Assert.True(primero.EsExitoso);
        Assert.False(segundo.EsExitoso);
        Assert.DoesNotContain(nueveAm, horarios);
        Assert.Contains(HoraLocalEnUtc(manana, 9, 30), horarios);
    }

    [Fact]
    public async Task AgendarAsync_AlLlegarAlTopeDeCitasFuturas_RechazaLaSiguiente()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente) = await SembrarAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;
        var servicioAuto = CrearServicio(db);
        var manana = HoyEnColombia().AddDays(1);

        for (var i = 0; i < IAutoagendamientoService.MaxCitasFuturasPorPaciente; i++)
        {
            var ok = await servicioAuto.AgendarAsync(tenant.Id, paciente.Id, servicio.Id, HoraLocalEnUtc(manana, 9 + i, 0), null);
            Assert.True(ok.EsExitoso, string.Join(" ", ok.Errores));
        }

        var extra = await servicioAuto.AgendarAsync(tenant.Id, paciente.Id, servicio.Id, HoraLocalEnUtc(manana, 15, 0), null);

        Assert.False(extra.EsExitoso);
        Assert.Equal(IAutoagendamientoService.MaxCitasFuturasPorPaciente, await db.Reservas.CountAsync(r => r.ClienteId == paciente.Id));
    }

    [Fact]
    public async Task AgendarAsync_MasAllaDelLimiteDeDias_Falla()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente) = await SembrarAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;
        var servicioAuto = CrearServicio(db);
        var lejos = HoyEnColombia().AddDays(IAutoagendamientoService.DiasMaximosAnticipacion + 1);

        var resultado = await servicioAuto.AgendarAsync(tenant.Id, paciente.Id, servicio.Id, HoraLocalEnUtc(lejos, 9, 0), null);

        Assert.False(resultado.EsExitoso);
        Assert.Empty(await servicioAuto.ObtenerHorariosAsync(tenant.Id, servicio.Id, lejos));
        Assert.Empty(await servicioAuto.ObtenerHorariosAsync(tenant.Id, servicio.Id, HoyEnColombia().AddDays(-1)));
    }

    [Fact]
    public async Task AgendarAsync_PacienteDeOtraInstitucion_Falla()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, _) = await SembrarAsync(db);
        var (_, _, pacienteAjeno) = await SembrarAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;

        var resultado = await CrearServicio(db).AgendarAsync(tenant.Id, pacienteAjeno.Id, servicio.Id, HoraLocalEnUtc(HoyEnColombia().AddDays(1), 9, 0), null);

        Assert.False(resultado.EsExitoso);
        Assert.False(await db.Reservas.AnyAsync(r => r.TenantId == tenant.Id));
    }

    [Fact]
    public async Task AgendarAsync_NotasMuyLargas_SeRecortan()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente) = await SembrarAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;

        var resultado = await CrearServicio(db).AgendarAsync(tenant.Id, paciente.Id, servicio.Id, HoraLocalEnUtc(HoyEnColombia().AddDays(1), 10, 0), new string('x', 2000));

        Assert.True(resultado.EsExitoso);
        Assert.Equal(500, (await db.Reservas.SingleAsync(r => r.Id == resultado.Valor)).Notas!.Length);
    }

    [Fact]
    public async Task DiaInicialAsync_SaltaLosDiasNoLaborales()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var esperado = HoyEnColombia().AddDays(2);
        var (tenant, _, _) = await SembrarAsync(db, diasLaborales: ((int)esperado.DayOfWeek).ToString());
        tenantProvider.TenantIdActual = tenant.Id;

        Assert.Equal(esperado, await CrearServicio(db).DiaInicialAsync(tenant.Id));
    }
}
