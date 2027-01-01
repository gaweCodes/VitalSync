using DotNet.Testcontainers.Builders;
using Npgsql;
using Testcontainers.PostgreSql;

namespace VitalSync.ServiceDefaults.Tests;

public sealed class PostgresServer : IAsyncLifetime
{
    private const string RequireContainersVariable = "THESSERA_REQUIRE_CONTAINERS";

    private PostgreSqlContainer? container;

    public string? SkipReason { get; private set; }

    private PostgreSqlContainer Container =>
        container ?? throw new InvalidOperationException(SkipReason ?? "The PostgreSQL container has not started.");

    public async ValueTask InitializeAsync()
    {
        try
        {
            container = new PostgreSqlBuilder("postgres:18.3").Build();
            await container.StartAsync();
        }
        catch (DockerUnavailableException exception) when (Environment.GetEnvironmentVariable(RequireContainersVariable) != "1")
        {
            SkipReason = $"PostgreSQL could not be started in a container: {exception.Message}";
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (container is not null)
        {
            await container.DisposeAsync();
        }
    }

    public string ConnectionStringFor(string database) =>
        new NpgsqlConnectionStringBuilder(Container.GetConnectionString()) { Database = database }.ConnectionString;

    public async Task<bool> DatabaseExistsAsync(string database)
    {
        await using var connection = new NpgsqlConnection(Container.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = $1", connection);
        command.Parameters.Add(new NpgsqlParameter { Value = database });
        return await command.ExecuteScalarAsync() is not null;
    }
}
