using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NexusCol.Application.Interfaces;
using NexusCol.Infrastructure.Identity;
using NexusCol.Infrastructure.Persistence;
using NexusCol.Infrastructure.Reportes;
using NexusCol.Infrastructure.Services;

namespace NexusCol.Infrastructure;

/// <summary>
/// Registra el DbContext y los servicios de negocio. El registro de ASP.NET Core Identity (AddIdentity, cookies
/// de autenticación) se hace desde WebUI/Program.cs porque requiere el framework reference de Microsoft.AspNetCore.App,
/// que solo tienen los proyectos Microsoft.NET.Sdk.Web — Infrastructure es un classlib puro.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("No se encontró la cadena de conexión 'DefaultConnection'.");

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddHttpContextAccessor();
        services.AddScoped<ITenantProvider, TenantProvider>();

        services.AddScoped<IReservaService, ReservaService>();
        services.AddScoped<IAutoagendamientoService, AutoagendamientoService>();
        services.AddScoped<IPagoService, PagoService>();
        services.AddScoped<IReporteService, ReporteService>();

        services.Configure<EmailSettings>(configuration.GetSection("Email"));
        services.AddScoped<IEmailService, MailKitEmailService>();

        services.Configure<TwilioSettings>(configuration.GetSection("Twilio"));
        services.AddScoped<ISmsService, TwilioSmsService>();
        services.AddScoped<IWhatsAppService, TwilioWhatsAppService>();

        services.Configure<RecordatorioSettings>(configuration.GetSection("Recordatorios"));
        services.AddScoped<IRecordatorioService, RecordatorioService>();

        services.AddScoped<IListaEsperaService, ListaEsperaService>();

        services.AddScoped<INotaClinicaService, NotaClinicaService>();

        return services;
    }
}
