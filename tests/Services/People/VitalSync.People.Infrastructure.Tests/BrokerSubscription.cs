using System.Text;
using RabbitMQ.Client;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Infrastructure.Tests;

internal sealed class BrokerSubscription(IConnection connection, IChannel channel, string queue) : IAsyncDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly List<Delivery> received = [];

    public static async Task<BrokerSubscription> OpenAsync(Uri brokerUri)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var connection = await new ConnectionFactory { Uri = brokerUri }.CreateConnectionAsync(cancellationToken);
        var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        var queue = await channel.QueueDeclareAsync(cancellationToken: cancellationToken);
        await channel.QueueBindAsync(queue.QueueName, PeopleService.ExchangeName, "people.#", cancellationToken: cancellationToken);
        return new BrokerSubscription(connection, channel, queue.QueueName);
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
