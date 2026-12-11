using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.Recipes;
using PenguinTwitchBot.Bot.Actions.Triggers;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Services;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Database.Bot.Models.Queues;
using PenguinTwitchBot.Database.Bot.Models.Timers;
using PenguinTwitchBot.TwitchApi.Models.ChannelPoints;

namespace PenguinTwitchBot.Test.Bot.Actions.Recipes;

public class ActionRecipeCreationServiceTests
{
    private readonly IActionManagementService _actions = Substitute.For<IActionManagementService>();
    private readonly IActionCommandService _commands = Substitute.For<IActionCommandService>();
    private readonly IQueueManager _queues = Substitute.For<IQueueManager>();
    private readonly IAutoTimers _timers = Substitute.For<IAutoTimers>();
    private readonly IRaffleSetupService _raffles = Substitute.For<IRaffleSetupService>();
    private readonly IActionRecipeTagStore _tags = Substitute.For<IActionRecipeTagStore>();
    private readonly ITwitchService _twitch = Substitute.For<ITwitchService>();
    private readonly IPointsSystem _points = Substitute.For<IPointsSystem>();
    private readonly ICounterService _counters = Substitute.For<ICounterService>();
    private readonly ActionRecipeCreationService _service;

    public ActionRecipeCreationServiceTests()
    {
        _queues.GetAllQueuesAsync().Returns([new QueueConfiguration { Name = "Alerts", Enabled = true }, new QueueConfiguration { Name = "Off", Enabled = false }]);
        _actions.GetActionSummariesAsync().Returns([new ActionType { Name = "Existing" }]);
        _actions.CreateActionAsync(Arg.Any<ActionType>()).Returns(call =>
        {
            var action = call.Arg<ActionType>();
            action.Id = Guid.NewGuid();
            return action;
        });
        _actions.GetActionByIdAsync(Arg.Any<Guid>()).Returns((ActionType?)null);
        _commands.GetAllAsync().Returns([]);
        _commands.AddAsync(Arg.Any<ActionCommand>()).Returns(call =>
        {
            var command = call.Arg<ActionCommand>();
            command.Id = Guid.NewGuid();
            return command;
        });
        _timers.GetTimerGroupsAsync().Returns([]);

        var services = new ServiceCollection().AddSingleton(_points).AddSingleton(_counters).BuildServiceProvider();
        _service = new ActionRecipeCreationService(
            _actions, _commands, _queues, _timers, _raffles, _tags, _twitch,
            services.GetRequiredService<IServiceScopeFactory>(), NullLogger<ActionRecipeCreationService>.Instance);
    }

    private static RecipeCreationRequest Request(
        Dictionary<string, string>? parameters = null,
        string actionName = "My Action",
        string queueName = "Default",
        string commandName = "",
        IReadOnlyList<TriggerType>? triggers = null,
        QueueConfiguration? newQueue = null,
        Rank rank = Rank.Viewer,
        int userCooldown = 0,
        int globalCooldown = 0) =>
        new(actionName, "Group", queueName, commandName, parameters ?? [], rank, userCooldown, globalCooldown, triggers ?? [], newQueue);

    private static Task<RecipeCreationException> Fails(Func<Task> act) => Assert.ThrowsAsync<RecipeCreationException>(act);

    private static TriggerType TwitchTrigger(string eventName) => new()
    {
        Name = eventName,
        Type = TriggerTypes.TwitchEvent,
        Configuration = JsonSerializer.Serialize(new TwitchEventTriggerConfig { EventName = eventName })
    };

