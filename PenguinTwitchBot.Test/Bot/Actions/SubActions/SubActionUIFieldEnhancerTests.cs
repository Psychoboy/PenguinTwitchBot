using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using OBSWebsocketDotNet;
using OBSWebsocketDotNet.Types;
using PenguinTwitchBot.Bot.Actions.SubActions;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Games.UfoClaw;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.ObsConnector;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.UI;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Games;
using PenguinTwitchBot.Database.Bot.Models.Obs;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Database.Bot.Models.Timers;
using System.Linq;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.Actions.SubActions;

public class SubActionUIFieldEnhancerTests
{
    [Fact]
    public async Task GetEnhancedFields_TimerGroupType_EnhancesWithTimerGroups()
    {
        var services = new ServiceCollection();
        var timerService = Substitute.For<IAutoTimers>();
        var timer1Id = Guid.CreateVersion7();
        var timer2Id = Guid.CreateVersion7();
        timerService.GetTimerGroupsAsync().Returns(new List<TimerGroup>
        {
            new TimerGroup { Id = timer1Id, Name = "Ad Timers" },
            new TimerGroup { Id = timer2Id, Name = "Social Timers" }
        });
        services.AddSingleton(timerService);
        var provider = services.BuildServiceProvider();

        var subAction = new TimerGroupSetEnabledStateType();
        var fields = new List<SubActionUIField>
        {
            new SubActionUIField { PropertyName = nameof(TimerGroupSetEnabledStateType.TimerGroupId) }
        };

        var result = await SubActionUIFieldEnhancer.GetEnhancedFieldsAsync(subAction, provider);

        var timerGroupField = result.First(f => f.PropertyName == nameof(TimerGroupSetEnabledStateType.TimerGroupId));
        Assert.NotNull(timerGroupField);
        Assert.Equal("Timer Group", timerGroupField.Label);
        Assert.Equal(UIFieldType.Select, timerGroupField.FieldType);
        Assert.True(timerGroupField.Required);
        Assert.NotNull(timerGroupField.SelectOptions);
        Assert.Equal(2, timerGroupField.SelectOptions.Count);
    }

    [Fact]
    public async Task GetEnhancedFields_RaffleStart_PopulatesPointTypeChoices()
    {
        var pointTypeId = Guid.CreateVersion7();
        var pointsSystem = Substitute.For<IPointsSystem>();
        pointsSystem.GetPointTypes().Returns(Task.FromResult<IEnumerable<PointType>>(
        [new PointType { Id = pointTypeId, Name = "Tickets" }]));
        pointsSystem.GetPointTypesForGames().Returns([new PointGamePair { Setting = new GameSetting { GameName = "heist" } }]);
        var services = new ServiceCollection();
        services.AddSingleton(pointsSystem);
        var provider = services.BuildServiceProvider();
        var subAction = new RaffleStartType();

        var fields = await SubActionUIFieldEnhancer.GetEnhancedFieldsAsync(subAction, provider);

        var pointTypeField = fields.Single(field => field.PropertyName == nameof(RaffleStartType.PointTypeId));
        Assert.Equal(UIFieldType.Select, pointTypeField.FieldType);
        var pointTypeOption = Assert.Single(pointTypeField.SelectOptions!);
        Assert.Equal(pointTypeId, pointTypeOption.Id);
        Assert.Equal("Tickets", pointTypeOption.Name);

        var pointGameField = fields.Single(field => field.PropertyName == nameof(RaffleStartType.PointGameName));
        Assert.Equal(["heist", "raffle"], pointGameField.Options!);
        Assert.True(pointGameField.AllowCustomValue);

        subAction.SetValues(new Dictionary<string, object?> { [nameof(RaffleStartType.PointTypeId)] = pointTypeId.ToString() });
        Assert.Equal(pointTypeId, subAction.PointTypeId);
    }

