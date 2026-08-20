using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NexusCol.Application.DTOs;
using NexusCol.Domain.Entities;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Identity;
using NexusCol.Infrastructure.Persistence;
using NexusCol.Infrastructure.Services;
using Xunit;

namespace NexusCol.Tests.Integration;

public class ListaEsperaServiceIntegrationTests(PostgresContainerFixture fixture) : IClassFixture<PostgresContainerFixture>
{
    private static ListaEsperaService CrearServicio(ApplicationDbContext db, NoOpEmailService email, NoOpSmsService sms, NoOpWhatsAppService whatsApp) =>
        new(db, email, sms, whatsApp, NullLogger<ListaEsperaService>.Instance);

    private static ReservaService CrearReservaServicio(ApplicationDbContext db, ListaEsperaService listaEspera) =>
        new(db, new NoOpEmailService(), listaEspera, NullLogger<ReservaService>.Instance);

    private static async Task<(Tenant tenant, ServicioReservable servicio, ApplicationUser pacienteA, ApplicationUser pacienteB)> SembrarNegocioAsync(ApplicationDbContext db)
    {
        var tenant = new Tenant
        {
            Nombre = "Clínica de Prueba",
            Nit = $"9{Random.Shared.Next(10000000, 99999999)}-1",
            Slug = $"clinica-{Guid.NewGuid():N}",
            EmailContacto = "contacto@pruebas.co",
            DiasLaborales = "0,1,2,3,4,5,6"
        };

        var servicio = new ServicioReservable
        {
            TenantId = tenant.Id,
            Nombre = "Consulta de prueba",
            DuracionMinutos = 30,
            Precio = 50000m,
            Activo = true
        };

        ApplicationUser NuevoPaciente(string nombre)
        {
            var email = $"paciente-{Guid.NewGuid():N}@pruebas.co";
            return new ApplicationUser
            {
                UserName = email,
                Email = email,
                NormalizedEmail = email.ToUpperInvariant(),
                NormalizedUserName = email.ToUpperInvariant(),
                NombreCompleto = nombre,
                PhoneNumber = "3001234567",
                TipoDocumento = TipoDocumento.CC,
                NumeroDocumento = $"{Random.Shared.Next(100000000, 999999999)}",
                TenantId = tenant.Id
            };
        }

        var pacienteA = NuevoPaciente("Paciente A (primero en la fila)");
        var pacienteB = NuevoPaciente("Paciente B (segundo en la fila)");

        db.Tenants.Add(tenant);
        db.Servicios.Add(servicio);
        db.Users.AddRange(pacienteA, pacienteB);
        await db.SaveChangesAsync();

        return (tenant, servicio, pacienteA, pacienteB);
    }

    [Fact]
    public async Task CancelarReservaAsync_ConGenteEnEspera_NotificaATodosLosCandidatosEnOrdenFifo()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, pacienteA, pacienteB) = await SembrarNegocioAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;

        // A se anotó primero, B segundo — la notificación debe respetar ese orden (FIFO).
        var emailListaEspera = new NoOpEmailService();
        var smsListaEspera = new NoOpSmsService();
        var whatsAppListaEspera = new NoOpWhatsAppService();
        var listaEsperaService = CrearServicio(db, emailListaEspera, smsListaEspera, whatsAppListaEspera);

        var altaA = await listaEsperaService.AgregarAsync(tenant.Id, new AgregarAListaEsperaRequest { ServicioId = servicio.Id, ClienteId = pacienteA.Id });
        Assert.True(altaA.EsExitoso);
        var altaB = await listaEsperaService.AgregarAsync(tenant.Id, new AgregarAListaEsperaRequest { ServicioId = servicio.Id, ClienteId = pacienteB.Id });
        Assert.True(altaB.EsExitoso);

        // Se agenda y luego se cancela una reserva de ese mismo servicio: eso es lo que debe disparar el aviso.
        var reservaService = CrearReservaServicio(db, listaEsperaService);
        var inicio = DateTime.UtcNow.AddDays(1).Date.AddHours(14);
        var creacion = await reservaService.CrearReservaAsync(tenant.Id, pacienteA.Id, new NexusCol.Application.DTOs.CrearReservaRequest
        {
            ServicioId = servicio.Id,
            FechaInicioUtc = inicio
        });
        Assert.True(creacion.EsExitoso);

        var cancelacion = await reservaService.CancelarReservaAsync(tenant.Id, creacion.Valor, pacienteA.Id, "Ya no puede asistir.");
        Assert.True(cancelacion.EsExitoso);

        // Con solo 2 personas en la fila y hasta 3 candidatos por cupo (CandidatosPorCupo), se avisa a ambas.
        Assert.Equal(2, emailListaEspera.Enviados.Count);
        Assert.Equal(2, smsListaEspera.Enviados.Count);
        Assert.Equal(2, whatsAppListaEspera.Enviados.Count);

        var entradas = await db.ListasEspera.OrderBy(l => l.CreatedAtUtc).ToListAsync();
        Assert.Equal(2, entradas.Count);
        Assert.All(entradas, e => Assert.Equal(EstadoListaEspera.Notificada, e.Estado));
        Assert.All(entradas, e => Assert.NotNull(e.NotificadaUtc));

        // El orden de notificación respeta FIFO: A (primero en anotarse) antes que B.
        Assert.Equal(pacienteA.Email, emailListaEspera.Enviados[0].Destinatario);
        Assert.Equal(pacienteB.Email, emailListaEspera.Enviados[1].Destinatario);
    }

    [Fact]
    public async Task NotificarCupoLiberadoAsync_ConFechaDeseadaDistinta_NoNotifica()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, pacienteA, _) = await SembrarNegocioAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;

        var email = new NoOpEmailService();
        var sms = new NoOpSmsService();
        var whatsApp = new NoOpWhatsAppService();
        var listaEsperaService = CrearServicio(db, email, sms, whatsApp);

        // El paciente solo puede un día específico, muy distinto al que se liberó.
        var fechaDeseada = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(20));
        var alta = await listaEsperaService.AgregarAsync(tenant.Id, new AgregarAListaEsperaRequest
        {
            ServicioId = servicio.Id,
            ClienteId = pacienteA.Id,
            FechaDeseada = fechaDeseada
        });
        Assert.True(alta.EsExitoso);

        await listaEsperaService.NotificarCupoLiberadoAsync(tenant.Id, servicio.Id, DateTime.UtcNow.AddDays(1));

        Assert.Empty(email.Enviados);
        Assert.Empty(sms.Enviados);
        Assert.Empty(whatsApp.Enviados);

        var entrada = await db.ListasEspera.SingleAsync(l => l.Id == alta.Valor);
        Assert.Equal(EstadoListaEspera.Activa, entrada.Estado);
    }
}
