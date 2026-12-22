using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using VitalSync.Bff.Contracts;
using VitalSync.DesignSystem.Accessibility;
using VitalSync.DesignSystem.Patterns.Data;
using VitalSync.DesignSystem.Patterns.Feedback;
using VitalSync.DesignSystem.Primitives.Inputs;
using VitalSync.Web.Components.Measurements;
using VitalSync.Web.Measurements;
using MeasurementsPage = VitalSync.Web.Components.Pages.Measurements;

namespace VitalSync.Web.Tests.Components.Measurements;

public sealed class MeasurementsTests : BunitContext
{
    private const string FocusIdentifier = "Blazor._internal.domWrapper.focus";
    private const string Rows = ".vs-data-table tbody tr";

    private static readonly DateOnly Today = new(2026, 12, 14);
    private static readonly DateTime RecordedAt = new(2026, 12, 14, 7, 30, 0, DateTimeKind.Utc);

    private static readonly MeasurementHistoryDocument Recorded = new(
        Today,
        [
            new BodyWeightEntryDocument(new DateOnly(2026, 12, 10), 72.5m, RecordedAt),
            new BodyWeightEntryDocument(new DateOnly(2026, 12, 12), 72.0m, RecordedAt),
        ],
        [new HeightEntryDocument(new DateOnly(2026, 1, 5), 178, RecordedAt)],
        []);

    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly FakeBackend _backend = new();
    private readonly HttpClient _http;

