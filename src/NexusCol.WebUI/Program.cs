using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using NexusCol.Application.Interfaces;
using NexusCol.Infrastructure;
using NexusCol.Infrastructure.Identity;
using NexusCol.Infrastructure.Persistence;
using NexusCol.WebUI.Filters;
using NexusCol.WebUI.Services;
using QuestPDF.Infrastructure;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

QuestPDF.Settings.License = LicenseType.Community;

builder.Services.AddInfrastructure(builder.Configuration);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("No se encontró la cadena de conexión 'DefaultConnection'.");

// Hangfire guarda sus jobs en el mismo Postgres de la app (una tabla más, nada de infraestructura aparte).
builder.Services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UsePostgreSqlStorage(options => options.UseNpgsqlConnection(connectionString)));
builder.Services.AddHangfireServer();

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
    {
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequireUppercase = true;
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedAccount = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddClaimsPrincipalFactory<ApplicationUserClaimsPrincipalFactory>()
    .AddDefaultTokenProviders();

// Login con Google/Microsoft: cada proveedor se activa solo si tiene ClientId Y ClientSecret configurados
// (con uno solo, el handler falla al validar sus opciones y tumba TODAS las páginas con 500).
var autenticacion = builder.Services.AddAuthentication();
if (!string.IsNullOrEmpty(builder.Configuration["Authentication:Google:ClientId"]) && !string.IsNullOrEmpty(builder.Configuration["Authentication:Google:ClientSecret"]))
{
    autenticacion.AddGoogle(options =>
    {
        options.ClientId = builder.Configuration["Authentication:Google:ClientId"]!;
        options.ClientSecret = builder.Configuration["Authentication:Google:ClientSecret"]!;
    });
}
if (!string.IsNullOrEmpty(builder.Configuration["Authentication:Microsoft:ClientId"]) && !string.IsNullOrEmpty(builder.Configuration["Authentication:Microsoft:ClientSecret"]))
{
    autenticacion.AddMicrosoftAccount(options =>
    {
        options.ClientId = builder.Configuration["Authentication:Microsoft:ClientId"]!;
        options.ClientSecret = builder.Configuration["Authentication:Microsoft:ClientSecret"]!;
        // Solo cuentas personales (Outlook/Hotmail/Live): ahí el correo ES la cuenta y Microsoft lo verificó.
        // Con el endpoint "common" una cuenta corporativa de Entra puede traer un correo que su admin escribió
        // a mano (ataque "nOAuth") y terminaríamos entregándole la cuenta de otra persona con ese correo.
        options.AuthorizationEndpoint = "https://login.microsoftonline.com/consumers/oauth2/v2.0/authorize";
        options.TokenEndpoint = "https://login.microsoftonline.com/consumers/oauth2/v2.0/token";
    });
}

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.SlidingExpiration = true;
});

builder.Services.AddDatabaseDeveloperPageExceptionFilter();
builder.Services.AddControllersWithViews();

builder.Services.Configure<AnthropicSettings>(builder.Configuration.GetSection("Anthropic"));
builder.Services.AddScoped<ChatAssistantService>();

// El widget de chat manda el token por header (no hay <form> de por medio en esas llamadas AJAX),
// en vez del campo oculto que usa el binding por defecto — igual criterio que en ecommerce-b2c.
builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");

// Limita el chat a la IA para que un mismo cliente no pueda saturar la API de Anthropic
// (y su costo) ni usar el endpoint como vector de denegación de servicio.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Horarios libres de la agenda pública: es anónima, así que se limita por IP para que no se use para
    // barrer la agenda de una institución a gran velocidad.
    options.AddPolicy("agenda-publica", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocido",
            _ => new FixedWindowRateLimiterOptions { Window = TimeSpan.FromMinutes(1), PermitLimit = 60, QueueLimit = 0 }));

    options.AddPolicy("chat", httpContext =>
    {
        var clave = httpContext.User.Identity?.IsAuthenticated == true
            ? httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "anonimo"
            : httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocido";

        return RateLimitPartition.GetFixedWindowLimiter(clave, _ => new FixedWindowRateLimiterOptions
        {
            Window = TimeSpan.FromMinutes(1),
            PermitLimit = 10,
            QueueLimit = 0,
        });
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();

// Resuelve el tenant de la petición (claim del usuario o slug de la URL pública) antes de que
// cualquier controlador o el DbContext lo necesiten para aplicar el filtro multi-tenant.
app.Use(async (context, next) =>
{
    var tenantProvider = context.RequestServices.GetRequiredService<ITenantProvider>();
    await tenantProvider.InicializarAsync(context.RequestAborted);
    await next();
});

app.UseAuthorization();
app.UseRateLimiter();

// Panel de monitoreo de jobs (incluye el de recordatorios) — restringido a Admin/SuperAdmin, ver HangfireAuthorizationFilter.
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = [new HangfireAuthorizationFilter()]
});

app.MapStaticAssets();

app.MapControllerRoute(
    name: "reservarPublico",
    pattern: "reservar/{tenant}/{action=Publico}/{id?}",
    defaults: new { controller = "Reservas" })
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

using (var scope = app.Services.CreateScope())
{
    await DbSeeder.SeedAsync(scope.ServiceProvider);
}

// Cada 15 min: manda el recordatorio de citas cuya hora cae dentro de la ventana configurada
// (Recordatorios:HorasAntes, 24h por defecto) y que todavía no lo recibieron.
RecurringJob.AddOrUpdate<IRecordatorioService>(
    "recordatorios-citas",
    servicio => servicio.EnviarRecordatoriosPendientesAsync(CancellationToken.None),
    "*/15 * * * *");

app.Run();
