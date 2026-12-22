using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using VitalSync.Bff.Contracts;
using VitalSync.DesignSystem.Accessibility;
using VitalSync.DesignSystem.Patterns.Feedback;
using VitalSync.DesignSystem.Primitives.Inputs;
using VitalSync.Web.Components.Profiles;
using VitalSync.Web.Preferences;

namespace VitalSync.Web.Tests.Components.Profiles;

public sealed class CalendarPreferencesTests : BunitContext
{
    private const string FocusIdentifier = "Blazor._internal.domWrapper.focus";
    private const string TimeZoneModule = "./time-zone.js";

    private static readonly PreferencesDocument Stored = new("Europe/Zurich", FirstDayOfWeek.Monday);

    private static readonly TimeZoneDocument[] Zones =
    [
        new("America/New_York", ["US/Eastern"]),
        new("Asia/Kolkata", ["Asia/Calcutta"]),
        new("Europe/Berlin", []),
        new("Europe/Zurich", []),
    ];

    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly FakeBackend _backend = new();
    private readonly FakeTimeProvider _time = new();
    private readonly HttpClient _http;

    public CalendarPreferencesTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-CH");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddScoped<LiveAnnouncer>();
        Services.AddScoped<ToastService>();
        Services.AddSingleton<TimeProvider>(_time);
        _http = new HttpClient(_backend) { BaseAddress = new Uri("http://backend-for-frontend/") };
        Services.AddSingleton(new PreferencesClient(_http, NullLogger<PreferencesClient>.Instance));
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    protected override void Dispose(bool disposing)
    {
        CultureInfo.CurrentCulture = _culture;
        _http.Dispose();
        _backend.Dispose();
        base.Dispose(disposing);
    }

