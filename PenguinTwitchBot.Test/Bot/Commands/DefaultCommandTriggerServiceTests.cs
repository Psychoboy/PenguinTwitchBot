using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Bot.Actions.Triggers;
using PenguinTwitchBot.Bot.Actions.Variables.Triggers;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Test.Helpers;

namespace PenguinTwitchBot.Test.Bot.Commands;

public abstract class DefaultCommandTriggerServiceTestBase : IDisposable
{
    protected readonly SqliteConnection _connection;
    protected readonly ApplicationDbContext _context;
    protected readonly IAction _actionService;
    protected readonly IFeatureRuntimeCoordinator _featureRuntimeCoordinator;
    protected readonly IServiceProvider _serviceProvider;

    protected DefaultCommandTriggerServiceTestBase()
    {
        _connection = SqliteTestDatabase.CreateConnection();

        var dbOptions = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new ApplicationDbContext(dbOptions);

        _actionService = Substitute.For<IAction>();
        _featureRuntimeCoordinator = Substitute.For<IFeatureRuntimeCoordinator>();
        _featureRuntimeCoordinator.GetFeatures().Returns([
            new RuntimeFeatureState(
                FeatureKeys.WheeledGame,
                "Wheeled Game",
                "WheelService",
                false,
                false,
                false,
                "Wheel feature")
        ]);

        var services = new ServiceCollection();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddSingleton(_actionService);
        services.AddSingleton(_featureRuntimeCoordinator);

        _serviceProvider = services.BuildServiceProvider();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
        (_serviceProvider as IDisposable)?.Dispose();
        GC.SuppressFinalize(this);
    }
}

