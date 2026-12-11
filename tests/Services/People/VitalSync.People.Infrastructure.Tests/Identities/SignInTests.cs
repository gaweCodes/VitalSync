using GaWeCodes.Thessera.Application.Privacy;
using GaWeCodes.Thessera.Application.Results;
using Microsoft.Extensions.DependencyInjection;
using VitalSync.People.Application.Identities;
using VitalSync.People.Application.Identities.Commands.SignIn;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Tests.Identities;

[Collection(SharedPeopleService.Name)]
public sealed class SignInTests(PeopleService service)
{
    [Fact]
    public async Task A_mapping_to_a_person_without_a_key_signs_in_as_no_one_and_the_next_sign_in_maps_a_new_person()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var subject = Guid.NewGuid().ToString();
        var personWithoutKey = PersonId.New();
        await MapAsync(subject, personWithoutKey);

        var first = await SignInAsync(subject);
        var second = await SignInAsync(subject);

        Assert.True(first.IsSuccess);
        Assert.Null(first.Value.PersonId);
        Assert.True(second.IsSuccess);
        Assert.NotNull(second.Value.PersonId);
        Assert.NotEqual(personWithoutKey, second.Value.PersonId.Value);
    }

    private Task<Result<SignInResult>> SignInAsync(string subject) =>
        service.SendAsync(new SignInCommand(PeopleService.Issuer, subject, "Anna Muster"));

    private async Task MapAsync(string subject, PersonId personId)
    {
        using var scope = service.Services.CreateScope();
        var pseudonym = IdentityPseudonyms.Current(
            scope.ServiceProvider.GetRequiredService<IPseudonymizer>(),
            PeopleService.Issuer,
            subject);
        var context = scope.ServiceProvider.GetRequiredService<PeopleWriteDbContext>();
        context.AuthenticatedIdentities.Add(new AuthenticatedIdentityState(pseudonym, personId));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
