using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PenguinTwitchBot.Bot.Admin;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Fishing.PeopleFish;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Commands.Moderation;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Services.WebSessions;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Giveaway;
using PenguinTwitchBot.Database.Bot.Models.IpLogs;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Models;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public class CommunityViewersControllersTests
{
    private static int StatusOf(IActionResult result) => Assert.IsType<ObjectResult>(result).StatusCode ?? 0;

    private static int StatusOf<T>(ActionResult<T> result) => Assert.IsType<ObjectResult>(result.Result).StatusCode ?? 0;

    private sealed class ViewersFixture
    {
        public IViewerFeature Viewers { get; } = Substitute.For<IViewerFeature>();
        public ILoyaltyFeature Loyalty { get; } = Substitute.For<ILoyaltyFeature>();
        public IPointsSystem Points { get; } = Substitute.For<IPointsSystem>();
        public ISubscriptionTracker Subs { get; } = Substitute.For<ISubscriptionTracker>();
        public IChatHistory Chat { get; } = Substitute.For<IChatHistory>();
        public IIpLogFeature IpLogs { get; } = Substitute.For<IIpLogFeature>();
        public IGiveawayFeature Giveaway { get; } = Substitute.For<IGiveawayFeature>();

        public ITwitchService Twitch { get; } = Substitute.For<ITwitchService>();
        public IPeopleFishService PeopleFish { get; } = Substitute.For<IPeopleFishService>();

        public ViewersController Create() => new(Viewers, Loyalty, Points, Subs, Chat, IpLogs, Giveaway, Twitch, PeopleFish,
            NullLogger<ViewersController>.Instance);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("ab")]
    [InlineData("@ab")]
    [InlineData("abcdefghijklmnopqrstuvwxyz")]
    public async Task Viewers_Search_RejectsOutOfRangeTerms(string? term)
    {
        var fx = new ViewersFixture();

        var result = await fx.Create().Search(term);

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await fx.Viewers.DidNotReceiveWithAnyArgs().SearchForViewer(default!);
    }

    [Fact]
    public async Task Viewers_Search_OrdersByLastSeenAndFlagsTruncation()
    {
        var fx = new ViewersFixture();
        var baseTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var matches = Enumerable.Range(0, ViewersController.MaxSearchResults + 5)
            .Select(i => new Viewer { Id = Guid.NewGuid(), Username = $"user{i}", LastSeen = baseTime.AddMinutes(i) })
            .ToList();
        fx.Viewers.SearchForViewer("user").Returns(matches);

        var result = await fx.Create().Search(" @user ");

        var dto = Assert.IsType<ViewerSearchResponse>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.True(dto.Truncated);
        Assert.Equal(ViewersController.MaxSearchResults, dto.Items.Count);
        Assert.Equal($"user{ViewersController.MaxSearchResults + 4}", dto.Items[0].Username);
        Assert.Equal($"user{ViewersController.MaxSearchResults + 4}", dto.Items[0].DisplayName);
    }

    [Fact]
    public async Task Viewers_Search_AddsPreviousNameMatchesNotAlreadyFound()
    {
        var fx = new ViewersFixture();
        var current = new Viewer { Id = Guid.NewGuid(), Username = "oldname", LastSeen = new DateTime(2026, 1, 1) };
        var renamed = new Viewer { Id = Guid.NewGuid(), Username = "newname", LastSeen = new DateTime(2026, 2, 1) };
        fx.Viewers.SearchForViewer("oldname").Returns([current]);
        fx.Viewers.SearchPreviousNames("oldname").Returns([new PreviousNameMatch(renamed, "OldName"), new PreviousNameMatch(current, "oldname1")]);

        var result = await fx.Create().Search("oldname");

        var dto = Assert.IsType<ViewerSearchResponse>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal([("newname", "OldName"), ("oldname", null)], dto.Items.Select(x => (x.Username, x.MatchedPreviousName)));
    }

    [Fact]
    public async Task Viewers_GetById_ReturnsNotFoundForUnknownViewer()
    {
        var fx = new ViewersFixture();

        var result = await fx.Create().GetById(Guid.NewGuid());

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(result));
    }

    [Fact]
    public async Task Viewers_GetByName_NormalizesAndBuildsProfile()
    {
        var fx = new ViewersFixture();
        var viewer = new Viewer { Id = Guid.NewGuid(), UserId = "42", Username = "alpha", DisplayName = "Alpha", Title = "Chief" };
        fx.Viewers.GetViewerByUserName("alpha").Returns(viewer);
        fx.Points.GetPointTypes().Returns([new PointType { Id = Guid.NewGuid(), Name = "Pasties" }]);

        fx.Viewers.GetNameHistory("42").Returns([new ViewerNameChange { OldUsername = "beta", NewUsername = "alpha" }]);

        var result = await fx.Create().GetByName(" @Alpha ");

        var dto = Assert.IsType<ViewerProfileDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(viewer.Id, dto.Id);
        Assert.Equal("Chief", dto.Title);
        Assert.Null(dto.LastSeenUtc);
        Assert.Null(dto.Subscription);
        Assert.Equal("0s", dto.WatchTime);
        var points = Assert.Single(dto.Points);
        Assert.Equal("Pasties", points.PointTypeName);
        Assert.Equal("beta", Assert.Single(dto.NameHistory).OldUsername);
        Assert.Equal(0, points.Points);
    }

    [Fact]
    public async Task Viewers_UpdateTitle_ValidatesBodyAndLength()
    {
        var fx = new ViewersFixture();
        var controller = fx.Create();

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.UpdateTitle(Guid.NewGuid(), null)));
        Assert.Equal(
            StatusCodes.Status400BadRequest,
            StatusOf(await controller.UpdateTitle(Guid.NewGuid(), new UpdateViewerTitleRequest(new string('x', ViewersController.MaxTitleLength + 1)))));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.UpdateTitle(Guid.NewGuid(), new UpdateViewerTitleRequest("ok"))));
        await fx.Viewers.DidNotReceiveWithAnyArgs().SaveViewer(default!);
    }

    [Fact]
    public async Task Viewers_UpdateTitle_TrimsAndSaves()
    {
        var fx = new ViewersFixture();
        var viewer = new Viewer { Id = Guid.NewGuid(), Username = "alpha" };
        fx.Viewers.GetViewerById(viewer.Id).Returns(viewer);

        var result = await fx.Create().UpdateTitle(viewer.Id, new UpdateViewerTitleRequest("  Captain  "));

        Assert.IsType<NoContentResult>(result);
        await fx.Viewers.Received(1).SaveViewer(Arg.Is<Viewer>(v => v.Title == "Captain"));
    }

    [Fact]
    public async Task Viewers_GetChat_ClampsPagingAndUsesZeroBasedPage()
    {
        var fx = new ViewersFixture();
        var viewer = new Viewer { Id = Guid.NewGuid(), UserId = "42", Username = "alpha" };
        fx.Viewers.GetViewerById(viewer.Id).Returns(viewer);
        fx.Chat.GetViewerChatMessages("42", Arg.Any<PaginationFilter>(), true)
            .Returns(new PagedDataResponse<ViewerChatHistory>
            {
                TotalItems = 3,
                Data = [new ViewerChatHistory { Id = "m1", Username = "alpha", DisplayName = "Alpha", Message = "hi", CreatedAt = null }],
            });

        var result = await fx.Create().GetChat(viewer.Id, page: 0, pageSize: 5000, includeCommands: true);

        var dto = Assert.IsType<ViewerChatPageDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(1, dto.Page);
        Assert.Equal(ViewersController.MaxChatPageSize, dto.PageSize);
        Assert.Equal(3, dto.TotalCount);
        Assert.Null(Assert.Single(dto.Items).CreatedUtc);
        await fx.Chat.Received(1).GetViewerChatMessages(
            "42",
            Arg.Is<PaginationFilter>(f => f.Page == 0 && f.Count == ViewersController.MaxChatPageSize && f.Filter == "alpha"),
            true);
    }

    [Fact]
    public async Task Viewers_GetIpLogs_ReturnsNotFoundForUnknownViewer()
    {
        var fx = new ViewersFixture();

        var result = await fx.Create().GetIpLogs(Guid.NewGuid());

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(result));
    }

    [Fact]
    public async Task Viewers_GetSharedIps_DedupesPairsAndFlagsExclusions()
    {
        var fx = new ViewersFixture();
        fx.IpLogs.GetAllDuplicateIps().Returns(new PagedDataResponse<IpLogUsersWithSameIp>
        {
            Data =
            [
                new IpLogUsersWithSameIp { User1 = "a", User2 = "b" },
                new IpLogUsersWithSameIp { User1 = "B", User2 = "A" },
                new IpLogUsersWithSameIp { User1 = "a", User2 = "c", User1Id = "1", User2Id = "3" },
            ],
        });
        fx.Giveaway.GetAllExclusions().Returns([new GiveawayExclusion { UserId = "3", Username = "old-c" }, new GiveawayExclusion { Username = "a" }]);

        var result = await fx.Create().GetSharedIps();

        var pairs = Assert.IsAssignableFrom<IReadOnlyList<SharedIpPairDto>>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(2, pairs.Count);
        Assert.Equal(new SharedIpPairDto("a", "b", false, false), pairs[0]);
        Assert.Equal(new SharedIpPairDto("a", "c", false, true), pairs[1]);
    }

    [Fact]
    public async Task KnownBots_Add_NormalizesAndCreates()
    {
        var bots = Substitute.For<IKnownBots>();
        bots.GetKnownBots().Returns([]);

        var result = await new KnownBotsController(bots).Add(new AddKnownBotRequest("  @NightBot "));

        var created = Assert.IsType<CreatedResult>(result.Result);
        Assert.Equal("nightbot", Assert.IsType<KnownBotDto>(created.Value).Username);
        await bots.Received(1).AddKnownBot(Arg.Is<KnownBot>(b => b.Username == "nightbot"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("bad name")]
    [InlineData("abcdefghijklmnopqrstuvwxyz")]
    public async Task KnownBots_Add_RejectsInvalidNames(string? name)
    {
        var bots = Substitute.For<IKnownBots>();
        bots.GetKnownBots().Returns([]);

        var result = await new KnownBotsController(bots).Add(new AddKnownBotRequest(name));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await bots.DidNotReceiveWithAnyArgs().AddKnownBot(default(KnownBot)!);
    }

    [Fact]
    public async Task KnownBots_Add_ReturnsConflictForDuplicate()
    {
        var bots = Substitute.For<IKnownBots>();
        bots.GetKnownBots().Returns([new KnownBot { Id = Guid.NewGuid(), Username = "nightbot" }]);

        var result = await new KnownBotsController(bots).Add(new AddKnownBotRequest("NightBot"));

        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(result));
    }

    [Fact]
    public async Task KnownBots_Remove_ReturnsNotFoundOrRemoves()
    {
        var bot = new KnownBot { Id = Guid.NewGuid(), Username = "nightbot" };
        var bots = Substitute.For<IKnownBots>();
        bots.GetKnownBots().Returns([bot]);
        var controller = new KnownBotsController(bots);

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.Remove(Guid.NewGuid())));
        Assert.IsType<NoContentResult>(await controller.Remove(bot.Id));
        await bots.Received(1).RemoveKnownBot(bot);
    }

    private static ConnectedViewersController CreateConnected(
        ConcurrentDictionary<string, CircuitUser> circuits,
        ISessionRevocationService? revocation = null,
        IViewerFeature? viewers = null,
        params string[] roles)
    {
        var bots = Substitute.For<IKnownBots>();
        bots.IsStreamerOrBot(Arg.Is<string>(n => string.Equals(n, "the_streamer", StringComparison.OrdinalIgnoreCase))).Returns(true);
        var circuitService = Substitute.For<ICircuitUserService>();
        circuitService.Circuits.Returns(circuits);
        var tracking = Substitute.For<ITwitchExtensionTrackingService>();
        tracking.GetActiveSessions().Returns([]);
        var identity = new ClaimsIdentity((roles.Length == 0 ? ["Streamer"] : roles).Select(r => new Claim(ClaimTypes.Role, r)), "test");
        return new ConnectedViewersController(circuitService, tracking, revocation ?? Substitute.For<ISessionRevocationService>(), viewers ?? Substitute.For<IViewerFeature>(), bots)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } },
        };
    }

    [Theory]
    [InlineData(new[] { "Moderator" }, false)]
    [InlineData(new[] { "Streamer" }, true)]
    [InlineData(new[] { "Moderator", "Editor" }, true)]
    public async Task ConnectedViewers_Get_OnlyExposesIpsToStreamersAndEditors(string[] roles, bool expectIp)
    {
        var circuits = new ConcurrentDictionary<string, CircuitUser>();
        circuits["c1"] = new CircuitUser { CircuitId = "c1", UserName = "alpha", UserId = "1", UserIp = "1.2.3.4" };

        var result = await CreateConnected(circuits, null, null, roles).Get();

        var dto = Assert.IsType<ConnectedViewersDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(expectIp ? "1.2.3.4" : null, Assert.Single(dto.WebSessions).Ip);
    }

    [Fact]
    public async Task Viewers_Roles_ListsEveryoneWithARoleExceptTheBroadcasterMostRecentFirst()
    {
        var f = new ViewersFixture();
        f.Viewers.GetViewersWithRoles().Returns(
        [
            new Viewer { Username = "old", isVip = true, LastSeen = DateTime.UtcNow.AddDays(-90) },
            new Viewer { Username = "streamer", isMod = true, isBroadcaster = true, LastSeen = DateTime.UtcNow },
            new Viewer { Username = "recent", isSub = true, LastSeen = DateTime.UtcNow.AddDays(-1) },
        ]);

        var result = await f.Create().GetViewersWithRoles();

        var items = Assert.IsAssignableFrom<IReadOnlyList<ViewerSummaryDto>>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(["recent", "old"], items.Select(v => v.Username));
    }

    [Fact]
    public async Task Viewers_RemoveVip_ClearsTheFlagOnlyWhenTwitchRemovesIt()
    {
        var f = new ViewersFixture();
        var viewer = new Viewer { Id = Guid.NewGuid(), UserId = "42", Username = "vip", isVip = true };
        f.Viewers.GetViewerById(viewer.Id).Returns(viewer);

        f.Twitch.RemoveVip("42").Returns(false);
        Assert.Equal(StatusCodes.Status502BadGateway, StatusOf(await f.Create().RemoveVip(viewer.Id)));
        Assert.True(viewer.isVip);

        f.Twitch.RemoveVip("42").Returns(true);
        Assert.IsType<NoContentResult>(await f.Create().RemoveVip(viewer.Id));
        Assert.False(viewer.isVip);
        await f.Viewers.Received(1).SaveViewer(viewer);
        await f.PeopleFish.Received(1).SyncAsync(false, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(nameof(ViewersController.GetIpLogs))]
    [InlineData(nameof(ViewersController.GetSharedIps))]
    [InlineData(nameof(ViewersController.RemoveVip))]
    public void Viewers_IpEndpoints_RequireStreamerOrEditor(string method)
    {
        var attribute = typeof(ViewersController).GetMethod(method)!
            .GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), false)
            .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>()
            .Single();
        Assert.Equal("Streamer, Editor", attribute.Roles);
    }

    [Fact]
    public async Task ConnectedViewers_Get_DefaultsBlankPageToRoot()
    {
        var circuits = new ConcurrentDictionary<string, CircuitUser>();
        circuits["c1"] = new CircuitUser { CircuitId = "c1", UserName = "alpha", UserId = "1", LastPage = "", UserIp = "1.2.3.4" };

        var result = await CreateConnected(circuits).Get();

        var dto = Assert.IsType<ConnectedViewersDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        var session = Assert.Single(dto.WebSessions);
        Assert.Equal("/", session.LastPage);
        Assert.Equal(DateTimeKind.Utc, session.LastSeenUtc.Kind);
        Assert.Empty(dto.ExtensionSessions);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task ConnectedViewers_Revoke_RejectsBlankUserId(string? userId)
    {
        var revocation = Substitute.For<ISessionRevocationService>();

        var result = await CreateConnected(new(), revocation).Revoke(new RevokeSessionRequest(userId));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await revocation.DidNotReceiveWithAnyArgs().RevokeAsync(default!);
    }

    [Fact]
    public async Task ConnectedViewers_Revoke_ReturnsNotFoundForUnknownUser()
    {
        var revocation = Substitute.For<ISessionRevocationService>();
        var viewers = Substitute.For<IViewerFeature>();
        viewers.GetViewerByUserId("99").Returns((Viewer?)null);

        var result = await CreateConnected(new(), revocation, viewers).Revoke(new RevokeSessionRequest("99"));

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(result));
        await revocation.DidNotReceiveWithAnyArgs().RevokeAsync(default!);
    }

    [Fact]
    public async Task ConnectedViewers_Revoke_RevokesKnownViewerWhoIsNotConnected()
    {
        var revocation = Substitute.For<ISessionRevocationService>();
        var viewers = Substitute.For<IViewerFeature>();
        viewers.GetViewerByUserId("42").Returns(new Viewer { UserId = "42", Username = "former_editor" });

        var result = await CreateConnected(new(), revocation, viewers).Revoke(new RevokeSessionRequest("42"));

        Assert.IsType<NoContentResult>(result);
        await revocation.Received(1).RevokeAsync("42");
    }

    [Fact]
    public async Task ConnectedViewers_Revoke_ModeratorCannotSignOutTheStreamer()
    {
        var circuits = new ConcurrentDictionary<string, CircuitUser>();
        circuits["c1"] = new CircuitUser { CircuitId = "c1", UserName = "the_streamer", UserId = "1" };
        var revocation = Substitute.For<ISessionRevocationService>();
        var viewers = Substitute.For<IViewerFeature>();
        viewers.GetViewerByUserId("2").Returns(new Viewer { UserId = "2", Username = "The_Streamer" });

        var connected = await CreateConnected(circuits, revocation, viewers, "Moderator").Revoke(new RevokeSessionRequest("1"));
        var offline = await CreateConnected(new(), revocation, viewers, "Moderator", "Editor").Revoke(new RevokeSessionRequest("2"));

        Assert.Equal(StatusCodes.Status403Forbidden, StatusOf(connected));
        Assert.Equal(StatusCodes.Status403Forbidden, StatusOf(offline));
        await revocation.DidNotReceiveWithAnyArgs().RevokeAsync(default!);
    }

    [Fact]
    public async Task ConnectedViewers_Revoke_StreamerCanSignOutThemselves()
    {
        var circuits = new ConcurrentDictionary<string, CircuitUser>();
        circuits["c1"] = new CircuitUser { CircuitId = "c1", UserName = "the_streamer", UserId = "1" };
        var revocation = Substitute.For<ISessionRevocationService>();

        var result = await CreateConnected(circuits, revocation, null, "Streamer").Revoke(new RevokeSessionRequest("1"));

        Assert.IsType<NoContentResult>(result);
        await revocation.Received(1).RevokeAsync("1");
    }

    [Fact]
    public async Task ConnectedViewers_Revoke_RevokesConnectedUser()
    {
        var circuits = new ConcurrentDictionary<string, CircuitUser>();
        circuits["c1"] = new CircuitUser { CircuitId = "c1", UserName = "alpha", UserId = "1" };
        var revocation = Substitute.For<ISessionRevocationService>();

        var result = await CreateConnected(circuits, revocation).Revoke(new RevokeSessionRequest(" 1 "));

        Assert.IsType<NoContentResult>(result);
        await revocation.Received(1).RevokeAsync("1");
    }

    [Theory]
    [InlineData("bogus", "totalmonths")]
    [InlineData("5", "totalmonths")]
    [InlineData("current", "nope")]
    public async Task Subscribers_GetPage_RejectsInvalidFilterOrSort(string filter, string sortBy)
    {
        var tracker = Substitute.For<ISubscriptionTracker>();

        var result = await new SubscribersController(tracker, Substitute.For<ISubscriberSyncRunner>())
            .GetPage(filter: filter, sortBy: sortBy);

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
    }

    [Fact]
    public async Task Subscribers_GetPage_ClampsPagingAndMapsRows()
    {
        var tracker = Substitute.For<ISubscriptionTracker>();
        var viewerId = Guid.NewGuid();
        tracker.GetSubscribersPageAsync(0, SubscribersController.MaxPageSize, SubscriberFilter.Past, "al", "tier", false, Arg.Any<CancellationToken>())
            .Returns(new SubscriberListPage(
                [new SubscriberListItem(Guid.NewGuid(), "1", "alpha", "", false, "2000", true, "gifter", 3, 2, DateTime.MinValue, null, viewerId, null)],
                1, 4, 1));
        var runner = Substitute.For<ISubscriberSyncRunner>();
        runner.LastError.Returns("boom");

        var result = await new SubscribersController(tracker, runner)
            .GetPage(page: -3, pageSize: 999, filter: "PAST", search: " al ", sortBy: "Tier", descending: false);

        var dto = Assert.IsType<SubscribersPageDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(1, dto.Page);
        Assert.Equal(4, dto.CurrentCount);
        var row = Assert.Single(dto.Items);
        Assert.Equal("alpha", row.DisplayName);
        Assert.Null(row.LastSubUtc);
        Assert.Equal(viewerId, row.ViewerId);
        Assert.Equal("boom", dto.Sync.LastError);
        Assert.Null(dto.Sync.LastResult);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(SubscribersController.MaxMonths + 1, 0)]
    [InlineData(0, SubscribersController.MaxMonths + 1)]
    public async Task Subscribers_UpdateMonths_RejectsOutOfRange(int total, int consecutive)
    {
        var tracker = Substitute.For<ISubscriptionTracker>();

        var result = await new SubscribersController(tracker, Substitute.For<ISubscriberSyncRunner>())
            .UpdateMonths(Guid.NewGuid(), new UpdateSubscriberMonthsRequest(total, consecutive));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await tracker.DidNotReceiveWithAnyArgs().UpdateSubscriberMonthsAsync(default, default, default);
    }

    [Fact]
    public async Task Subscribers_UpdateMonths_MapsMissingRecordToNotFound()
    {
        var tracker = Substitute.For<ISubscriptionTracker>();
        tracker.UpdateSubscriberMonthsAsync(Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<int>()).ThrowsAsync(new InvalidOperationException());
        var controller = new SubscribersController(tracker, Substitute.For<ISubscriberSyncRunner>());

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.UpdateMonths(Guid.NewGuid(), null)));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.UpdateMonths(Guid.NewGuid(), new UpdateSubscriberMonthsRequest(5, 2))));
    }

    [Fact]
    public void Subscribers_Sync_ReturnsConflictWhenAlreadyRunningOrNothingToCancel()
    {
        var runner = Substitute.For<ISubscriberSyncRunner>();
        runner.TryStart().Returns(false);
        runner.Cancel().Returns(false);
        var controller = new SubscribersController(Substitute.For<ISubscriptionTracker>(), runner);

        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(controller.StartSync()));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(controller.CancelSync()));
    }

    [Fact]
    public void Subscribers_Sync_AcceptsStartAndCancel()
    {
        var runner = Substitute.For<ISubscriberSyncRunner>();
        runner.TryStart().Returns(true);
        runner.Cancel().Returns(true);
        runner.IsRunning.Returns(true);
        var controller = new SubscribersController(Substitute.For<ISubscriptionTracker>(), runner);

        var started = Assert.IsType<AcceptedResult>(controller.StartSync().Result);
        Assert.True(Assert.IsType<SubscriberSyncStatusDto>(started.Value).IsRunning);
        Assert.IsType<NoContentResult>(controller.CancelSync());
    }

    [Fact]
    public async Task SubscriberSyncRunner_RecordsCancellationAndRejectsConcurrentStart()
    {
        var tracker = Substitute.For<ISubscriptionTracker>();
        var gate = new TaskCompletionSource();
        tracker.SyncSubscribersFromTwitchAsync(Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                var token = call.Arg<CancellationToken>();
                await gate.Task.WaitAsync(token);
                return new SubscriberSyncResult(0, 0, 0, 0, 0, 0, 0, DateTime.UtcNow);
            });
        var runner = new SubscriberSyncRunner(tracker, NullLogger<SubscriberSyncRunner>.Instance);

        Assert.True(runner.TryStart());
        Assert.False(runner.TryStart());
        Assert.True(runner.CanCancel);
        Assert.True(runner.Cancel());
        Assert.False(runner.Cancel());

        await WaitUntilAsync(() => !runner.IsRunning);
        Assert.Equal("The subscriber sync was cancelled.", runner.LastError);
    }

    [Fact]
    public async Task SubscriberSyncRunner_RecordsFailureAndClearsOnNextStart()
    {
        var tracker = Substitute.For<ISubscriptionTracker>();
        tracker.SyncSubscribersFromTwitchAsync(Arg.Any<CancellationToken>())
            .Returns(
                _ => Task.FromException<SubscriberSyncResult>(new InvalidOperationException("twitch down")),
                _ => Task.FromResult(new SubscriberSyncResult(1, 1, 1, 0, 0, 1, 0, DateTime.UtcNow)));
        var runner = new SubscriberSyncRunner(tracker, NullLogger<SubscriberSyncRunner>.Instance);

        Assert.True(runner.TryStart());
        await WaitUntilAsync(() => !runner.IsRunning);
        Assert.Equal("Subscriber sync failed: twitch down", runner.LastError);

        Assert.True(runner.TryStart());
        await WaitUntilAsync(() => !runner.IsRunning);
        Assert.Null(runner.LastError);
    }

    [Fact]
    public async Task SubscriberSyncRunner_HidesErrorOnceALaterSyncSucceeds()
    {
        var tracker = Substitute.For<ISubscriptionTracker>();
        tracker.SyncSubscribersFromTwitchAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<SubscriberSyncResult>(new InvalidOperationException("twitch down")));
        var runner = new SubscriberSyncRunner(tracker, NullLogger<SubscriberSyncRunner>.Instance);

        Assert.True(runner.TryStart());
        await WaitUntilAsync(() => !runner.IsRunning);
        Assert.NotNull(runner.LastError);

        tracker.LastSyncResult.Returns(new SubscriberSyncResult(1, 1, 0, 0, 0, 1, 0, DateTime.UtcNow.AddSeconds(1)));

        Assert.Null(runner.LastError);
    }

    [Fact]
    public void Subscribers_SyncStatus_ReadsRunningStateBeforeResult()
    {
        var tracker = Substitute.For<ISubscriptionTracker>();
        var runner = Substitute.For<ISubscriberSyncRunner>();

        new SubscribersController(tracker, runner).GetSyncStatus();

        Received.InOrder(() =>
        {
            _ = runner.IsRunning;
            _ = tracker.LastSyncResult;
        });
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("Condition was not met in time.");
            await Task.Delay(10);
        }
    }

    private static QuotesAdminController CreateQuotes(IQuoteManagementService quotes, bool enabled = true, string? userName = "streamer_user")
    {
        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        features.IsEnabled(FeatureKeys.QuoteSystem).Returns(enabled);
        var identity = userName is null ? new ClaimsIdentity() : new ClaimsIdentity([new Claim(ClaimTypes.Name, userName)], "test");
        return new QuotesAdminController(quotes, features)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } },
        };
    }

    [Fact]
    public async Task QuotesAdmin_GetAll_ReturnsDisabledStateWithoutItems()
    {
        var quotes = Substitute.For<IQuoteManagementService>();

        var result = await CreateQuotes(quotes, enabled: false).GetAll();

        var dto = Assert.IsType<QuoteManagementStateDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.False(dto.FeatureEnabled);
        Assert.Empty(dto.Items);
        await quotes.DidNotReceive().GetAllQuotesForManagement();
    }

    [Fact]
    public async Task QuotesAdmin_GetAll_OrdersByNumberDescending()
    {
        var quotes = Substitute.For<IQuoteManagementService>();
        quotes.GetAllQuotesForManagement().Returns([
            new FilteredQuoteType { Id = Guid.NewGuid(), Number = 1, Quote = "first" },
            new FilteredQuoteType { Id = Guid.NewGuid(), Number = 3, Quote = "third" },
        ]);

        var result = await CreateQuotes(quotes).GetAll();

        var dto = Assert.IsType<QuoteManagementStateDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal([3, 1], dto.Items.Select(q => q.Number));
    }

    [Fact]
    public async Task QuotesAdmin_Mutations_ReturnConflictWhenFeatureDisabled()
    {
        var quotes = Substitute.For<IQuoteManagementService>();
        var controller = CreateQuotes(quotes, enabled: false);

        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.Create(new CreateQuoteRequest("hi", null, null))));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.Update(Guid.NewGuid(), new UpdateQuoteRequest("hi", null))));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.Delete(Guid.NewGuid())));
        await quotes.DidNotReceiveWithAnyArgs().AddQuote(default!);
    }

    [Fact]
    public async Task QuotesAdmin_Create_ValidatesInput()
    {
        var quotes = Substitute.For<IQuoteManagementService>();
        var controller = CreateQuotes(quotes);

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.Create(null)));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.Create(new CreateQuoteRequest("   ", null, null))));
        Assert.Equal(
            StatusCodes.Status400BadRequest,
            StatusOf(await controller.Create(new CreateQuoteRequest(new string('q', QuotesAdminController.MaxQuoteLength + 1), null, null))));
        Assert.Equal(
            StatusCodes.Status400BadRequest,
            StatusOf(await controller.Create(new CreateQuoteRequest("ok", new string('g', QuotesAdminController.MaxGameLength + 1), null))));
        Assert.Equal(
            StatusCodes.Status400BadRequest,
            StatusOf(await controller.Create(new CreateQuoteRequest("ok", null, new string('c', QuotesAdminController.MaxCreatedByLength + 1)))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await CreateQuotes(quotes, userName: null).Create(new CreateQuoteRequest("ok", null, null))));
        await quotes.DidNotReceiveWithAnyArgs().AddQuote(default!);
    }

    [Fact]
    public async Task QuotesAdmin_Create_DefaultsCreatedByToCurrentUser()
    {
        var quotes = Substitute.For<IQuoteManagementService>();
        var id = Guid.NewGuid();
        quotes.AddQuote(Arg.Any<QuoteType>()).Returns(call =>
        {
            var q = call.Arg<QuoteType>();
            q.Id = id;
            return q;
        });
        quotes.GetAllQuotesForManagement().Returns([new FilteredQuoteType { Id = id, Number = 12 }]);

        var result = await CreateQuotes(quotes).Create(new CreateQuoteRequest("  a quote  ", " Game ", "  "));

        var dto = Assert.IsType<QuoteDto>(Assert.IsType<CreatedResult>(result.Result).Value);
        Assert.Equal(12, dto.Number);
        Assert.Equal("streamer_user", dto.CreatedBy);
        await quotes.Received(1).AddQuote(Arg.Is<QuoteType>(q => q.Quote == "a quote" && q.Game == "Game" && q.CreatedBy == "streamer_user"));
    }

    [Fact]
    public async Task QuotesAdmin_UpdateAndDelete_ReturnNotFoundForUnknownQuote()
    {
        var quotes = Substitute.For<IQuoteManagementService>();
        quotes.UpdateQuote(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>()).Returns(false);
        quotes.DeleteQuote(Arg.Any<Guid>()).Returns(false);
        var controller = CreateQuotes(quotes);

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.Update(Guid.NewGuid(), new UpdateQuoteRequest("text", ""))));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.Delete(Guid.NewGuid())));
    }

    [Fact]
    public async Task QuotesAdmin_Update_ReturnsUpdatedQuote()
    {
        var quotes = Substitute.For<IQuoteManagementService>();
        var id = Guid.NewGuid();
        quotes.UpdateQuote(id, "new text", "Game").Returns(true);
        quotes.GetAllQuotesForManagement().Returns([new FilteredQuoteType { Id = id, Number = 4, Quote = "new text", Game = "Game" }]);

        var result = await CreateQuotes(quotes).Update(id, new UpdateQuoteRequest(" new text ", " Game "));

        var dto = Assert.IsType<QuoteDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(4, dto.Number);
        Assert.Equal("new text", dto.Quote);
    }
}