public sealed class DefaultCommandTriggerServiceTests : DefaultCommandTriggerServiceTestBase
{
    [Fact]
    public async Task TriggerDefaultCommandEventAsync_ExecutesWizardStyleNestedTrigger()
    {
        var defaultCommand = new DefaultCommand { CommandName = "plinko", CustomCommandName = "plinko", ModuleName = "DropGames" };
        _context.DefaultCommands.Add(defaultCommand);
        await _context.SaveChangesAsync();
        var action = new ActionType
        {
            Name = "Plinko Bounce Plinko - Win", Enabled = true, QueueName = "Default",
            Triggers =
            [
                new()
                {
                    Name = "Plinko Bounce Plinko - Win", Type = TriggerTypes.DefaultCommand, Enabled = true,
                    DefaultCommandId = defaultCommand.Id,
                    Configuration = JsonSerializer.Serialize(new DefaultCommandTriggerConfiguration
                    {
                        DefaultCommandName = "plinko", EventType = DefaultCommandEventTypes.PlinkoWin
                    })
                }
            ]
        };
        using (var scope = _serviceProvider.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Actions.CreateActionAsync(action);

        var service = new DefaultCommandTriggerService(
            _serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<ILogger<DefaultCommandTriggerService>>(), _featureRuntimeCoordinator);
        await service.TriggerDefaultCommandEventAsync("plinko", DefaultCommandEventTypes.PlinkoWin,
            new CommandEventArgs { Command = "plinko", DisplayName = "Pilot", Name = "pilot" });

        await _actionService.Received(1).EnqueueAction(Arg.Any<System.Collections.Concurrent.ConcurrentDictionary<string, string>>(),
            Arg.Is<ActionType>(queued => queued.Id == action.Id));
    }

    [Fact]
    public void DefaultCommandNames_UseCatalogLabelsAcrossAllBuiltInCategories()
    {
        foreach (var item in TriggerCatalog.AllTriggers.Where(item => item.Type == TriggerTypes.DefaultCommand))
        {
            Assert.Equal(item.DisplayName, TriggerCatalog.GetDefaultCommandTriggerName(item.DefaultCommandName!, item.DefaultCommandEventType!));
            var trigger = new TriggerType
            {
                Type = item.Type,
                Name = $"{item.DefaultCommandName}_{item.DefaultCommandEventType!.Split('.').Last()}",
                Configuration = JsonSerializer.Serialize(new DefaultCommandTriggerConfiguration
                {
                    DefaultCommandName = item.DefaultCommandName!, EventType = item.DefaultCommandEventType!
                })
            };
            Assert.Equal(item.DisplayName, TriggerCatalog.GetDefaultCommandTriggerDisplayName(trigger));
        }
    }

    [Fact]
    public async Task TriggerDefaultCommandEventAsync_DoesNotExecuteActions_WhenFeatureDisabled()
    {
        var defaultCommand = new DefaultCommand
        {
            CommandName = "spinwheel",
            CustomCommandName = "spinwheel",
            ModuleName = "WheelService"
        };

        _context.DefaultCommands.Add(defaultCommand);

        var action = new ActionType
        {
            Name = "Wheel Action",
            Enabled = true
        };
        _context.Actions.Add(action);

        await _context.SaveChangesAsync();

        _context.Triggers.Add(new TriggerType
        {
            Name = "Wheel Spin Result",
            Type = TriggerTypes.DefaultCommand,
            Enabled = true,
            Configuration = JsonSerializer.Serialize(new DefaultCommandTriggerConfiguration
            {
                DefaultCommandName = "spinwheel",
                EventType = DefaultCommandEventTypes.WheelSpinResult
            }),
            ActionId = action.Id,
            DefaultCommandId = defaultCommand.Id
        });

        await _context.SaveChangesAsync();

        var service = new DefaultCommandTriggerService(
            _serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<ILogger<DefaultCommandTriggerService>>(),
            _featureRuntimeCoordinator);

        await service.TriggerDefaultCommandEventAsync(
            "spinwheel",
            DefaultCommandEventTypes.WheelSpinResult,
            new CommandEventArgs
            {
                Command = "spinwheel",
                DisplayName = "TestUser",
                Name = "testuser"
            },
            new Dictionary<string, string>
            {
                ["WinningLabel"] = "Prize"
            });

        await _actionService.DidNotReceiveWithAnyArgs().EnqueueAction(default!, default!);
    }

    [Fact]
    public async Task TriggerDefaultCommandEventAsync_RacingPlacementFilter_ExecutesOnlyForMatchingPlacement()
    {
        var raceCommand = new DefaultCommand
        {
            CommandName = "race",
            CustomCommandName = "race",
            ModuleName = "Racing"
        };
        _context.DefaultCommands.Add(raceCommand);

        var firstPlaceAction = new ActionType { Name = "First Place Action", Enabled = true };
        _context.Actions.Add(firstPlaceAction);
        await _context.SaveChangesAsync();

        _context.Triggers.Add(new TriggerType
        {
            Name = "Racing 1st Place",
            Type = TriggerTypes.DefaultCommand,
            Enabled = true,
            Configuration = JsonSerializer.Serialize(new DefaultCommandTriggerConfiguration
            {
                DefaultCommandName = "race",
                EventType = DefaultCommandEventTypes.RacingEnd,
                Placements = [1]
            }),
            ActionId = firstPlaceAction.Id,
            DefaultCommandId = raceCommand.Id
        });
        await _context.SaveChangesAsync();

        var service = new DefaultCommandTriggerService(
            _serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<ILogger<DefaultCommandTriggerService>>(),
            _featureRuntimeCoordinator);

        var eventArgs = new CommandEventArgs { Command = "race", DisplayName = "Winner", Name = "winner" };

        // Test 2nd place - should NOT fire
        await service.TriggerDefaultCommandEventAsync("race", DefaultCommandEventTypes.RacingEnd, eventArgs, new Dictionary<string, string>
        {
            ["Placement"] = "2",
            ["RacingMode"] = "GrandPrix"
        });
        await _actionService.DidNotReceiveWithAnyArgs().EnqueueAction(default!, default!);

        // Test 1st place - SHOULD fire
        await service.TriggerDefaultCommandEventAsync("race", DefaultCommandEventTypes.RacingEnd, eventArgs, new Dictionary<string, string>
        {
            ["Placement"] = "1",
            ["RacingMode"] = "GrandPrix"
        });
        await _actionService.Received(1).EnqueueAction(
            Arg.Is<System.Collections.Concurrent.ConcurrentDictionary<string, string>>(dict => dict["Placement"] == "1"),
            Arg.Is<ActionType>(a => a.Id == firstPlaceAction.Id));
    }

    [Fact]
    public void DefaultCommandTriggerConfiguration_MatchesVariables_ValidatesAllRacingFilters()
    {
        var config = new DefaultCommandTriggerConfiguration
        {
            DefaultCommandName = "race",
            EventType = DefaultCommandEventTypes.RacingEnd,
            Placements = [1, 2, 3],
            RacingGameModes = ["DestructionDerby"],
            RacingOutcomeFilter = "Survived",
            MinKnockouts = 2
        };

        // Complete match
        var matchingVars = new Dictionary<string, string>
        {
            ["Placement"] = "1",
            ["RacingMode"] = "DestructionDerby",
            ["IsTotaled"] = "False",
            ["KnockoutCount"] = "3"
        };
        Assert.True(config.MatchesVariables(matchingVars));

        // Wrong placement
        var wrongPlace = new Dictionary<string, string>(matchingVars) { ["Placement"] = "4" };
        Assert.False(config.MatchesVariables(wrongPlace));

        // Wrong game mode
        var wrongMode = new Dictionary<string, string>(matchingVars) { ["RacingMode"] = "GrandPrix" };
        Assert.False(config.MatchesVariables(wrongMode));

        // Totaled when requiring Survived
        var totaled = new Dictionary<string, string>(matchingVars) { ["IsTotaled"] = "True" };
        Assert.False(config.MatchesVariables(totaled));

        // Not enough knockouts
        var lowKOs = new Dictionary<string, string>(matchingVars) { ["KnockoutCount"] = "1" };
        Assert.False(config.MatchesVariables(lowKOs));
    }

    [Fact]
    public void DefaultCommandTriggerConfiguration_MatchesVariables_FiltersGolfHoleInOne()
    {
        var config = new DefaultCommandTriggerConfiguration
        {
            DefaultCommandName = "golf",
            EventType = DefaultCommandEventTypes.GolfWin,
            GolfHoleInOneFilter = "HoleInOne"
        };

        Assert.True(config.MatchesVariables(new Dictionary<string, string> { ["IsHoleInOne"] = "true" }));
        Assert.False(config.MatchesVariables(new Dictionary<string, string> { ["IsHoleInOne"] = "false" }));
        Assert.False(config.MatchesVariables(new Dictionary<string, string>()));

        config.GolfHoleInOneFilter = "NotHoleInOne";
        Assert.True(config.MatchesVariables(new Dictionary<string, string> { ["IsHoleInOne"] = "false" }));
        Assert.False(config.MatchesVariables(new Dictionary<string, string> { ["IsHoleInOne"] = "true" }));

        config.GolfHoleInOneFilter = "Any";
        Assert.True(config.MatchesVariables(new Dictionary<string, string>()));
    }
}