    [Fact]
    public async Task Standard_CreatesCommandWithSettingsTagsActionAndKeepsTriggers()
    {
        var keyword = new TriggerType { Name = "kw", Type = TriggerTypes.Keyword, KeywordId = Guid.NewGuid() };

        var result = await _service.CreateAsync(new SendMessageRecipe(), Request(
            new() { ["MessageText"] = "hi" }, commandName: "!Hello", rank: Rank.Moderator, userCooldown: 99999, globalCooldown: 7));

        await _commands.Received(1).AddAsync(Arg.Is<ActionCommand>(c =>
            c.CommandName == "hello" && c.MinimumRank == Rank.Moderator && c.UserCooldown == 86400 &&
            c.GlobalCooldown == 7 && c.SourceOnly && c.Category == "Recipes / Chat"));
        Assert.Equal("Group", result.Action.Group);
        Assert.Contains(result.Action.Triggers, t => t.Type == TriggerTypes.Command);
        Assert.Contains("My Action", result.Message);
        await _tags.Received(1).TagAsync(result.Action.Id, "chat-command-send-message", Arg.Any<IReadOnlyDictionary<string, string>>());
        Assert.Empty(result.Warnings);

        var withTrigger = await _service.CreateAsync(new AlertRecipe(), Request(
            new() { ["AlertText"] = "Hey", ["Duration"] = "6", ["Volume"] = "0.8" }, actionName: "Alert", triggers: [keyword]));
        Assert.Contains(withTrigger.Action.Triggers, t => t.KeywordId == keyword.KeywordId);
    }

    [Fact]
    public async Task Standard_ReusesExistingCommandAndRejectsOtherCommandTypes()
    {
        var existing = new ActionCommand { Id = Guid.NewGuid(), CommandName = "hello" };
        _commands.GetByCommandNameAsync("hello").Returns(existing);

        await _service.CreateAsync(new SendMessageRecipe(), Request(new() { ["MessageText"] = "hi" }, commandName: "hello"));
        await _commands.DidNotReceive().AddAsync(Arg.Any<ActionCommand>());

        _commands.CommandExistsAsync("quote").Returns(true);
        var conflict = await Fails(() => _service.CreateAsync(new SendMessageRecipe(), Request(new() { ["MessageText"] = "hi" }, actionName: "Other", commandName: "quote")));
        Assert.True(conflict.IsConflict);
    }

    [Theory]
    [InlineData("Existing", "", "ok", true)]
    [InlineData("New", "Missing", "ok", false)]
    [InlineData("New", "Off", "ok", false)]
    [InlineData("New", "Default", " ! ", false)]
    [InlineData("New", "Alerts", "two words", false)]
    public async Task Standard_ValidatesNameQueueAndCommand(string actionName, string queueName, string commandName, bool conflict)
    {
        var ex = await Fails(() => _service.CreateAsync(new SendMessageRecipe(), Request(
            new() { ["MessageText"] = "hi" }, actionName: actionName, queueName: queueName, commandName: commandName)));
        Assert.Equal(conflict, ex.IsConflict);
        await _actions.DidNotReceive().CreateActionAsync(Arg.Any<ActionType>());
    }

