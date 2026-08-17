using Microsoft.EntityFrameworkCore;
using NexusCol.Infrastructure.Persistence;
using Testcontainers.PostgreSql;
using Xunit;

namespace NexusCol.Tests.Integration;

/// <summary>
/// Levanta un contenedor Postgres real (vía Testcontainers/Docker) una sola vez para toda la clase de test
/// que lo use, aplica las migraciones de EF Core, y expone una fábrica de DbContext. Contrastar la lógica de
/// negocio contra Postgres real importa acá porque el filtro global multi-tenant y el chequeo de solapamiento
/// se traducen a SQL — un fake en memoria no garantiza que esa traducción sea correcta.
/// </summary>
public class PostgresContainerFixture : IAsyncLifetime
{
    private PostgreSqlContainer _container = null!;

    public async Task InitializeAsync()
    {
        _container = new PostgreSqlBuilder("postgres:18-alpine")
            .WithDatabase("nexuscol_test")
            .WithUsername("nexuscol_test")
            .WithPassword("nexuscol_test")
            .Build();

        await _container.StartAsync();

        await using var db = CreateDbContext(new FakeTenantProvider());
        await db.Database.MigrateAsync();
    }

    public ApplicationDbContext CreateDbContext(FakeTenantProvider tenantProvider)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .Options;

        return new ApplicationDbContext(options, tenantProvider);
    }

    public async Task DisposeAsync() => await _container.DisposeAsync();
}
