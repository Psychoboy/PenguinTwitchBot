using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.Recipes;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Bot.WebSocketEvents;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Models.Overlay;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Test.Controllers;

public class ActionRecipesControllerTests
{
    private readonly IStarterPackService _starterPacks = Substitute.For<IStarterPackService>();
    private readonly IActionRecipeCreationService _creation = Substitute.For<IActionRecipeCreationService>();
    private readonly IWebSocketMessenger _messenger = Substitute.For<IWebSocketMessenger>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ActionRecipesController _controller;

    public ActionRecipesControllerTests()
    {
        var registry = new ActionRecipeRegistry([new SendMessageRecipe(), new TimedAnnouncementRecipe(), new ChannelPointActionRecipe(), new TwitchEventReactionRecipe()]);
        var services = new ServiceCollection().AddSingleton(_unitOfWork).BuildServiceProvider();
        _controller = new ActionRecipesController(
            registry,
            _creation,
            _starterPacks,
            Substitute.For<IActionManagementService>(),
            Substitute.For<IActionCommandService>(),
            Substitute.For<IQueueManager>(),
            Substitute.For<ITwitchService>(),
            _messenger,
            services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<ActionRecipesController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    RequestServices = new ServiceCollection().AddLogging().AddMvcCore().Services.BuildServiceProvider()
                }
            }
        };
    }

    private static CreateFromRecipeRequest Request(
        string? rank = null,
        List<SaveTriggerRequest>? triggers = null,
        RecipeNewQueueRequest? newQueue = null) =>
        new("Name", " Group ", "Default", "cmd", new() { ["MessageText"] = "hi" }, rank, 5, 10, triggers, newQueue);

    private static int StatusOf<T>(ActionResult<T> result) => Assert.IsType<ObjectResult>(result.Result).StatusCode ?? 0;

    [Fact]
    public void GetRecipes_MapsKindsAndTriggerRules()
    {
        var recipes = Assert.IsAssignableFrom<IReadOnlyList<ActionRecipeDto>>(Assert.IsType<OkObjectResult>(_controller.GetRecipes().Result).Value);

        Assert.Equal("Standard", recipes.Single(r => r.Id == "chat-command-send-message").Kind);
        Assert.True(recipes.Single(r => r.Id == "chat-command-send-message").SupportsCommandSettings);
        Assert.Equal("Timer", recipes.Single(r => r.Id == "timed-announcements").Kind);
        Assert.Equal("ChannelPoint", recipes.Single(r => r.Id == "channel-point-action").Kind);
        var twitch = recipes.Single(r => r.Id == "twitch-event-reaction");
        Assert.Equal("TwitchResponse", twitch.Kind);
        Assert.True(twitch.RequiresTrigger);
        Assert.Equal(["TwitchEvent"], twitch.AllowedTriggerTypes);
        Assert.Contains("ChannelFollow", twitch.AllowedTwitchEventNames!);
        Assert.Equal(["MessageText", "AlertText"], twitch.VariableParameterKeys);
    }

    [Fact]
    public async Task CreateFromRecipe_RejectsUnknownRecipeRankTriggerTypeAndBlankQueue()
    {
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await _controller.CreateFromRecipe("missing", Request())));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.CreateFromRecipe("chat-command-send-message", Request(rank: "Boss"))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.CreateFromRecipe("chat-command-send-message",
            Request(triggers: [new SaveTriggerRequest("x", "NotAType", "", true)]))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.CreateFromRecipe("chat-command-send-message",
            Request(newQueue: new RecipeNewQueueRequest(" ")))));
        await _creation.DidNotReceiveWithAnyArgs().CreateAsync(default!, default!);
    }

    [Fact]
    public async Task CreateStarterPack_RejectsUnknownPackEmptySelectionAndUnknownItem()
    {
        CreateStarterPackRequest Items(params string[] ids) => new(ids.Select(id => new CreateStarterPackItemRequest(id, null)).ToList());

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await _controller.CreateStarterPack("missing", Items("hug"))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.CreateStarterPack("chat-basics", Items())));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.CreateStarterPack("chat-basics", Items("hug", "raffle"))));
        await _starterPacks.DidNotReceiveWithAnyArgs().CreateAsync(default!, default!);
    }

    [Theory]
    [InlineData(true, StatusCodes.Status409Conflict)]
    [InlineData(false, StatusCodes.Status400BadRequest)]
    public async Task CreateFromRecipe_MapsCreationErrors(bool conflict, int expected)
    {
        _creation.CreateAsync(Arg.Any<IActionRecipe>(), Arg.Any<RecipeCreationRequest>())
            .ThrowsAsync(new RecipeCreationException("nope", conflict));

        var result = await _controller.CreateFromRecipe("chat-command-send-message", Request());

        Assert.Equal(expected, StatusOf(result));
        Assert.Equal("nope", Assert.IsType<ProblemDetails>(Assert.IsType<ObjectResult>(result.Result).Value).Detail);
    }

    [Fact]
    public async Task CreateFromRecipe_PassesTriggersQueueAndCommandSettingsAndReturnsWarnings()
    {
        var action = new ActionType { Id = Guid.NewGuid(), Name = "Name", QueueName = "Serial" };
        _creation.CreateAsync(Arg.Any<IActionRecipe>(), Arg.Any<RecipeCreationRequest>())
            .Returns(new RecipeCreationResult(action, "Created!", ["tag failed"]));
        var keywordId = Guid.NewGuid();

        var result = await _controller.CreateFromRecipe("chat-command-send-message", Request(
            rank: "moderator",
            triggers: [new SaveTriggerRequest(" ", "Keyword", "{}", false, KeywordId: keywordId)],
            newQueue: new RecipeNewQueueRequest(" Serial ", true, true, 0)));

        var created = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        var body = Assert.IsType<CreateFromRecipeResponse>(created.Value);
        Assert.Equal("Created!", body.Message);
        Assert.Equal(["tag failed"], body.Warnings);
        Assert.Equal(action.Id, body.Action.Id);
        await _creation.Received(1).CreateAsync(Arg.Is<IActionRecipe>(r => r.Id == "chat-command-send-message"), Arg.Is<RecipeCreationRequest>(r =>
            r.GroupName == "Group" && r.CommandMinimumRank == Rank.Moderator && r.CommandUserCooldown == 5 && r.CommandGlobalCooldown == 10 &&
            r.Triggers.Single().Name == "Keyword" && r.Triggers.Single().Enabled && r.Triggers.Single().KeywordId == keywordId &&
            r.NewQueue!.Name == "Serial" && r.NewQueue.MaxConcurrentActions == 1));
    }

    [Fact]
    public async Task TestFireworks_RequiresEnabledWidgetAndClampsValues()
    {
        _unitOfWork.OverlayLayouts.GetAllWithWidgetsAsync().Returns([new OverlayLayout { Widgets = [new OverlayWidget { WidgetType = "fireworks", IsEnabled = false }] }]);
        var missing = Assert.IsType<ObjectResult>(await _controller.TestFireworks(new RecipeFireworksTestRequest()));
        Assert.Equal(StatusCodes.Status409Conflict, missing.StatusCode);

        _unitOfWork.OverlayLayouts.GetAllWithWidgetsAsync().Returns([new OverlayLayout { Widgets = [new OverlayWidget { WidgetType = "Fireworks", IsEnabled = true }] }]);
        Assert.IsType<NoContentResult>(await _controller.TestFireworks(new RecipeFireworksTestRequest(500, -5, " ring ", "big")));

        await _messenger.Received(1).AddToQueue(Arg.Is<WsEvent>(e =>
            e.Event.Type == "Fireworks" && (int)e.Data["count"] == 100 && (int)e.Data["delayMs"] == 0 && (string)e.Data["shell"] == "ring"));
    }
}
