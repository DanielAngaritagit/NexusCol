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
///
/// Sin Docker: si existe la variable de entorno NEXUSCOL_TEST_CONNECTION (un usuario de Postgres con permiso
/// CREATEDB, nunca el de la app), se crea una base temporal nueva por clase de test y se borra al terminar — el
/// mismo aislamiento que da un contenedor por clase, sin que los datos de una clase afecten a otra.
/// </summary>
public class PostgresContainerFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _container;
    private string _connectionString = string.Empty;

    public async Task InitializeAsync()
    {
        var externa = Environment.GetEnvironmentVariable("NEXUSCOL_TEST_CONNECTION");
        if (!string.IsNullOrWhiteSpace(externa))
        {
            _connectionString = new Npgsql.NpgsqlConnectionStringBuilder(externa)
            {
                Database = $"nexuscol_test_{Guid.NewGuid():N}"
            }.ConnectionString;
            await using var dbExterna = CreateDbContext(new FakeTenantProvider());
            await dbExterna.Database.MigrateAsync(); // crea la base temporal y aplica las migraciones
            return;
        }

        _container = new PostgreSqlBuilder("postgres:18-alpine")
            .WithDatabase("nexuscol_test")
            .WithUsername("nexuscol_test")
            .WithPassword("nexuscol_test")
            .Build();

        await _container.StartAsync();
        _connectionString = _container.GetConnectionString();

        await using var db = CreateDbContext(new FakeTenantProvider());
        await db.Database.MigrateAsync();
    }

    public ApplicationDbContext CreateDbContext(FakeTenantProvider tenantProvider)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_connectionString)
            .Options;

        return new ApplicationDbContext(options, tenantProvider);
    }

    public async Task DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
            return;
        }

        await using var db = CreateDbContext(new FakeTenantProvider());
        await db.Database.EnsureDeletedAsync();
    }
}