    public MeasurementsTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-CH");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddScoped<LiveAnnouncer>();
        Services.AddScoped<ToastService>();
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider());
        _http = new HttpClient(_backend) { BaseAddress = new Uri("http://backend-for-frontend/") };
        Services.AddSingleton(new MeasurementsClient(_http, NullLogger<MeasurementsClient>.Instance));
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
    public void Shows_that_the_measurements_are_loading_until_they_arrive()
    {
        var answer = _backend.AnswerLater();

        var cut = Render<MeasurementsPage>();

        Assert.Equal("Messwerte werden geladen\u00A0…", cut.Find(".vs-spinner__label").TextContent);

        answer.SetResult(new Reply(HttpStatusCode.OK, Json(Recorded)));

        cut.WaitForAssertion(() => Assert.Equal(["Gewicht", "Grösse", "Aktivität"], TabTitles(cut)));
        Assert.Empty(cut.FindAll(".vs-spinner"));
    }

    [Fact]
    public void Lists_each_measure_newest_day_first()
    {
        var cut = RenderLoaded(Recorded);

        var weights = cut.FindComponent<BodyWeights>();
        Assert.Equal(["12.12.2026", "10.12.2026"], [.. weights.FindAll(Rows).Select(row => row.Children[0].TextContent.Trim())]);
        Assert.Equal(["72.0", "72.5"], [.. weights.FindAll(Rows).Select(row => row.Children[1].TextContent.Trim())]);
        Assert.Equal("Erfasste Gewichte", weights.Find(".vs-data-table caption").TextContent.Trim());
        Assert.Equal("178", cut.FindComponent<Heights>().Find(Rows).Children[1].TextContent.Trim());
    }

    [Fact]
    public void A_measure_without_entries_explains_how_to_start()
    {
        var cut = RenderLoaded(Recorded);

        var levels = cut.FindComponent<DailyActivityLevels>();
        Assert.Equal("Noch kein Aktivitätsniveau erfasst", levels.Find(".vs-empty-state__title").TextContent.Trim());
        Assert.Empty(levels.FindAll("table"));
    }

    [Fact]
    public void The_day_starts_at_today_and_says_that_a_new_value_replaces_the_old()
    {
        var cut = RenderLoaded(Recorded);

        var weights = cut.FindComponent<BodyWeights>();
        Assert.Equal("14", weights.Find(".vs-date-field__part--day input").GetAttribute("value"));
        Assert.Equal("Hat der Tag schon einen Wert, ersetzt ihn der neue.", weights.Find(".vs-date-field__helper").TextContent.Trim());
    }

    [Fact]
    public async Task Reports_a_failure_to_load_and_a_failed_retry_moves_focus_to_it()
    {
        _backend.Otherwise = HttpStatusCode.InternalServerError;
        var cut = Render<MeasurementsPage>();
        cut.WaitForAssertion(() => Assert.Equal("Fehler – Messwerte nicht geladen", cut.Find(".vs-alert__title").TextContent));

        await cut.Find(".vs-alert__action button").ClickAsync();

        cut.WaitForAssertion(() => Assert.NotNull(LastFocused()));
        var focused = LastFocused();
        Assert.Equal(focused, await FocusedBy(cut, cut.FindComponent<Alert>().Instance.FocusAsync));
        Assert.Equal(2, _backend.Requests.Count);
    }

    [Fact]
    public async Task A_successful_retry_shows_the_measurements_and_moves_focus_to_the_day()
    {
        _backend.Answer(HttpStatusCode.InternalServerError);
        _backend.Answer(HttpStatusCode.OK, Json(Recorded));
        var cut = Render<MeasurementsPage>();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".vs-alert")));

        await cut.Find(".vs-alert__action button").ClickAsync();

        cut.WaitForAssertion(() => Assert.NotNull(LastFocused()));
        var focused = LastFocused();
        var day = cut.FindComponent<BodyWeights>().FindComponent<DateField>().Instance;
        Assert.Equal(focused, await FocusedBy(cut, day.FocusAsync));
    }

    [Fact]
    public void Saving_a_weight_sends_it_adds_the_row_and_confirms()
    {
        _backend.Answer(HttpStatusCode.OK, Json(Recorded));
        _backend.Answer(HttpStatusCode.OK, Json(new RecordedMeasurementDocument(Today, RecordedAt)));
        var toasts = Render<ToastRegion>();
        var cut = RenderLoaded();
        var weights = cut.FindComponent<BodyWeights>();

        weights.Find("input[inputmode=decimal]").Change("71.8");
        weights.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal(3, weights.FindAll(Rows).Count));
        var request = _backend.Requests[1];
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal("/api/measurements/body-weights/2026-12-14", request.Path);
        Assert.Equal("""{"kilograms":71.8}""", request.Body);
        Assert.Equal("71.8", weights.Find(Rows).Children[1].TextContent.Trim());
        toasts.WaitForAssertion(() => Assert.Equal("Erfolg – Messwert gespeichert", toasts.Find(".vs-toast__title").TextContent));
    }

    [Fact]
    public void Saving_a_value_for_a_recorded_day_replaces_its_row()
    {
        _backend.Answer(HttpStatusCode.OK, Json(Recorded));
        _backend.Answer(HttpStatusCode.OK, Json(new RecordedMeasurementDocument(new DateOnly(2026, 12, 12), RecordedAt)));
        var cut = RenderLoaded();
        var weights = cut.FindComponent<BodyWeights>();

        weights.Find(".vs-date-field__part--day input").Change("12");
        weights.Find("input[inputmode=decimal]").Change("70.9");
        weights.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal("70.9", weights.Find(Rows).Children[1].TextContent.Trim()));
        Assert.Equal(2, weights.FindAll(Rows).Count);
    }

    [Fact]
    public void Saving_an_activity_level_sends_its_name_and_lists_it_by_its_short_label()
    {
        _backend.Answer(HttpStatusCode.OK, Json(Recorded));
        _backend.Answer(HttpStatusCode.OK, Json(new RecordedMeasurementDocument(Today, RecordedAt)));
        var cut = RenderLoaded();
        var levels = cut.FindComponent<DailyActivityLevels>();

        levels.FindAll("label.vs-radio__label")
            .Single(label => label.TextContent.Trim().StartsWith("Überwiegend sitzend", StringComparison.Ordinal))
            .QuerySelector("input")!
            .Change(true);
        levels.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal("Überwiegend sitzend", levels.Find(Rows).Children[1].TextContent.Trim()));
        Assert.Equal("""{"dailyActivityLevel":"mostly-sedentary"}""", _backend.Requests[1].Body);
    }

    [Fact]
    public void A_missing_value_is_caught_before_sending()
    {
        var cut = RenderLoaded(Recorded);
        var heights = cut.FindComponent<Heights>();

        heights.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Bitte gib deine Grösse ein.", heights.Markup, StringComparison.Ordinal));
        Assert.Single(_backend.Requests);
    }

    [Fact]
    public void A_value_the_server_rejects_shows_a_hint_and_takes_focus()
    {
        _backend.Answer(HttpStatusCode.OK, Json(Recorded));
        _backend.Answer(HttpStatusCode.BadRequest, """{"errors":{"kilograms":["body-weight.out-of-range"]}}""");
        var cut = RenderLoaded();
        var weights = cut.FindComponent<BodyWeights>();

        weights.Find("input[inputmode=decimal]").Change("900");
        weights.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal("true", weights.Find("input[inputmode=decimal]").GetAttribute("aria-invalid")));
        Assert.Contains("Bitte Eingabe prüfen", weights.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("body-weight.out-of-range", weights.Markup, StringComparison.Ordinal);
        cut.WaitForAssertion(() => Assert.Equal(weights.FindComponent<Input<decimal?>>().Instance.Element?.Id, LastFocused()));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadRequest)]
    public void Any_other_failure_on_saving_reports_that_saving_failed(HttpStatusCode status)
    {
        _backend.Answer(HttpStatusCode.OK, Json(Recorded));
        _backend.Answer(status);
        var toasts = Render<ToastRegion>();
        var cut = RenderLoaded();
        var weights = cut.FindComponent<BodyWeights>();

        weights.Find("input[inputmode=decimal]").Change("71.8");
        weights.Find("form").Submit();

        toasts.WaitForAssertion(() => Assert.Equal("Fehler – Speichern fehlgeschlagen", toasts.Find(".vs-toast__title").TextContent));
        Assert.Equal(2, weights.FindAll(Rows).Count);
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    public void Removing_an_entry_asks_first_then_drops_its_row_and_returns_focus_to_the_list(HttpStatusCode status)
    {
        _backend.Answer(HttpStatusCode.OK, Json(Recorded));
        _backend.Answer(status);
        var toasts = Render<ToastRegion>();
        var cut = RenderLoaded();
        var weights = cut.FindComponent<BodyWeights>();

        RemoveButton(weights, "10.12.2026").Click();
        Assert.Contains("Der Eintrag vom 10.12.2026 wird entfernt.", weights.Find(".vs-dialog__content").TextContent, StringComparison.Ordinal);
        Assert.Single(_backend.Requests);
        weights.Find(".vs-dialog__footer button:last-child").Click();

        cut.WaitForAssertion(() => Assert.Single(weights.FindAll(Rows)));
        var request = _backend.Requests[1];
        Assert.Equal(HttpMethod.Delete, request.Method);
        Assert.Equal("/api/measurements/body-weights/2026-12-10", request.Path);
        toasts.WaitForAssertion(() => Assert.Equal("Erfolg – Eintrag entfernt", toasts.Find(".vs-toast__title").TextContent));
        cut.WaitForAssertion(() => Assert.Equal(weights.FindComponent<DataTable<BodyWeightEntryDocument>>().Instance.CaptionElement.Id, ClosedOnto()));
    }

    [Fact]
    public void Removing_the_last_entry_returns_focus_to_the_empty_state()
    {
        _backend.Answer(HttpStatusCode.OK, Json(Recorded));
        _backend.Answer(HttpStatusCode.NoContent);
        var cut = RenderLoaded();
        var heights = cut.FindComponent<Heights>();

        RemoveButton(heights, "05.01.2026").Click();
        heights.Find(".vs-dialog__footer button:last-child").Click();

        cut.WaitForAssertion(() => Assert.Equal("Noch keine Grösse erfasst", heights.Find(".vs-empty-state__title").TextContent.Trim()));
        cut.WaitForAssertion(() => Assert.Equal(heights.FindComponent<EmptyState>().Instance.TitleElement.Id, ClosedOnto()));
    }

    [Fact]
    public void A_failed_removal_keeps_the_row_reports_it_and_returns_focus_to_the_button()
    {
        _backend.Answer(HttpStatusCode.OK, Json(Recorded));
        _backend.Answer(HttpStatusCode.InternalServerError);
        var toasts = Render<ToastRegion>();
        var cut = RenderLoaded();
        var weights = cut.FindComponent<BodyWeights>();

        RemoveButton(weights, "10.12.2026").Click();
        weights.Find(".vs-dialog__footer button:last-child").Click();

        toasts.WaitForAssertion(() => Assert.Equal("Fehler – Entfernen fehlgeschlagen", toasts.Find(".vs-toast__title").TextContent));
        Assert.Equal(2, weights.FindAll(Rows).Count);
        cut.WaitForAssertion(() => Assert.Empty(weights.FindAll(".vs-dialog__header")));
        Assert.Null(ClosedOnto());
    }

    [Fact]
    public void The_weight_chart_covers_the_chosen_period_with_gaps_on_days_without_a_value()
    {
        var cut = RenderLoaded(Recorded);
        var chart = cut.FindComponent<MetricChart>();

        Assert.Equal(90, chart.Instance.Points.Count);
        Assert.Equal(Today, chart.Instance.Points[^1].Date);
        Assert.Equal(72.0m, chart.Instance.Points.Single(point => point.Date == new DateOnly(2026, 12, 12)).Value);
        Assert.Null(chart.Instance.Points.Single(point => point.Date == new DateOnly(2026, 12, 11)).Value);

        cut.FindComponent<BodyWeights>().FindAll("button")
            .Single(button => button.TextContent.Trim() == "30 Tage")
            .Click();

        Assert.Equal(30, cut.FindComponent<MetricChart>().Instance.Points.Count);
    }

    [Fact]
    public void Without_weights_there_is_no_chart()
    {
        var cut = RenderLoaded(Recorded with { BodyWeights = [] });

        Assert.Empty(cut.FindComponents<MetricChart>());
        Assert.Equal("Noch kein Gewicht erfasst", cut.FindComponent<BodyWeights>().Find(".vs-empty-state__title").TextContent.Trim());
    }

    private IRenderedComponent<MeasurementsPage> RenderLoaded(MeasurementHistoryDocument? history = null)
    {
        if (history is not null)
        {
            _backend.Answer(HttpStatusCode.OK, Json(history));
        }

        var cut = Render<MeasurementsPage>();
        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(".vs-tabs__tab").Count));
        return cut;
    }

    private static string[] TabTitles(IRenderedComponent<MeasurementsPage> cut) =>
        [.. cut.FindAll(".vs-tabs__title").Select(title => title.TextContent.Trim())];

    private static IElement RemoveButton<TComponent>(IRenderedComponent<TComponent> tab, string day)
        where TComponent : IComponent =>
        tab.FindAll("tbody button").Single(button => button.TextContent.Trim() == $"Entfernen: {day}");

    private async Task<string?> FocusedBy(IRenderedComponent<MeasurementsPage> cut, Func<ValueTask> focus)
    {
        await cut.InvokeAsync(() => focus().AsTask());
        return LastFocused();
    }

    private string? LastFocused() =>
        JSInterop.Invocations
            .Where(invocation => invocation.Identifier == FocusIdentifier)
            .Select(invocation => ((ElementReference)invocation.Arguments[0]!).Id)
            .LastOrDefault();

    private string? ClosedOnto() =>
        JSInterop.Invocations
            .Where(invocation => invocation.Identifier == "close")
            .Select(invocation => invocation.Arguments[1] is ElementReference target ? target.Id : null)
            .LastOrDefault();

    private static string Json<T>(T document) => JsonSerializer.Serialize(document, JsonSerializerOptions.Web);

    private sealed record Reply(HttpStatusCode Status, string? Json = null);

    private sealed class FakeBackend : HttpMessageHandler
    {
        private readonly Lock _gate = new();
        private readonly Queue<Task<Reply>> _replies = new();
        private readonly List<(HttpMethod Method, string Path, string? Body)> _requests = [];

        public HttpStatusCode Otherwise { get; set; } = HttpStatusCode.InternalServerError;

        public IReadOnlyList<(HttpMethod Method, string Path, string? Body)> Requests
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
                _requests.Add((request.Method, request.RequestUri!.AbsolutePath, body));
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
