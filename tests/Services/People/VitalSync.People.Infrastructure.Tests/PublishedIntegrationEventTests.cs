using VitalSync.People.Application.Measurements.Commands.RecordBodyWeight;
using VitalSync.People.Application.Persons.Commands.ChangeProfile;
using VitalSync.People.Application.Persons.Queries.GetProfile;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Infrastructure.Tests;

[Collection(SharedPeopleService.Name)]
public sealed class PublishedIntegrationEventTests(PeopleService service)
{
    [Fact]
    public async Task A_new_person_is_announced_with_its_id()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        await using var subscription = await BrokerSubscription.OpenAsync(service.BrokerUri);

        var personId = await service.SignInAsync();

        await subscription.ReceiveAsync("people.profile-created", personId);
    }

    [Fact]
    public async Task Personal_data_reaches_the_broker_encrypted()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        await using var subscription = await BrokerSubscription.OpenAsync(service.BrokerUri);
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
}