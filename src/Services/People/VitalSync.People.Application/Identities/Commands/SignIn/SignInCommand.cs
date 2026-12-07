namespace VitalSync.People.Application.Identities.Commands.SignIn;

public sealed record SignInCommand(string Issuer, string Subject, string DisplayName) : ICommand<SignInResult>;
