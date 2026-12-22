namespace VitalSync.Bff.Contracts;

public sealed record DailyActivityLevelEntryDocument(DateOnly Day, DailyActivityLevel DailyActivityLevel, DateTime RecordedAt);