    [Fact]
    public async Task GetEnhancedFields_RaffleFollowUp_OffersKeysFromExistingRaffles()
    {
        var unitOfWork = Substitute.For<PenguinTwitchBot.Database.Repository.IUnitOfWork>();
        unitOfWork.Actions.GetAllWithDetailsAsync().Returns(
        [
            new PenguinTwitchBot.Database.Bot.Actions.ActionType { SubActions = [new RaffleStartType { RaffleKey = "weekly" }] },
            new PenguinTwitchBot.Database.Bot.Actions.ActionType
            {
                SubActions = [new LogicIfElseType { TrueSubActions = [new RaffleEndType { RaffleKey = "Daily" }], FalseSubActions = [new RaffleEnterType { RaffleKey = "WEEKLY" }] }]
            },
        ]);
        var services = new ServiceCollection();
        services.AddSingleton(unitOfWork);

        var fields = await SubActionUIFieldEnhancer.GetEnhancedFieldsAsync(new RaffleEnterType(), services.BuildServiceProvider());

        var keyField = fields.Single(f => f.PropertyName == nameof(RaffleEnterType.RaffleKey));
        Assert.Equal(UIFieldType.Select, keyField.FieldType);
        Assert.True(keyField.AllowCustomValue);
        Assert.Equal(["Daily", "weekly"], keyField.Options!);
    }

    [Fact]
    public async Task GetEnhancedFields_UfoClawShow_OffersPrizeSetsByName()
    {
        var claw = Substitute.For<IUfoClawService>();
        claw.GetAsync().Returns(new UfoClawDocument
        {
            Settings = new UfoClawSettings { PrizeSets = [new UfoClawPrizeSet { Id = "set-1", Name = "Big Prizes" }] }
        });
        var provider = new ServiceCollection().AddSingleton(claw).BuildServiceProvider();

        var fields = await SubActionUIFieldEnhancer.GetEnhancedFieldsAsync(new UfoClawControlType { Operation = "show" }, provider);

        var field = fields.Single(f => f.PropertyName == nameof(UfoClawControlType.PrizeSetId));
        Assert.Equal(UIFieldType.Select, field.FieldType);
        Assert.True(field.AllowCustomValue);
        var option = Assert.Single(field.SelectOptions!);
        Assert.Equal(("Big Prizes", "set-1"), (option.Name, option.Value));
    }

    [Fact]
    public async Task GetEnhancedFields_ResetCooldowns_OffersTheNamesCooldownsAreStoredUnder()
    {
        var actionCommands = Substitute.For<IActionCommandService>();
        actionCommands.GetAllAsync().Returns([new ActionCommand { CommandName = "hydrate" }]);
        var commandHandler = Substitute.For<ICommandHandler>();
        commandHandler.GetDefaultCommandsFromDb().Returns([new DefaultCommand { CommandName = "ffa", CustomCommandName = "brawl" }]);
        var keywords = Substitute.For<IActionKeywordService>();
        keywords.GetAllAsync().Returns([new ActionKeyword { CommandName = "hello" }]);
        var provider = new ServiceCollection()
            .AddSingleton(actionCommands).AddSingleton(commandHandler).AddSingleton(keywords)
            .BuildServiceProvider();

        var fields = await SubActionUIFieldEnhancer.GetEnhancedFieldsAsync(new ResetCooldownsType(), provider);

        var field = fields.Single(f => f.PropertyName == nameof(ResetCooldownsType.CommandName));
        Assert.True(field.AllowCustomValue);
        Assert.Equal("%CooldownCommandName%", field.SelectOptions![0].Value);
        Assert.Equal(
            ["!brawl (Default)=ffa", "!hydrate (Action)=hydrate", "hello (Keyword)=keyword hello"],
            field.SelectOptions.Skip(1).Select(o => $"{o.Name}={o.Value}"));
    }

