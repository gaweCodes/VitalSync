using GaWeCodes.Thessera.Application.Persistence;
using GaWeCodes.Thessera.Application.Privacy;
using GaWeCodes.Thessera.Application.Results;
using GaWeCodes.Thessera.Domain.Entities;
using NSubstitute;
using VitalSync.People.Application.Identities.Commands.SignIn;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Identities.Commands;

public sealed class SignInHandlerTests
{
    private const string Issuer = "https://login.example.ch";
    private const string Subject = "subject-1";

    private readonly IRepository<AuthenticatedIdentity, AuthenticatedIdentityKey> repository =
        Substitute.For<IRepository<AuthenticatedIdentity, AuthenticatedIdentityKey>>();

    private readonly IDataSubjectKeyCheck keyCheck = Substitute.For<IDataSubjectKeyCheck>();

    private readonly FakePseudonymizer pseudonymizer = new(2, 1);

    [Fact]
    public async Task A_known_identity_whose_person_has_a_key_signs_in_as_that_person()
    {
        var identity = Stored(FakePseudonymizer.KeyUnder(2, Issuer, Subject), PersonId.New());
        keyCheck.HasKeyAsync(Arg.Any<IEntityKey>(), Arg.Any<CancellationToken>()).Returns(true);

        var result = await SignInAsync();

        Assert.Equal(new SignInResult(identity.PersonId), result.Value);
        await repository.DidNotReceive().RemoveAsync(Arg.Any<AuthenticatedIdentity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_known_identity_whose_person_was_erased_is_removed_and_signs_in_as_no_one()
    {
        var identity = Stored(FakePseudonymizer.KeyUnder(2, Issuer, Subject), PersonId.New());
        keyCheck.HasKeyAsync(Arg.Any<IEntityKey>(), Arg.Any<CancellationToken>()).Returns(false);

        var result = await SignInAsync();

        Assert.Equal(new SignInResult(null), result.Value);
        Assert.Single(identity.DomainEvents.OfType<AuthenticatedIdentityRemoved>());
        await repository.Received(1).RemoveAsync(identity, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_identity_known_under_an_older_secret_moves_to_the_current_one()
    {
        var personId = PersonId.New();
        var older = Stored(FakePseudonymizer.KeyUnder(1, Issuer, Subject), personId);
        var current = FakePseudonymizer.KeyUnder(2, Issuer, Subject);
        keyCheck.HasKeyAsync(Arg.Any<IEntityKey>(), Arg.Any<CancellationToken>()).Returns(true);

        var result = await SignInAsync();

        Assert.Equal(new SignInResult(personId), result.Value);
        await repository.Received(1).AddAsync(
            Arg.Is<AuthenticatedIdentity>(identity => identity.Id == current && identity.PersonId == personId),
            Arg.Any<CancellationToken>());
        Assert.Single(older.DomainEvents.OfType<AuthenticatedIdentityRemoved>());
        await repository.Received(1).RemoveAsync(older, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_identity_known_under_an_older_secret_whose_person_was_erased_is_removed_and_signs_in_as_no_one()
    {
        var older = Stored(FakePseudonymizer.KeyUnder(1, Issuer, Subject), PersonId.New());
        keyCheck.HasKeyAsync(Arg.Any<IEntityKey>(), Arg.Any<CancellationToken>()).Returns(false);

        var result = await SignInAsync();

        Assert.Equal(new SignInResult(null), result.Value);
        Assert.Single(older.DomainEvents.OfType<AuthenticatedIdentityRemoved>());
        await repository.Received(1).RemoveAsync(older, Arg.Any<CancellationToken>());
        await repository.DidNotReceive().AddAsync(Arg.Any<AuthenticatedIdentity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_identity_is_mapped_to_a_new_person()
    {
        var current = FakePseudonymizer.KeyUnder(2, Issuer, Subject);
        AuthenticatedIdentity? added = null;
        await repository.AddAsync(
            Arg.Do<AuthenticatedIdentity>(identity => added = identity),
            Arg.Any<CancellationToken>());

        var result = await SignInAsync();

        Assert.NotNull(added);
        Assert.Equal(current, added.Id);
        Assert.Equal(new SignInResult(added.PersonId), result.Value);
        Assert.Equal(
            new AuthenticatedIdentityMappedToNewPerson(current, added.PersonId, "Anna Muster"),
            Assert.Single(added.DomainEvents.OfType<AuthenticatedIdentityMappedToNewPerson>()));
    }

    private Task<Result<SignInResult>> SignInAsync() =>
        new SignInHandler(repository, pseudonymizer, keyCheck).HandleAsync(
            new SignInCommand(Issuer, Subject, "Anna Muster"),
            TestContext.Current.CancellationToken);

    private AuthenticatedIdentity Stored(AuthenticatedIdentityKey pseudonym, PersonId personId)
    {
        var identity = AuthenticatedIdentity.MapToExistingPerson(pseudonym, personId);
        repository.GetByIdAsync(pseudonym, Arg.Any<CancellationToken>()).Returns(identity);
        return identity;
    }
}
