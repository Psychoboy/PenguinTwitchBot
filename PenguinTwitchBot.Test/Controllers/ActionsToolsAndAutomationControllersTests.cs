using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.Triggers;
using PenguinTwitchBot.Bot.Actions.Variables;
using PenguinTwitchBot.Bot.Actions.Variables.Triggers;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.WheelSpin;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Models.Wheel;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.TwitchApi.Models.Bits;

namespace PenguinTwitchBot.Test.Controllers;

public class ActionsToolsAndAutomationControllersTests
{
    private static int StatusOf<T>(ActionResult<T> result) => Assert.IsType<ObjectResult>(result.Result).StatusCode ?? 0;

    private static IServiceProvider ProblemServices(Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection().AddLogging();
        configure?.Invoke(services);
        return services.AddMvcCore().Services.BuildServiceProvider();
    }

    private static T WithContext<T>(T controller, ClaimsPrincipal user, IServiceProvider services) where T : ControllerBase
    {
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user, RequestServices = services } };
        return controller;
    }

    private static ClaimsPrincipal Role(string role) => new(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "test"));

    private static ActionsToolsController Tools(IActionManagementService actions, string? webAuth, ClaimsPrincipal user, IServiceProvider? services = null)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["webauth"] = webAuth }).Build();
        return WithContext(
            new ActionsToolsController(actions, Substitute.For<IFeatureRuntimeCoordinator>(), Substitute.For<IStreamTimerService>(), config),
            user,
            services ?? ProblemServices());
    }

    [Fact]
    public async Task TriggerMetadata_GroupsMinigameTriggersByGameAndListsPrizeLabels()
    {
        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        features.IsEnabled(Arg.Any<string>()).Returns(true);
        var wheels = Substitute.For<IWheelService>();
        wheels.GetWheels().Returns([
            new Wheel { Properties = [new WheelProperty { Label = "Jackpot" }, new WheelProperty { Label = " jackpot " }, new WheelProperty { Label = "" }] }
        ]);
        var config = new ConfigurationBuilder().Build();
        var controller = WithContext(
            new ActionsToolsController(Substitute.For<IActionManagementService>(), features, Substitute.For<IStreamTimerService>(), config),
            Role("Streamer"),
            ProblemServices(s => s.AddSingleton(wheels)));

        var meta = Assert.IsType<TriggerMetadataResponse>(Assert.IsType<OkObjectResult>((await controller.GetTriggerMetadata()).Result).Value);

        var groupIds = meta.MinigameTriggerGroups.Select(g => g.Id).ToHashSet();
        var minigameItems = meta.Items.Where(i => i.CategoryId == "minigames").ToList();
        Assert.NotEmpty(minigameItems);
        Assert.Contains(minigameItems, i => i.MinigameGroupId == "racing");
        Assert.All(minigameItems, i => Assert.Contains(i.MinigameGroupId ?? "", groupIds));
        Assert.All(meta.Items.Where(i => i.CategoryId != "minigames"), i => Assert.Null(i.MinigameGroupId));
        Assert.Equal(["Jackpot"], meta.PrizeLabels["WheelSpin.Result"]);
        Assert.Empty(meta.PrizeLabels["UfoClaw.Result"]);
    }

    [Fact]
    public async Task TriggerMetadata_ListsCustomPowerUpsByTitle()
    {
        var twitch = Substitute.For<ITwitchService>();
        twitch.GetChannelPointRewards().Returns([]);
        twitch.GetCustomPowerUps().Returns([new CustomPowerUpReward("2", "Rain", 100), new CustomPowerUpReward("1", "Confetti", 300)]);
        var controller = Tools(Substitute.For<IActionManagementService>(), null, Role("Streamer"), ProblemServices(s => s.AddSingleton(twitch)));

        var meta = Assert.IsType<TriggerMetadataResponse>(Assert.IsType<OkObjectResult>((await controller.GetTriggerMetadata()).Result).Value);

        Assert.Equal([new CustomPowerUpOptionDto("1", "Confetti", 300), new CustomPowerUpOptionDto("2", "Rain", 100)], meta.CustomPowerUps);
    }

    [Fact]
    public async Task ApiInfo_OnlyRevealsWebAuthToTheStreamer()
    {
        var actions = Substitute.For<IActionManagementService>();
        var action = new ActionType { Id = Guid.NewGuid(), Name = "Hydrate" };
        actions.GetActionByIdAsync(action.Id).Returns(action);

        var editor = Assert.IsType<ActionApiInfoResponse>(Assert.IsType<OkObjectResult>(
            (await Tools(actions, "secret", Role("Editor")).GetActionApiInfo(action.Id)).Result).Value);
        Assert.True(editor.HasWebAuth);
        Assert.Null(editor.WebAuth);

        var streamer = Assert.IsType<ActionApiInfoResponse>(Assert.IsType<OkObjectResult>(
            (await Tools(actions, "secret", Role("Streamer")).GetActionApiInfo(action.Id)).Result).Value);
        Assert.Equal("secret", streamer.WebAuth);

        Assert.IsType<NotFoundResult>((await Tools(actions, "secret", Role("Streamer")).GetActionApiInfo(Guid.NewGuid())).Result);
    }

    [Fact]
    public void SubActionCatalog_ListsAMinigameGroupForEveryMinigameStep()
    {
        var catalog = Assert.IsType<SubActionCatalogResponse>(Assert.IsType<OkObjectResult>(
            Tools(Substitute.For<IActionManagementService>(), null, Role("Streamer")).GetSubActionCatalog().Result).Value);
        var groupKeys = catalog.MinigameGroups.Select(g => g.GroupKey).ToHashSet();

        var missing = catalog.Items
            .Where(i => i.MinigameGroup != null && !groupKeys.Contains(i.MinigameGroup))
            .Select(i => $"{i.Type} ({i.MinigameGroup})")
            .ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public async Task AvailableVariables_SkipsNullAndUnknownTriggersAndValidateHandlesMissingService()
    {
        var resolver = Substitute.For<IActionVariableResolver>();
        IEnumerable<TriggerType>? captured = null;
        resolver.ResolveVariablesAsync(Arg.Any<Guid?>(), Arg.Do<IEnumerable<TriggerType>?>(t => captured = t), Arg.Any<IEnumerable<global::PenguinTwitchBot.Database.Bot.Actions.SubActions.Types.SubActionType>?>(), Arg.Any<bool>())
            .Returns([new ActionVariableInfo("user", "Trigger", "User", "Command", null)]);
        var controller = Tools(Substitute.For<IActionManagementService>(), null, Role("Editor"), ProblemServices(s => s.AddSingleton(resolver)));
        var request = new AvailableVariablesRequest(null, Triggers: [null!, new SaveTriggerRequest("", "NotAType", "", true), new SaveTriggerRequest("", "Command", "", true)]);

        var variables = Assert.IsAssignableFrom<IReadOnlyList<AvailableVariableDto>>(Assert.IsType<OkObjectResult>((await controller.GetAvailableVariables(request)).Result).Value);

        Assert.Equal("user", Assert.Single(variables).Name);
        var trigger = Assert.Single(captured!);
        Assert.Equal(TriggerTypes.Command, trigger.Type);
        Assert.Equal("Command", trigger.Name);

        var summary = Assert.IsType<ValidationSummaryResponse>(Assert.IsType<OkObjectResult>((await controller.ValidateActions()).Result).Value);
        Assert.False(summary.HasIssues);
        Assert.Empty(summary.Issues);
    }

    private static GameAutomationController Automation(IActionManagementService actions, ICommandHandler commands) =>
        WithContext(
            new GameAutomationController(actions, commands, Substitute.For<IPointsSystem>(), Array.Empty<ITriggerVariableResolver>(), ProblemServices()),
            Role("Streamer"),
            ProblemServices());

    private static CreateGameAutomationRequest NewActionRequest(string command, string eventType, string? name) =>
        new(command, "Game", eventType, null, true, name, false, null, null, null, null, false, null, null);

    [Fact]
    public async Task Automation_ValidatesOutcomeCommandAndNewActionName()
    {
        var outcome = TriggerCatalog.AllTriggers.First(t => t.Type == TriggerTypes.DefaultCommand && t.DefaultCommandEventType != null && t.DefaultCommandName != null);
        var actions = Substitute.For<IActionManagementService>();
        actions.GetAllActionsAsync().Returns([new ActionType { Name = "Taken" }]);
        var commands = Substitute.For<ICommandHandler>();
        var controller = Automation(actions, commands);

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.GetAutomations(" ")));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.CreateAutomation(NewActionRequest("nope", "nope", "x"))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.CreateAutomation(NewActionRequest(outcome.DefaultCommandName!, outcome.DefaultCommandEventType!, "x"))));

        commands.GetDefaultCommandByDefaultCommandName(outcome.DefaultCommandName!).Returns(new global::PenguinTwitchBot.Database.Bot.Models.Commands.DefaultCommand { Id = Guid.NewGuid() });
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.CreateAutomation(NewActionRequest(outcome.DefaultCommandName!, outcome.DefaultCommandEventType!, " "))));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.CreateAutomation(NewActionRequest(outcome.DefaultCommandName!, outcome.DefaultCommandEventType!, "taken"))));
        await actions.DidNotReceive().CreateActionAsync(Arg.Any<ActionType>());
    }

    [Fact]
    public async Task Automation_OnlyAddsScorePointsWhenTheScoreIsAboveZero()
    {
        var actions = Substitute.For<IActionManagementService>();
        actions.GetAllActionsAsync().Returns([]);
        ActionType? created = null;
        actions.CreateActionAsync(Arg.Do<ActionType>(a => created = a)).Returns(c => c.Arg<ActionType>());
        var commands = Substitute.For<ICommandHandler>();
        commands.GetDefaultCommandByDefaultCommandName("platform").Returns(new global::PenguinTwitchBot.Database.Bot.Models.Commands.DefaultCommand { Id = Guid.NewGuid() });
        var controller = Automation(actions, commands);

        var request = new CreateGameAutomationRequest("platform", "Platforms Roulette", global::PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations.DefaultCommandEventTypes.PlatformLose,
            null, true, "Fell", true, "Coins", "Add", null, "%Score%", true, "%User% fell", null);
        Assert.IsType<OkObjectResult>((await controller.CreateAutomation(request)).Result);

        Assert.NotNull(created);
        var guard = Assert.IsType<global::PenguinTwitchBot.Database.Bot.Actions.SubActions.Types.LogicIfElseType>(created!.SubActions[0]);
        Assert.Equal("%Score%", guard.LeftValue);
        Assert.Equal(global::PenguinTwitchBot.Database.Bot.Actions.SubActions.Types.ComparisonOperator.GreaterThan, guard.Operator);
        Assert.IsType<global::PenguinTwitchBot.Database.Bot.Actions.SubActions.Types.ManagePointsType>(Assert.Single(guard.TrueSubActions));
        Assert.IsType<global::PenguinTwitchBot.Database.Bot.Actions.SubActions.Types.SendMessageType>(created.SubActions[1]);
    }

    [Fact]
    public void Automation_PreviewAmountRejectsBadInputAndFormatsValidAmounts()
    {
        var controller = Automation(Substitute.For<IActionManagementService>(), Substitute.For<ICommandHandler>());

        var bad = Assert.IsType<PreviewAutomationAmountResponse>(Assert.IsType<OkObjectResult>(
            controller.PreviewAmount(new PreviewAutomationAmountRequest("x", "y", "Teleport", "Pasties", "100")).Result).Value);
        Assert.False(bad.Valid);

        var negative = Assert.IsType<PreviewAutomationAmountResponse>(Assert.IsType<OkObjectResult>(
            controller.PreviewAmount(new PreviewAutomationAmountRequest("x", "y", "Add", "Pasties", "-5")).Result).Value);
        Assert.False(negative.Valid);

        var ok = Assert.IsType<PreviewAutomationAmountResponse>(Assert.IsType<OkObjectResult>(
            controller.PreviewAmount(new PreviewAutomationAmountRequest("x", "y", "add", "Pasties", "1500")).Result).Value);
        Assert.True(ok.Valid);
        Assert.Contains($"Add {1500:N0} Pasties", ok.Message);
    }
}
