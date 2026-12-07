using System.Text;
using RabbitMQ.Client;
using VitalSync.People.Application.Measurements.Commands.RecordBodyWeight;
using VitalSync.People.Application.Persons.Commands.ChangeProfile;
using VitalSync.People.Application.Persons.Queries.GetProfile;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Infrastructure.Tests;

[Collection(SharedPeopleService.Name)]
public sealed class PublishedIntegrationEventTests(PeopleService service)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task A_new_person_is_announced_with_its_id()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        await using var subscription = await Subscription.OpenAsync(service.BrokerUri);

        var personId = await service.SignInAsync();

        await subscription.ReceiveAsync("people.profile-created", personId);
    }

    [Fact]
    public async Task Personal_data_reaches_the_broker_encrypted()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        await using var subscription = await Subscription.OpenAsync(service.BrokerUri);
        var personId = await service.SignInAsync();
        await service.WaitUntilAsync(new GetProfileQuery(personId), _ => true);

        Assert.True((await service.SendAsync(new ChangeProfileCommand(personId, "Anna Muster", new DateOnly(1987, 11, 23), BiologicalSex.Female))).IsSuccess);
        Assert.True((await service.SendAsync(new RecordBodyWeightCommand(personId, 68.3m, new DateOnly(2026, 1, 5)))).IsSuccess);

        var profileChanged = await subscription.ReceiveAsync("people.profile-changed", personId);
        Assert.DoesNotContain("1987-11-23", profileChanged, StringComparison.Ordinal);
        Assert.DoesNotContain("Female", profileChanged, StringComparison.Ordinal);
        Assert.DoesNotContain("Anna Muster", profileChanged, StringComparison.Ordinal);
        var bodyWeightRecorded = await subscription.ReceiveAsync("people.body-weight-recorded", personId);
        Assert.DoesNotContain("68.3", bodyWeightRecorded, StringComparison.Ordinal);
        Assert.DoesNotContain("2026-01-05", bodyWeightRecorded, StringComparison.Ordinal);
    }

    private sealed class Subscription(IConnection connection, IChannel channel, string queue) : IAsyncDisposable
    {
        private readonly List<Delivery> received = [];

        public static async Task<Subscription> OpenAsync(Uri brokerUri)
        {
            var cancellationToken = TestContext.Current.CancellationToken;
            var connection = await new ConnectionFactory { Uri = brokerUri }.CreateConnectionAsync(cancellationToken);
            var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
            var queue = await channel.QueueDeclareAsync(cancellationToken: cancellationToken);
            await channel.QueueBindAsync(queue.QueueName, PeopleService.ExchangeName, "people.#", cancellationToken: cancellationToken);
            return new Subscription(connection, channel, queue.QueueName);
        }

        public async Task<string> ReceiveAsync(string topic, PersonId personId)
        {
            var deadline = DateTimeOffset.UtcNow + Patience;
            var person = personId.Value.ToString();
            while (true)
            {
                if (received.Find(message => message.RoutingKey == topic && message.Body.Contains(person, StringComparison.Ordinal)) is { } match)
                {
                    return match.Body;
                }

                var delivered = await channel.BasicGetAsync(queue, autoAck: true, TestContext.Current.CancellationToken);
                if (delivered is not null)
                {
                    received.Add(new Delivery(delivered.RoutingKey, Encoding.UTF8.GetString(delivered.Body.Span)));
                    continue;
                }

                if (DateTimeOffset.UtcNow > deadline)
                {
                    Assert.Fail($"No {topic} for {personId} reached the broker within {Patience}.");
                }

                await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
            }
        }

        public async ValueTask DisposeAsync()
        {
            await channel.DisposeAsync();
            await connection.DisposeAsync();
        }

        private sealed record Delivery(string RoutingKey, string Body);
    }
}