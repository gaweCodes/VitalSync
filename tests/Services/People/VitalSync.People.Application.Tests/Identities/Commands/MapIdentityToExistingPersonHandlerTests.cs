using GaWeCodes.Thessera.Application.Persistence;
using GaWeCodes.Thessera.Application.Results;
using NSubstitute;
using VitalSync.People.Application.Identities.Commands.MapIdentityToExistingPerson;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Identities.Commands;

public sealed class MapIdentityToExistingPersonHandlerTests
{
    private const string Issuer = "https://login.example.ch";
    private const string Subject = "subject-1";

    private readonly IRepository<AuthenticatedIdentity, AuthenticatedIdentityKey> repository =
        Substitute.For<IRepository<AuthenticatedIdentity, AuthenticatedIdentityKey>>();

    private readonly FakePseudonymizer pseudonymizer = new(2, 1);

    [Fact]
    public async Task An_unmapped_identity_is_mapped_to_the_person_under_the_current_secret()
    {
        var personId = PersonId.New();
        var current = FakePseudonymizer.KeyUnder(2, Issuer, Subject);

        var result = await new MapIdentityToExistingPersonHandler(repository, pseudonymizer).HandleAsync(
            new MapIdentityToExistingPersonCommand(Issuer, Subject, personId),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        await repository.Received(1).AddAsync(
            Arg.Is<AuthenticatedIdentity>(identity => identity.Id == current && identity.PersonId == personId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_mapping_to_the_same_person_succeeds_without_a_change()
    {
        var personId = PersonId.New();
        var current = FakePseudonymizer.KeyUnder(2, Issuer, Subject);
        repository.GetByIdAsync(current, Arg.Any<CancellationToken>())
            .Returns(AuthenticatedIdentity.MapToExistingPerson(current, personId));

        var result = await new MapIdentityToExistingPersonHandler(repository, pseudonymizer).HandleAsync(
            new MapIdentityToExistingPersonCommand(Issuer, Subject, personId),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        await repository.DidNotReceive().AddAsync(Arg.Any<AuthenticatedIdentity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_mapping_to_another_person_is_refused()
    {
        var current = FakePseudonymizer.KeyUnder(2, Issuer, Subject);
        repository.GetByIdAsync(current, Arg.Any<CancellationToken>())
            .Returns(AuthenticatedIdentity.MapToExistingPerson(current, PersonId.New()));

        var result = await new MapIdentityToExistingPersonHandler(repository, pseudonymizer).HandleAsync(
            new MapIdentityToExistingPersonCommand(Issuer, Subject, PersonId.New()),
            TestContext.Current.CancellationToken);

        var failure = Assert.Single(result.Failures);
        Assert.Equal("authenticated-identity.mapped-to-other-person", failure.Code);
        Assert.Equal(FailureCategory.BusinessRule, failure.Category);
        await repository.DidNotReceive().AddAsync(Arg.Any<AuthenticatedIdentity>(), Arg.Any<CancellationToken>());
    }
}