    [Fact]
    public async Task GetEnhancedFields_MultiCounter_OffersExistingCounterNames()
    {
        var counterService = Substitute.For<PenguinTwitchBot.Bot.Services.ICounterService>();
        counterService.GetAllCountersAsync().Returns(
        [
            new PenguinTwitchBot.Database.Bot.Models.Counter { CounterName = "deaths" },
            new PenguinTwitchBot.Database.Bot.Models.Counter { CounterName = "Boss" },
        ]);
        var services = new ServiceCollection();
        services.AddSingleton(counterService);

        var fields = await SubActionUIFieldEnhancer.GetEnhancedFieldsAsync(new MultiCounterType(), services.BuildServiceProvider());

        var nameField = fields.Single(f => f.PropertyName == nameof(MultiCounterType.Name));
        Assert.True(nameField.AllowCustomValue);
        Assert.Equal(["Boss", "deaths"], nameField.Options!);
    }

    [Fact]
    public async Task GetEnhancedFields_ObsBrowserSource_UsesOptionalObsInputListMethod()
    {
        var services = new ServiceCollection();
        var connectionManager = Substitute.For<IOBSConnectionManager>();
        var obs = Substitute.For<IOBSWebsocket>();
        var inputList = new List<InputBasicInfo>
        {
            new() { InputName = "Browser One", InputKind = "browser_source" },
            new() { InputName = "Browser Two", InputKind = "browser_source" }
        };

        obs.GetInputList(Arg.Any<string>()).Returns(inputList);

        var connectionId = Guid.CreateVersion7();
        var connectionConfig = new OBSConnection
        {
            Id = connectionId,
            Name = "Main",
            Url = "ws://localhost:4455",
            Password = "test",
            Enabled = true
        };
        var logger = Substitute.For<ILogger<ManagedOBSConnection>>();
        var connection = new ManagedOBSConnection(connectionConfig, obs, logger);
        typeof(ManagedOBSConnection).GetProperty("IsConnected")!.SetValue(connection, true);

        connectionManager.GetAllManagedConnections().Returns(new List<ManagedOBSConnection> { connection });
        connectionManager.GetAllConnectionsAsync().Returns(Task.FromResult(new List<OBSConnection> { connectionConfig }));
        services.AddSingleton(connectionManager);
        var provider = services.BuildServiceProvider();

        var subAction = new ObsSetBrowserSourceUrlType { OBSConnectionId = connectionId };
        var fields = new List<SubActionUIField>
        {
            new() { PropertyName = nameof(ObsSetBrowserSourceUrlType.InputName) }
        };

        var result = await SubActionUIFieldEnhancer.GetEnhancedFieldsAsync(subAction, provider);

        var browserField = result.First(f => f.PropertyName == nameof(ObsSetBrowserSourceUrlType.InputName));
        Assert.Equal(UIFieldType.Select, browserField.FieldType);
        Assert.NotNull(browserField.SelectOptions);
        Assert.Contains(browserField.SelectOptions, option => option.Name == "Browser One");
        Assert.Contains(browserField.SelectOptions, option => option.Name == "Browser Two");
    }

