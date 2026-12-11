using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Services;
using PenguinTwitchBot.Bot.StreamSchedule;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public class HomepageControllerTests
{
    private readonly IHomepageLayoutService _layout = Substitute.For<IHomepageLayoutService>();
    private readonly ICounterService _counters = Substitute.For<ICounterService>();
    private readonly IDeathCounterService _deaths = Substitute.For<IDeathCounterService>();
    private readonly ISchedule _schedule = Substitute.For<ISchedule>();
    private readonly IStreamerToolsService _tools = Substitute.For<IStreamerToolsService>();

    private static readonly Guid CountersWidgetId = Guid.Parse("0b5f6f6e-0000-4000-8000-000000000001");

    public HomepageControllerTests()
    {
        var layout = new HomepageLayoutConfig
        {
            Widgets =
            [
                new HomepageWidgetConfig { Type = HomepageWidgetCatalog.Giveaway },
                new HomepageWidgetConfig
                {
                    Id = CountersWidgetId,
                    Type = HomepageWidgetCatalog.Counters,
                    Counters =
                    [
                        new HomepageCounterItemConfig { CounterType = "death" },
                        new HomepageCounterItemConfig { CounterType = "generic", CounterName = "wins" },
                        new HomepageCounterItemConfig { CounterType = "generic", CounterName = "fails", CustomLabel = "Oops" },
                    ]
                }
            ]
        };
        _layout.GetLayoutWithRevisionAsync().Returns((layout, "rev-1"));
        _layout.TrySaveLayoutAsync(Arg.Any<HomepageLayoutConfig>(), Arg.Any<string?>()).Returns(true);
        _layout.TryResetLayoutAsync(Arg.Any<string?>()).Returns(true);
        _deaths.GetCurrentDeathCountAsync().Returns(("Elden Ring", 42));
    }

    private HomepageController Controller() => new(_layout, _counters, _deaths, _schedule, _tools);

    private static int StatusOf(IActionResult result) => Assert.IsAssignableFrom<IStatusCodeActionResult>(result).StatusCode ?? 0;

    private static int StatusOf<T>(ActionResult<T> result) =>
        result.Result is IStatusCodeActionResult status ? status.StatusCode ?? 0 : StatusCodes.Status200OK;

    private static T ValueOf<T>(ActionResult<T> result) =>
        Assert.IsAssignableFrom<T>(Assert.IsAssignableFrom<ObjectResult>(result.Result).Value);

    private static HomepageWidgetDto Widget(string type, Guid? id = null, string? title = null, int? songLimit = null, int? months = null, IReadOnlyList<HomepageCounterItemDto>? counters = null) =>
        new(id ?? Guid.NewGuid(), type, title, songLimit, months, null, counters ?? []);

    [Fact]
    public async Task GetLayout_ReturnsWidgetsRevisionAndCatalog()
    {
        var dto = ValueOf(await Controller().GetLayout());

        Assert.Equal("rev-1", dto.Revision);
        Assert.Equal([HomepageWidgetCatalog.Giveaway, HomepageWidgetCatalog.Counters], dto.Widgets.Select(w => w.Type));
        Assert.Equal(3, dto.Widgets[1].Counters.Count);
        Assert.Equal(HomepageWidgetCatalog.Definitions.Count, dto.Catalog.Count);
        Assert.True(dto.Catalog.Single(c => c.Type == HomepageWidgetCatalog.StreamerTools).StreamerOnly);
    }

    [Fact]
    public async Task SaveLayout_RejectsNullBody()
    {
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await Controller().SaveLayout(null)));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await Controller().SaveLayout(new UpdateHomepageLayoutRequest(null, "rev-1"))));
        await _layout.DidNotReceiveWithAnyArgs().TrySaveLayoutAsync(default!, default);
    }

    public static TheoryData<HomepageWidgetDto[]> InvalidLayouts()
    {
        var id = Guid.NewGuid();
        return new()
        {
            new[] { Widget("not-a-widget") },
            new[] { Widget(HomepageWidgetCatalog.SongRequests, songLimit: 0) },
            new[] { Widget(HomepageWidgetCatalog.SongRequests, songLimit: HomepageController.MaxSongLimit + 1) },
            new[] { Widget(HomepageWidgetCatalog.TopRequestedSongs, months: -1) },
            new[] { Widget(HomepageWidgetCatalog.Counters, title: new string('x', HomepageController.MaxTitleLength + 1)) },
            new[] { Widget(HomepageWidgetCatalog.Giveaway, id), Widget(HomepageWidgetCatalog.Counters, id) },
            new[] { Widget(HomepageWidgetCatalog.Counters, counters: Enumerable.Range(0, HomepageController.MaxCountersPerWidget + 1).Select(i => new HomepageCounterItemDto("generic", $"c{i}", null)).ToList()) },
            Enumerable.Range(0, HomepageController.MaxWidgets + 1).Select(_ => Widget(HomepageWidgetCatalog.Giveaway)).ToArray(),
        };
    }

    [Theory]
    [MemberData(nameof(InvalidLayouts))]
    public async Task SaveLayout_RejectsInvalidWidgets(HomepageWidgetDto[] widgets)
    {
        var result = await Controller().SaveLayout(new UpdateHomepageLayoutRequest(widgets, "rev-1"));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await _layout.DidNotReceiveWithAnyArgs().TrySaveLayoutAsync(default!, default);
    }

    [Fact]
    public async Task SaveLayout_PassesWidgetsAndRevision()
    {
        var id = Guid.NewGuid();
        var request = new UpdateHomepageLayoutRequest(
            [
                Widget(HomepageWidgetCatalog.SongRequests, id, "Queue", songLimit: 3),
                Widget(HomepageWidgetCatalog.Counters, counters: [new HomepageCounterItemDto("generic", "wins", "W")])
            ],
            "rev-1");

        var result = await Controller().SaveLayout(request);

        Assert.Equal(StatusCodes.Status200OK, StatusOf(result));
        await _layout.Received(1).TrySaveLayoutAsync(
            Arg.Is<HomepageLayoutConfig>(c =>
                c.Widgets.Count == 2
                && c.Widgets[0].Id == id && c.Widgets[0].Title == "Queue" && c.Widgets[0].SongLimit == 3
                && c.Widgets[1].Counters.Single().CounterName == "wins"),
            "rev-1");
    }

    [Fact]
    public async Task SaveLayout_StoresCanonicalWidgetType()
    {
        var request = new UpdateHomepageLayoutRequest([Widget(" Song-Requests ")], "rev-1");

        var result = await Controller().SaveLayout(request);

        Assert.Equal(StatusCodes.Status200OK, StatusOf(result));
        await _layout.Received(1).TrySaveLayoutAsync(
            Arg.Is<HomepageLayoutConfig>(c => c.Widgets.Single().Type == HomepageWidgetCatalog.SongRequests),
            "rev-1");
    }

    [Fact]
    public async Task SaveAndReset_ReturnConflictWhenRevisionIsStale()
    {
        _layout.TrySaveLayoutAsync(Arg.Any<HomepageLayoutConfig>(), Arg.Any<string?>()).Returns(false);
        _layout.TryResetLayoutAsync(Arg.Any<string?>()).Returns(false);

        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await Controller().SaveLayout(new UpdateHomepageLayoutRequest([], "old"))));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await Controller().ResetLayout(new ResetHomepageLayoutRequest("old"))));
    }

    [Fact]
    public async Task ResetLayout_AllowsEmptyBody()
    {
        Assert.Equal(StatusCodes.Status200OK, StatusOf(await Controller().ResetLayout(null)));
        await _layout.Received(1).TryResetLayoutAsync(null);
    }

    [Fact]
    public async Task GetWidgetCounters_ResolvesLabelsAndValues()
    {
        _counters.GetCounterByNameAsync("wins").Returns(new Counter { CounterName = "wins", DisplayName = "Wins", Amount = 7 });
        _counters.GetCounterByNameAsync("fails").Returns(new Counter { CounterName = "fails", Amount = 2 });

        var dto = ValueOf(await Controller().GetWidgetCounters(CountersWidgetId));

        Assert.Equal("Elden Ring", dto.CurrentGame);
        Assert.Equal(
            [("death", "Deaths", 42), ("generic", "Wins", 7), ("generic", "Oops", 2)],
            dto.Items.Select(i => (i.CounterType, i.Label, i.Value)));
    }

    [Fact]
    public async Task GetWidgetCounters_Returns404ForUnknownOrNonCounterWidget()
    {
        var giveawayId = (await _layout.GetLayoutWithRevisionAsync()).Layout.Widgets[0].Id;

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await Controller().GetWidgetCounters(Guid.NewGuid())));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await Controller().GetWidgetCounters(giveawayId)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("set")]
    [InlineData("")]
    public async Task AdjustCounter_RejectsUnknownOperation(string? operation)
    {
        var result = await Controller().AdjustCounter(new AdjustHomepageCounterRequest("generic", "wins", operation));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await _counters.DidNotReceiveWithAnyArgs().AdjustCounterAsync(default!, default);
    }

    [Fact]
    public async Task AdjustCounter_RejectsNullBodyAndMissingName()
    {
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await Controller().AdjustCounter(null)));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await Controller().AdjustCounter(new AdjustHomepageCounterRequest("generic", " ", "increment"))));
    }

    [Fact]
    public async Task AdjustCounter_AdjustsDeathCounter()
    {
        _deaths.AdjustCurrentDeathCountAsync(CounterOperation.Reset).Returns(("Elden Ring", 0));

        var dto = ValueOf(await Controller().AdjustCounter(new AdjustHomepageCounterRequest("death", null, "reset")));

        Assert.Equal((0, "Elden Ring"), (dto.Value, dto.CurrentGame));
    }

    [Fact]
    public async Task AdjustCounter_AdjustsGenericCounterAndReportsFailures()
    {
        _counters.AdjustCounterAsync("wins", CounterOperation.Increment).Returns(new CounterResult { Success = true, NewValue = 8 });
        _counters.AdjustCounterAsync("capped", CounterOperation.Increment).Returns(new CounterResult { Success = false, ErrorMessage = "At maximum." });

        Assert.Equal(8, ValueOf(await Controller().AdjustCounter(new AdjustHomepageCounterRequest("generic", "wins", "Increment"))).Value);

        var failed = await Controller().AdjustCounter(new AdjustHomepageCounterRequest("generic", "capped", "increment"));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(failed));
        Assert.Equal("At maximum.", Assert.IsType<ProblemDetails>(Assert.IsType<ObjectResult>(failed.Result).Value).Detail);
    }

    [Fact]
    public async Task GetSchedule_ReturnsNextFiveStreamsAsUtc()
    {
        var start = new DateTime(2026, 12, 11, 20, 0, 0, DateTimeKind.Unspecified);
        _schedule.GetNextStreams().Returns(Enumerable.Range(0, 7)
            .Select(i => new ScheduledStream { Title = $"Stream {i}", Start = start.AddDays(i), End = start.AddDays(i).AddHours(3) })
            .ToList());

        var streams = ValueOf(await Controller().GetSchedule());

        Assert.Equal(5, streams.Count);
        Assert.Equal("Stream 0", streams[0].Title);
        Assert.Equal(DateTimeKind.Utc, streams[0].Start.Kind);
        Assert.Equal(start, DateTime.SpecifyKind(streams[0].Start, DateTimeKind.Unspecified));
    }

    [Theory]
    [InlineData("pause-alerts", StreamerQuickTool.PauseAlerts)]
    [InlineData("resume-alerts", StreamerQuickTool.ResumeAlerts)]
    [InlineData("reconnect", StreamerQuickTool.Reconnect)]
    [InlineData("force-online", StreamerQuickTool.ForceOnline)]
    [InlineData("force-offline", StreamerQuickTool.ForceOffline)]
    [InlineData("update-events", StreamerQuickTool.UpdateEvents)]
    [InlineData("update-schedule", StreamerQuickTool.UpdateSchedule)]
    [InlineData("update-editors", StreamerQuickTool.UpdateEditors)]
    [InlineData("cleanup-logs", StreamerQuickTool.CleanupLogs)]
    public async Task RunTool_RunsMatchingTool(string route, StreamerQuickTool tool)
    {
        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(await Controller().RunTool(route)));
        await _tools.Received(1).RunAsync(tool);
    }

    [Fact]
    public async Task RunTool_Returns404ForUnknownTool()
    {
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await Controller().RunTool("shutdown")));
        await _tools.DidNotReceiveWithAnyArgs().RunAsync(default);
    }

    [Fact]
    public async Task SendMessage_RoutesBySender()
    {
        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(await Controller().SendMessage(new HomepageSendMessageRequest(" hi ", "streamer", false))));
        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(await Controller().SendMessage(new HomepageSendMessageRequest("yo", "Bot", true))));

        await _tools.Received(1).SendAsStreamerAsync("hi");
        await _tools.Received(1).SendAsBotAsync("yo", true);
    }

    [Theory]
    [InlineData(null, "streamer")]
    [InlineData("   ", "streamer")]
    [InlineData("hello", "moderator")]
    [InlineData("hello", null)]
    public async Task SendMessage_RejectsInvalidRequests(string? message, string? sendAs)
    {
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await Controller().SendMessage(new HomepageSendMessageRequest(message, sendAs, false))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await Controller().SendMessage(new HomepageSendMessageRequest(new string('a', HomepageController.MaxMessageLength + 1), "bot", false))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await Controller().SendMessage(null)));

        await _tools.DidNotReceiveWithAnyArgs().SendAsStreamerAsync(default!);
        await _tools.DidNotReceiveWithAnyArgs().SendAsBotAsync(default!, default);
    }
}
