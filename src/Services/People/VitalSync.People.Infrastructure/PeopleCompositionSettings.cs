using GaWeCodes.Thessera.Gdpr;

namespace VitalSync.People.Infrastructure;

public sealed record PeopleCompositionSettings(
    string WriteConnectionString,
    string KeyStoreConnectionString,
    Uri MessagingUri,
    string IntegrationEventExchangeName,
    Func<IServiceProvider, IMasterKey> MasterKey,
    PseudonymSecrets PseudonymSecrets);
