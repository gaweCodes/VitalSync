using System.Globalization;
using System.Security.Cryptography;
using DotNet.Testcontainers.Builders;
using GaWeCodes.Thessera;
using GaWeCodes.Thessera.Application.Cqrs;
using GaWeCodes.Thessera.Application.Results;
using GaWeCodes.Thessera.Core.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using VitalSync.People.Application.Identities.Commands.SignIn;
using VitalSync.People.Application.Persons.Commands.RemovePerson;
using VitalSync.People.Domain.Measurements;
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

    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:18.3").Build();

    private readonly RabbitMqContainer broker = new RabbitMqBuilder("rabbitmq:4.3").Build();

    private IHost? host;

    public string? SkipReason { get; private set; }

    public IServiceProvider Services =>
        (host ?? throw new InvalidOperationException("The People service is not running.")).Services;

    public string WriteConnectionString => ConnectionStringFor("people-write");

    public Uri BrokerUri => new(broker.GetConnectionString());

    public async ValueTask InitializeAsync()
    {
        try
        {
            await Task.WhenAll(container.StartAsync(), broker.StartAsync());
        }
        catch (DockerUnavailableException exception) when (Environment.GetEnvironmentVariable(RequireContainersVariable) != "1")
        {
            SkipReason = $"PostgreSQL and RabbitMQ could not be started in containers: {exception.Message}";
            return;
        }

        foreach (var database in new[] { "people-write", "people-read", "vitalsync-keys" })
        {
            await CreateDatabaseAsync(database);
        }

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddPeopleInfrastructure(ConnectionStringFor("people-read"));
        builder.AddThessera(options => options
            .AddHandlersFrom(typeof(RemovePersonCommand).Assembly)
            .AddHandlersFrom(typeof(PeopleWriteDbContext).Assembly)
            .AddDomainEventsFrom(typeof(Person).Assembly)
            .UseEfCoreStateStore<PeopleWriteDbContext>(WriteConnectionString)
            .UseMartenEventStore(WriteConnectionString, typeof(MeasurementHistory))
            .UseWolverineMessaging(BrokerUri, ExchangeName, "people")
            .UseGdpr(
                ConnectionStringFor("vitalsync-keys"),
                Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
                TimeSpan.FromDays(30),
                subjectId => new RemovePersonCommand(new PersonId(Guid.Parse(subjectId, CultureInfo.InvariantCulture))))
            .UseKeyedPseudonyms(1, new Dictionary<int, string> { [1] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) })
            .ProvisionInfrastructure(InfrastructureProvisioning.AtStartup)
            .CustomizeWolverine(wolverine =>
            {
                wolverine.Durability.Mode = DurabilityMode.Solo;
                wolverine.ApplicationAssembly = typeof(RemovePersonCommand).Assembly;
            }));
        host = builder.Build();

        using (var scope = host.Services.CreateScope())
        {
            await CreateTablesAsync(scope.ServiceProvider.GetRequiredService<PeopleWriteDbContext>());
            await CreateTablesAsync(scope.ServiceProvider.GetRequiredService<PeopleReadDbContext>());
        }

        await host.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (host is not null)
        {
            await host.StopAsync();
            host.Dispose();
        }

        await container.DisposeAsync();
        await broker.DisposeAsync();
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

    private static Task CreateTablesAsync(DbContext context) =>
        context.GetService<IRelationalDatabaseCreator>().CreateTablesAsync(TestContext.Current.CancellationToken);

    private string ConnectionStringFor(string database) =>
        new NpgsqlConnectionStringBuilder(container.GetConnectionString()) { Database = database }.ConnectionString;

    private async Task CreateDatabaseAsync(string database)
    {
        var created = await container.ExecScriptAsync($"CREATE DATABASE \"{database}\"");
        if (created.ExitCode != 0)
        {
            throw new InvalidOperationException($"The database {database} could not be created: {created.Stderr}");
        }
    }
}