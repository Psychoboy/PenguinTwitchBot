using System.Net.WebSockets;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.TwitchApi.Models.Moderation;

namespace PenguinTwitchBot.Test.Services;

public sealed class GettingStartedServiceTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ServiceProvider _services;
    private readonly ITwitchService _twitch = Substitute.For<ITwitchService>();
    private readonly IWebSocketMessenger _messenger = Substitute.For<IWebSocketMessenger>();
    private readonly IActionManagementService _actions = Substitute.For<IActionManagementService>();

    public GettingStartedServiceTests()
    {
        _connection.Open();
        _services = new ServiceCollection()
            .AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection))
            .AddScoped<IUnitOfWork, UnitOfWork>()
            .AddSingleton(_actions)
            .BuildServiceProvider();
        using var scope = _services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();

        _twitch.GetBotUserId().Returns("bot");
        _twitch.GetBroadcasterUserId().Returns("streamer");
        _twitch.GetModerators().Returns([]);
        _actions.GetActionSummariesAsync().Returns([]);
        Connections();
    }

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
    }

    private GettingStartedService Service(params (string Key, string Value)[] settings) => new(
        _services.GetRequiredService<IServiceScopeFactory>(),
        new ConfigurationBuilder().AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value)).Build(),
        _twitch,
        _messenger,
        NullLogger<GettingStartedService>.Instance);

    private void Connections(params string[] names) => _messenger.GetStatusAsync().Returns(new WebSocketMessengerStatus(0, 0, 0,
        names.Select(name => new WebSocketClientStatus(Guid.NewGuid(), name, WebSocketState.Open, 0, 0, 0, [])).ToList()));

    [Fact]
    public async Task FreshInstall_HasEverythingLeftToDo()
    {
        Assert.Equal(new GettingStartedStatus(false, false, false, false, false, false, null, false, false), await Service().GetStatusAsync());
    }

    [Fact]
    public async Task FinishedSteps_StayDoneWhenObsClosesOrTwitchIsDown()
    {
        _twitch.IsServiceUp().Returns(true);
        _twitch.GetModerators().Returns([new Moderator("bot", "bot", "Bot")]);
        _actions.GetActionSummariesAsync().Returns([new ActionType { Name = "Hug" }]);
        Connections("Overlay: main overlay");
        await Service().RecordBotTestAsync();

        Assert.True((await Service(("youtubeApi", "key")).GetStatusAsync()) is
            { StreamerConnected: true, BotTested: true, BotIsModerator: true, HasAction: true, OverlayConnected: true, HasIntegration: true, Completed: true });

        Connections();
        _twitch.IsServiceUp().Returns(false);
        _twitch.GetModerators().Returns((List<Moderator>?)null);
        Assert.True((await Service().GetStatusAsync()) is
            { StreamerConnected: false, BotTested: true, BotIsModerator: true, OverlayConnected: true, HasIntegration: false, Completed: true });
    }

    [Fact]
    public async Task ChangingTheBotAccount_NeedsANewTestAndModerator()
    {
        _twitch.GetModerators().Returns([new Moderator("bot", "bot", "Bot")]);
        await Service().RecordBotTestAsync();
        Assert.True((await Service().GetStatusAsync()) is { BotTested: true, BotIsModerator: true });

        _twitch.GetBotUserId().Returns("other");
        Assert.True((await Service().GetStatusAsync()) is { BotTested: false, BotIsModerator: false });
    }

    [Fact]
    public async Task StreamerAccountAsBot_NeedsNoModerator()
    {
        _twitch.GetBotUserId().Returns("streamer");

        Assert.True((await Service().GetStatusAsync()).BotIsModerator);
        await _twitch.DidNotReceive().GetModerators();
    }

    [Fact]
    public async Task Dismissing_CanBeUndone()
    {
        await Service().SetDismissedAsync(true);
        Assert.True((await Service().GetStatusAsync()).Dismissed);

        await Service().SetDismissedAsync(false);
        Assert.False((await Service().GetStatusAsync()).Dismissed);
    }

    [Fact]
    public async Task StarterOverlay_IsCreatedOnceWithAlertsAndFireworks()
    {
        Assert.Equal("Main overlay", await Service().EnsureStarterOverlayAsync());
        Assert.Equal("Main overlay", await Service().EnsureStarterOverlayAsync());

        using var scope = _services.CreateScope();
        var layout = Assert.Single(await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().OverlayLayouts.GetAllWithWidgetsAsync());
        Assert.True(layout.IsDefault);
        Assert.Equal(["alerts", "fireworks"], layout.Widgets.OrderBy(widget => widget.ZIndex).Select(widget => widget.WidgetType));
        Assert.Equal("Main overlay", (await Service().GetStatusAsync()).OverlayLayoutName);
    }
}
