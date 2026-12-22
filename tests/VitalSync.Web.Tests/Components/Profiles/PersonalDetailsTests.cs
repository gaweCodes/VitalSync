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
using VitalSync.Web.Components.Profiles;
using VitalSync.Web.Profiles;

namespace VitalSync.Web.Tests.Components.Profiles;

public sealed class PersonalDetailsTests : BunitContext
{
    private const string FocusIdentifier = "Blazor._internal.domWrapper.focus";

    private static readonly ProfileDocument Stored = new("John Doe", new DateOnly(1985, 3, 9), BiologicalSex.Male);

    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly FakeBackend _backend = new();
    private readonly FakeTimeProvider _time = new();
    private readonly HttpClient _http;

    public PersonalDetailsTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-CH");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddScoped<LiveAnnouncer>();
        Services.AddScoped<ToastService>();
        Services.AddSingleton<TimeProvider>(_time);
        _http = new HttpClient(_backend) { BaseAddress = new Uri("http://backend-for-frontend/") };
        Services.AddSingleton(new ProfileClient(_http, NullLogger<ProfileClient>.Instance));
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
    public void Shows_that_the_profile_is_loading_until_it_arrives()
    {
        var answer = _backend.AnswerLater();

        var cut = Render<PersonalDetails>();

        Assert.Equal("Profil wird geladen\u00A0…", cut.Find(".vs-spinner__label").TextContent);
        Assert.Empty(cut.FindAll("form"));

        answer.SetResult(new Reply(HttpStatusCode.OK, Document(Stored)));

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("form")));
        Assert.Empty(cut.FindAll(".vs-spinner"));
    }

    [Fact]
    public void Shows_the_stored_profile_with_the_hint_on_the_biological_sex()
    {
        _backend.Answer(HttpStatusCode.OK, Document(Stored));

        var cut = Render<PersonalDetails>();

        cut.WaitForAssertion(() => Assert.Equal("John Doe", cut.Find("input[autocomplete=nickname]").GetAttribute("value")));
        Assert.Equal("9", cut.Find("input[autocomplete=bday-day]").GetAttribute("value"));
        Assert.Equal("3", cut.Find("input[autocomplete=bday-month]").GetAttribute("value"));
        Assert.Equal("1985", cut.Find("input[autocomplete=bday-year]").GetAttribute("value"));
        Assert.Equal(["Männlich"], CheckedOptions(cut));
        Assert.StartsWith("Kalorienbedarf und ähnliche Berechnungen", cut.Find(".vs-radio-group__helper").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Shows_keine_angabe_for_a_profile_without_biological_sex()
    {
        _backend.Answer(HttpStatusCode.OK, Document(Stored with { BiologicalSex = null }));

        var cut = Render<PersonalDetails>();

        cut.WaitForAssertion(() => Assert.Equal(["Keine Angabe"], CheckedOptions(cut)));
    }

    [Fact]
    public void Asks_again_while_the_new_profile_is_not_yet_there()
    {
        _backend.Answer(HttpStatusCode.NotFound);
        _backend.Answer(HttpStatusCode.NotFound);
        _backend.Answer(HttpStatusCode.OK, Document(Stored));

        var cut = Render<PersonalDetails>();

        AdvanceUntilRequested(cut, 2);
        AdvanceUntilRequested(cut, 3);

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("form")));
        Assert.Empty(cut.FindAll(".vs-alert"));
    }

    [Fact]
    public void Reports_a_failure_once_the_profile_stays_missing_for_some_seconds()
    {
        _backend.Otherwise = HttpStatusCode.NotFound;

        var cut = Render<PersonalDetails>();

        for (var request = 2; request <= 11; request++)
        {
            AdvanceUntilRequested(cut, request);
        }

        cut.WaitForAssertion(() => Assert.Equal("Fehler – Profil nicht geladen", cut.Find(".vs-alert__title").TextContent));
        Assert.Equal("Erneut versuchen", cut.Find(".vs-alert__action button").TextContent.Trim());
        _time.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(11, _backend.Requests.Count);
    }

    [Fact]
    public void Reports_any_other_failure_at_once()
    {
        _backend.Answer(HttpStatusCode.InternalServerError);

        var cut = Render<PersonalDetails>();

        cut.WaitForAssertion(() => Assert.Equal("Fehler – Profil nicht geladen", cut.Find(".vs-alert__title").TextContent));
        Assert.Single(_backend.Requests);
        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public void A_successful_retry_shows_the_profile_and_moves_focus()
    {
        _backend.Answer(HttpStatusCode.InternalServerError);
        _backend.Answer(HttpStatusCode.OK, Document(Stored));
        var cut = Render<PersonalDetails>();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".vs-alert")));

        cut.Find(".vs-alert__action button").Click();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("form")));
        cut.WaitForAssertion(() => Assert.Single(JSInterop.Invocations[FocusIdentifier]));

    }

    [Fact]
    public async Task A_failed_retry_keeps_the_message_and_moves_focus_to_it()
    {
        _backend.Otherwise = HttpStatusCode.InternalServerError;
        var cut = Render<PersonalDetails>();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".vs-alert")));

        await cut.Find(".vs-alert__action button").ClickAsync();

        cut.WaitForAssertion(() => Assert.NotNull(LastFocused()));
        var focused = LastFocused();
        Assert.Equal(focused, await FocusedBy(cut, cut.FindComponent<Alert>().Instance.FocusAsync));
        Assert.Equal(2, _backend.Requests.Count);
        Assert.Equal("Erneut versuchen", cut.Find(".vs-alert__action button").TextContent.Trim());
    }

    [Fact]
    public void Saving_sends_the_entered_values_keeps_them_and_confirms()
    {
        _backend.Answer(HttpStatusCode.OK, Document(Stored));
        _backend.Answer(HttpStatusCode.NoContent);
        var toasts = Render<ToastRegion>();
        var cut = RenderLoaded();

        cut.Find("input[autocomplete=nickname]").Change("Jane Roe");
        cut.Find("input[autocomplete=bday-day]").Change("17");
        cut.Find("input[autocomplete=bday-month]").Change("5");
        cut.Find("input[autocomplete=bday-year]").Change("1990");
        RadioOption(cut, "Weiblich").Change(true);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal(2, _backend.Requests.Count));
        var (method, body) = _backend.Requests[1];
        Assert.Equal(HttpMethod.Put, method);
        Assert.Equal("""{"displayName":"Jane Roe","dateOfBirth":"1990-05-17","biologicalSex":"female"}""", body);
        toasts.WaitForAssertion(() => Assert.Equal("Erfolg – Profil gespeichert", toasts.Find(".vs-toast__title").TextContent));
        Assert.Equal("Jane Roe", cut.Find("input[autocomplete=nickname]").GetAttribute("value"));
        Assert.Equal(["Weiblich"], CheckedOptions(cut));
    }

    [Fact]
    public void Saving_without_biological_sex_and_date_of_birth_sends_null()
    {
        _backend.Answer(HttpStatusCode.OK, Document(Stored));
        _backend.Answer(HttpStatusCode.NoContent);
        var cut = RenderLoaded();

        cut.Find("input[autocomplete=bday-day]").Change(string.Empty);
        cut.Find("input[autocomplete=bday-month]").Change(string.Empty);
        cut.Find("input[autocomplete=bday-year]").Change(string.Empty);
        RadioOption(cut, "Keine Angabe").Change(true);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal(2, _backend.Requests.Count));
        Assert.Equal("""{"displayName":"John Doe","dateOfBirth":null,"biologicalSex":null}""", _backend.Requests[1].Body);
    }

    [Fact]
    public void An_empty_display_name_is_caught_before_sending()
    {
        _backend.Answer(HttpStatusCode.OK, Document(Stored));
        var cut = RenderLoaded();

        cut.Find("input[autocomplete=nickname]").Change("   ");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Bitte gib einen Anzeigenamen ein.", cut.Markup, StringComparison.Ordinal));
        Assert.Single(_backend.Requests);
    }

    [Fact]
    public void A_field_the_server_rejects_shows_a_hint_instead_of_the_server_message_and_takes_focus()
    {
        _backend.Answer(HttpStatusCode.OK, Document(Stored));
        _backend.Answer(HttpStatusCode.BadRequest, """{"errors":{"dateOfBirth":["profile.date-of-birth.in-future"]}}""");
        var cut = RenderLoaded();

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Bitte Eingabe prüfen", cut.Find(".vs-date-field").TextContent, StringComparison.Ordinal));
        Assert.DoesNotContain("profile.date-of-birth.in-future", cut.Markup, StringComparison.Ordinal);
        Assert.Equal("true", cut.Find("input[autocomplete=bday-day]").GetAttribute("aria-invalid"));
        Assert.False(cut.Find("input[autocomplete=nickname]").HasAttribute("aria-invalid"));
        cut.WaitForAssertion(() => Assert.Single(JSInterop.Invocations[FocusIdentifier]));

    }

    [Fact]
    public void The_hint_from_the_server_disappears_once_the_field_changes()
    {
        _backend.Answer(HttpStatusCode.OK, Document(Stored));
        _backend.Answer(HttpStatusCode.BadRequest, """{"errors":{"displayName":["profile.display-name.too-long"]}}""");
        var cut = RenderLoaded();
        cut.Find("form").Submit();
        cut.WaitForAssertion(() => Assert.Contains("Bitte Eingabe prüfen", cut.Markup, StringComparison.Ordinal));

        cut.Find("input[autocomplete=nickname]").Change("John");

        Assert.DoesNotContain("Bitte Eingabe prüfen", cut.Markup, StringComparison.Ordinal);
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

    private IRenderedComponent<PersonalDetails> RenderLoaded()
    {
        var cut = Render<PersonalDetails>();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("form")));
        return cut;
    }

    private void AdvanceUntilRequested(IRenderedComponent<PersonalDetails> cut, int requests)
    {
        cut.WaitForAssertion(() => Assert.Equal(requests - 1, _backend.Requests.Count));
        cut.WaitForAssertion(() =>
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            Assert.Equal(requests, _backend.Requests.Count);
        });
    }

    private static string[] CheckedOptions(IRenderedComponent<PersonalDetails> cut) =>
        [.. cut.FindAll("label.vs-radio__label")
            .Where(label => label.QuerySelector("input")!.HasAttribute("checked"))
            .Select(label => label.TextContent.Trim())];

    private static AngleSharp.Dom.IElement RadioOption(IRenderedComponent<PersonalDetails> cut, string label) =>
        cut.FindAll("label.vs-radio__label")
            .Single(candidate => candidate.TextContent.Trim() == label)
            .QuerySelector("input")!;

    private async Task<string?> FocusedBy(IRenderedComponent<PersonalDetails> cut, Func<ValueTask> focus)
    {
        await cut.InvokeAsync(() => focus().AsTask());
        return LastFocused();
    }

    private string? LastFocused() =>
        JSInterop.Invocations
            .Where(invocation => invocation.Identifier == FocusIdentifier)
            .Select(invocation => ((ElementReference)invocation.Arguments[0]!).Id)
            .LastOrDefault();

    private static string Document(ProfileDocument profile) =>
        JsonSerializer.Serialize(profile, JsonSerializerOptions.Web);

    private sealed record Reply(HttpStatusCode Status, string? Json = null);

    private sealed class FakeBackend : HttpMessageHandler
    {
        private readonly Lock _gate = new();
        private readonly Queue<Task<Reply>> _replies = new();
        private readonly List<(HttpMethod Method, string? Body)> _requests = [];

        public HttpStatusCode Otherwise { get; set; } = HttpStatusCode.InternalServerError;

        public IReadOnlyList<(HttpMethod Method, string? Body)> Requests
        {
            get
            {
                lock (_gate)
                {
                    return [.. _requests];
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
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Task<Reply> pending;
            lock (_gate)
            {
                _requests.Add((request.Method, body));
                pending = _replies.Count > 0 ? _replies.Dequeue() : Task.FromResult(new Reply(Otherwise));
            }

            var reply = await pending.WaitAsync(cancellationToken);
            return new HttpResponseMessage(reply.Status)
            {
                Content = reply.Json is null ? null : new StringContent(reply.Json, Encoding.UTF8, "application/json"),
            };
        }
    }
}