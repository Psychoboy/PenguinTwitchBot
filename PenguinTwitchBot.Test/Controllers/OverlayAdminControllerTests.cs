using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Bot.Overlay.Credits;
using PenguinTwitchBot.Bot.Services;
using PenguinTwitchBot.Bot.WebSocketEvents;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Test.Helpers;

namespace PenguinTwitchBot.Test.Controllers;

public sealed class OverlayAdminControllerTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _services;
    private readonly IWebSocketMessenger _messenger = Substitute.For<IWebSocketMessenger>();
    private readonly OverlayAdminController _controller;

    public OverlayAdminControllerTests()
    {
        _connection = SqliteTestDatabase.CreateConnection();
        _services = new ServiceCollection()
            .AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection))
            .AddScoped<IUnitOfWork, UnitOfWork>()
            .BuildServiceProvider();
        var security = Substitute.For<IOverlaySecurityService>();
        security.RegenerateOverlayKeyAsync().Returns("new-key");
        _controller = new OverlayAdminController(
            _services.GetRequiredService<IServiceScopeFactory>(),
            security,
            Substitute.For<IStreamTimerService>(),
            Substitute.For<ICounterService>(),
            Substitute.For<ICreditsService>(),
            _messenger);
    }

    [Theory]
    [InlineData(true, 204)]
    [InlineData(false, 409)]
    public async Task TestVote_IsRefusedWhileARealOneRuns(bool started, int expected)
    {
        var votes = Substitute.For<PenguinTwitchBot.Bot.Overlay.TwitchVotes.ITwitchVoteService>();
        votes.StartTestAsync(PenguinTwitchBot.Bot.Overlay.TwitchVotes.TwitchVoteKind.Poll).Returns(started);
        var result = await _controller.TestVote(PenguinTwitchBot.Bot.Overlay.TwitchVotes.TwitchVoteKind.Poll, votes);
        Assert.Equal(expected, ((Microsoft.AspNetCore.Mvc.Infrastructure.IStatusCodeActionResult)result).StatusCode);
    }

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
    }

    private static int StatusOf(IActionResult result) => Assert.IsType<ObjectResult>(result).StatusCode ?? 0;

    private static int StatusOf<T>(ActionResult<T> result) => Assert.IsType<ObjectResult>(result.Result).StatusCode ?? 0;

    private async Task<OverlayLayoutDetailDto> CreateAsync(string name, int width = 1920, int height = 1080)
    {
        var created = Assert.IsType<ObjectResult>((await _controller.CreateLayout(new CreateOverlayLayoutRequest(name, width, height))).Result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        return Assert.IsType<OverlayLayoutDetailDto>(created.Value);
    }

    private static SaveOverlayWidgetDto Widget(Guid? id, int width = 300) =>
        new(id, "chat", true, 10, 20, width, 200, 1, "{}");

    [Fact]
    public async Task CreateLayout_FirstIsDefaultAndCanvasIsClamped()
    {
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.CreateLayout(new CreateOverlayLayoutRequest(" "))));

        var first = await CreateAsync(" Main ", 99999, 10);
        var second = await CreateAsync("Second");

        Assert.Equal("Main", first.Name);
        Assert.True(first.IsDefault);
        Assert.False(second.IsDefault);
        Assert.Equal(7680, first.CanvasWidth);
        Assert.Equal(240, first.CanvasHeight);
    }

    [Fact]
    public async Task SaveLayout_ReplacesWidgetsValidatesBodyAndReloadsOverlay()
    {
        var layout = await CreateAsync("Main");
        var request = new SaveOverlayLayoutRequest("Main", 1920, 1080, [Widget(null), Widget(null, width: 5)]);

        var saved = Assert.IsType<OverlayLayoutDetailDto>(Assert.IsType<OkObjectResult>((await _controller.SaveLayout(layout.Id, request)).Result).Value);
        Assert.Equal(2, saved.Widgets.Count);
        Assert.Contains(saved.Widgets, w => w.Width == 20);
        await _messenger.Received(1).AddToQueue(WsTopics.Overlay, Arg.Is<string>(s => s.Contains("overlay_reload")));

        var keep = saved.Widgets[0];
        var trimmed = Assert.IsType<OverlayLayoutDetailDto>(Assert.IsType<OkObjectResult>(
            (await _controller.SaveLayout(layout.Id, request with { Widgets = [Widget(keep.Id)] })).Result).Value);
        Assert.Equal(keep.Id, Assert.Single(trimmed.Widgets).Id);

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.SaveLayout(layout.Id, request with { Widgets = [null!] })));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.SaveLayout(layout.Id, request with { Name = "" })));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await _controller.SaveLayout(Guid.NewGuid(), request)));
    }

    [Fact]
    public async Task SetDefaultDuplicateAndDelete_HandleMissingLayouts()
    {
        var first = await CreateAsync("Main");
        var second = await CreateAsync("Second");

        Assert.IsType<NoContentResult>(await _controller.SetDefault(second.Id));
        var reloadedFirst = Assert.IsType<OverlayLayoutDetailDto>(Assert.IsType<OkObjectResult>((await _controller.GetLayout(first.Id)).Result).Value);
        Assert.False(reloadedFirst.IsDefault);

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await _controller.SetDefault(Guid.NewGuid())));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await _controller.DuplicateLayout(Guid.NewGuid())));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await _controller.DeleteLayout(Guid.NewGuid())));

        Assert.IsType<NoContentResult>(await _controller.DeleteLayout(first.Id));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await _controller.GetLayout(first.Id)));
    }

    [Fact]
    public async Task RegenerateKeyAndTestFireworks_UseServices()
    {
        var key = Assert.IsType<RegenerateOverlayKeyResponse>(Assert.IsType<OkObjectResult>((await _controller.RegenerateKey()).Result).Value);
        Assert.Equal("new-key", key.OverlayKey);

        var widgetId = Guid.NewGuid();
        Assert.IsType<NoContentResult>(await _controller.TestFireworks(widgetId));
        await _messenger.Received(1).AddToQueue(Arg.Is<WsEvent>(e => e.Event.Type == "Fireworks" && (string)e.Data["widgetId"] == widgetId.ToString("D")));
    }
}
