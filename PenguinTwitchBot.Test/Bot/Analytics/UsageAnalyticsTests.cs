using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using PenguinTwitchBot.Bot.Analytics;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models.Analytics;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Test.Helpers;

namespace PenguinTwitchBot.Test.Bot.Analytics;

public sealed class UsageAnalyticsTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _services;
    private readonly IUsageAnalyticsSettingsService _settings = Substitute.For<IUsageAnalyticsSettingsService>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
    private readonly UsageTracker _tracker;

    public UsageAnalyticsTests()
    {
        _connection = SqliteTestDatabase.CreateConnection();
        _services = new ServiceCollection()
            .AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection))
            .BuildServiceProvider();
        _settings.Current.Returns(new UsageAnalyticsSettings());
        _tracker = new UsageTracker(_services.GetRequiredService<IServiceScopeFactory>(), _settings, NullLogger<UsageTracker>.Instance, _time);
    }

    public void Dispose()
    {
        _tracker.Dispose();
        _services.Dispose();
        _connection.Dispose();
    }

    private ApplicationDbContext Db() => _services.CreateScope().ServiceProvider.GetRequiredService<ApplicationDbContext>();

    private UsageAnalyticsQueryService Query() =>
        new(_services.GetRequiredService<IServiceScopeFactory>(), _tracker, _settings, NullLogger<UsageAnalyticsQueryService>.Instance);

    [Fact]
    public async Task Flush_AggregatesCountsAndAddsToExistingRows()
    {
        _tracker.Record(UsageCategories.Command, "hello", "101");
        _tracker.Record(UsageCategories.Command, "hello", "101");
        _tracker.Record(UsageCategories.Command, "hello");
        await _tracker.FlushAsync();
        _tracker.Record(UsageCategories.Command, "hello", "101", 3);
        await _tracker.FlushAsync();

        var rows = await Db().UsageDailyCounts.OrderBy(r => r.UserId).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.Equal(("", 1L), (rows[0].UserId, rows[0].Count));
        Assert.Equal(("101", 5L), (rows[1].UserId, rows[1].Count));
        Assert.All(rows, r => Assert.Equal(new DateTime(2026, 6, 15), r.Day.Date));
    }

    [Fact]
    public async Task Record_IgnoresDisabledAreasUnknownCategoriesAndBlankItems()
    {
        _settings.Current.Returns(new UsageAnalyticsSettings(Emotes: false));
        _tracker.Record(UsageCategories.Emote, "Kappa", "202");
        _tracker.Record("Nope", "x");
        _tracker.Record(UsageCategories.Command, "  ");
        _tracker.Record(UsageCategories.Command, "ok", count: 0);
        await _tracker.FlushAsync();

        Assert.Empty(await Db().UsageDailyCounts.ToListAsync());
    }

    [Fact]
    public async Task Record_TruncatesLongItems()
    {
        _tracker.Record(UsageCategories.Command, new string('a', 300));
        await _tracker.FlushAsync();

        Assert.Equal(UsageTracker.MaxItemLength, (await Db().UsageDailyCounts.SingleAsync()).Item.Length);
    }

    [Fact]
    public async Task Flush_RemovesRowsOlderThanRetention()
    {
        _settings.Current.Returns(new UsageAnalyticsSettings(RetentionDays: 30));
        await using (var db = Db())
        {
            db.UsageDailyCounts.Add(new UsageDailyCount { Day = new DateTime(2026, 5, 1), Category = UsageCategories.Command, Item = "old", UserId = "", Count = 1 });
            db.UsageDailyCounts.Add(new UsageDailyCount { Day = new DateTime(2026, 6, 1), Category = UsageCategories.Command, Item = "recent", UserId = "", Count = 1 });
            await db.SaveChangesAsync();
        }

        await _tracker.FlushAsync();

        Assert.Equal("recent", (await Db().UsageDailyCounts.SingleAsync()).Item);
    }

    [Fact]
    public async Task Summary_ReturnsTopItemsDailyTrendViewersAndUnusedCommands()
    {
        await using (var db = Db())
        {
            db.DefaultCommands.Add(new DefaultCommand { CommandName = "hello", CustomCommandName = "hello", ModuleName = "Misc" });
            db.DefaultCommands.Add(new DefaultCommand { CommandName = "quiet", CustomCommandName = "quiet", ModuleName = "Misc" });
            db.UsageDailyCounts.Add(new UsageDailyCount { Day = new DateTime(2026, 6, 14), Category = UsageCategories.Command, Item = "hello", UserId = "101", Count = 4 });
            db.UsageDailyCounts.Add(new UsageDailyCount { Day = new DateTime(2026, 4, 1), Category = UsageCategories.Command, Item = "quiet", UserId = "", Count = 9 });
            await db.SaveChangesAsync();
        }
        _tracker.Record(UsageCategories.Command, "helo", "202");

        var summary = await Query().GetSummaryAsync(UsageArea.Commands, 30, 10);

        Assert.Equal("2026-05-17", summary.From);
        var commands = summary.Categories.Single(c => c.Category == UsageCategories.Command);
        Assert.Equal(5, commands.Total);
        Assert.Equal(["hello", "helo"], commands.TopItems.Select(i => i.Name));
        Assert.Equal(["2026-06-14", "2026-06-15"], summary.Daily.Select(d => d.Day));
        Assert.Equal(["101", "202"], summary.TopViewers.Select(v => v.Name));
        Assert.Equal(["quiet"], summary.Unused.Single(g => g.Label == "Commands nobody used").Items);
        Assert.Equal(["helo"], summary.Unused.Single(g => g.Label.StartsWith("Typed but not")).Items);
    }

    [Fact]
    public async Task Summary_Fishing_IncludesCatchesAndUnusedShopItems()
    {
        await using (var db = Db())
        {
            var fish = new FishType { Name = "Trout" };
            db.FishTypes.AddRange(fish, new FishType { Name = "Pike" });
            db.FishCatches.Add(new FishCatch { UserId = "1", Username = "a", FishType = fish, CaughtAt = new DateTime(2026, 6, 15, 1, 0, 0, DateTimeKind.Utc) });
            db.FishingShopItems.AddRange(new FishingShopItem { Name = "Worm" }, new FishingShopItem { Name = "Spinner" });
            await db.SaveChangesAsync();
        }
        _tracker.Record(UsageCategories.FishingItemUsed, "Worm");

        var summary = await Query().GetSummaryAsync(UsageArea.Fishing, 7, 10);

        Assert.Equal(1, summary.Categories.Single(c => c.Category == UsageAnalyticsQueryService.FishCaughtCategory).Total);
        Assert.Equal(["Spinner"], summary.Unused.Single(g => g.Label.StartsWith("Shop items")).Items);
        Assert.Equal(["Pike"], summary.Unused.Single(g => g.Label == "Fish nobody caught").Items);
    }

    [Fact]
    public async Task Summary_Fishing_UsesLocalDayBoundariesForCatches()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("Test-5", TimeSpan.FromHours(-5), "Test-5", "Test-5"));
        await using (var db = Db())
        {
            var fish = new FishType { Name = "Trout" };
            db.FishTypes.Add(fish);
            db.FishCatches.AddRange(
                new FishCatch { UserId = "1", Username = "a", FishType = fish, CaughtAt = new DateTime(2026, 6, 15, 3, 0, 0, DateTimeKind.Utc) },
                new FishCatch { UserId = "1", Username = "a", FishType = fish, CaughtAt = new DateTime(2026, 6, 15, 6, 0, 0, DateTimeKind.Utc) },
                new FishCatch { UserId = "1", Username = "a", FishType = fish, CaughtAt = new DateTime(2026, 6, 16, 2, 0, 0, DateTimeKind.Utc) },
                new FishCatch { UserId = "1", Username = "a", FishType = fish, CaughtAt = new DateTime(2026, 6, 16, 4, 0, 0, DateTimeKind.Utc) });
            await db.SaveChangesAsync();
        }

        var summary = await Query().GetSummaryAsync(UsageArea.Fishing, 1, 10);

        Assert.Equal(3, summary.Categories.Single(c => c.Category == UsageAnalyticsQueryService.FishCaughtCategory).Total);
    }

    [Fact]
    public async Task Summary_AttachesEmoteImagesByExactName()
    {
        _tracker.Record(UsageCategories.Emote, "LUL", "101", 2);
        _tracker.Record(UsageCategories.Emote, "lul", "101");
        _tracker.Record(UsageCategories.Emote, "Unknown", "101");
        var emotes = Substitute.For<PenguinTwitchBot.Services.IEmoteService>();
        emotes.GetEmotesAsync().Returns(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["LUL"] = "https://img/lul.png" });
        var query = new UsageAnalyticsQueryService(_services.GetRequiredService<IServiceScopeFactory>(), _tracker, _settings, NullLogger<UsageAnalyticsQueryService>.Instance, emoteService: emotes);

        var items = (await query.GetSummaryAsync(UsageArea.Emotes, 7, 10)).Categories.Single(c => c.Category == UsageCategories.Emote).TopItems;
        var viewerItems = (await query.GetViewerAsync("101", 7, 10)).Categories.Single().TopItems;

        Assert.Equal("https://img/lul.png", items.Single(i => i.Name == "LUL").ImageUrl);
        Assert.Null(items.Single(i => i.Name == "lul").ImageUrl);
        Assert.Null(items.Single(i => i.Name == "Unknown").ImageUrl);
        Assert.Equal("https://img/lul.png", viewerItems.Single(i => i.Name == "LUL").ImageUrl);
    }

    [Fact]
    public async Task EmoteImagesSeenInChatArePersistedAndPreferred()
    {
        _tracker.Record(UsageCategories.Emote, "Kappa", "101");
        _tracker.RecordEmoteImage("Kappa", "https://cdn/old.png");
        await _tracker.FlushAsync();
        _tracker.RecordEmoteImage("Kappa", "https://cdn/kappa.png");
        _tracker.RecordEmoteImage("Unsafe", "javascript:alert(1)");
        _tracker.RecordEmoteImage("Plain", "http://cdn/plain.png");
        await _tracker.FlushAsync();

        var stored = await Db().UsageEmoteImages.ToListAsync();
        Assert.Equal(("Kappa", "https://cdn/kappa.png"), (Assert.Single(stored).Name, stored[0].ImageUrl));

        var emotes = Substitute.For<PenguinTwitchBot.Services.IEmoteService>();
        emotes.GetEmotesAsync().Returns(new Dictionary<string, string> { ["Kappa"] = "https://other/kappa.png" });
        var query = new UsageAnalyticsQueryService(_services.GetRequiredService<IServiceScopeFactory>(), _tracker, _settings, NullLogger<UsageAnalyticsQueryService>.Instance, emoteService: emotes);

        var item = (await query.GetSummaryAsync(UsageArea.Emotes, 7, 10)).Categories.Single(c => c.Category == UsageCategories.Emote).TopItems.Single();
        Assert.Equal("https://cdn/kappa.png", item.ImageUrl);
        await emotes.DidNotReceive().GetEmotesAsync();
    }

    [Fact]
    public async Task EmoteImagesAreNotRecordedWhenEmoteTrackingIsOff()
    {
        _settings.Current.Returns(new UsageAnalyticsSettings { Emotes = false });

        _tracker.RecordEmoteImage("Kappa", "https://cdn/kappa.png");
        await _tracker.FlushAsync();

        Assert.Empty(await Db().UsageEmoteImages.ToListAsync());
    }

    [Fact]
    public async Task EmoteHandler_RecordsImageUrlsFromFragmentsAndKnownEmotes()
    {
        var tracker = Substitute.For<IUsageTracker>();
        var emotes = Substitute.For<PenguinTwitchBot.Services.IEmoteService>();
        emotes.GetEmotesAsync().Returns(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["catJAM"] = "https://7tv/catjam.webp" });
        var message = new PenguinTwitchBot.Application.ChatMessage.Notifications.ReceivedChatMessage
        {
            EventArgs = new ChatMessageEventArgs
            {
                Name = "alice", UserId = "101",
                Fragments =
                [
                    new PenguinTwitchBot.Bot.Models.Chat.ChatOverlayFragment { Type = "emote", Text = "Kappa", EmoteUrl = "https://twitch/kappa.png" },
                    new PenguinTwitchBot.Bot.Models.Chat.ChatOverlayFragment { Type = "text", Text = " catJAM catjam" },
                ],
            },
        };

        await new UsageEmoteHandler(tracker, _settings, emotes).Handle(message, default);

        tracker.Received(1).RecordEmoteImage("Kappa", "https://twitch/kappa.png");
        tracker.Received(1).RecordEmoteImage("catJAM", "https://7tv/catjam.webp");
        tracker.ReceivedWithAnyArgs(2).RecordEmoteImage(default!, default);
    }

    [Fact]
    public async Task Summary_StillLoadsWhenEmotesCannotBeFetched()
    {
        _tracker.Record(UsageCategories.Emote, "LUL", "101");
        var emotes = Substitute.For<PenguinTwitchBot.Services.IEmoteService>();
        emotes.GetEmotesAsync().Returns<Dictionary<string, string>>(_ => throw new HttpRequestException("down"));
        var query = new UsageAnalyticsQueryService(_services.GetRequiredService<IServiceScopeFactory>(), _tracker, _settings, NullLogger<UsageAnalyticsQueryService>.Instance, emoteService: emotes);

        var item = (await query.GetSummaryAsync(UsageArea.Emotes, 7, 10)).Categories.Single(c => c.Category == UsageCategories.Emote).TopItems.Single();

        Assert.Equal(("LUL", 1L, (string?)null), (item.Name, item.Count, item.ImageUrl));
    }

    [Fact]
    public async Task EmoteHandler_CountsOnlyExactEmoteNames()
    {
        var tracker = Substitute.For<IUsageTracker>();
        var emotes = Substitute.For<PenguinTwitchBot.Services.IEmoteService>();
        emotes.GetEmotesAsync().Returns(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["LUL"] = "https://img/lul.png" });
        var message = new PenguinTwitchBot.Application.ChatMessage.Notifications.ReceivedChatMessage
        {
            EventArgs = new ChatMessageEventArgs
            {
                Name = "alice", UserId = "101",
                Fragments = [new PenguinTwitchBot.Bot.Models.Chat.ChatOverlayFragment { Type = "text", Text = "lul LUL Lul" }],
            },
        };

        await new UsageEmoteHandler(tracker, _settings, emotes).Handle(message, default);

        tracker.Received(1).Record(UsageCategories.Emote, "LUL", "101");
        tracker.ReceivedWithAnyArgs(1).Record(default!, default);
    }

    [Fact]
    public async Task Viewer_ReturnsOnlyThatViewersCounts()
    {
        _tracker.Record(UsageCategories.Command, "hello", "101", 2);
        _tracker.Record(UsageCategories.Minigame, "Plinko", "101");
        _tracker.Record(UsageCategories.Command, "hello", "202");

        var viewer = await Query().GetViewerAsync(" 101 ", 30, 10);

        Assert.Equal("101", viewer.UserId);
        Assert.Equal([UsageCategories.Command, UsageCategories.Minigame], viewer.Categories.Select(c => c.Category));
        Assert.Equal(2, viewer.Categories[0].Total);
    }

    [Fact]
    public async Task CommandHandler_RecordsLowercasedCommandWithUserId()
    {
        var tracker = Substitute.For<IUsageTracker>();
        await new UsageCommandHandler(tracker).Handle(new RunCommandNotification { EventArgs = new CommandEventArgs { Command = "Hello", Name = "alice", UserId = "101" } }, default);

        tracker.Received(1).Record(UsageCategories.Command, "hello", "101");
    }

    [Fact]
    public async Task Controller_ValidatesAreaViewerAndSettings()
    {
        var query = Substitute.For<IUsageAnalyticsQueryService>();
        var controller = new AnalyticsController(query, _settings);

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf((await controller.GetSummary("bogus", null, null, default)).Result));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf((await controller.GetViewer(" ", null, null, default)).Result));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf((await controller.SaveSettings(null)).Result));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf((await controller.SaveSettings(new SaveAnalyticsSettingsRequest(true, true, true, true, true, true, 0))).Result));
        await _settings.DidNotReceiveWithAnyArgs().SaveAsync(default!);

        await controller.GetSummary("fishing", 7, 999, default);
        await query.Received(1).GetSummaryAsync(UsageArea.Fishing, 7, AnalyticsController.MaxTop, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Controller_SaveSettingsKeepsRetentionWhenOmitted()
    {
        _settings.Current.Returns(new UsageAnalyticsSettings(RetentionDays: 200));
        _settings.SaveAsync(Arg.Any<UsageAnalyticsSettings>()).Returns(ci => ci.Arg<UsageAnalyticsSettings>());
        var controller = new AnalyticsController(Substitute.For<IUsageAnalyticsQueryService>(), _settings);

        var result = await controller.SaveSettings(new SaveAnalyticsSettingsRequest(true, false, true, true, true, false, null));

        var dto = Assert.IsType<AnalyticsSettingsDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(new AnalyticsSettingsDto(true, false, true, true, true, false, 200), dto);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("admin")]
    [InlineData("/admin?x=1")]
    [InlineData("/admin\r\nfake")]
    public void PageView_RejectsInvalidRoutes(string? route)
    {
        var tracker = Substitute.For<IUsageTracker>();
        var result = new PageViewAnalyticsController(tracker).RecordPageView(new RecordPageViewRequest(route));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        tracker.DidNotReceiveWithAnyArgs().Record(default!, default);
    }

    [Fact]
    public void PageView_RecordsRoutePattern()
    {
        var tracker = Substitute.For<IUsageTracker>();
        tracker.Today().Returns(new DateTime(2026, 1, 2));
        var result = new PageViewAnalyticsController(tracker).RecordPageView(new RecordPageViewRequest("/admin/fishing/:tab"));

        Assert.IsType<NoContentResult>(result);
        tracker.Received(1).Record(UsageCategories.PageView, "/admin/fishing/:tab");
    }

    [Fact]
    public void PageView_CapsDistinctRoutesPerDay()
    {
        var day = new DateTime(2001, 1, 1);
        for (var i = 0; i < PageViewAnalyticsController.MaxDistinctRoutesPerDay; i++)
        {
            Assert.True(PageViewAnalyticsController.AllowRoute($"/r{i}", day));
        }

        Assert.False(PageViewAnalyticsController.AllowRoute("/another", day));
        Assert.True(PageViewAnalyticsController.AllowRoute("/r0", day));
        Assert.True(PageViewAnalyticsController.AllowRoute("/another", day.AddDays(1)));
    }

    private static int StatusOf(IActionResult? result) => result switch
    {
        ObjectResult o => o.StatusCode ?? 0,
        StatusCodeResult s => s.StatusCode,
        _ => 0,
    };
}
