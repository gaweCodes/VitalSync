using GaWeCodes.Thessera.Application.Persistence;
using GaWeCodes.Thessera.Application.Privacy;
using GaWeCodes.Thessera.Domain.Entities;
using NSubstitute;
using VitalSync.People.Application.Identities.Commands.RemoveAuthenticatedIdentity;
using VitalSync.People.Application.Identities.Commands.RemoveOrphanedAuthenticatedIdentity;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Identities.Commands;

public sealed class RemoveAuthenticatedIdentityHandlerTests
{
    private static readonly AuthenticatedIdentityKey Pseudonym = new("1:3q2-7Pv0aZ");

    private readonly IRepository<AuthenticatedIdentity, AuthenticatedIdentityKey> repository =
        Substitute.For<IRepository<AuthenticatedIdentity, AuthenticatedIdentityKey>>();

    private readonly IDataSubjectKeyCheck keyCheck = Substitute.For<IDataSubjectKeyCheck>();

    [Fact]
    public async Task Removing_an_identity_raises_the_removal_and_removes_it()
    {
        var identity = Stored();

        var result = await new RemoveAuthenticatedIdentityHandler(repository).HandleAsync(
            new RemoveAuthenticatedIdentityCommand(Pseudonym),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new AuthenticatedIdentityRemoved(Pseudonym, identity.PersonId),
            Assert.Single(identity.DomainEvents.OfType<AuthenticatedIdentityRemoved>()));
        await repository.Received(1).RemoveAsync(identity, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Removing_a_missing_identity_succeeds()
    {
        var result = await new RemoveAuthenticatedIdentityHandler(repository).HandleAsync(
            new RemoveAuthenticatedIdentityCommand(Pseudonym),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        await repository.DidNotReceive().RemoveAsync(Arg.Any<AuthenticatedIdentity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_identity_whose_person_lost_its_key_is_removed_as_orphaned()
    {
        var identity = Stored();
        keyCheck.HasKeyAsync(Arg.Any<IEntityKey>(), Arg.Any<CancellationToken>()).Returns(false);

        var result = await new RemoveOrphanedAuthenticatedIdentityHandler(repository, keyCheck).HandleAsync(
            new RemoveOrphanedAuthenticatedIdentityCommand(Pseudonym),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        await repository.Received(1).RemoveAsync(identity, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_identity_whose_person_has_a_key_is_not_orphaned()
    {
        var identity = Stored();
        keyCheck.HasKeyAsync(Arg.Any<IEntityKey>(), Arg.Any<CancellationToken>()).Returns(true);

        var result = await new RemoveOrphanedAuthenticatedIdentityHandler(repository, keyCheck).HandleAsync(
            new RemoveOrphanedAuthenticatedIdentityCommand(Pseudonym),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Empty(identity.DomainEvents.OfType<AuthenticatedIdentityRemoved>());
        await repository.DidNotReceive().RemoveAsync(Arg.Any<AuthenticatedIdentity>(), Arg.Any<CancellationToken>());
    }

    private AuthenticatedIdentity Stored()
    {
        var identity = AuthenticatedIdentity.MapToExistingPerson(Pseudonym, PersonId.New());
        repository.GetByIdAsync(Pseudonym, Arg.Any<CancellationToken>()).Returns(identity);
        return identity;
    }
}
