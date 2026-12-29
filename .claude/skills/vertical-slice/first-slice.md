# First slice of a context

Nutrition, Fitness and HealthAnalytics start with an empty `Api` and `MigrationService`. Before their
first feature they get the layers People has. This is a session and a commit of its own.

1. **Projects.** `Domain`, `Application`, `Infrastructure`, `Grpc.Contracts`, and `IntegrationEvents`
   once the context publishes events. Copy the project files of People and keep only the packages the
   context needs. Add every project, with its test project, to `VitalSync.slnx`.
2. **Composition.** `Infrastructure/PeopleComposition.cs`, `Infrastructure/PeopleCompositionSettings.cs`
   and `Infrastructure/PeopleInfrastructureExtensions.cs` are the model. Leave out Marten without an
   event-sourced aggregate, and the key store without personal data.
3. **Hosts.** Bring `Api/Program.cs` and `MigrationService/Program.cs` to the form People has. Both
   compose Thessera the same way; the worker adds `RunAsMaintenanceJob()`.
4. **AppHost.** In `src/Aspire/VitalSync.AppHost/AppHost.cs` the service becomes an `AsGrpcService`,
   and its migration worker gets what it now provisions, such as `messaging`.
5. **BFF.** `src/Bff/VitalSync.Bff/BackendForFrontend.cs` gets the address of the service, for plain
   and for secured HTTP.
6. **Tests.** `Domain.Tests/AggregateConventionTests.cs`, `Domain.Tests/PersistedSchemaTests.cs`,
   `Infrastructure.Tests/Persistence/MigrationTests.cs` and, in
   `tests/VitalSync.AppHost.Tests/LocalAppHostTests.cs`, the test that the worker ends and the service
   becomes healthy.

`tests/VitalSync.Architecture.Tests` checks the references of the new projects on its own.
