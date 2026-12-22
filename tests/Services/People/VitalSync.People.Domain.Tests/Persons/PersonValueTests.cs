using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Domain.Tests.Persons;

public sealed class PersonValueTests
{
    private static readonly DateOnly Today = new(2026, 3, 15);

    [Fact]
    public void A_display_name_is_trimmed()
    {
        var name = DisplayName.From("  Anna  ");

        Assert.Equal("Anna", name.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_display_name_needs_at_least_one_character(string? value) =>
        Assert.Equal("person.display-name.length", Violations.CodeOf(() => DisplayName.From(value)));

    [Fact]
    public void A_display_name_takes_up_to_one_hundred_characters()
    {
        Assert.Equal(100, DisplayName.From(new string('a', 100)).Value.Length);
        Assert.Equal(
            "person.display-name.length",
            Violations.CodeOf(() => DisplayName.From(new string('a', 101))));
    }

    [Fact]
    public void A_date_of_birth_lies_before_today()
    {
        Assert.Equal(Today.AddDays(-1), DateOfBirth.From(Today.AddDays(-1), Today).Value);
        Assert.Equal(
            "person.date-of-birth.not-before-today",
            Violations.CodeOf(() => DateOfBirth.From(Today, Today)));
    }

    [Fact]
    public void An_undefined_biological_sex_is_rejected()
    {
        Assert.False(new BiologicalSexMustBeKnown(BiologicalSex.Diverse).IsInvalid());
        Assert.True(new BiologicalSexMustBeKnown((BiologicalSex)3).IsInvalid());
    }

    [Fact]
    public void A_time_zone_is_an_iana_time_zone()
    {
        Assert.Equal("Europe/Zurich", TimeZoneId.From("Europe/Zurich").Value);
        Assert.Equal("Europe/Zurich", TimeZoneId.Default.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Europe/Atlantis")]
    [InlineData("UTC")]
    [InlineData("Etc/GMT+1")]
    [InlineData("US/Eastern")]
    [InlineData("Asia/Calcutta")]
    [InlineData("europe/zurich")]
    public void An_unknown_time_zone_is_rejected(string? value) =>
        Assert.Equal("person.time-zone.unknown", Violations.CodeOf(() => TimeZoneId.From(value)));

    [Theory]
    [InlineData("Europe/Oslo")]
    [InlineData("Europe/Amsterdam")]
    [InlineData("Asia/Kolkata")]
    [InlineData("Europe/Kyiv")]
    public void A_canonical_time_zone_is_kept_as_given(string value) =>
        Assert.Equal(value, TimeZoneId.From(value).Value);

    [Fact]
    public void The_canonical_time_zones_are_sorted_by_id()
    {
        var ids = CanonicalTimeZones.All.Select(zone => zone.Id).ToList();

        Assert.Equal(ids.Order(StringComparer.Ordinal), ids);
        Assert.Contains("Europe/Zurich", ids);
    }

    [Fact]
    public void A_canonical_time_zone_carries_its_former_names()
    {
        Assert.Contains("Asia/Calcutta", CanonicalTimeZones.All.Single(zone => zone.Id == "Asia/Kolkata").Aliases);
        Assert.Contains("Europe/Kiev", CanonicalTimeZones.All.Single(zone => zone.Id == "Europe/Kyiv").Aliases);
        Assert.DoesNotContain(
            CanonicalTimeZones.All.SelectMany(zone => zone.Aliases),
            alias => CanonicalTimeZones.Contains(alias));
    }

    [Fact]
    public void Every_canonical_time_zone_has_a_today()
    {
        var now = new DateTimeOffset(2026, 3, 15, 12, 0, 0, TimeSpan.Zero);

        Assert.All(CanonicalTimeZones.All, zone => TimeZoneCalendar.Today(zone.Id, now));
    }

    [Theory]
    [InlineData("Pacific/Kiritimati", 2026, 3, 16)]
    [InlineData("Europe/Zurich", 2026, 3, 16)]
    [InlineData("America/New_York", 2026, 3, 15)]
    [InlineData("Asia/Calcutta", 2026, 3, 16)]
    public void Today_depends_on_the_time_zone(string timeZone, int year, int month, int day)
    {
        var now = new DateTimeOffset(2026, 3, 15, 23, 0, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(year, month, day), TimeZoneCalendar.Today(timeZone, now));
    }

    [Theory]
    [InlineData(0, 30, 1, 30)]
    [InlineData(1, 30, 3, 30)]
    public void A_local_date_time_follows_the_daylight_saving_change(int utcHour, int utcMinute, int localHour, int localMinute)
    {
        var instant = new DateTimeOffset(2026, 3, 29, utcHour, utcMinute, 0, TimeSpan.Zero);

        var local = TimeZoneCalendar.LocalDateTime("Europe/Zurich", instant);

        Assert.Equal(new DateTime(2026, 3, 29, localHour, localMinute, 0, DateTimeKind.Unspecified), local);
        Assert.Equal(DateTimeKind.Unspecified, local.Kind);
    }
}
