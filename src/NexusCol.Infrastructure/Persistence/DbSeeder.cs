using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexusCol.Domain.Common;
using NexusCol.Domain.Entities;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Identity;

namespace NexusCol.Infrastructure.Persistence;

/// <summary>Siembra datos mínimos para poder probar el sistema de punta a punta: roles, un tenant demo, usuarios y servicios.</summary>
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        await db.Database.MigrateAsync();

        foreach (var rol in AppRoles.Todos)
        {
            if (!await roleManager.RoleExistsAsync(rol))
                await roleManager.CreateAsync(new IdentityRole<Guid>(rol));
        }

        var tenant = await db.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Slug == "clinica-vitalis");
        if (tenant is null)
        {
            tenant = new Tenant
            {
                Nombre = "Clínica Vitalis",
                Nit = "901234567-7",
                Slug = "clinica-vitalis",
                EmailContacto = "contacto@clinicavitalis.co",
                TelefonoContacto = "+57 300 456 7890",
                ColorPrimarioHex = "#2563EB",
                IvaPorcentajeDefecto = 0m,
                PermitePropina = false,
                // La demo muestra el autoagendamiento encendido para que se pueda probar desde /reservar/clinica-vitalis.
                PermiteAutoagendamiento = true,
                Activo = true
            };
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync();
        }

        var superAdminEmail = "superadmin@nexuscol.co";
        if (await userManager.FindByEmailAsync(superAdminEmail) is null)
        {
            var superAdmin = new ApplicationUser
            {
                UserName = superAdminEmail,
                Email = superAdminEmail,
                EmailConfirmed = true,
                NombreCompleto = "Super Administrador NexusCol",
                TipoDocumento = TipoDocumento.CC,
                NumeroDocumento = "1000000000",
                TenantId = null,
                AceptoHabeasData = true,
                FechaAceptacionHabeasData = DateTime.UtcNow
            };
            var resultado = await userManager.CreateAsync(superAdmin, "SuperAdmin#2026!");
            if (resultado.Succeeded)
                await userManager.AddToRoleAsync(superAdmin, AppRoles.SuperAdmin);
        }

        var adminEmail = "admin@clinicavitalis.co";
        var admin = await userManager.FindByEmailAsync(adminEmail);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
                NombreCompleto = "Dra. Camila Vargas",
                TipoDocumento = TipoDocumento.CC,
                NumeroDocumento = "1010101010",
                TenantId = tenant.Id,
                AceptoHabeasData = true,
                FechaAceptacionHabeasData = DateTime.UtcNow
            };
            var resultado = await userManager.CreateAsync(admin, "Admin#2026!");
            if (resultado.Succeeded)
                await userManager.AddToRoleAsync(admin, AppRoles.Admin);
        }

        var operadorEmail = "operador@clinicavitalis.co";
        var operador = await userManager.FindByEmailAsync(operadorEmail);
        if (operador is null)
        {
            operador = new ApplicationUser
            {
                UserName = operadorEmail,
                Email = operadorEmail,
                EmailConfirmed = true,
                NombreCompleto = "Dr. Julián Restrepo",
                TipoDocumento = TipoDocumento.CC,
                NumeroDocumento = "1020304050",
                TenantId = tenant.Id,
                AceptoHabeasData = true,
                FechaAceptacionHabeasData = DateTime.UtcNow
            };
            var resultado = await userManager.CreateAsync(operador, "Operador#2026!");
            if (resultado.Succeeded)
                await userManager.AddToRoleAsync(operador, AppRoles.Operador);
        }

        var clienteEmail = "paciente@ejemplo.co";
        if (await userManager.FindByEmailAsync(clienteEmail) is null)
        {
            var cliente = new ApplicationUser
            {
                UserName = clienteEmail,
                Email = clienteEmail,
                EmailConfirmed = true,
                NombreCompleto = "María Fernanda López",
                TipoDocumento = TipoDocumento.CC,
                NumeroDocumento = "1030405060",
                TenantId = tenant.Id,
                AceptoHabeasData = true,
                FechaAceptacionHabeasData = DateTime.UtcNow
            };
            var resultado = await userManager.CreateAsync(cliente, "Cliente#2026!");
            if (resultado.Succeeded)
                await userManager.AddToRoleAsync(cliente, AppRoles.Cliente);
        }

        if (!await db.Servicios.IgnoreQueryFilters().AnyAsync(s => s.TenantId == tenant.Id))
        {
            db.Servicios.AddRange(
                new ServicioReservable { TenantId = tenant.Id, Nombre = "Consulta medicina general", Descripcion = "Valoración médica general con historia clínica.", DuracionMinutos = 20, Precio = 60000m },
                new ServicioReservable { TenantId = tenant.Id, Nombre = "Consulta odontológica", Descripcion = "Revisión y limpieza dental general.", DuracionMinutos = 30, Precio = 85000m },
                new ServicioReservable { TenantId = tenant.Id, Nombre = "Control y seguimiento", Descripcion = "Cita de control para pacientes en tratamiento.", DuracionMinutos = 15, Precio = 35000m },
                new ServicioReservable { TenantId = tenant.Id, Nombre = "Valoración nutricional", Descripcion = "Consulta con nutricionista, plan alimentario personalizado.", DuracionMinutos = 40, Precio = 70000m }
            );
            await db.SaveChangesAsync();
        }
    }
}
