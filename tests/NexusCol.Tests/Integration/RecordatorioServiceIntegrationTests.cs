using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NexusCol.Domain.Entities;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Identity;
using NexusCol.Infrastructure.Persistence;
using NexusCol.Infrastructure.Services;
using Xunit;

namespace NexusCol.Tests.Integration;

/// <summary>
/// El job de recordatorios corre fuera de un request HTTP (no hay tenant "actual" resuelto), así que estas
/// pruebas construyen el DbContext con un FakeTenantProvider SIN tenant seteado al llamar al servicio —
/// igual que en producción — para confirmar que igual encuentra reservas de cualquier tenant.
/// </summary>
public class RecordatorioServiceIntegrationTests(PostgresContainerFixture fixture) : IClassFixture<PostgresContainerFixture>
{
    private static RecordatorioService CrearServicio(
        ApplicationDbContext db, NoOpEmailService email, NoOpSmsService sms, NoOpWhatsAppService whatsApp, int horasAntes = 24) =>
        new(db, email, sms, whatsApp, Options.Create(new RecordatorioSettings { HorasAntes = horasAntes }), NullLogger<RecordatorioService>.Instance);

    private static async Task<(Tenant tenant, ServicioReservable servicio, ApplicationUser paciente)> SembrarNegocioAsync(ApplicationDbContext db)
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

        var emailPaciente = $"paciente-{Guid.NewGuid():N}@pruebas.co";
        var paciente = new ApplicationUser
        {
            UserName = emailPaciente,
            Email = emailPaciente,
            NormalizedEmail = emailPaciente.ToUpperInvariant(),
            NormalizedUserName = emailPaciente.ToUpperInvariant(),
            NombreCompleto = "Paciente de Prueba",
            PhoneNumber = "3001234567",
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

    private static Reserva NuevaReserva(Tenant tenant, ServicioReservable servicio, ApplicationUser paciente, DateTime fechaInicioUtc,
        EstadoReserva estado = EstadoReserva.Pendiente, DateTime? recordatorioEnviadoUtc = null) => new()
    {
        TenantId = tenant.Id,
        ServicioId = servicio.Id,
        ClienteId = paciente.Id,
        FechaInicioUtc = fechaInicioUtc,
        FechaFinUtc = fechaInicioUtc.AddMinutes(servicio.DuracionMinutos),
        Estado = estado,
        RecordatorioEnviadoUtc = recordatorioEnviadoUtc
    };

    [Fact]
    public async Task EnviarRecordatoriosPendientesAsync_ReservaDentroDeLaVentana_MandaPorLosTresCanalesYMarcaComoEnviado()
    {
        var tenantProviderSetup = new FakeTenantProvider();
        await using var dbSetup = fixture.CreateDbContext(tenantProviderSetup);
        var (tenant, servicio, paciente) = await SembrarNegocioAsync(dbSetup);

        tenantProviderSetup.TenantIdActual = tenant.Id;
        var reserva = NuevaReserva(tenant, servicio, paciente, DateTime.UtcNow.AddHours(5));
        dbSetup.Reservas.Add(reserva);
        await dbSetup.SaveChangesAsync();

        // Simula el job real: sin tenant resuelto (no hay HTTP request detrás de un job en background).
        var tenantProviderJob = new FakeTenantProvider { TenantIdActual = null };
        await using var dbJob = fixture.CreateDbContext(tenantProviderJob);
        var email = new NoOpEmailService();
        var sms = new NoOpSmsService();
        var whatsApp = new NoOpWhatsAppService();
        var recordatorioService = CrearServicio(dbJob, email, sms, whatsApp);

        var procesadas = await recordatorioService.EnviarRecordatoriosPendientesAsync();

        Assert.Equal(1, procesadas);
        Assert.Single(email.Enviados);
        Assert.Single(sms.Enviados);
        Assert.Single(whatsApp.Enviados);
        // La normalización a E.164 (+57...) es responsabilidad de TwilioSmsService/TwilioWhatsAppService,
        // no de RecordatorioService — acá solo confirmamos que reenvía el número tal como lo tiene el paciente.
        Assert.Equal(paciente.PhoneNumber, sms.Enviados[0].Numero);

        await using var dbVerificacion = fixture.CreateDbContext(new FakeTenantProvider { TenantIdActual = tenant.Id });
        var reservaActualizada = await dbVerificacion.Reservas.SingleAsync(r => r.Id == reserva.Id);
        Assert.NotNull(reservaActualizada.RecordatorioEnviadoUtc);
    }

    [Fact]
    public async Task EnviarRecordatoriosPendientesAsync_ReservaFueraDeLaVentanaOYaNotificadaOCancelada_NoManda()
    {
        var tenantProviderSetup = new FakeTenantProvider();
        await using var dbSetup = fixture.CreateDbContext(tenantProviderSetup);
        var (tenant, servicio, paciente) = await SembrarNegocioAsync(dbSetup);
        tenantProviderSetup.TenantIdActual = tenant.Id;

        // Muy lejos en el futuro (fuera de la ventana de 24h por defecto).
        dbSetup.Reservas.Add(NuevaReserva(tenant, servicio, paciente, DateTime.UtcNow.AddDays(3)));
        // Dentro de la ventana pero ya se le mandó el recordatorio antes.
        dbSetup.Reservas.Add(NuevaReserva(tenant, servicio, paciente, DateTime.UtcNow.AddHours(5), recordatorioEnviadoUtc: DateTime.UtcNow.AddMinutes(-10)));
        // Dentro de la ventana pero cancelada.
        dbSetup.Reservas.Add(NuevaReserva(tenant, servicio, paciente, DateTime.UtcNow.AddHours(5), estado: EstadoReserva.Cancelada));
        await dbSetup.SaveChangesAsync();

        var tenantProviderJob = new FakeTenantProvider { TenantIdActual = null };
        await using var dbJob = fixture.CreateDbContext(tenantProviderJob);
        var email = new NoOpEmailService();
        var sms = new NoOpSmsService();
        var whatsApp = new NoOpWhatsAppService();
        var recordatorioService = CrearServicio(dbJob, email, sms, whatsApp);

        var procesadas = await recordatorioService.EnviarRecordatoriosPendientesAsync();

        Assert.Equal(0, procesadas);
        Assert.Empty(email.Enviados);
        Assert.Empty(sms.Enviados);
        Assert.Empty(whatsApp.Enviados);
    }
}
