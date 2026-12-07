using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Identities.Commands.SignIn;

public sealed record SignInResult(PersonId? PersonId);
