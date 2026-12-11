using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PenguinTwitchBot.Bot.Actions.Recipes;
using PenguinTwitchBot.Bot.Commands.Alias;
using PenguinTwitchBot.Bot.Commands.AudioCommand;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Bot.WebSocketEvents;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.Test.Helpers;

namespace PenguinTwitchBot.Test.Controllers;

public sealed class GamesAndMediaAdminControllersTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _services;

    public GamesAndMediaAdminControllersTests()
    {
        _connection = SqliteTestDatabase.CreateConnection();
        _services = new ServiceCollection()
            .AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection))
            .AddScoped<IUnitOfWork, UnitOfWork>()
            .BuildServiceProvider();
    }

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
    }

    private static int StatusOf<T>(ActionResult<T> result) => Assert.IsType<ObjectResult>(result.Result).StatusCode ?? 0;

    private static T WithServices<T>(T controller, IServiceProvider? services, ClaimsPrincipal? user = null) where T : ControllerBase
    {
        var context = new DefaultHttpContext { User = user ?? new ClaimsPrincipal(new ClaimsIdentity()) };
        if (services != null) context.RequestServices = services;
        controller.ControllerContext = new ControllerContext { HttpContext = context };
        return controller;
    }

    [Fact]
    public async Task FireworksQueue_ClampsGlobalCapAndSendsOverlayControls()
    {
        var messenger = Substitute.For<IWebSocketMessenger>();
        var security = Substitute.For<IOverlaySecurityService>();
        security.GetOverlayKeyAsync().Returns("key with space");
        var controller = new FireworksQueueV1Controller(
            _services.GetRequiredService<IServiceScopeFactory>(), Substitute.For<IFireworksQueueStatusStore>(), messenger, security);

        var state = Assert.IsType<FireworksQueueStateDto>(Assert.IsType<OkObjectResult>(
            (await controller.SetGlobalCap(new UpdateFireworksGlobalCapRequest(5000))).Result).Value);
        Assert.Equal(2000, state.GlobalMaxQueuedBursts);
        Assert.Contains("key=key%20with%20space", state.StandaloneUrl);
        Assert.Empty(state.Queues);
        await messenger.Received(1).AddToQueue(WsTopics.Overlay, Arg.Is<string>(s => s.Contains("overlay_reload")));

        var widgetId = Guid.NewGuid();
        Assert.IsType<NoContentResult>(await controller.CancelJob(widgetId, "job-1"));
        await messenger.Received(1).AddToQueue(Arg.Is<WsEvent>(e =>
            e.Event.Type == "FireworksCancelJob" &&
            (string)e.Data["jobId"] == "job-1" &&
            (string)e.Data["widgetId"] == widgetId.ToString("D")));

        Assert.IsType<NoContentResult>(await controller.ClearAll());
        await messenger.Received(1).AddToQueue(Arg.Is<WsEvent>(e => e.Event.Type == "FireworksClearQueue" && e.Data.Count == 0));
    }

    [Fact]
    public async Task AudioCommands_HidesDisabledRestrictedAndPrivilegedCommandsFromViewers()
    {
        var media = new MediaUploadService(Path.GetTempPath(), NullLogger<MediaUploadService>.Instance);
        var audio = new AudioCommands(
            Substitute.For<global::PenguinTwitchBot.Application.Notifications.IPenguinDispatcher>(),
            Substitute.For<IServiceScopeFactory>(),
            Substitute.For<ILogger<AudioCommands>>(),
            Substitute.For<global::PenguinTwitchBot.Bot.Core.IServiceBackbone>(),
            Substitute.For<global::PenguinTwitchBot.Bot.Core.ILanguage>(),
            Substitute.For<global::PenguinTwitchBot.Bot.Commands.ICommandHandler>());
        var field = typeof(AudioCommands).GetField("Commands", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var store = (System.Collections.Concurrent.ConcurrentDictionary<string, AudioCommand>)field.GetValue(audio)!;
        store["horn"] = new AudioCommand { CommandName = "horn", AudioFile = "horn.mp3", Category = "Fun", MinimumRank = Rank.Viewer };
        store["off"] = new AudioCommand { CommandName = "off", AudioFile = "off.mp3", Disabled = true };
        store["modonly"] = new AudioCommand { CommandName = "modonly", AudioFile = "mod.mp3", MinimumRank = Rank.Moderator };
        store["mine"] = new AudioCommand { CommandName = "mine", AudioFile = "mine.mp3", SpecificUserOnly = "someoneelse" };
        var aliases = Substitute.For<IAlias>();
        aliases.GetAliasesAsync().Returns([new global::PenguinTwitchBot.Database.Bot.Models.AliasModel { AliasName = "toot", CommandName = "horn" }]);
        var controller = WithServices(new AudioCommandsController(audio, aliases, media), null);

        var result = Assert.IsType<AudioCommandsResponseDto>(Assert.IsType<OkObjectResult>((await controller.GetAudioCommands()).Result).Value);

        Assert.Equal(["!horn", "!toot"], result.Items.Select(i => i.Command));
        Assert.Equal(["Fun"], result.Categories);

        var searched = Assert.IsType<AudioCommandsResponseDto>(Assert.IsType<OkObjectResult>(
            (await controller.GetAudioCommands(search: "toot", pageSize: 5000)).Result).Value);
        Assert.Equal("!toot", Assert.Single(searched.Items).Command);
        Assert.Equal(200, searched.PageSize);
    }

    [Fact]
    public async Task GameThemes_RejectsEmptyOrNullThemesAndResetsMissingActiveThemes()
    {
        var settingsService = Substitute.For<IDropGamesSettingsService>();
        var settings = new DropGamesSettings();
        settings.Balloon.ActiveThemeId = "winter";
        settingsService.GetSettingsAsync().Returns(settings);
        var controller = new GameThemesController(settingsService, Substitute.For<IFeatureRuntimeCoordinator>());

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveThemes(new SaveGameThemesRequest([]))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveThemes(new SaveGameThemesRequest([null!]))));
        await settingsService.DidNotReceive().SaveSettingsAsync(Arg.Any<DropGamesSettings>());

        var custom = new DropGameTheme { Id = "custom-1", Name = "Custom", IsStock = false };
        var saved = Assert.IsType<GameThemesResponseDto>(Assert.IsType<OkObjectResult>(
            (await controller.SaveThemes(new SaveGameThemesRequest([custom]))).Result).Value);

        Assert.Equal("custom-1", Assert.Single(saved.Themes).Id);
        Assert.Equal("spring", settings.Balloon.ActiveThemeId);
        await settingsService.Received(1).SaveSettingsAsync(settings);
    }

    [Fact]
    public async Task ActionRecipes_HandlesMissingRegistryUnknownRecipeAndMissingCommand()
    {
        var controller = WithServices(new ActionRecipesController(
            Substitute.For<global::PenguinTwitchBot.Bot.Actions.IActionManagementService>(),
            Substitute.For<global::PenguinTwitchBot.Bot.Commands.IActionCommandService>(),
            Substitute.For<global::PenguinTwitchBot.Bot.Commands.Misc.IAutoTimers>()), new ServiceCollection().AddLogging().AddMvcCore().Services.BuildServiceProvider());
        var request = new CreateFromRecipeRequest("Name", null, null, null, null);

        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<ActionRecipeDto>>(Assert.IsType<OkObjectResult>(controller.GetRecipes().Result).Value));
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, StatusOf(await controller.CreateFromRecipe("x", request)));

        var registry = Substitute.For<IActionRecipeRegistry>();
        registry.GetById("missing").Returns(_ => throw new KeyNotFoundException());
        registry.GetById("shoutout").Returns(new CommandRecipe());
        WithServices(controller, new ServiceCollection().AddLogging().AddSingleton(registry).AddMvcCore().Services.BuildServiceProvider());

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.CreateFromRecipe("missing", request)));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.CreateFromRecipe("shoutout", request with { CommandName = " ! " })));
    }

    private sealed class CommandRecipe : IActionRecipe
    {
        public string Id => "shoutout";
        public string Title => "Shoutout";
        public string Category => "Chat";
        public string Icon => string.Empty;
        public string Description => string.Empty;
        public IReadOnlyList<ActionRecipeParameter> Parameters => [];
        public global::PenguinTwitchBot.Database.Bot.Actions.ActionType Build(ActionRecipeContext context, IReadOnlyDictionary<string, string> parameters) =>
            throw new InvalidOperationException("Build should not run without a command name.");
    }
}
