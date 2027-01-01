using System.Security.Cryptography;
using DotNet.Testcontainers.Builders;
using GaWeCodes.Thessera;
using GaWeCodes.Thessera.Application.Cqrs;
using GaWeCodes.Thessera.Application.Results;
using GaWeCodes.Thessera.Core.DependencyInjection;
using GaWeCodes.Thessera.Gdpr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using VitalSync.People.Application.Identities.Commands.SignIn;
using VitalSync.People.Application.Persons.Commands.RemovePerson;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;
using Wolverine;

namespace VitalSync.People.Infrastructure.Tests;

public sealed class PeopleService : IAsyncLifetime
{
    public const string Issuer = "https://login.vitalsync.test";

    public const string ExchangeName = "vitalsync.integration-events";

    private const string RequireContainersVariable = "THESSERA_REQUIRE_CONTAINERS";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private PostgreSqlContainer? container;

    private RabbitMqContainer? broker;

    private readonly string masterKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private readonly string pseudonymSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private IHost? host;

    public string? SkipReason { get; private set; }

    public IServiceProvider Services =>
        (host ?? throw new InvalidOperationException("The People service is not running.")).Services;

    public string WriteConnectionString => ConnectionStringFor("people-write");

    public Uri BrokerUri => new(Broker.GetConnectionString());

    private PostgreSqlContainer Container =>
        container ?? throw new InvalidOperationException(SkipReason ?? "The PostgreSQL container has not started.");

    private RabbitMqContainer Broker =>
        broker ?? throw new InvalidOperationException(SkipReason ?? "The RabbitMQ container has not started.");

    public async ValueTask InitializeAsync()
    {
        try
        {
            container = new PostgreSqlBuilder("postgres:18.3").Build();
            broker = new RabbitMqBuilder("rabbitmq:4.3").Build();
            await Task.WhenAll(container.StartAsync(), broker.StartAsync());
        }
        catch (DockerUnavailableException exception) when (Environment.GetEnvironmentVariable(RequireContainersVariable) != "1")
        {
            SkipReason = $"PostgreSQL and RabbitMQ could not be started in containers: {exception.Message}";
            return;
        }

        foreach (var database in new[] { "people-write", "people-read", "vitalsync-keys" })
        {
            await ExecuteAsync($"CREATE DATABASE \"{database}\"");
        }

        host = BuildHost();

        using (var scope = host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<PeopleWriteDbContext>().Database.MigrateAsync(TestContext.Current.CancellationToken);
            await scope.ServiceProvider.GetRequiredService<PeopleReadDbContext>().Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        await host.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await StopHostAsync();
        if (container is not null)
        {
            await container.DisposeAsync();
        }

        if (broker is not null)
        {
            await broker.DisposeAsync();
        }
    }

    public async Task RestartAsync(Func<Task> whileStopped)
    {
        ArgumentNullException.ThrowIfNull(whileStopped);
        await StopHostAsync();
        await whileStopped();
        host = BuildHost();
        await host.StartAsync();
    }

    public async Task CopyDatabaseAsync(string source, string target)
    {
        await ExecuteAsync($"SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname IN ('{source}', '{target}') AND pid <> pg_backend_pid()");
        await ExecuteAsync($"DROP DATABASE IF EXISTS \"{target}\" WITH (FORCE)");
        await ExecuteAsync($"CREATE DATABASE \"{target}\" TEMPLATE \"{source}\"");
    }

    public async Task<PersonId> SignInAsync(string displayName = "Anna Muster")
    {
        var signedIn = await SendAsync(new SignInCommand(Issuer, Guid.NewGuid().ToString(), displayName));
        Assert.True(signedIn.IsSuccess);
        return signedIn.Value.PersonId ?? throw new InvalidOperationException("The first sign-in mapped no person.");
    }

    public async Task<Result> SendAsync(ICommand command)
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().SendAsync(command, TestContext.Current.CancellationToken);
    }

    public async Task<Result<TResult>> SendAsync<TResult>(ICommand<TResult> command)
        where TResult : notnull
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().SendAsync(command, TestContext.Current.CancellationToken);
    }

    public async Task<Result<TResult>> SendAsync<TResult>(IQuery<TResult> query)
        where TResult : notnull
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().SendAsync(query, TestContext.Current.CancellationToken);
    }

    public async Task<TResult> WaitUntilAsync<TResult>(IQuery<TResult> query, Func<TResult, bool> condition)
        where TResult : notnull
    {
        ArgumentNullException.ThrowIfNull(condition);
        var deadline = DateTimeOffset.UtcNow + Patience;
        while (true)
        {
            var result = await SendAsync(query);
            if (result.IsSuccess && condition(result.Value))
            {
                return result.Value;
            }

            if (DateTimeOffset.UtcNow > deadline)
            {
                Assert.Fail($"{query} did not reach the expected state within {Patience}.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        }
    }

    public async Task<Failure> WaitUntilFailedAsync<TResult>(IQuery<TResult> query)
        where TResult : notnull
    {
        var deadline = DateTimeOffset.UtcNow + Patience;
        while (true)
        {
            var result = await SendAsync(query);
            if (result.IsFailure)
            {
                return Assert.Single(result.Failures);
            }

            if (DateTimeOffset.UtcNow > deadline)
            {
                Assert.Fail($"{query} still succeeded after {Patience}.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        }
    }

    public async Task<TResult> ReadAsync<TResult>(Func<PeopleReadDbContext, Task<TResult>> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        using var scope = Services.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<PeopleReadDbContext>());
    }

    public async Task<object?> StoredDisplayNameAsync(PersonId personId)
    {
        await using var connection = new NpgsqlConnection(WriteConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand("SELECT display_name FROM persons WHERE id = $1", connection);
        command.Parameters.Add(new NpgsqlParameter { Value = personId.Value });
        return await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
    }

    private string ConnectionStringFor(string database) =>
        new NpgsqlConnectionStringBuilder(Container.GetConnectionString()) { Database = database }.ConnectionString;

    private IHost BuildHost()
    {
        var builder = Host.CreateApplicationBuilder(
            new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        builder.Services.AddPeopleInfrastructure(ConnectionStringFor("people-read"));
        builder.Services.AddPeopleBackgroundWork();
        builder.AddThessera(options => options
            .ComposePeople(new PeopleCompositionSettings(
                WriteConnectionString,
                ConnectionStringFor("vitalsync-keys"),
                BrokerUri,
                ExchangeName,
                services => new DevelopmentMasterKey(masterKey, services.GetRequiredService<IHostEnvironment>()),
                new PseudonymSecrets(1, new Dictionary<int, string> { [1] = pseudonymSecret })))
            .ProvisionInfrastructure(InfrastructureProvisioning.AtStartup)
            .CustomizeWolverine(wolverine =>
            {
                wolverine.Durability.Mode = DurabilityMode.Solo;
                wolverine.ApplicationAssembly = typeof(RemovePersonCommand).Assembly;
            }));
        return builder.Build();
    }

    private async Task StopHostAsync()
    {
        if (host is null)
        {
            return;
        }

        await host.StopAsync();
        host.Dispose();
        host = null;
        NpgsqlConnection.ClearAllPools();
    }

    private async Task ExecuteAsync(string sql)
    {
        var executed = await Container.ExecScriptAsync(sql);
        if (executed.ExitCode != 0)
        {
            throw new InvalidOperationException($"'{sql}' failed: {executed.Stderr}");
        }
    }
}