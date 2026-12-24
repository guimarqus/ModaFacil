using Microsoft.EntityFrameworkCore;
using ModaFacil.Infrastructure.Persistence;
using Npgsql;

namespace ModaFacil.Tests.Infrastructure;

public sealed class PostgresIntegrationFactAttribute : FactAttribute
{
    public PostgresIntegrationFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MODAFACIL_TEST_POSTGRES_ADMIN")))
            Skip = "Defina MODAFACIL_TEST_POSTGRES_ADMIN para executar testes PostgreSQL descartáveis.";
    }
}

public sealed class PostgresTestDatabase : IAsyncDisposable
{
    private readonly string adminConnectionString;
    public string ConnectionString { get; }

    private PostgresTestDatabase(string adminConnectionString, string connectionString)
        => (this.adminConnectionString, ConnectionString) = (adminConnectionString, connectionString);

    public static async Task<PostgresTestDatabase> CreateAsync()
    {
        var adminConnectionString = Environment.GetEnvironmentVariable("MODAFACIL_TEST_POSTGRES_ADMIN")
            ?? throw new InvalidOperationException("PostgreSQL de teste não configurado.");
        var builder = new NpgsqlConnectionStringBuilder(adminConnectionString) { Database = "postgres" };
        var databaseName = $"modafacil_test_{Guid.NewGuid():N}";
        await using (var connection = new NpgsqlConnection(builder.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE DATABASE \"{databaseName}\"";
            await command.ExecuteNonQueryAsync();
        }

        builder.Database = databaseName;
        var testDatabase = new PostgresTestDatabase(adminConnectionString, builder.ConnectionString);
        try
        {
            await using var db = testDatabase.CreateContext();
            await db.Database.MigrateAsync();
            return testDatabase;
        }
        catch
        {
            await testDatabase.DisposeAsync();
            throw;
        }
    }

    public ModaFacilDbContext CreateContext()
        => new(new DbContextOptionsBuilder<ModaFacilDbContext>().UseNpgsql(ConnectionString).Options);

    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        var builder = new NpgsqlConnectionStringBuilder(adminConnectionString) { Database = "postgres" };
        await using var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        var testBuilder = new NpgsqlConnectionStringBuilder(ConnectionString);
        command.CommandText = $"DROP DATABASE IF EXISTS \"{testBuilder.Database}\" WITH (FORCE)";
        await command.ExecuteNonQueryAsync();
    }
}
