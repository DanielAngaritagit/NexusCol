using Microsoft.EntityFrameworkCore;
using NexusCol.Application.DTOs;
using NexusCol.Domain.Entities;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Identity;
using NexusCol.Infrastructure.Persistence;
using NexusCol.Infrastructure.Services;
using Xunit;

namespace NexusCol.Tests.Integration;

public class NotaClinicaServiceIntegrationTests(PostgresContainerFixture fixture) : IClassFixture<PostgresContainerFixture>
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

    private static Reserva NuevaReserva(Tenant tenant, ServicioReservable servicio, ApplicationUser paciente, EstadoReserva estado, DateTime? fechaInicioUtc = null) => new()
    {
        TenantId = tenant.Id,
        ServicioId = servicio.Id,
        ClienteId = paciente.Id,
        FechaInicioUtc = fechaInicioUtc ?? DateTime.UtcNow.AddDays(-1),
        FechaFinUtc = (fechaInicioUtc ?? DateTime.UtcNow.AddDays(-1)).AddMinutes(servicio.DuracionMinutos),
        Estado = estado
    };

    [Fact]
    public async Task GuardarAsync_ReservaConfirmada_CreaLaNotaYQuedaVinculadaAlPaciente()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente, operador) = await SembrarNegocioAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;

        var reserva = NuevaReserva(tenant, servicio, paciente, EstadoReserva.Confirmada);
        db.Reservas.Add(reserva);
        await db.SaveChangesAsync();

        var notaClinicaService = new NotaClinicaService(db);
        var resultado = await notaClinicaService.GuardarAsync(tenant.Id, reserva.Id, operador.Id, new GuardarNotaClinicaRequest
        {
            MotivoConsulta = "Dolor de garganta de 3 días de evolución.",
            DiagnosticoCie10 = "j00",
            DiagnosticoDescripcion = "Rinofaringitis aguda",
            Tratamiento = "Reposo, líquidos abundantes, acetaminofén cada 8 horas."
        });

        Assert.True(resultado.EsExitoso, string.Join(" ", resultado.Errores));

        var nota = await db.NotasClinicas.SingleAsync(n => n.ReservaId == reserva.Id);
        Assert.Equal(paciente.Id, nota.PacienteId);
        Assert.Equal(operador.Id, nota.OperadorId);
        // Se normaliza a mayúsculas.
        Assert.Equal("J00", nota.DiagnosticoCie10);
    }

    [Fact]
    public async Task GuardarAsync_ReservaPendiente_Rechaza()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente, operador) = await SembrarNegocioAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;

        var reserva = NuevaReserva(tenant, servicio, paciente, EstadoReserva.Pendiente, DateTime.UtcNow.AddDays(1));
        db.Reservas.Add(reserva);
        await db.SaveChangesAsync();

        var notaClinicaService = new NotaClinicaService(db);
        var resultado = await notaClinicaService.GuardarAsync(tenant.Id, reserva.Id, operador.Id, new GuardarNotaClinicaRequest
        {
            MotivoConsulta = "No debería poder registrarse todavía."
        });

        Assert.False(resultado.EsExitoso);
    }

    [Fact]
    public async Task GuardarAsync_CieConFormatoInvalido_Rechaza()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente, operador) = await SembrarNegocioAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;

        var reserva = NuevaReserva(tenant, servicio, paciente, EstadoReserva.Confirmada);
        db.Reservas.Add(reserva);
        await db.SaveChangesAsync();

        var notaClinicaService = new NotaClinicaService(db);
        var resultado = await notaClinicaService.GuardarAsync(tenant.Id, reserva.Id, operador.Id, new GuardarNotaClinicaRequest
        {
            MotivoConsulta = "Consulta de control.",
            DiagnosticoCie10 = "no-es-un-codigo-valido"
        });

        Assert.False(resultado.EsExitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("CIE-10"));
    }

    [Fact]
    public async Task GuardarAsync_LlamadoDosVeces_ActualizaLaMismaNotaEnVezDeDuplicar()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente, operador) = await SembrarNegocioAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;

        var reserva = NuevaReserva(tenant, servicio, paciente, EstadoReserva.Completada);
        db.Reservas.Add(reserva);
        await db.SaveChangesAsync();

        var notaClinicaService = new NotaClinicaService(db);
        await notaClinicaService.GuardarAsync(tenant.Id, reserva.Id, operador.Id, new GuardarNotaClinicaRequest { MotivoConsulta = "Primera versión." });
        var segundo = await notaClinicaService.GuardarAsync(tenant.Id, reserva.Id, operador.Id, new GuardarNotaClinicaRequest { MotivoConsulta = "Versión corregida." });

        Assert.True(segundo.EsExitoso);
        var notas = await db.NotasClinicas.Where(n => n.ReservaId == reserva.Id).ToListAsync();
        Assert.Single(notas);
        Assert.Equal("Versión corregida.", notas[0].MotivoConsulta);
    }

    [Fact]
    public async Task ObtenerHistorialPacienteAsync_DevuelveConsultasConYSinNotaOrdenadasPorFechaDesc()
    {
        var tenantProvider = new FakeTenantProvider();
        await using var db = fixture.CreateDbContext(tenantProvider);
        var (tenant, servicio, paciente, operador) = await SembrarNegocioAsync(db);
        tenantProvider.TenantIdActual = tenant.Id;

        var reservaAntigua = NuevaReserva(tenant, servicio, paciente, EstadoReserva.Completada, DateTime.UtcNow.AddDays(-30));
        var reservaReciente = NuevaReserva(tenant, servicio, paciente, EstadoReserva.Completada, DateTime.UtcNow.AddDays(-1));
        var reservaCancelada = NuevaReserva(tenant, servicio, paciente, EstadoReserva.Cancelada, DateTime.UtcNow.AddDays(-2));
        db.Reservas.AddRange(reservaAntigua, reservaReciente, reservaCancelada);
        await db.SaveChangesAsync();

        var notaClinicaService = new NotaClinicaService(db);
        await notaClinicaService.GuardarAsync(tenant.Id, reservaReciente.Id, operador.Id, new GuardarNotaClinicaRequest { MotivoConsulta = "Consulta reciente." });
        // reservaAntigua se deja sin nota a propósito, para verificar que igual aparece en el historial.

        var historial = await notaClinicaService.ObtenerHistorialPacienteAsync(tenant.Id, paciente.Id);

        // La cancelada no aparece: no hubo encuentro clínico.
        Assert.Equal(2, historial.Count);
        Assert.Equal(reservaReciente.Id, historial[0].ReservaId);
        Assert.NotNull(historial[0].Nota);
        Assert.Equal(reservaAntigua.Id, historial[1].ReservaId);
        Assert.Null(historial[1].Nota);
    }
}
