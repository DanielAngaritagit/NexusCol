using Microsoft.EntityFrameworkCore;
using NexusCol.Domain.Entities;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Identity;
using NexusCol.Infrastructure.Persistence;
using NexusCol.Infrastructure.Reportes;
using Xunit;

namespace NexusCol.Tests.Integration;

public class ReporteServiceIntegrationTests(PostgresContainerFixture fixture) : IClassFixture<PostgresContainerFixture>
{
    private static async Task<(Tenant tenant, ServicioReservable servicio, ApplicationUser paciente, ApplicationUser operador)> SembrarNegocioAsync(ApplicationDbContext db)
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

        ApplicationUser NuevoUsuario(string nombre)
        {
            var email = $"usuario-{Guid.NewGuid():N}@pruebas.co";
            return new ApplicationUser
            {
                UserName = email,
                Email = email,
                NormalizedEmail = email.ToUpperInvariant(),
                NormalizedUserName = email.ToUpperInvariant(),
                NombreCompleto = nombre,
                TipoDocumento = TipoDocumento.CC,
                NumeroDocumento = $"{Random.Shared.Next(100000000, 999999999)}",
                TenantId = tenant.Id
            };
        }

        var paciente = NuevoUsuario("Paciente de Prueba");
        var operador = NuevoUsuario("Dra. Prueba");

        db.Tenants.Add(tenant);
        db.Servicios.Add(servicio);
        db.Users.AddRange(paciente, operador);
        await db.SaveChangesAsync();

        return (tenant, servicio, paciente, operador);
    }

    private static Reserva NuevaReserva(Tenant tenant, ServicioReservable servicio, ApplicationUser paciente, ApplicationUser? operador,
        EstadoReserva estado, decimal? totalPagoAprobado = null)
    {
        var inicio = DateTime.UtcNow.Date.AddHours(10);
        var reserva = new Reserva
        {
            TenantId = tenant.Id,
            ServicioId = servicio.Id,
            ClienteId = paciente.Id,
            OperadorId = operador?.Id,
            FechaInicioUtc = inicio,
            FechaFinUtc = inicio.AddMinutes(servicio.DuracionMinutos),
            Estado = estado
        };

        if (totalPagoAprobado is { } total)
        {
            reserva.Pago = new Pago
            {
                TenantId = tenant.Id,
                Total = total,
                Estado = EstadoPago.Aprobado,
                MetodoPago = "Tarjeta de crédito",
                ReferenciaTransaccion = Guid.NewGuid().ToString("N")
            };
        }

        return reserva;
    }

    [Fact]
    public async Task ObtenerMetricasAsync_ConCitasCompletadasYNoShow_CalculaTasaDeInasistenciaSoloSobreLasQueYaOcurrieron()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente, operador) = await SembrarNegocioAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;

        // 2 completadas, 1 no-show -> universo de 3, tasa de inasistencia = 1/3 = 33.3%.
        // La Pendiente (cita futura) y la Cancelada NO deben contar en el universo de inasistencia.
        db.Reservas.AddRange(
            NuevaReserva(tenant, servicio, paciente, operador, EstadoReserva.Completada, totalPagoAprobado: 50000m),
            NuevaReserva(tenant, servicio, paciente, operador, EstadoReserva.Completada, totalPagoAprobado: 50000m),
            NuevaReserva(tenant, servicio, paciente, operador, EstadoReserva.NoShow),
            NuevaReserva(tenant, servicio, paciente, operador, EstadoReserva.Pendiente),
            NuevaReserva(tenant, servicio, paciente, operador, EstadoReserva.Cancelada));
        await db.SaveChangesAsync();

        var reporteService = new ReporteService(db);
        var metricas = await reporteService.ObtenerMetricasAsync(tenant.Id);

        Assert.Equal(5, metricas.TotalReservasMes);
        Assert.Equal(33.3m, metricas.TasaInasistenciaPorcentaje);
    }

    [Fact]
    public async Task ObtenerMetricasAsync_SinCitasQueYaOcurrieron_TasaDeInasistenciaEsCero()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente, operador) = await SembrarNegocioAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;

        db.Reservas.Add(NuevaReserva(tenant, servicio, paciente, operador, EstadoReserva.Pendiente));
        await db.SaveChangesAsync();

        var reporteService = new ReporteService(db);
        var metricas = await reporteService.ObtenerMetricasAsync(tenant.Id);

        Assert.Equal(0m, metricas.TasaInasistenciaPorcentaje);
    }

    [Fact]
    public async Task ObtenerMetricasAsync_ConVariosOperadores_AgrupaCargaEIngresosPorOperador()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente, operadorA) = await SembrarNegocioAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;

        var operadorB = new ApplicationUser
        {
            UserName = $"op2-{Guid.NewGuid():N}@pruebas.co",
            Email = $"op2-{Guid.NewGuid():N}@pruebas.co",
            NombreCompleto = "Dr. Segundo",
            TipoDocumento = TipoDocumento.CC,
            NumeroDocumento = $"{Random.Shared.Next(100000000, 999999999)}",
            TenantId = tenant.Id
        };
        db.Users.Add(operadorB);

        db.Reservas.AddRange(
            NuevaReserva(tenant, servicio, paciente, operadorA, EstadoReserva.Completada, totalPagoAprobado: 80000m),
            NuevaReserva(tenant, servicio, paciente, operadorA, EstadoReserva.NoShow),
            NuevaReserva(tenant, servicio, paciente, operadorB, EstadoReserva.Completada, totalPagoAprobado: 30000m),
            // Sin operador asignado: no debe aparecer en el desglose por operador.
            NuevaReserva(tenant, servicio, paciente, null, EstadoReserva.Pendiente));
        await db.SaveChangesAsync();

        var reporteService = new ReporteService(db);
        var metricas = await reporteService.ObtenerMetricasAsync(tenant.Id);

        Assert.Equal(2, metricas.MetricasPorOperador.Count);

        var metricaA = metricas.MetricasPorOperador.Single(o => o.Nombre == "Dra. Prueba");
        Assert.Equal(2, metricaA.TotalReservas);
        Assert.Equal(1, metricaA.Completadas);
        Assert.Equal(1, metricaA.NoShow);
        Assert.Equal(80000m, metricaA.IngresosGenerados);

        var metricaB = metricas.MetricasPorOperador.Single(o => o.Nombre == "Dr. Segundo");
        Assert.Equal(1, metricaB.TotalReservas);
        Assert.Equal(30000m, metricaB.IngresosGenerados);
    }
}
