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
        new(db, new NoOpEmailService(), CrearListaEsperaService(db), NullLogger<ReservaService>.Instance);

    private static ListaEsperaService CrearListaEsperaService(NexusCol.Infrastructure.Persistence.ApplicationDbContext db) =>
        new(db, new NoOpEmailService(), new NoOpSmsService(), new NoOpWhatsAppService(), NullLogger<ListaEsperaService>.Instance);

    private static async Task<(Tenant tenant, ServicioReservable servicio, ApplicationUser paciente)> SembrarNegocioAsync(
        NexusCol.Infrastructure.Persistence.ApplicationDbContext db)
    {
        var tenant = new Tenant
        {
            Nombre = "Clínica de Prueba",
            // Nit tiene índice único: no puede repetirse entre los tenants que siembra cada test
            // en el mismo contenedor Postgres compartido (ver PostgresContainerFixture).
            Nit = $"9{Random.Shared.Next(10000000, 99999999)}-1",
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

        // Email/UserName únicos por llamada: Identity tiene un índice único real sobre NormalizedUserName
        // ("UserNameIndex"), así que hay que derivarlo del mismo valor, no hardcodearlo aparte.
        var emailPaciente = $"paciente-{Guid.NewGuid():N}@pruebas.co";
        var paciente = new ApplicationUser
        {
            UserName = emailPaciente,
            Email = emailPaciente,
            NormalizedEmail = emailPaciente.ToUpperInvariant(),
            NormalizedUserName = emailPaciente.ToUpperInvariant(),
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
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente) = await SembrarNegocioAsync(db);

        // El filtro global multi-tenant de ApplicationDbContext exige que TenantIdActual esté seteado
        // ANTES de cualquier consulta — en producción lo hace el middleware al resolver el tenant de la
        // petición; acá lo simulamos a mano, recién después de sembrar los datos.
        tenantProvider.TenantIdActual = tenant.Id;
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
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente) = await SembrarNegocioAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;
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
        var tenantProviderSetup = new FakeTenantProvider();
        await using var dbSetup = fixture.CreateDbContext(tenantProviderSetup);
        var (tenantA, servicioA, pacienteA) = await SembrarNegocioAsync(dbSetup);
        var (tenantB, servicioB, pacienteB) = await SembrarNegocioAsync(dbSetup);

        var reservaServiceSetup = CrearServicio(dbSetup);
        var inicio = DateTime.UtcNow.AddDays(3).Date.AddHours(9);

        // Cada creación necesita que TenantIdActual apunte al tenant dueño de esa reserva — igual que en
        // producción, donde cada request trae su propio tenant resuelto.
        tenantProviderSetup.TenantIdActual = tenantA.Id;
        var creacionA = await reservaServiceSetup.CrearReservaAsync(tenantA.Id, pacienteA.Id, new CrearReservaRequest { ServicioId = servicioA.Id, FechaInicioUtc = inicio });
        Assert.True(creacionA.EsExitoso, string.Join(" ", creacionA.Errores));

        tenantProviderSetup.TenantIdActual = tenantB.Id;
        var creacionB = await reservaServiceSetup.CrearReservaAsync(tenantB.Id, pacienteB.Id, new CrearReservaRequest { ServicioId = servicioB.Id, FechaInicioUtc = inicio });
        Assert.True(creacionB.EsExitoso, string.Join(" ", creacionB.Errores));

        // Nos "logueamos" como tenant A (nuevo DbContext con el filtro apuntando a A) y consultamos todas las reservas.
        var tenantProviderA = new FakeTenantProvider { TenantIdActual = tenantA.Id };
        await using var dbComoTenantA = fixture.CreateDbContext(tenantProviderA);

        var reservasVisibles = await dbComoTenantA.Reservas.ToListAsync();

        Assert.Single(reservasVisibles);
        Assert.All(reservasVisibles, r => Assert.Equal(tenantA.Id, r.TenantId));

        // Confirmamos que la reserva de B sí existe en la base (no es que falló crearla), solo que el filtro la
        // esconde. Acotado a los tenants de este test: el contenedor Postgres se comparte entre los tests de la
        // clase (ver PostgresContainerFixture), así que contar "toda la tabla" arrastraría filas de otros tests.
        var todasSinFiltro = await dbComoTenantA.Reservas
            .IgnoreQueryFilters()
            .Where(r => r.TenantId == tenantA.Id || r.TenantId == tenantB.Id)
            .ToListAsync();
        Assert.Equal(2, todasSinFiltro.Count);
    }
}