    [Fact]
    public async Task NewQueue_IsCreatedOnlyWhenValidAndRolledBackWhenBuildFails()
    {
        var reservedDefault = await Fails(() => _service.CreateAsync(new SendMessageRecipe(), Request(
            new() { ["MessageText"] = "hi" }, commandName: "a", newQueue: new QueueConfiguration { Name = "Default", Enabled = true })));
        Assert.Contains("reserved", reservedDefault.Message);
        Assert.True((await Fails(() => _service.CreateAsync(new SendMessageRecipe(), Request(
            new() { ["MessageText"] = "hi" }, queueName: "Alerts", commandName: "a", newQueue: new QueueConfiguration { Name = "Alerts", Enabled = true })))).IsConflict);

        _actions.CreateActionAsync(Arg.Any<ActionType>()).ThrowsAsync(new InvalidOperationException("db down"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(new SendMessageRecipe(), Request(
            new() { ["MessageText"] = "hi" }, queueName: "Serial", commandName: "fresh", newQueue: new QueueConfiguration { Name = "Serial", Enabled = true })));

        await _queues.Received(1).CreateQueueAsync(Arg.Is<QueueConfiguration>(q => q.Name == "Serial"));
        await _queues.Received(1).DeleteQueueAsync("Serial");
        await _commands.Received(1).DeleteAsync(Arg.Any<Guid>());
    }

    [Fact]
    public async Task TwitchEventReaction_RequiresSupportedTriggerAndValidAlert()
    {
        var recipe = new TwitchEventReactionRecipe();
        var parameters = new Dictionary<string, string> { ["MessageText"] = "Thanks", ["FireworksCount"] = "0", ["AlertEnabled"] = "false" };

        Assert.Contains("follow", (await Fails(() => _service.CreateAsync(recipe, Request(parameters)))).Message);
        await Fails(() => _service.CreateAsync(recipe, Request(parameters, triggers: [TwitchTrigger("ChannelPointsCustomRewardRedemptionAdd")])));
        await Fails(() => _service.CreateAsync(recipe, Request(parameters, triggers: [new TriggerType { Type = TriggerTypes.Keyword }])));
        await Fails(() => _service.CreateAsync(recipe, Request(
            new(parameters) { ["AlertEnabled"] = "true", ["AlertText"] = "", ["AlertDuration"] = "6", ["AlertVolume"] = "0.8" },
            triggers: [TwitchTrigger("ChannelFollow")])));

        var created = await _service.CreateAsync(recipe, Request(
            new(parameters) { ["AlertEnabled"] = "true", ["AlertText"] = "New follower", ["AlertDuration"] = "6", ["AlertVolume"] = "0.8", ["AlertCss"] = ".a{}" },
            triggers: [TwitchTrigger("ChannelFollow")]));
        var alert = Assert.IsType<PenguinTwitchBot.Database.Bot.Actions.SubActions.Types.AlertType>(created.Action.SubActions.Single(s => s is PenguinTwitchBot.Database.Bot.Actions.SubActions.Types.AlertType));
        Assert.Equal(".a{}", alert.CSS);
    }

    [Fact]
    public async Task ChannelPoint_CreatesRewardAndDeletesItWhenActionSaveFails()
    {
        var recipe = new ChannelPointActionRecipe();
        var parameters = Defaults(recipe);
        parameters["MessageText"] = "Redeemed";
        parameters["RewardMode"] = "CreateNew";
        parameters["NewRewardTitle"] = "Hydrate";
        parameters["RewardCost"] = "500";
        _twitch.GetChannelPointRewards(true).Returns(
            [Reward("1", "Existing")],
            [Reward("1", "Existing"), Reward("2", "Hydrate")]);

        var created = await _service.CreateAsync(recipe, Request(parameters));

        await _twitch.Received(1).CreateChannelPointReward(Arg.Is<CreateChannelPointRewardRequest>(r => r.Title == "Hydrate" && r.Cost == 500));
        Assert.Contains("Hydrate", created.Action.Triggers.Single().Configuration);

        _twitch.GetChannelPointRewards(true).Returns(
            [Reward("1", "Existing")],
            [Reward("1", "Existing"), Reward("3", "Stretch")]);
        _actions.CreateActionAsync(Arg.Any<ActionType>()).ThrowsAsync(new InvalidOperationException("db down"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(recipe, Request(
            new(parameters) { ["NewRewardTitle"] = "Stretch" }, actionName: "Second")));
        await _twitch.Received(1).DeleteChannelPointReward("3");
    }

    [Fact]
    public async Task ChannelPoint_RejectsDuplicateNewTitleAndUnknownExistingReward()
    {
        var recipe = new ChannelPointActionRecipe();
        _twitch.GetChannelPointRewards(true).Returns([Reward("1", "Existing")]);
        var baseParameters = new Dictionary<string, string> { ["MessageText"] = "Hi", ["FireworksCount"] = "0", ["AlertEnabled"] = "false", ["RewardCost"] = "100" };

        Assert.True((await Fails(() => _service.CreateAsync(recipe, Request(
            new(baseParameters) { ["RewardMode"] = "CreateNew", ["NewRewardTitle"] = "existing" })))).IsConflict);
        await Fails(() => _service.CreateAsync(recipe, Request(
            new(baseParameters) { ["RewardMode"] = "Existing", ["RewardTitle"] = "Nope" })));
        await _twitch.DidNotReceive().CreateChannelPointReward(Arg.Any<CreateChannelPointRewardRequest>());
    }

    [Fact]
    public async Task PickerRecipes_RejectUnknownPointTypesCountersAndCommands()
    {
        _points.GetPointTypes().Returns([new PointType { Id = Guid.NewGuid(), Name = "Coins" }]);
        await Fails(() => _service.CreateAsync(new PointsRewardRecipe(), Request(new()
        {
            ["PointTypeName"] = "Gems", ["Operation"] = "Add", ["Amount"] = "5", ["TargetUser"] = "%user%"
        })));
        await Fails(() => _service.CreateAsync(new PointsRewardRecipe(), Request(new()
        {
            ["PointTypeName"] = "Coins", ["Operation"] = "Add", ["Amount"] = "5", ["TargetUser"] = ""
        })));

        _counters.GetAllCountersAsync().Returns([new Counter { CounterName = "deaths" }]);
        await Fails(() => _service.CreateAsync(new CounterCommandRecipe(), Request(new() { ["CounterName"] = "wins", ["Step"] = "1" }, commandName: "wins")));
        await Fails(() => _service.CreateAsync(new CounterCommandRecipe(), Request(new() { ["CounterName"] = "deaths", ["Step"] = "0" }, commandName: "d")));

        _commands.GetAllAsync().Returns([new ActionCommand { CommandName = "lurk", Disabled = false }, new ActionCommand { CommandName = "off", Disabled = true }]);
        await Fails(() => _service.CreateAsync(new CommandAliasRecipe(), Request(new() { ["TargetCommand"] = "off", ["Arguments"] = "%message%" }, commandName: "l")));
        await Fails(() => _service.CreateAsync(new CommandAliasRecipe(), Request(new() { ["TargetCommand"] = "lurk", ["Arguments"] = "%message%" }, commandName: "lurk")));
        await Fails(() => _service.CreateAsync(new CommandGroupToggleRecipe(), Request(new() { ["CommandNamesJson"] = "[\"ghost\"]", ["Operation"] = "Enable" })));
        await _actions.DidNotReceive().CreateActionAsync(Arg.Any<ActionType>());
    }

    [Fact]
    public async Task TimerGroup_RejectsDuplicatesAndRollsBackOnFailure()
    {
        var recipe = new TimedAnnouncementRecipe();
        var parameters = new Dictionary<string, string>
        {
            ["TimerName"] = "Socials", ["IntervalSeconds"] = "300", ["MinimumMessages"] = "15", ["Message1"] = "Follow!", ["Message2"] = "Discord!"
        };

        await Fails(() => _service.CreateAsync(recipe, Request(new(parameters) { ["Message1"] = "", ["Message2"] = "" })));

        _timers.GetTimerGroupsAsync().Returns([new TimerGroup { Name = "socials" }]);
        Assert.True((await Fails(() => _service.CreateAsync(recipe, Request(parameters)))).IsConflict);

        _timers.GetTimerGroupsAsync().Returns([]);
        var first = new ActionType { Id = Guid.NewGuid(), Name = "first" };
        _actions.CreateActionAsync(Arg.Any<ActionType>()).Returns(
            _ => Task.FromResult(first),
            _ => throw new InvalidOperationException("db down"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(recipe, Request(parameters)));
        await _actions.Received(1).DeleteActionAsync(first.Id);
        await _timers.Received(1).DeleteTimerGroup(Arg.Is<TimerGroup>(g => g.Name == "Socials"));
    }

    [Fact]
    public async Task Raffle_ReportsSetupErrorsAndRemovesNewQueue()
    {
        _raffles.CreateAsync(Arg.Any<RaffleSetupRequest>()).Returns(RaffleSetupResult.Failure(["Join command taken."]));
        var parameters = Defaults(new TimedRaffleRecipe());
        parameters["RaffleName"] = "Weekly";
        parameters["RaffleKey"] = "weekly";

        var ex = await Fails(() => _service.CreateAsync(new TimedRaffleRecipe(), Request(
            parameters, queueName: "Raffles", newQueue: new QueueConfiguration { Name = "Raffles", Enabled = true })));

        Assert.Equal("Join command taken.", ex.Message);
        await _queues.Received(1).DeleteQueueAsync("Raffles");
    }

    private static Dictionary<string, string> Defaults(IActionRecipe recipe) =>
        recipe.Parameters.ToDictionary(p => p.Key, p => p.DefaultValue, StringComparer.OrdinalIgnoreCase);

    private static ChannelPointReward Reward(string id, string title) =>
        new(id, title, true, false, 100, null, false, null, false, null, null, null, null, null, null);
}
