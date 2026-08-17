using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NexusCol.Application.DTOs;
using NexusCol.Domain.Entities;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Identity;
using NexusCol.Infrastructure.Services;
using Xunit;

namespace NexusCol.Tests.Integration;

/// <summary>
/// Pruebas de ReservaService contra un Postgres real (Testcontainers), no un fake en memoria — requieren
/// Docker corriendo en la máquina que ejecuta los tests. Ver PostgresContainerFixture para el porqué.
/// </summary>
public class ReservaServiceIntegrationTests(PostgresContainerFixture fixture) : IClassFixture<PostgresContainerFixture>
{
    private static ReservaService CrearServicio(NexusCol.Infrastructure.Persistence.ApplicationDbContext db) =>
        new(db, new NoOpEmailService(), NullLogger<ReservaService>.Instance);

    private static async Task<(Tenant tenant, ServicioReservable servicio, ApplicationUser paciente)> SembrarNegocioAsync(
        NexusCol.Infrastructure.Persistence.ApplicationDbContext db)
    {
        var tenant = new Tenant
        {
            Nombre = "Clínica de Prueba",
            Nit = "900123456-8",
            Slug = $"clinica-{Guid.NewGuid():N}",
            EmailContacto = "contacto@pruebas.co",
            DiasLaborales = "0,1,2,3,4,5,6" // todos los días habilitados, para no depender del día en que corra el test
        };

        var servicio = new ServicioReservable
        {
            TenantId = tenant.Id,
            Nombre = "Consulta de prueba",
            DuracionMinutos = 30,
            Precio = 50000m,
            Activo = true
        };

        var paciente = new ApplicationUser
        {
            UserName = $"paciente-{Guid.NewGuid():N}@pruebas.co",
            Email = $"paciente-{Guid.NewGuid():N}@pruebas.co",
            NormalizedEmail = "PACIENTE@PRUEBAS.CO",
            NormalizedUserName = "PACIENTE@PRUEBAS.CO",
            NombreCompleto = "Paciente de Prueba",
            TipoDocumento = TipoDocumento.CC,
            NumeroDocumento = "1000000001",
            TenantId = tenant.Id
        };

        db.Tenants.Add(tenant);
        db.Servicios.Add(servicio);
        db.Users.Add(paciente);
        await db.SaveChangesAsync();

        return (tenant, servicio, paciente);
    }

    [Fact]
    public async Task CrearReservaAsync_EnHorarioLibre_PersisteConEstadoPendiente()
    {
        await using var db = fixture.CreateDbContext(new FakeTenantProvider());
        var (tenant, servicio, paciente) = await SembrarNegocioAsync(db);
        var reservaService = CrearServicio(db);

        var inicio = DateTime.UtcNow.AddDays(1).Date.AddHours(14);
        var resultado = await reservaService.CrearReservaAsync(tenant.Id, paciente.Id, new CrearReservaRequest
        {
            ServicioId = servicio.Id,
            FechaInicioUtc = inicio
        });

        Assert.True(resultado.EsExitoso, string.Join(" ", resultado.Errores));

        var reservaGuardada = await db.Reservas.SingleAsync(r => r.Id == resultado.Valor);
        Assert.Equal(EstadoReserva.Pendiente, reservaGuardada.Estado);
        Assert.Equal(paciente.Id, reservaGuardada.ClienteId);
        Assert.Equal(inicio.AddMinutes(servicio.DuracionMinutos), reservaGuardada.FechaFinUtc);
    }

    [Fact]
    public async Task CrearReservaAsync_EnHorarioYaOcupado_RechazaLaReserva()
    {
        await using var db = fixture.CreateDbContext(new FakeTenantProvider());
        var (tenant, servicio, paciente) = await SembrarNegocioAsync(db);
        var reservaService = CrearServicio(db);
        var inicio = DateTime.UtcNow.AddDays(2).Date.AddHours(10);

        var primera = await reservaService.CrearReservaAsync(tenant.Id, paciente.Id, new CrearReservaRequest
        {
            ServicioId = servicio.Id,
            FechaInicioUtc = inicio
        });
        Assert.True(primera.EsExitoso);

        // Mismo servicio, mismo horario exacto: debe chocar con la reserva recién creada.
        var segunda = await reservaService.CrearReservaAsync(tenant.Id, paciente.Id, new CrearReservaRequest
        {
            ServicioId = servicio.Id,
            FechaInicioUtc = inicio
        });

        Assert.False(segunda.EsExitoso);
        Assert.Contains(segunda.Errores, e => e.Contains("disponible", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task FiltroGlobalMultiTenant_UnTenantNuncaVeReservasDeOtroTenant()
    {
        await using var dbSetup = fixture.CreateDbContext(new FakeTenantProvider());
        var (tenantA, servicioA, pacienteA) = await SembrarNegocioAsync(dbSetup);
        var (tenantB, servicioB, pacienteB) = await SembrarNegocioAsync(dbSetup);

        var servicioParaA = CrearServicio(dbSetup);
        var inicio = DateTime.UtcNow.AddDays(3).Date.AddHours(9);

        await servicioParaA.CrearReservaAsync(tenantA.Id, pacienteA.Id, new CrearReservaRequest { ServicioId = servicioA.Id, FechaInicioUtc = inicio });
        await servicioParaA.CrearReservaAsync(tenantB.Id, pacienteB.Id, new CrearReservaRequest { ServicioId = servicioB.Id, FechaInicioUtc = inicio });

        // Nos "logueamos" como tenant A (nuevo DbContext con el filtro apuntando a A) y consultamos todas las reservas.
        var tenantProviderA = new FakeTenantProvider { TenantIdActual = tenantA.Id };
        await using var dbComoTenantA = fixture.CreateDbContext(tenantProviderA);

        var reservasVisibles = await dbComoTenantA.Reservas.ToListAsync();

        Assert.Single(reservasVisibles);
        Assert.All(reservasVisibles, r => Assert.Equal(tenantA.Id, r.TenantId));

        // Confirmamos que la reserva de B sí existe en la base (no es que falló crearla), solo que el filtro la esconde.
        var todasSinFiltro = await dbComoTenantA.Reservas.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(2, todasSinFiltro.Count);
    }
}
