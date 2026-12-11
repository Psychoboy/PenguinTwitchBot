using PenguinTwitchBot.Models.Api.V1;
using System.Net.WebSockets;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.ObsConnector;
using PenguinTwitchBot.Bot.Validation;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Models.Obs;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public class OperationsAdminControllersTests
{
    private static int StatusOf(IActionResult result) => Assert.IsAssignableFrom<IStatusCodeActionResult>(result).StatusCode ?? 0;

    private static int StatusOf<T>(ActionResult<T> result) =>
        result.Result is IStatusCodeActionResult status ? status.StatusCode ?? 0 : StatusCodes.Status200OK;

    private static T ValueOf<T>(ActionResult<T> result) =>
        Assert.IsAssignableFrom<T>(Assert.IsAssignableFrom<ObjectResult>(result.Result).Value);

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("Condition was not met in time.");
            await Task.Delay(10);
        }
    }

    #region OBS connections

    private static OBSConnection Connection(string password = "secret") => new()
    {
        Id = Guid.CreateVersion7(),
        Name = "Main OBS",
        Url = "ws://localhost:4455",
        Password = password,
        Enabled = true,
    };

    [Theory]
    [InlineData("", "ws://localhost:4455")]
    [InlineData("Main", "")]
    [InlineData("Main", "http://localhost:4455")]
    [InlineData("Main", "localhost:4455")]
    public async Task Obs_CreateRejectsInvalidInput(string name, string url)
    {
        var manager = Substitute.For<IOBSConnectionManager>();

        var result = await new ObsConnectionsController(manager).Create(new SaveObsConnectionRequest(name, url, null, true));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await manager.DidNotReceiveWithAnyArgs().CreateConnectionAsync(default!);
    }

    [Fact]
    public async Task Obs_ListNeverExposesPasswords()
    {
        var manager = Substitute.For<IOBSConnectionManager>();
        manager.GetAllConnectionsAsync().Returns([Connection(), Connection(password: "")]);

        var list = ValueOf(await new ObsConnectionsController(manager).GetAll());

        Assert.Equal([true, false], list.Select(c => c.HasPassword));
        Assert.DoesNotContain(typeof(ObsConnectionDto).GetProperties(), p => p.Name == "Password");
    }

    [Theory]
    [InlineData(null, "secret")]
    [InlineData("", "")]
    [InlineData("new-pass", "new-pass")]
    public async Task Obs_UpdateKeepsClearsOrReplacesPassword(string? requested, string expected)
    {
        var manager = Substitute.For<IOBSConnectionManager>();
        var existing = Connection();
        manager.GetConnectionAsync(existing.Id).Returns(existing);
        manager.UpdateConnectionAsync(Arg.Any<OBSConnection>()).Returns(call => call.Arg<OBSConnection>());

        var result = await new ObsConnectionsController(manager).Update(existing.Id, new SaveObsConnectionRequest(" Renamed ", "wss://obs.example:4455", requested, false));

        Assert.Equal(StatusCodes.Status200OK, StatusOf(result));
        await manager.Received(1).UpdateConnectionAsync(Arg.Is<OBSConnection>(c =>
            c.Name == "Renamed" && c.Url == "wss://obs.example:4455" && c.Password == expected && !c.Enabled));
    }

    [Fact]
    public async Task Obs_MissingConnectionsReturn404()
    {
        var manager = Substitute.For<IOBSConnectionManager>();
        var controller = new ObsConnectionsController(manager);
        var id = Guid.CreateVersion7();

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.Update(id, new SaveObsConnectionRequest("A", "ws://a", null, true))));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.SetEnabled(id, new ObsConnectionEnabledRequest(true))));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.Delete(id)));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.Test(id)));
        await manager.DidNotReceiveWithAnyArgs().DeleteConnectionAsync(default);
    }

    [Fact]
    public async Task Obs_TestUsesStoredCredentials()
    {
        var manager = Substitute.For<IOBSConnectionManager>();
        var existing = Connection();
        manager.GetConnectionAsync(existing.Id).Returns(existing);
        manager.TestConnectionAsync(existing.Url, "secret").Returns(true);

        var result = ValueOf(await new ObsConnectionsController(manager).Test(existing.Id));

        Assert.True(result.Success);
    }

    #endregion

    #region Follower sync

    [Fact]
    public async Task Followers_GetPageRejectsUnknownSortAndClampsPaging()
    {
        var tracker = Substitute.For<IFollowTracker>();
        tracker.GetPersistedFollowersPageAsync(default, default, default, default, default, default)
            .ReturnsForAnyArgs(new PersistedFollowerPage(
                [new PersistedFollowerListItem(Guid.CreateVersion7(), "u1", "viewer", "", DateTime.MinValue, null, null, false, false, false, false)],
                1));
        tracker.GetPersistedFollowerCountAsync(Arg.Any<CancellationToken>()).Returns(42);
        var controller = new FollowerSyncController(tracker, Substitute.For<IFollowerSyncRunner>());

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.GetPage(sortBy: "lastseen")));

        var page = ValueOf(await controller.GetPage(page: 0, pageSize: 1000, search: "  vie ", sortBy: "USERNAME", descending: false));

        Assert.Equal(1, page.Page);
        Assert.Equal(FollowerSyncController.MaxPageSize, page.PageSize);
        Assert.Equal(42, page.PersistedCount);
        var row = Assert.Single(page.Items);
        Assert.Equal("viewer", row.DisplayName);
        Assert.Null(row.FollowDateUtc);
        await tracker.Received(1).GetPersistedFollowersPageAsync(0, FollowerSyncController.MaxPageSize, "vie", "username", false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Followers_ScheduleAnchorsFirstRunAndValidatesInterval()
    {
        var tracker = Substitute.For<IFollowTracker>();
        tracker.GetScheduleConfigAsync(Arg.Any<CancellationToken>()).Returns(new FollowerSyncScheduleConfig());
        var controller = new FollowerSyncController(tracker, Substitute.For<IFollowerSyncRunner>());

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveSchedule(new SaveFollowerScheduleRequest(true, 0, false))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveSchedule(null)));

        var before = DateTime.UtcNow;
        var saved = ValueOf(await controller.SaveSchedule(new SaveFollowerScheduleRequest(true, 14, true)));

        Assert.True(saved.LastScheduledRunUtc >= before);
        Assert.Equal(saved.LastScheduledRunUtc!.Value.AddDays(14), saved.NextScheduledRunUtc);
        await tracker.Received(1).SaveScheduleConfigAsync(
            Arg.Is<FollowerSyncScheduleConfig>(c => c.Enabled && c.IntervalDays == 14 && c.RemoveUnfollowed && c.LastScheduledRunUtc != null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Followers_StartReturns409WhenAlreadyRunning()
    {
        var runner = Substitute.For<IFollowerSyncRunner>();
        runner.TryStart(true).Returns(false);
        var controller = new FollowerSyncController(Substitute.For<IFollowTracker>(), runner);

        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(controller.StartSync(new StartFollowerSyncRequest(true))));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(controller.CancelSync()));
    }

    [Fact]
    public async Task FollowerSyncRunner_ReportsProgressModeAndCancellation()
    {
        var tracker = Substitute.For<IFollowTracker>();
        var gate = new TaskCompletionSource();
        tracker.SyncFollowersAsync(Arg.Any<bool>(), Arg.Any<IProgress<FollowerSyncProgress>?>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                call.Arg<IProgress<FollowerSyncProgress>?>()!.Report(new FollowerSyncProgress(10, 100));
                await gate.Task.WaitAsync(call.Arg<CancellationToken>());
                return new FollowerSyncResult(0, 0, 0, 0, 0, DateTime.UtcNow);
            });
        var runner = new FollowerSyncRunner(tracker, NullLogger<FollowerSyncRunner>.Instance);

        Assert.True(runner.TryStart(removeUnfollowed: true));
        Assert.False(runner.TryStart(removeUnfollowed: false));
        await WaitUntilAsync(() => runner.Progress is not null);
        Assert.Equal(new FollowerSyncProgress(10, 100), runner.Progress);
        Assert.True(runner.RunningRemovesUnfollowed);
        await tracker.Received(1).SyncFollowersAsync(true, Arg.Any<IProgress<FollowerSyncProgress>?>(), Arg.Any<CancellationToken>());

        Assert.True(runner.Cancel());
        await WaitUntilAsync(() => !runner.IsRunning);
        Assert.Equal("The follower sync was cancelled.", runner.LastError);
        Assert.Null(runner.Progress);
        Assert.Null(runner.RunningRemovesUnfollowed);
    }

    [Fact]
    public async Task FollowerSyncRunner_HidesErrorOnceALaterSyncSucceeds()
    {
        var tracker = Substitute.For<IFollowTracker>();
        FollowerSyncResult? last = null;
        tracker.LastSyncResult.Returns(_ => last);
        tracker.SyncFollowersAsync(Arg.Any<bool>(), Arg.Any<IProgress<FollowerSyncProgress>?>(), Arg.Any<CancellationToken>())
            .Returns(
                _ => Task.FromException<FollowerSyncResult>(new InvalidOperationException("twitch down")),
                _ =>
                {
                    last = new FollowerSyncResult(1, 1, 0, 0, 1, DateTime.UtcNow.AddSeconds(1));
                    return Task.FromResult(last);
                });
        var runner = new FollowerSyncRunner(tracker, NullLogger<FollowerSyncRunner>.Instance);

        Assert.True(runner.TryStart(false));
        await WaitUntilAsync(() => !runner.IsRunning);
        Assert.Equal("Follower sync failed: twitch down", runner.LastError);

        Assert.True(runner.TryStart(false));
        await WaitUntilAsync(() => !runner.IsRunning);
        Assert.Null(runner.LastError);
    }

    #endregion

    #region WebSockets

    [Theory]
    [InlineData(null, 10)]
    [InlineData(0, 10)]
    [InlineData(100_001, 10)]
    [InlineData(10, 0)]
    [InlineData(10, 10_001)]
    public async Task WebSockets_SaveRejectsOutOfRangeCapacities(int? global, int? perSocket)
    {
        var messenger = Substitute.For<IWebSocketMessenger>();

        var result = await new WebSocketSettingsController(messenger).SaveSettings(new SaveWebSocketSettingsRequest(global, perSocket));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await messenger.DidNotReceiveWithAnyArgs().ApplySettingsAsync(default, default);
    }

    [Fact]
    public async Task WebSockets_SaveAppliesAndReconnectMapsMissingClient()
    {
        var messenger = Substitute.For<IWebSocketMessenger>();
        var clientId = Guid.CreateVersion7();
        messenger.GetStatusAsync().Returns(new WebSocketMessengerStatus(
            3, 500, 50, [new WebSocketClientStatus(clientId, "Overlay", WebSocketState.Open, 5, 1, 2, ["alerts"])]));
        var controller = new WebSocketSettingsController(messenger);

        var saved = ValueOf(await controller.SaveSettings(new SaveWebSocketSettingsRequest(500, 50)));

        await messenger.Received(1).ApplySettingsAsync(500, 50);
        Assert.Equal("Open", Assert.Single(saved.Connections).State);
        Assert.Equal(WebSocketSettingsController.MaxGlobalQueueCapacity, saved.MaxGlobalQueueCapacity);
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.Reconnect(Guid.CreateVersion7())));
    }

    #endregion

    #region Validation

    [Fact]
    public async Task Validation_SetIgnoredRequiresKnownKey()
    {
        var service = Substitute.For<IValidationService>();
        var issue = new ValidationIssue { IssueType = default, EntityType = "Command", EntityName = "!hug", Message = "Broken" };
        service.GetLastValidationResult().Returns(new ValidationResult { Issues = [issue] });
        var controller = new ValidationController(service);

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SetIgnored(new SetValidationIssueIgnoredRequest(" ", true))));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.SetIgnored(new SetValidationIssueIgnoredRequest("unknown", true))));
        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(await controller.SetIgnored(new SetValidationIssueIgnoredRequest(issue.Key, true))));
        await service.Received(1).SetIssueIgnoredAsync(issue.Key, true);
    }

    [Fact]
    public void Validation_GetMapsCountsAndDerivedLinks()
    {
        var service = Substitute.For<IValidationService>();
        var actionId = Guid.CreateVersion7();
        service.GetLastValidationResult().Returns(new ValidationResult
        {
            Issues =
            [
                new ValidationIssue { Severity = ValidationSeverity.Error, EntityType = "Trigger", EntityName = "On follow", RelatedActionId = actionId, RelatedActionName = "Alerts", Message = "x" },
                new ValidationIssue { Severity = ValidationSeverity.Warning, EntityType = "Action", EntityId = actionId, EntityName = "Alerts", RelatedActionName = "Alerts", Message = "y", Ignored = true },
                new ValidationIssue { Severity = ValidationSeverity.Info, EntityType = "Settings", EntityName = "Points", Message = "z", Link = "/settings/points" },
            ],
            Stats = new() { ["Actions"] = 3 },
        });

        var state = ValueOf(new ValidationController(service).Get());

        Assert.False(state.IsRunning);
        var result = Assert.IsType<ValidationStatusResultDto>(state.Result);
        Assert.Equal((1, 0, 1, 1), (result.ErrorCount, result.WarningCount, result.InfoCount, result.IgnoredCount));
        Assert.Equal(
            [$"/actions/manage?actionId={actionId}", $"/actions/manage?actionId={actionId}", "/settings/points"],
            result.Issues.Select(i => i.Link));
        Assert.Equal(["Alerts", null, null], result.Issues.Select(i => i.RelatedActionName));
        Assert.Equal(3, result.Stats["Actions"]);
    }

    #endregion
}
