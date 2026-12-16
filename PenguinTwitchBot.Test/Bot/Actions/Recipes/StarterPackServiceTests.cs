using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.Recipes;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Services;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Database.Bot.Models.Queues;
using PenguinTwitchBot.Database.Bot.Models.Timers;

namespace PenguinTwitchBot.Test.Bot.Actions.Recipes;

public class StarterPackServiceTests
{
    private static readonly IReadOnlyDictionary<string, string> OnlyTheStreamerKnows = new Dictionary<string, string>
    {
        ["Links"] = "youtube.com/@penguin",
        ["Invite"] = "https://discord.gg/penguin"
    };

    private readonly IActionManagementService _actions = Substitute.For<IActionManagementService>();
    private readonly IActionCommandService _commands = Substitute.For<IActionCommandService>();
    private readonly IQueueManager _queues = Substitute.For<IQueueManager>();
    private readonly IAutoTimers _timers = Substitute.For<IAutoTimers>();
    private readonly IRaffleSetupService _raffles = Substitute.For<IRaffleSetupService>();
    private readonly ActionRecipeRegistry _registry = new(
    [
        new ChatReplyRecipe(), new TimedAnnouncementRecipe(), new TwitchEventReactionRecipe(),
        new TimedRaffleRecipe(), new PointsRewardRecipe(), new FireworksShowRecipe()
    ]);
    private readonly List<ActionType> _created = [];
    private readonly StarterPackService _service;