    [Fact]
    public void Shows_that_the_calendar_is_loading_until_it_arrives()
    {
        var answer = _backend.AnswerLater();

        var cut = Render<CalendarPreferences>();

        Assert.Equal("Kalender wird geladen\u00A0…", cut.Find(".vs-spinner__label").TextContent);
        Assert.Empty(cut.FindAll("form"));

        answer.SetResult(new Reply(HttpStatusCode.OK, Document(Stored)));

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("form")));
        Assert.Empty(cut.FindAll(".vs-spinner"));
    }

    [Fact]
    public void Shows_the_stored_time_zone_and_all_seven_days_from_monday()
    {
        _backend.Answer(HttpStatusCode.OK, Document(Stored with { FirstDayOfWeek = FirstDayOfWeek.Sunday }));

        var cut = Render<CalendarPreferences>();

        cut.WaitForAssertion(() => Assert.Equal("Europe/Zurich", TimeZoneInput(cut).GetAttribute("value")));
        Assert.Equal(
            ["Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag", "Sonntag"],
            cut.FindAll("label.vs-radio__label").Select(label => label.TextContent.Trim()));
        Assert.Equal(["Sonntag"], CheckedOptions(cut));
    }

    [Fact]
    public void Asks_again_while_the_new_preferences_are_not_yet_there()
    {
        _backend.Answer(HttpStatusCode.NotFound);
        _backend.Answer(HttpStatusCode.OK, Document(Stored));

        var cut = Render<CalendarPreferences>();

        AdvanceUntilRequested(cut, 2);

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("form")));
        Assert.Empty(cut.FindAll(".vs-alert"));
    }

    [Fact]
    public void Reports_a_failure_once_the_preferences_stay_missing_for_some_seconds()
    {
        _backend.Otherwise = HttpStatusCode.NotFound;

        var cut = Render<CalendarPreferences>();

        for (var request = 2; request <= 11; request++)
        {
            AdvanceUntilRequested(cut, request);
        }

        cut.WaitForAssertion(() => Assert.Equal("Fehler – Kalender nicht geladen", cut.Find(".vs-alert__title").TextContent));
        Assert.Equal("Erneut versuchen", cut.Find(".vs-alert__action button").TextContent.Trim());
    }

    [Fact]
    public void Reports_a_failure_at_once_when_the_preferences_cannot_be_read()
    {
        _backend.Answer(HttpStatusCode.InternalServerError);

        var cut = Render<CalendarPreferences>();

        cut.WaitForAssertion(() => Assert.Equal("Fehler – Kalender nicht geladen", cut.Find(".vs-alert__title").TextContent));
        Assert.Single(_backend.PreferenceRequests);
        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public void Reports_a_failure_when_the_time_zones_cannot_be_read()
    {
        _backend.Answer(HttpStatusCode.OK, Document(Stored));
        _backend.TimeZonesStatus = HttpStatusCode.InternalServerError;

        var cut = Render<CalendarPreferences>();

        cut.WaitForAssertion(() => Assert.Equal("Fehler – Kalender nicht geladen", cut.Find(".vs-alert__title").TextContent));
        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public void A_successful_retry_shows_the_calendar_and_moves_focus()
    {
        _backend.Answer(HttpStatusCode.InternalServerError);
        _backend.Answer(HttpStatusCode.OK, Document(Stored));
        var cut = Render<CalendarPreferences>();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".vs-alert")));

        cut.Find(".vs-alert__action button").Click();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("form")));
        cut.WaitForAssertion(() => Assert.Single(JSInterop.Invocations[FocusIdentifier]));
    }

    [Fact]
    public void Saving_sends_the_zone_found_by_its_former_name_and_the_chosen_day_and_confirms()
    {
        _backend.Answer(HttpStatusCode.OK, Document(Stored));
        _backend.Answer(HttpStatusCode.NoContent);
        var toasts = Render<ToastRegion>();
        var cut = RenderLoaded();

        TimeZoneInput(cut).Input("Calcutta");
        Assert.Equal(["Asia/Kolkata"], cut.FindAll("li[role=option]").Select(option => option.TextContent.Trim()));
        cut.Find("li[role=option]").Click();
        RadioOption(cut, "Sonntag").Change(true);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal(2, _backend.PreferenceRequests.Count));
        var (method, body) = _backend.PreferenceRequests[1];
        Assert.Equal(HttpMethod.Put, method);
        Assert.Equal("""{"timeZone":"Asia/Kolkata","firstDayOfWeek":"sunday"}""", body);
        toasts.WaitForAssertion(() => Assert.Equal("Erfolg – Kalender gespeichert", toasts.Find(".vs-toast__title").TextContent));
        Assert.Equal("Asia/Kolkata", TimeZoneInput(cut).GetAttribute("value"));
    }

    [Fact]
    public void An_empty_time_zone_is_caught_before_sending()
    {
        _backend.Answer(HttpStatusCode.OK, Document(Stored));
        var cut = RenderLoaded();

        TimeZoneInput(cut).Input(string.Empty);
        TimeZoneInput(cut).Blur();
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Bitte wähle eine Zeitzone aus.", cut.Markup, StringComparison.Ordinal));
        Assert.Single(_backend.PreferenceRequests);
    }

    [Fact]
    public void A_time_zone_the_server_rejects_shows_a_hint_instead_of_the_server_message_and_takes_focus()
    {
        _backend.Answer(HttpStatusCode.OK, Document(Stored));
        _backend.Answer(HttpStatusCode.BadRequest, """{"errors":{"timeZone":["person.time-zone.unknown"]}}""");
        var cut = RenderLoaded();

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Bitte Eingabe prüfen", cut.Find(".vs-combobox").TextContent, StringComparison.Ordinal));
        Assert.DoesNotContain("person.time-zone.unknown", cut.Markup, StringComparison.Ordinal);
        Assert.Equal("true", TimeZoneInput(cut).GetAttribute("aria-invalid"));
        cut.WaitForAssertion(() => Assert.Equal(TimeZoneFieldReference(cut), LastFocused()));
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadRequest)]
    public void Any_other_failure_on_saving_reports_that_saving_failed(HttpStatusCode status)
    {
        _backend.Answer(HttpStatusCode.OK, Document(Stored));
        _backend.Answer(status);
        var toasts = Render<ToastRegion>();
        var cut = RenderLoaded();

        cut.Find("form").Submit();

        toasts.WaitForAssertion(() => Assert.Equal("Fehler – Speichern fehlgeschlagen", toasts.Find(".vs-toast__title").TextContent));
        Assert.DoesNotContain("Bitte Eingabe prüfen", cut.Markup, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Europe/Berlin", "Europe/Berlin")]
    [InlineData("US/Eastern", "America/New_York")]
    public void Offers_the_time_zone_of_the_device_by_its_canonical_name_when_it_differs(string device, string offered)
    {
        DeviceTimeZone(device);
        _backend.Answer(HttpStatusCode.OK, Document(Stored));

        var cut = RenderLoaded();

        cut.WaitForAssertion(() => Assert.Equal($"Dein Gerät verwendet die Zeitzone {offered}.", cut.Find(".vs-alert__text").TextContent));
        Assert.Equal("Übernehmen", cut.Find(".vs-alert__action button").TextContent.Trim());
    }

    [Theory]
    [InlineData("Europe/Zurich")]
    [InlineData("Antarctica/Nowhere")]
    [InlineData(null)]
    public void Offers_nothing_when_the_device_has_the_stored_or_an_unknown_time_zone(string? device)
    {
        DeviceTimeZone(device);
        _backend.Answer(HttpStatusCode.OK, Document(Stored));

        var cut = RenderLoaded();

        Assert.Empty(cut.FindAll(".vs-alert"));
    }

    [Fact]
    public void Taking_the_device_time_zone_only_fills_the_field_and_moves_focus_to_it()
    {
        DeviceTimeZone("Europe/Berlin");
        _backend.Answer(HttpStatusCode.OK, Document(Stored));
        var cut = RenderLoaded();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".vs-alert")));

        cut.Find(".vs-alert__action button").Click();

        Assert.Equal("Europe/Berlin", TimeZoneInput(cut).GetAttribute("value"));
        Assert.Empty(cut.FindAll(".vs-alert"));
        cut.WaitForAssertion(() => Assert.Equal(TimeZoneFieldReference(cut), LastFocused()));
        Assert.Single(_backend.PreferenceRequests);
    }

    [Fact]
    public void Taking_the_device_time_zone_replaces_text_that_matched_no_time_zone()
    {
        DeviceTimeZone("Europe/Berlin");
        _backend.Answer(HttpStatusCode.OK, Document(Stored));
        var cut = RenderLoaded();
        TimeZoneInput(cut).Input("Atlantis");
        TimeZoneInput(cut).Blur();
        cut.WaitForAssertion(() => Assert.Equal("true", TimeZoneInput(cut).GetAttribute("aria-invalid")));

        cut.Find(".vs-alert__action button").Click();

        Assert.Equal("Europe/Berlin", TimeZoneInput(cut).GetAttribute("value"));
        Assert.Equal("false", TimeZoneInput(cut).GetAttribute("aria-invalid"));
        Assert.Empty(cut.FindAll(".vs-combobox__error"));
    }

    private IRenderedComponent<CalendarPreferences> RenderLoaded()
    {
        var cut = Render<CalendarPreferences>();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("form")));
        return cut;
    }

    private void DeviceTimeZone(string? timeZone) =>
        JSInterop.SetupModule(TimeZoneModule).Setup<string?>("deviceTimeZone").SetResult(timeZone);

    private void AdvanceUntilRequested(IRenderedComponent<CalendarPreferences> cut, int requests)
    {
        cut.WaitForAssertion(() => Assert.Equal(requests - 1, _backend.PreferenceRequests.Count));
        cut.WaitForAssertion(() =>
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            Assert.Equal(requests, _backend.PreferenceRequests.Count);
        });
    }

    private static AngleSharp.Dom.IElement TimeZoneInput(IRenderedComponent<CalendarPreferences> cut) =>
        cut.Find("input[role=combobox]");

    private static string[] CheckedOptions(IRenderedComponent<CalendarPreferences> cut) =>
        [.. cut.FindAll("label.vs-radio__label")
            .Where(label => label.QuerySelector("input")!.HasAttribute("checked"))
            .Select(label => label.TextContent.Trim())];

    private static AngleSharp.Dom.IElement RadioOption(IRenderedComponent<CalendarPreferences> cut, string label) =>
        cut.FindAll("label.vs-radio__label")
            .Single(candidate => candidate.TextContent.Trim() == label)
            .QuerySelector("input")!;

    private static string? TimeZoneFieldReference(IRenderedComponent<CalendarPreferences> cut) =>
        cut.FindComponent<Combobox<string>>().Instance.Element?.Id;

    private string? LastFocused() =>
        JSInterop.Invocations
            .Where(invocation => invocation.Identifier == FocusIdentifier)
            .Select(invocation => ((ElementReference)invocation.Arguments[0]!).Id)
            .LastOrDefault();

    private static string Document<T>(T document) =>
        JsonSerializer.Serialize(document, JsonSerializerOptions.Web);

    private sealed record Reply(HttpStatusCode Status, string? Json = null);

    private sealed class FakeBackend : HttpMessageHandler
    {
        private readonly Lock _gate = new();
        private readonly Queue<Task<Reply>> _replies = new();
        private readonly List<(HttpMethod Method, string? Body)> _preferenceRequests = [];

        public HttpStatusCode Otherwise { get; set; } = HttpStatusCode.InternalServerError;

        public HttpStatusCode TimeZonesStatus { get; set; } = HttpStatusCode.OK;

        public IReadOnlyList<(HttpMethod Method, string? Body)> PreferenceRequests
        {
            get
            {
                lock (_gate)
                {
                    return [.. _preferenceRequests];
                }
            }
        }

        public void Answer(HttpStatusCode status, string? json = null)
        {
            lock (_gate)
            {
                _replies.Enqueue(Task.FromResult(new Reply(status, json)));
            }
        }

        public TaskCompletionSource<Reply> AnswerLater()
        {
            var reply = new TaskCompletionSource<Reply>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_gate)
            {
                _replies.Enqueue(reply.Task);
            }

            return reply;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == "/api/time-zones")
            {
                return Respond(new Reply(TimeZonesStatus, TimeZonesStatus == HttpStatusCode.OK ? Document(Zones) : null));
            }

            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Task<Reply> pending;
            lock (_gate)
            {
                _preferenceRequests.Add((request.Method, body));
                pending = _replies.Count > 0 ? _replies.Dequeue() : Task.FromResult(new Reply(Otherwise));
            }

            return Respond(await pending.WaitAsync(cancellationToken));
        }

        private static HttpResponseMessage Respond(Reply reply) =>
            new(reply.Status)
            {
                Content = reply.Json is null ? null : new StringContent(reply.Json, Encoding.UTF8, "application/json"),
            };
    }
}