    [Fact]
    public async Task GetEnhancedFields_ObsSourceVisibility_UsesSceneItemsAndObsSceneOrder()
    {
        var services = new ServiceCollection();
        var connectionManager = Substitute.For<IOBSConnectionManager>();
        var obs = Substitute.For<IOBSWebsocket>();
        obs.GetSceneList().Returns(new GetSceneListInfo
        {
            Scenes =
            [
                new() { Name = "Scene Z", Index = "0" },
                new() { Name = "Scene A", Index = "1" }
            ]
        });
        obs.GetSceneItemList("Scene Z").Returns(new List<SceneItemDetails>
        {
            new SceneItemDetails { SourceName = "Top Source" },
            new SceneItemDetails { SourceName = "Bottom Source" }
        });
        obs.GetInputList(Arg.Any<string>()).Returns(new List<InputBasicInfo>
        {
            new() { InputName = "Source In Another Scene", InputKind = "browser_source" }
        });

        var connectionId = Guid.CreateVersion7();
        var connectionConfig = new OBSConnection
        {
            Id = connectionId,
            Name = "Main",
            Url = "ws://localhost:4455",
            Password = "test",
            Enabled = true
        };
        var logger = Substitute.For<ILogger<ManagedOBSConnection>>();
        var connection = new ManagedOBSConnection(connectionConfig, obs, logger);
        typeof(ManagedOBSConnection).GetProperty("IsConnected")!.SetValue(connection, true);

        connectionManager.GetAllManagedConnections().Returns(new List<ManagedOBSConnection> { connection });
        connectionManager.GetAllConnectionsAsync().Returns(Task.FromResult(new List<OBSConnection> { connectionConfig }));
        services.AddSingleton(connectionManager);
        var provider = services.BuildServiceProvider();
        var subAction = new ObsSetSourceVisibilityType
        {
            OBSConnectionId = connectionId,
            SceneName = "Scene Z"
        };

        var result = await SubActionUIFieldEnhancer.GetEnhancedFieldsAsync(subAction, provider);

        var sceneField = result.First(field => field.PropertyName == nameof(ObsSetSourceVisibilityType.SceneName));
        Assert.Equal(["Scene A", "Scene Z"], sceneField.SelectOptions!.Select(option => option.Name));
        var sourceField = result.First(field => field.PropertyName == nameof(ObsSetSourceVisibilityType.SourceName));
        Assert.Equal(["Top Source", "Bottom Source"], sourceField.SelectOptions!.Select(option => option.Name));
        Assert.DoesNotContain(sourceField.SelectOptions!, option => option.Name == "Source In Another Scene");
        obs.DidNotReceive().GetInputList(Arg.Any<string>());
    }

