using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GaWeCodes.Thessera.Application.Results;
using Grpc.Core;
using NSubstitute;
using ProtoBuf.Grpc;
using VitalSync.Grpc;
using VitalSync.People.Grpc.Contracts;

namespace VitalSync.Bff.Tests;

public sealed class MeasurementsEndpointTests
{
    private static readonly Uri History = new("/api/measurements", UriKind.Relative);
    private static readonly DateOnly Today = new(2026, 12, 22);
    private static readonly DateOnly Yesterday = new(2026, 12, 21);
    private static readonly DateTime RecordedAt = new(2026, 12, 22, 13, 28, 41, 123);

    public static TheoryData<DailyActivityLevel, string> Levels => new()
    {
        { DailyActivityLevel.Sedentary, "sedentary" },
        { DailyActivityLevel.MostlySedentary, "mostly-sedentary" },
        { DailyActivityLevel.MostlyStandingOrWalking, "mostly-standing-or-walking" },
        { DailyActivityLevel.PhysicallyDemanding, "physically-demanding" },
    };

    public static TheoryData<string, string, string> MissingValues => new()
    {
        { "body-weights", "kilograms", "measurements.body-weight.required" },
        { "heights", "centimetres", "measurements.height.required" },
        { "daily-activity-levels", "dailyActivityLevel", "measurements.daily-activity-level.required" },
    };

    public static TheoryData<string> Measurements => new() { "body-weights", "heights", "daily-activity-levels" };

    [Fact]
    public async Task Get_returns_today_and_every_entry()
    {
        await using var host = await SignedInHostAsync();
        host.MeasurementsService
            .GetHistoryAsync(Arg.Any<GetMeasurementHistoryRequest>(), Arg.Any<CallContext>())
            .Returns(_ =>
            {
                var reply = new MeasurementHistoryReply { Today = Today };
                reply.BodyWeights.Add(new BodyWeightEntry { Day = Yesterday, Kilograms = 72.4m, RecordedAt = RecordedAt });
                reply.Heights.Add(new HeightEntry { Day = Yesterday, Centimetres = 178, RecordedAt = RecordedAt });
                reply.DailyActivityLevels.Add(new DailyActivityLevelEntry
                {
                    Day = Today,
                    Level = DailyActivityLevel.MostlySedentary,
                    RecordedAt = RecordedAt,
                });
                return reply;
            });

        using var response = await host.Client.GetAsync(History, TestContext.Current.CancellationToken);
        using var document = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = document.RootElement;
        Assert.Equal("2026-12-22", root.GetProperty("today").GetString());
        var bodyWeight = Assert.Single(root.GetProperty("bodyWeights").EnumerateArray());
        Assert.Equal("2026-12-21", bodyWeight.GetProperty("day").GetString());
        Assert.Equal(72.4m, bodyWeight.GetProperty("kilograms").GetDecimal());
        Assert.Equal("2026-12-22T13:28:41.123", bodyWeight.GetProperty("recordedAt").GetString());
        var height = Assert.Single(root.GetProperty("heights").EnumerateArray());
        Assert.Equal(178, height.GetProperty("centimetres").GetInt32());
        var level = Assert.Single(root.GetProperty("dailyActivityLevels").EnumerateArray());
        Assert.Equal("mostly-sedentary", level.GetProperty("dailyActivityLevel").GetString());
        await host.MeasurementsService.Received(1).GetHistoryAsync(
            Arg.Is<GetMeasurementHistoryRequest>(request => request.PersonId == Replies.PersonId),
            Arg.Any<CallContext>());
    }

