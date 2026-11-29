using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using PenguinTwitchBot.Application.Notifications;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.SubActions;
using PenguinTwitchBot.Bot.Actions.SubActions.Handlers;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.TwitchApi.EventSub;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using BotAction = PenguinTwitchBot.Bot.Actions.Action;

namespace PenguinTwitchBot.Test.Bot.Actions;

public class ActionResultPipelineTests
{
    private sealed class SetVarTestHandler(
        Func<SubActionType, ConcurrentDictionary<string, string>, ActionExecutionContext?, int, Task<SubActionResult>> execute) : ISubActionHandler
    {
        public SubActionTypes SupportedType => SubActionTypes.SetVariable;

        public Task<SubActionResult> ExecuteAsync(
            SubActionType subAction,
            ConcurrentDictionary<string, string> variables,
            ActionExecutionContext? context,
            int subActionIndex) => execute(subAction, variables, context, subActionIndex);
    }

    private sealed class SendMsgTestHandler(
        Func<SubActionType, ConcurrentDictionary<string, string>, ActionExecutionContext?, int, Task<SubActionResult>> execute) : ISubActionHandler
    {
        public SubActionTypes SupportedType => SubActionTypes.SendMessage;

        public Task<SubActionResult> ExecuteAsync(
            SubActionType subAction,
            ConcurrentDictionary<string, string> variables,
            ActionExecutionContext? context,
            int subActionIndex) => execute(subAction, variables, context, subActionIndex);
    }

    private sealed class TestCommandService(
        IServiceBackbone backbone,
        ICommandHandler commandHandler,
        IPenguinDispatcher dispatcher,
        Func<CommandEventArgs, CommandResult> handler) : BaseCommandService(backbone, commandHandler, "TestModule", dispatcher)
    {
        public int Invocations { get; private set; }

        public override Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            Invocations++;
            return Task.FromResult(handler(e));
        }