    public StarterPackServiceTests()
    {
        _queues.GetAllQueuesAsync().Returns([]);
        _actions.GetActionSummariesAsync().Returns([]);
        _actions.CreateActionAsync(Arg.Any<ActionType>()).Returns(call =>
        {
            var action = call.Arg<ActionType>();
            action.Id = Guid.NewGuid();
            _created.Add(action);
            return action;
        });
        _actions.GetActionByIdAsync(Arg.Any<Guid>()).Returns(call => _created.FirstOrDefault(action => action.Id == call.Arg<Guid>()) ?? new ActionType());
        _commands.AddAsync(Arg.Any<ActionCommand>()).Returns(call =>
        {
            var command = call.Arg<ActionCommand>();
            command.Id = Guid.NewGuid();
            return command;
        });
        _timers.GetTimerGroupsAsync().Returns([]);
        _raffles.CreateAsync(Arg.Any<RaffleSetupRequest>()).Returns(call =>
            RaffleSetupResult.SuccessResult(call.Arg<RaffleSetupRequest>(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));
        var points = Substitute.For<IPointsSystem>();
        points.GetPointTypes().Returns([new PointType { Id = Guid.NewGuid(), Name = "Fish" }]);

        var services = new ServiceCollection().AddSingleton(points).BuildServiceProvider();
        var creation = new ActionRecipeCreationService(
            _actions, _commands, _queues, _timers, _raffles, Substitute.For<IActionRecipeTagStore>(), Substitute.For<ITwitchService>(),
            services.GetRequiredService<IServiceScopeFactory>(), NullLogger<ActionRecipeCreationService>.Instance);
        _service = new StarterPackService(_registry, creation, _actions, _commands, _queues, points, NullLogger<StarterPackService>.Instance);
    }

    public static TheoryData<string> PackIds => new(StarterPacks.All.Select(pack => pack.Id));

    private static StarterPack Pack(string id) => StarterPacks.All.Single(pack => pack.Id == id);

    private static StarterPackSelection Select(string id, params (string Key, string Value)[] values) =>
        new(id, values.Select(v => KeyValuePair.Create(v.Key, v.Value)).Concat(OnlyTheStreamerKnows).DistinctBy(v => v.Key).ToDictionary());

    [Theory]
    [MemberData(nameof(PackIds))]
    public async Task EveryItemCreatesWithItsSuggestedValues(string packId)
    {
        var pack = Pack(packId);

        var results = await _service.CreateAsync(pack, pack.Items.Select(item => Select(item.Id)).ToList());

        Assert.All(results, result => Assert.True(result.Status == StarterPackItemStatus.Created, $"{result.ItemId}: {result.Message}"));
        Assert.Equal(pack.Items.Count, results.Count);
        Assert.DoesNotContain(_created.SelectMany(action => action.SubActions).OfType<ChatType>(), message => message.Text.Contains('{'));
    }

    [Fact]
    public void EveryItemUsesRealRecipeParametersAndUniqueIds()
    {
        foreach (var pack in StarterPacks.All)
        {
            Assert.Equal(pack.Items.Count, pack.Items.Select(item => item.Id).Distinct().Count());
            foreach (var item in pack.Items)
            {
                var recipe = _registry.GetById(item.RecipeId);
                var known = recipe.Parameters.Select(parameter => parameter.Key).ToHashSet();
                if (recipe.RequiresCommand) known.Add(StarterPacks.CommandNameKey);
                var templates = item.Parameters.Values.Concat(item.Fields.Select(field => field.Value)).ToList();

                Assert.All(item.Parameters.Keys, key => Assert.Contains(key, known));
                Assert.All(item.Fields, field => Assert.True(
                    known.Contains(field.Key) || templates.Any(template => template.Contains($"{{{field.Key}}}")),
                    $"{item.Id} never uses {field.Key}"));
            }
        }
    }

    [Fact]
    public async Task Create_FillsInTheStreamersValues()
    {
        await _service.CreateAsync(Pack("chat-basics"), [Select("discord", ("CommandName", "!Server"), ("ActionName", "My Discord"))]);

        var action = Assert.Single(_created);
        Assert.Equal("My Discord", action.Name);
        Assert.Equal("Join the Discord: https://discord.gg/penguin", Assert.IsType<ReplyToMessageType>(Assert.Single(action.SubActions)).Text);
        await _commands.Received(1).AddAsync(Arg.Is<ActionCommand>(command => command.CommandName == "server"));
    }

    [Fact]
    public async Task Create_SubscriptionAlertHandlesNewAndReturningSubscribers()
    {
        await _service.CreateAsync(Pack("stream-alerts"), [Select("sub")]);

        var action = Assert.Single(_created);
        Assert.Contains(action.SubActions, subAction => subAction is AlertType);
        Assert.Equal(["ChannelSubscribe", "ChannelSubscriptionMessage"], action.Triggers.Select(trigger => trigger.Name));
        Assert.All(action.Triggers, trigger => Assert.Equal(TriggerTypes.TwitchEvent, trigger.Type));
    }

    [Fact]
    public async Task Create_NothingIsCreatedWhenOneItemNeedsChanges()
    {
        _commands.CommandExistsAsync("hug").Returns(true);

        var results = await _service.CreateAsync(Pack("chat-basics"), [Select("socials"), Select("hug")]);

        Assert.Equal(StarterPackItemStatus.NeedsChanges, results.Single(result => result.ItemId == "hug").Status);
        Assert.Contains("!hug", results.Single(result => result.ItemId == "hug").Message);
        Assert.Equal(StarterPackItemStatus.NotCreated, results.Single(result => result.ItemId == "socials").Status);
        Assert.Empty(_created);
        await _commands.DidNotReceive().AddAsync(Arg.Any<ActionCommand>());
    }

    [Theory]
    [InlineData("socials", "Links", " ", "Your links is required")]
    [InlineData("hug", "CommandName", "big hug", "can't contain spaces")]
    [InlineData("hug", "CommandName", "socials", "used twice")]
    [InlineData("hug", "ActionName", "Taken", "already exists")]
    [InlineData("hug", "ActionName", "Socials", "already called")]
    [InlineData("reminder", "IntervalSeconds", "soon", "whole number")]
    [InlineData("reminder", "IntervalSeconds", "5", "30 to 86400")]
    [InlineData("reminder", "ActionName", "Old timer", "already exists")]
    public async Task Create_ReportsWhatToFix(string itemId, string key, string value, string expected)
    {
        _actions.GetActionSummariesAsync().Returns([new ActionType { Name = "Taken" }]);
        _timers.GetTimerGroupsAsync().Returns([new TimerGroup { Name = "Old timer" }]);

        var selections = new List<StarterPackSelection> { Select(itemId, (key, value)) };
        if (itemId != "socials") selections.Insert(0, Select("socials"));
        var results = await _service.CreateAsync(Pack("chat-basics"), selections);

        Assert.Contains(expected, Assert.Single(results, result => result.Status == StarterPackItemStatus.NeedsChanges).Message);
        Assert.Empty(_created);
    }

    [Fact]
    public async Task Create_KeepsTheOthersWhenOneFailsLater()
    {
        _raffles.CreateAsync(Arg.Any<RaffleSetupRequest>()).Returns(RaffleSetupResult.Failure(["No luck."]));

        var results = await _service.CreateAsync(Pack("community-fun"), [Select("raffle"), Select("fireworks")]);

        Assert.Equal((StarterPackItemStatus.Failed, "No luck."), (results[0].Status, results[0].Message));
        Assert.Equal(StarterPackItemStatus.Created, results[1].Status);
        await _commands.Received(1).AddAsync(Arg.Is<ActionCommand>(command => command.CommandName == "fireworks" && command.GlobalCooldown == 60));
    }

    [Fact]
    public async Task Create_ReusesAnExistingRecommendedQueue()
    {
        _queues.GetAllQueuesAsync().Returns([new QueueConfiguration { Name = "Fireworks", Enabled = true }]);

        await _service.CreateAsync(Pack("community-fun"), [Select("fireworks")]);

        Assert.Equal("Fireworks", Assert.Single(_created).QueueName);
        await _queues.DidNotReceive().CreateQueueAsync(Arg.Any<QueueConfiguration>());
    }

    [Fact]
    public async Task GetAddedItemIds_RecognisesEveryKindOfItem()
    {
        _actions.GetActionSummariesAsync().Returns(
        [
            new ActionType { Name = "hug" }, new ActionType { Name = "Follow reminder - 1" }, new ActionType { Name = "Raffle: Community raffle Start" }
        ]);

        Assert.Equal(["hug", "reminder"], (await _service.GetAddedItemIdsAsync(Pack("chat-basics"))).Order());
        Assert.Equal(["raffle"], await _service.GetAddedItemIdsAsync(Pack("community-fun")));
    }
}