    [Fact]
    public async Task GetEnhancedFields_NullSubAction_ReturnsEmpty()
    {
        SubActionType? subAction = null;

        var result = await SubActionUIFieldEnhancer.GetEnhancedFieldsAsync(subAction, null);

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetEnhancedFields_TimerGroup_NullServiceProvider_ReturnsBaseFields()
    {
        var subAction = new TimerGroupSetEnabledStateType();

        var result = await SubActionUIFieldEnhancer.GetEnhancedFieldsAsync(subAction, null);

        Assert.NotEmpty(result);
    }

    [Fact]
    public async Task GetEnhancedFields_FishingModify_FishMode_EnhancesWithFishTypesAndSettings()
    {
        var services = new ServiceCollection();
        var fishingService = Substitute.For<PenguinTwitchBot.Bot.Commands.Fishing.IFishingService>();
        var shopService = Substitute.For<PenguinTwitchBot.Bot.Commands.Fishing.IFishingShopService>();

        var fish1Id = Guid.CreateVersion7();
        var fish2Id = Guid.CreateVersion7();
        fishingService.GetAllFishTypes().Returns(new List<PenguinTwitchBot.Database.Bot.Models.Fishing.FishType>
        {
            new() { Id = fish1Id, Name = "Salmon", Rarity = PenguinTwitchBot.Database.Bot.Models.Fishing.FishRarity.Common, BaseGold = 10, Enabled = true },
            new() { Id = fish2Id, Name = "Tuna", Rarity = PenguinTwitchBot.Database.Bot.Models.Fishing.FishRarity.Rare, BaseGold = 75, Enabled = true }
        });
        fishingService.GetSettings().Returns(new PenguinTwitchBot.Database.Bot.Models.Fishing.FishingSettings
        {
            RarityUncommonThreshold = 35,
            RarityRareThreshold = 60,
            RarityEpicThreshold = 110,
            RarityLegendaryThreshold = 201,
            RarityMythicalThreshold = 300
        });

        services.AddSingleton(fishingService);
        services.AddSingleton(shopService);
        var provider = services.BuildServiceProvider();

        var subAction = new FishingModifyType
        {
            TargetType = FishingModifyTargetType.Fish,
            TargetFish = fish1Id.ToString()
        };

        var result = await SubActionUIFieldEnhancer.GetEnhancedFieldsAsync(subAction, provider);

        var targetFishField = result.First(f => f.PropertyName == nameof(FishingModifyType.TargetFish));
        Assert.NotNull(targetFishField.SelectOptions);
        Assert.Equal(2, targetFishField.SelectOptions.Count);
        Assert.Contains(targetFishField.SelectOptions, o => o.Id == fish1Id && o.Name.Contains("Salmon"));

        var rarityField = result.First(f => f.PropertyName == nameof(FishingModifyType.RarityMode));
        Assert.NotNull(rarityField.HelperText);
        Assert.Contains("201g", rarityField.HelperText);
    }

    [Fact]
    public async Task GetEnhancedFields_FishingModify_ShopItemMode_EnhancesWithShopItems()
    {
        var services = new ServiceCollection();
        var fishingService = Substitute.For<PenguinTwitchBot.Bot.Commands.Fishing.IFishingService>();
        var shopService = Substitute.For<PenguinTwitchBot.Bot.Commands.Fishing.IFishingShopService>();

        var shopItem1Id = Guid.CreateVersion7();
        var shopItem2Id = Guid.CreateVersion7();
        shopService.GetAllShopItems().Returns(new List<PenguinTwitchBot.Database.Bot.Models.Fishing.FishingShopItem>
        {
            new() { Id = shopItem1Id, Name = "Basic Rod", Cost = 100, Enabled = true },
            new() { Id = shopItem2Id, Name = "Golden Reel", Cost = 500, Enabled = false }
        });

        services.AddSingleton(fishingService);
        services.AddSingleton(shopService);
        var provider = services.BuildServiceProvider();

        var subAction = new FishingModifyType
        {
            TargetType = FishingModifyTargetType.ShopItem,
            TargetShopItem = shopItem1Id.ToString()
        };

        var result = await SubActionUIFieldEnhancer.GetEnhancedFieldsAsync(subAction, provider);

        var targetShopField = result.First(f => f.PropertyName == nameof(FishingModifyType.TargetShopItem));
        Assert.NotNull(targetShopField.SelectOptions);
        Assert.Equal(2, targetShopField.SelectOptions.Count);
        Assert.Contains(targetShopField.SelectOptions, o => o.Id == shopItem1Id && o.Name.Contains("Basic Rod"));
    }

    [Fact]
    public async Task GetEnhancedFields_OpenAiType_WhenCachedModelsAvailable_EnhancesOptions()
    {
        var services = new ServiceCollection();
        var modelService = Substitute.For<PenguinTwitchBot.Bot.Ai.IOpenAiModelService>();
        modelService.CachedModels.Returns(new List<string> { "gpt-5.1", "custom-gpt-test" });
        services.AddSingleton(modelService);
        var provider = services.BuildServiceProvider();

        var subAction = new OpenAiType();
        var result = await SubActionUIFieldEnhancer.GetEnhancedFieldsAsync(subAction, provider);

        var modelField = result.First(f => f.PropertyName == nameof(OpenAiType.Model));
        Assert.NotNull(modelField.Options);
        Assert.Contains("custom-gpt-test", modelField.Options);
    }

    [Fact]
    public async Task GetEnhancedFields_OpenAiType_WhenCachedModelsNull_LeavesDefaultOptionsWithoutCallingApi()
    {
        var services = new ServiceCollection();
        var modelService = Substitute.For<PenguinTwitchBot.Bot.Ai.IOpenAiModelService>();
        modelService.CachedModels.Returns((IReadOnlyList<string>?)null);
        services.AddSingleton(modelService);
        var provider = services.BuildServiceProvider();

        var subAction = new OpenAiType();
        var result = await SubActionUIFieldEnhancer.GetEnhancedFieldsAsync(subAction, provider);

        var modelField = result.First(f => f.PropertyName == nameof(OpenAiType.Model));
        Assert.NotNull(modelField.Options);
        Assert.Contains("gpt-5.1", modelField.Options);
        Assert.Contains("gpt-4o", modelField.Options);
        await modelService.DidNotReceiveWithAnyArgs().GetAvailableTextModelsAsync();
    }
}
