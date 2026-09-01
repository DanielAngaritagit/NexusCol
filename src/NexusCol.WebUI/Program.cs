using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.Identity;
using NexusCol.Application.Interfaces;
using NexusCol.Infrastructure;
using NexusCol.Infrastructure.Identity;
using NexusCol.Infrastructure.Persistence;
using NexusCol.WebUI.Filters;
using NexusCol.WebUI.Services;
using QuestPDF.Infrastructure;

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