        public override Task Register() => Task.CompletedTask;
    }

    private static (BotAction ActionService, ServiceProvider Provider) BuildActionPipeline(params ISubActionHandler[] handlers)
    {
        var services = new ServiceCollection();
        var featureCoordinator = Substitute.For<IFeatureRuntimeCoordinator>();
        featureCoordinator.IsEnabled(Arg.Any<string>()).Returns(true);

        services.AddSingleton(Substitute.For<ILogger<SubActionHandlerFactory>>());
        services.AddSingleton(Substitute.For<ILogger<LogicIfElseHandler>>());
        services.AddSingleton(Substitute.For<ILogger<BotAction>>());
        services.AddSingleton(featureCoordinator);

        foreach (var h in handlers)
        {
            services.AddSingleton<ISubActionHandler>(h);
            services.AddSingleton(h.GetType(), h);
        }

        services.AddScoped<SubActionHandlerFactory>();

        var provider = services.BuildServiceProvider();
        var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();
        var actionService = new BotAction(
            provider.GetRequiredService<ILogger<BotAction>>(),
            scopeFactory,
            Substitute.For<IServiceBackbone>());

        return (actionService, provider);
    }

    [Fact]
    public async Task RunAction_WhenBreakEncountered_StopsSubsequentSubActionsAndCompletesAction()
    {
        var executed = new List<string>();
        var firstHandler = new SetVarTestHandler((_, _, _, _) =>
        {
            executed.Add("first");
            return Task.FromResult(SubActionResult.Completed());
        });
        var secondHandler = new SendMsgTestHandler((_, _, _, _) =>
        {
            executed.Add("after-break");
            return Task.FromResult(SubActionResult.Completed());
        });

        var (actionService, provider) = BuildActionPipeline(firstHandler, new BreakHandler(), secondHandler);
        using var _ = provider;

        var action = new ActionType
        {
            Name = "BreakTest",
            Enabled = true,
            SubActions =
            [
                new SetVariableType { Enabled = true, Index = 0 },
                new BreakType { Enabled = true, Index = 1 },
                new SendMessageType { Enabled = true, Index = 2 }
            ]
        };

        var result = await actionService.RunAction(new ConcurrentDictionary<string, string>(), action);

        Assert.True(result.IsCompleted);
        Assert.Equal(["first"], executed);
    }

    [Fact]
    public async Task RunAction_WhenBreakInsideLogicIfElse_UnwindsBranchAndOuterAction()
    {
        var executed = new List<string>();
        var services = new ServiceCollection();
        var featureCoordinator = Substitute.For<IFeatureRuntimeCoordinator>();
        featureCoordinator.IsEnabled(Arg.Any<string>()).Returns(true);

        var setVarHandler = new SetVarTestHandler((_, _, _, _) =>
        {
            executed.Add("branch-before-break");
            return Task.FromResult(SubActionResult.Completed());
        });
        var sendMsgHandler = new SendMsgTestHandler((_, _, _, _) =>
        {
            executed.Add("should-not-run");
            return Task.FromResult(SubActionResult.Completed());
        });

        services.AddSingleton(Substitute.For<ILogger<SubActionHandlerFactory>>());
        services.AddSingleton(Substitute.For<ILogger<LogicIfElseHandler>>());
        services.AddSingleton(Substitute.For<ILogger<BotAction>>());
        services.AddSingleton(featureCoordinator);
        services.AddSingleton<ISubActionHandler>(setVarHandler);
        services.AddSingleton<ISubActionHandler>(sendMsgHandler);
        services.AddSingleton<ISubActionHandler, BreakHandler>();
        services.AddSingleton<BreakHandler>();
        services.AddSingleton<ISubActionHandler, LogicIfElseHandler>();
        services.AddSingleton<LogicIfElseHandler>();
        services.AddScoped<SubActionHandlerFactory>();

        using var provider = services.BuildServiceProvider();
        var actionService = new BotAction(
            provider.GetRequiredService<ILogger<BotAction>>(),
            provider.GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<IServiceBackbone>());

        var action = new ActionType
        {
            Name = "NestedBreakTest",
            Enabled = true,
            SubActions =
            [
                new LogicIfElseType
                {
                    Enabled = true,
                    Index = 0,
                    LeftValue = "10",
                    RightValue = "5",
                    Operator = ComparisonOperator.GreaterThan,
                    TrueSubActions =
                    [
                        new SetVariableType { Enabled = true, Index = 0 },
                        new BreakType { Enabled = true, Index = 1 },
                        new SendMessageType { Enabled = true, Index = 2 }
                    ],
                    FalseSubActions = []
                },
                new SendMessageType { Enabled = true, Index = 1 }
            ]
        };

        var result = await actionService.RunAction(new ConcurrentDictionary<string, string>(), action);

        Assert.True(result.IsCompleted);
        Assert.Equal(["branch-before-break"], executed);
    }

    [Fact]
    public async Task RunAction_WhenUserFacingFailureInsideLogicIfElse_PropagatesFailureAndStopsAction()
    {
        var executedAfter = false;
        var services = new ServiceCollection();
        var featureCoordinator = Substitute.For<IFeatureRuntimeCoordinator>();
        featureCoordinator.IsEnabled(Arg.Any<string>()).Returns(true);

        var failingHandler = new SetVarTestHandler((sa, _, _, _) =>
            Task.FromResult(SubActionResult.UserFacingFailure(sa, "Not enough points")));
        var afterHandler = new SendMsgTestHandler((_, _, _, _) =>
        {
            executedAfter = true;
            return Task.FromResult(SubActionResult.Completed());
        });

        services.AddSingleton(Substitute.For<ILogger<SubActionHandlerFactory>>());
        services.AddSingleton(Substitute.For<ILogger<LogicIfElseHandler>>());
        services.AddSingleton(Substitute.For<ILogger<BotAction>>());
        services.AddSingleton(featureCoordinator);
        services.AddSingleton<ISubActionHandler>(failingHandler);
        services.AddSingleton<ISubActionHandler>(afterHandler);
        services.AddSingleton<ISubActionHandler, LogicIfElseHandler>();
        services.AddSingleton<LogicIfElseHandler>();
        services.AddScoped<SubActionHandlerFactory>();

        using var provider = services.BuildServiceProvider();
        var actionService = new BotAction(
            provider.GetRequiredService<ILogger<BotAction>>(),
            provider.GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<IServiceBackbone>());

        var action = new ActionType
        {
            Name = "NestedUserFacingFailureTest",
            Enabled = true,
            SubActions =
            [
                new LogicIfElseType
                {
                    Enabled = true,
                    Index = 0,
                    LeftValue = "a",
                    RightValue = "a",
                    Operator = ComparisonOperator.Equals,
                    TrueSubActions = [new SetVariableType { Enabled = true, Index = 0 }],
                    FalseSubActions = []
                },
                new SendMessageType { Enabled = true, Index = 1 }
            ]
        };

        var result = await actionService.RunAction(new ConcurrentDictionary<string, string>(), action);

        Assert.Equal(SubActionOutcome.UserFacingFailure, result.Outcome);
        Assert.Equal("Not enough points", result.Message);
        Assert.False(executedAfter);
    }

    [Fact]
    public void AggregateConcurrentResults_EnforcesDeterministicPrecedence()
    {
        var userFacing = SubActionResult.UserFacingFailure(null, "user error");
        var failure = SubActionResult.Failure(null, "internal error");
        var brk = SubActionResult.Break("break");
        var ok = SubActionResult.Completed();

        Assert.Equal(SubActionOutcome.UserFacingFailure, BotAction.AggregateConcurrentResults([ok, brk, failure, userFacing]).Outcome);
        Assert.Equal(SubActionOutcome.Failure, BotAction.AggregateConcurrentResults([ok, brk, failure]).Outcome);
        Assert.Equal(SubActionOutcome.Break, BotAction.AggregateConcurrentResults([ok, brk]).Outcome);
        Assert.Equal(SubActionOutcome.Completed, BotAction.AggregateConcurrentResults([ok, ok]).Outcome);
    }

    [Fact]
    public async Task BaseCommandService_WhisperCommandEventAdapter_InvokesOnCommandCleanly()
    {
        var backbone = Substitute.For<IServiceBackbone>();
        var commandHandler = Substitute.For<ICommandHandler>();
        var dispatcher = Substitute.For<IPenguinDispatcher>();
        AsyncEventHandler<CommandEventArgs>? subscribedHandler = null;
        backbone.When(b => b.CommandEvent += Arg.Any<AsyncEventHandler<CommandEventArgs>>())
            .Do(ci => subscribedHandler = ci.Arg<AsyncEventHandler<CommandEventArgs>>());

        var service = new TestCommandService(backbone, commandHandler, dispatcher, _ => CommandResult.SkipCooldown("test"));

        Assert.NotNull(subscribedHandler);
        await subscribedHandler!(this, new CommandEventArgs { Command = "entries", Name = "viewer" });

        Assert.Equal(1, service.Invocations);
    }

    [Fact]
    public void DefaultResultStructs_AreSafeAndConsistent()
    {
        CommandResult defaultCmd = default;
        Assert.Equal(CommandOutcome.NoOp, defaultCmd.Outcome);
        Assert.False(defaultCmd.IsSuccess);
        Assert.False(defaultCmd.ShouldApplyCooldown);

        SubActionResult defaultSub = default;
        Assert.NotNull(defaultSub.Args);
        Assert.Empty(defaultSub.Args);

        Result<string> defaultGeneric = default;
        var converted = defaultGeneric.ToResult();
        Assert.True(converted.IsFailure);
        Assert.NotNull(converted.Error);
    }
}
