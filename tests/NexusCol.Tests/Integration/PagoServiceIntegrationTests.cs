using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NexusCol.Domain.Entities;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Identity;
using NexusCol.Infrastructure.Persistence;
using NexusCol.Infrastructure.Services;
using Xunit;

namespace NexusCol.Tests.Integration;

public class PagoServiceIntegrationTests(PostgresContainerFixture fixture) : IClassFixture<PostgresContainerFixture>
{
    // Config vacía: PagoService cae al secreto de sandbox por defecto cuando no hay
    // "Pagos:SecretoWebhookSandbox" configurado, que es suficiente para estas pruebas.
    private static readonly IConfiguration Configuracion = new ConfigurationBuilder().Build();

    private static async Task<(Tenant tenant, ServicioReservable servicio, ApplicationUser paciente)> SembrarNegocioAsync(
        ApplicationDbContext db, decimal precioServicio = 100_000m, decimal ivaPorcentaje = 19m)
    {
        var tenant = new Tenant
        {
            Nombre = "Clínica de Prueba",
            Nit = $"9{Random.Shared.Next(10000000, 99999999)}-1",
            Slug = $"clinica-{Guid.NewGuid():N}",
            EmailContacto = "contacto@pruebas.co",
            DiasLaborales = "0,1,2,3,4,5,6",
            IvaPorcentajeDefecto = ivaPorcentaje,
            PermitePropina = true
        };

        var servicio = new ServicioReservable
        {
            TenantId = tenant.Id,
            Nombre = "Consulta de prueba",
            DuracionMinutos = 30,
            Precio = precioServicio,
            Activo = true
        };

        var email = $"paciente-{Guid.NewGuid():N}@pruebas.co";
        var paciente = new ApplicationUser
        {
            UserName = email,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            NormalizedUserName = email.ToUpperInvariant(),
            NombreCompleto = "Paciente de Prueba",
            TipoDocumento = TipoDocumento.CC,
            NumeroDocumento = $"{Random.Shared.Next(100000000, 999999999)}",
            TenantId = tenant.Id
        };

        db.Tenants.Add(tenant);
        db.Servicios.Add(servicio);
        db.Users.Add(paciente);
        await db.SaveChangesAsync();

        return (tenant, servicio, paciente);
    }