    [Fact]
    public async Task Get_returns_today_for_an_empty_history()
    {
        await using var host = await SignedInHostAsync();
        host.MeasurementsService
            .GetHistoryAsync(Arg.Any<GetMeasurementHistoryRequest>(), Arg.Any<CallContext>())
            .Returns(_ => new MeasurementHistoryReply { Today = Today });

        using var response = await host.Client.GetAsync(History, TestContext.Current.CancellationToken);
        using var document = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("2026-12-22", document.RootElement.GetProperty("today").GetString());
        Assert.Empty(document.RootElement.GetProperty("bodyWeights").EnumerateArray());
        Assert.Empty(document.RootElement.GetProperty("heights").EnumerateArray());
        Assert.Empty(document.RootElement.GetProperty("dailyActivityLevels").EnumerateArray());
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public async Task Get_names_every_daily_activity_level(DailyActivityLevel contractLevel, string expectedLevel)
    {
        await using var host = await SignedInHostAsync();
        host.MeasurementsService
            .GetHistoryAsync(Arg.Any<GetMeasurementHistoryRequest>(), Arg.Any<CallContext>())
            .Returns(_ =>
            {
                var reply = new MeasurementHistoryReply { Today = Today };
                reply.DailyActivityLevels.Add(new DailyActivityLevelEntry { Day = Today, Level = contractLevel, RecordedAt = RecordedAt });
                return reply;
            });

        using var response = await host.Client.GetAsync(History, TestContext.Current.CancellationToken);
        using var document = await ReadJsonAsync(response);

        var level = Assert.Single(document.RootElement.GetProperty("dailyActivityLevels").EnumerateArray());
        Assert.Equal(expectedLevel, level.GetProperty("dailyActivityLevel").GetString());
    }

    [Fact]
    public async Task Put_body_weight_sends_the_day_of_the_address_and_answers_with_the_day_and_the_time()
    {
        await using var host = await SignedInHostAsync();
        host.MeasurementsService
            .RecordBodyWeightAsync(Arg.Any<RecordBodyWeightRequest>(), Arg.Any<CallContext>())
            .Returns(_ => new RecordMeasurementReply { Day = Yesterday, RecordedAt = RecordedAt });

        using var response = await host.Client.PutAsJsonAsync(
            Address("body-weights", "2026-12-21"),
            new { kilograms = 72.4m },
            TestContext.Current.CancellationToken);
        using var document = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("2026-12-21", document.RootElement.GetProperty("day").GetString());
        Assert.Equal("2026-12-22T13:28:41.123", document.RootElement.GetProperty("recordedAt").GetString());
        await host.MeasurementsService.Received(1).RecordBodyWeightAsync(
            Arg.Is<RecordBodyWeightRequest>(request =>
                request.PersonId == Replies.PersonId
                && request.Kilograms == 72.4m
                && request.Day == Yesterday),
            Arg.Any<CallContext>());
    }

    [Fact]
    public async Task Put_height_sends_the_day_of_the_address()
    {
        await using var host = await SignedInHostAsync();
        host.MeasurementsService
            .RecordHeightAsync(Arg.Any<RecordHeightRequest>(), Arg.Any<CallContext>())
            .Returns(_ => new RecordMeasurementReply { Day = Yesterday, RecordedAt = RecordedAt });

        using var response = await host.Client.PutAsJsonAsync(
            Address("heights", "2026-12-21"),
            new { centimetres = 178 },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await host.MeasurementsService.Received(1).RecordHeightAsync(
            Arg.Is<RecordHeightRequest>(request =>
                request.PersonId == Replies.PersonId
                && request.Centimetres == 178
                && request.Day == Yesterday),
            Arg.Any<CallContext>());
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public async Task Put_daily_activity_level_sends_the_mapped_level(DailyActivityLevel expectedLevel, string level)
    {
        await using var host = await SignedInHostAsync();
        host.MeasurementsService
            .RecordDailyActivityLevelAsync(Arg.Any<RecordDailyActivityLevelRequest>(), Arg.Any<CallContext>())
            .Returns(_ => new RecordMeasurementReply { Day = Yesterday, RecordedAt = RecordedAt });

        using var response = await host.Client.PutAsJsonAsync(
            Address("daily-activity-levels", "2026-12-21"),
            new { dailyActivityLevel = level },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await host.MeasurementsService.Received(1).RecordDailyActivityLevelAsync(
            Arg.Is<RecordDailyActivityLevelRequest>(request =>
                request.PersonId == Replies.PersonId
                && request.Level == expectedLevel
                && request.Day == Yesterday),
            Arg.Any<CallContext>());
    }

    [Theory]
    [MemberData(nameof(MissingValues))]
    public async Task Put_without_a_value_is_rejected_with_a_code(string measurement, string field, string code)
    {
        await using var host = await SignedInHostAsync();

        using var response = await host.Client.PutAsJsonAsync(
            Address(measurement, "2026-12-21"),
            new { },
            TestContext.Current.CancellationToken);
        using var document = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([code], Codes(document, field));
        Assert.Empty(host.MeasurementsService.ReceivedCalls());
    }

    [Fact]
    public async Task Put_with_an_unknown_daily_activity_level_is_rejected_with_a_code()
    {
        await using var host = await SignedInHostAsync();

        using var response = await host.Client.PutAsJsonAsync(
            Address("daily-activity-levels", "2026-12-21"),
            new { dailyActivityLevel = 99 },
            TestContext.Current.CancellationToken);
        using var document = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["measurements.daily-activity-level.unknown"], Codes(document, "dailyActivityLevel"));
        Assert.Empty(host.MeasurementsService.ReceivedCalls());
    }

    [Theory]
    [MemberData(nameof(Measurements))]
    public async Task An_address_without_a_valid_day_is_rejected(string measurement)
    {
        await using var host = await SignedInHostAsync();

        using var put = await host.Client.PutAsJsonAsync(
            Address(measurement, "yesterday"),
            new { kilograms = 72.4m, centimetres = 178, dailyActivityLevel = "sedentary" },
            TestContext.Current.CancellationToken);
        using var delete = await host.Client.DeleteAsync(Address(measurement, "2026-13-01"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, delete.StatusCode);
        Assert.Empty(host.MeasurementsService.ReceivedCalls());
    }

    [Fact]
    public async Task Delete_sends_the_day_of_the_address_for_each_measurement()
    {
        await using var host = await SignedInHostAsync();

        using var bodyWeight = await host.Client.DeleteAsync(Address("body-weights", "2026-12-21"), TestContext.Current.CancellationToken);
        using var height = await host.Client.DeleteAsync(Address("heights", "2026-12-21"), TestContext.Current.CancellationToken);
        using var level = await host.Client.DeleteAsync(
            Address("daily-activity-levels", "2026-12-21"),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, bodyWeight.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, height.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, level.StatusCode);
        await host.MeasurementsService.Received(1).RemoveBodyWeightAsync(
            Arg.Is<RemoveMeasurementRequest>(request => request.PersonId == Replies.PersonId && request.Day == Yesterday),
            Arg.Any<CallContext>());
        await host.MeasurementsService.Received(1).RemoveHeightAsync(
            Arg.Is<RemoveMeasurementRequest>(request => request.PersonId == Replies.PersonId && request.Day == Yesterday),
            Arg.Any<CallContext>());
        await host.MeasurementsService.Received(1).RemoveDailyActivityLevelAsync(
            Arg.Is<RemoveMeasurementRequest>(request => request.PersonId == Replies.PersonId && request.Day == Yesterday),
            Arg.Any<CallContext>());
    }

    [Fact]
    public async Task Removing_a_day_without_a_value_is_answered_as_unprocessable()
    {
        await using var host = await SignedInHostAsync();
        var rejection = FailureStatusMapping.ToRpcException(Result.Failed(
            new Failure("measurement.day.no-value", "The measurement has no value on this day.", FailureCategory.BusinessRule)));
        host.MeasurementsService
            .RemoveBodyWeightAsync(Arg.Any<RemoveMeasurementRequest>(), Arg.Any<CallContext>())
            .Returns(Replies.Failed<RemoveMeasurementReply>(rejection));

        using var response = await host.Client.DeleteAsync(Address("body-weights", "2026-12-21"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Validation_failures_of_people_arrive_with_their_codes_per_field()
    {
        await using var host = await SignedInHostAsync();
        var rejection = FailureStatusMapping.ToRpcException(Result.Failed(
        [
            new Failure("measurement.body-weight.out-of-range", "A body weight must lie between 1 and 500 kg.", FailureCategory.Validation)
            {
                Target = "Kilograms",
            },
            new Failure("measurement.day.in-the-future", "A measurement cannot be recorded for a day in the future.", FailureCategory.Validation)
            {
                Target = "Day",
            },
        ]));
        host.MeasurementsService
            .RecordBodyWeightAsync(Arg.Any<RecordBodyWeightRequest>(), Arg.Any<CallContext>())
            .Returns(Replies.Failed<RecordMeasurementReply>(rejection));

        using var response = await host.Client.PutAsJsonAsync(
            Address("body-weights", "2999-01-01"),
            new { kilograms = 900m },
            TestContext.Current.CancellationToken);
        using var document = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["measurement.body-weight.out-of-range"], Codes(document, "kilograms"));
        Assert.Equal(["measurement.day.in-the-future"], Codes(document, "day"));
    }

    [Fact]
    public async Task A_removed_person_is_forgotten_and_signed_in_again()
    {
        await using var host = await SignedInHostAsync();
        host.MeasurementsService
            .GetHistoryAsync(Arg.Any<GetMeasurementHistoryRequest>(), Arg.Any<CallContext>())
            .Returns(
                Replies.Failed<MeasurementHistoryReply>(StatusCode.NotFound),
                _ => new MeasurementHistoryReply { Today = Today });

        using var removed = await host.Client.GetAsync(History, TestContext.Current.CancellationToken);
        using var signedInAgain = await host.Client.GetAsync(History, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, removed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, signedInAgain.StatusCode);
        await host.IdentityService.Received(2).SignInAsync(Arg.Any<SignInRequest>(), Arg.Any<CallContext>());
    }

    private static Uri Address(string measurement, string day) =>
        new($"/api/measurements/{measurement}/{day}", UriKind.Relative);

    private static async Task<BffHost> SignedInHostAsync()
    {
        var host = await BffHost.StartAsync();
        host.IdentityService.SignInAnswers(Replies.SignedIn(Replies.PersonId));
        return host;
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response) =>
        await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);

    private static string?[] Codes(JsonDocument document, string field) =>
        [.. document.RootElement.GetProperty("errors").GetProperty(field).EnumerateArray().Select(static code => code.GetString())];
}