    [Fact]
    public async Task CalcularResumenAsync_PacienteParticular_CobraElPrecioCompleto()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente) = await SembrarNegocioAsync(db, precioServicio: 100_000m, ivaPorcentaje: 0m);
        tenantProvider.TenantIdActual = tenant.Id;

        var reserva = new Reserva { TenantId = tenant.Id, ServicioId = servicio.Id, ClienteId = paciente.Id, FechaInicioUtc = DateTime.UtcNow.AddDays(1), FechaFinUtc = DateTime.UtcNow.AddDays(1).AddMinutes(30) };
        db.Reservas.Add(reserva);
        await db.SaveChangesAsync();

        var pagoService = new PagoService(db, Configuracion);
        var resumen = await pagoService.CalcularResumenAsync(tenant.Id, reserva.Id, propinaMonto: 0);

        Assert.True(resumen.EsExitoso);
        Assert.Null(resumen.Valor!.AseguradoraNombre);
        Assert.Equal(0m, resumen.Valor.MontoCubierto);
        Assert.Equal(100_000m, resumen.Valor.Subtotal);
        Assert.Equal(100_000m, resumen.Valor.Total);
    }

    [Fact]
    public async Task CalcularResumenAsync_PacienteAfiliadoAAseguradoraActiva_CobraSoloElCopago()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente) = await SembrarNegocioAsync(db, precioServicio: 100_000m, ivaPorcentaje: 0m);
        tenantProvider.TenantIdActual = tenant.Id;

        var aseguradora = new Aseguradora { TenantId = tenant.Id, Nombre = "Nueva EPS", Nit = "900123456", PorcentajeCobertura = 80m, Activa = true };
        db.Aseguradoras.Add(aseguradora);
        paciente.AseguradoraId = aseguradora.Id;
        await db.SaveChangesAsync();

        var reserva = new Reserva { TenantId = tenant.Id, ServicioId = servicio.Id, ClienteId = paciente.Id, FechaInicioUtc = DateTime.UtcNow.AddDays(1), FechaFinUtc = DateTime.UtcNow.AddDays(1).AddMinutes(30) };
        db.Reservas.Add(reserva);
        await db.SaveChangesAsync();

        var pagoService = new PagoService(db, Configuracion);
        var resumen = await pagoService.CalcularResumenAsync(tenant.Id, reserva.Id, propinaMonto: 0);

        Assert.True(resumen.EsExitoso);
        Assert.Equal("Nueva EPS", resumen.Valor!.AseguradoraNombre);
        Assert.Equal(80_000m, resumen.Valor.MontoCubierto); // 80% de 100.000
        Assert.Equal(20_000m, resumen.Valor.Subtotal);      // copago: el 20% restante
        Assert.Equal(20_000m, resumen.Valor.Total);
    }

    [Fact]
    public async Task CalcularResumenAsync_AseguradoraInactiva_TrataAlPacienteComoParticular()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente) = await SembrarNegocioAsync(db, precioServicio: 100_000m, ivaPorcentaje: 0m);
        tenantProvider.TenantIdActual = tenant.Id;

        var aseguradora = new Aseguradora { TenantId = tenant.Id, Nombre = "EPS Desactivada", Nit = "900999999", PorcentajeCobertura = 80m, Activa = false };
        db.Aseguradoras.Add(aseguradora);
        paciente.AseguradoraId = aseguradora.Id;
        await db.SaveChangesAsync();

        var reserva = new Reserva { TenantId = tenant.Id, ServicioId = servicio.Id, ClienteId = paciente.Id, FechaInicioUtc = DateTime.UtcNow.AddDays(1), FechaFinUtc = DateTime.UtcNow.AddDays(1).AddMinutes(30) };
        db.Reservas.Add(reserva);
        await db.SaveChangesAsync();

        var pagoService = new PagoService(db, Configuracion);
        var resumen = await pagoService.CalcularResumenAsync(tenant.Id, reserva.Id, propinaMonto: 0);

        Assert.True(resumen.EsExitoso);
        Assert.Null(resumen.Valor!.AseguradoraNombre);
        Assert.Equal(100_000m, resumen.Valor.Total);
    }

    [Fact]
    public async Task CalcularResumenAsync_ConIva_SeCalculaSoloSobreElCopago()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente) = await SembrarNegocioAsync(db, precioServicio: 100_000m, ivaPorcentaje: 19m);
        tenantProvider.TenantIdActual = tenant.Id;

        var aseguradora = new Aseguradora { TenantId = tenant.Id, Nombre = "Sura EPS", Nit = "900888888", PorcentajeCobertura = 70m, Activa = true };
        db.Aseguradoras.Add(aseguradora);
        paciente.AseguradoraId = aseguradora.Id;
        await db.SaveChangesAsync();

        var reserva = new Reserva { TenantId = tenant.Id, ServicioId = servicio.Id, ClienteId = paciente.Id, FechaInicioUtc = DateTime.UtcNow.AddDays(1), FechaFinUtc = DateTime.UtcNow.AddDays(1).AddMinutes(30) };
        db.Reservas.Add(reserva);
        await db.SaveChangesAsync();

        var pagoService = new PagoService(db, Configuracion);
        var resumen = await pagoService.CalcularResumenAsync(tenant.Id, reserva.Id, propinaMonto: 0);

        Assert.True(resumen.EsExitoso);
        // Copago (subtotal) = 100.000 * 30% = 30.000; IVA = 19% de 30.000 = 5.700; no de los 100.000 completos.
        Assert.Equal(30_000m, resumen.Valor!.Subtotal);
        Assert.Equal(5_700m, resumen.Valor.IvaMonto);
        Assert.Equal(35_700m, resumen.Valor.Total);
    }
}
