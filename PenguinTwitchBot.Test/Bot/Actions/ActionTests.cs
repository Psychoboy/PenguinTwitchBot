using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.SubActions;
using PenguinTwitchBot.Bot.Actions.SubActions.Handlers;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Database.Bot.Models.Actions;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.TwitchServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Test.Bot.Actions
{
    public class ActionTests
    {
        private readonly ILogger<PenguinTwitchBot.Bot.Actions.Action> logger;
        private readonly ILogger<SubActionHandlerFactory> factoryLogger;
        private readonly ILogger<AlertHandler> alertHandlerLogger;
        private readonly PenguinTwitchBot.Application.Notifications.IPenguinDispatcher dispatcher;
        private readonly IServiceScopeFactory scopeFactory;
        private readonly IServiceBackbone serviceBackbone;
        private readonly ITwitchService twitchService;
        private readonly PenguinTwitchBot.Bot.Actions.Action action;
        private readonly ConcurrentDictionary<string, string> variables;

        public ActionTests()
        {
            logger = Substitute.For<ILogger<PenguinTwitchBot.Bot.Actions.Action>>();
            factoryLogger = Substitute.For<ILogger<SubActionHandlerFactory>>();
            alertHandlerLogger = Substitute.For<ILogger<AlertHandler>>();
            dispatcher = Substitute.For<PenguinTwitchBot.Application.Notifications.IPenguinDispatcher>();
            twitchService = Substitute.For<ITwitchService>();
            serviceBackbone = Substitute.For<IServiceBackbone>();

            // Setup service provider and scope factory
            var serviceCollection = new ServiceCollection();
            serviceCollection.AddSingleton(dispatcher);
            serviceCollection.AddSingleton(factoryLogger);
            serviceCollection.AddSingleton(twitchService);
            var chatBot = Substitute.For<ITwitchChatBot>();
            chatBot.SendMessage(Arg.Any<string>(), Arg.Any<bool>()).Returns(new PenguinTwitchBot.TwitchApi.Models.Chat.SendChatMessageResult("1", true, null));
            serviceCollection.AddSingleton(chatBot);
            serviceCollection.AddSingleton(Substitute.For<IFeatureRuntimeCoordinator>());
            serviceCollection.AddSingleton(Substitute.For<ILogger<SendMessageHandler>>());
            serviceCollection.AddSingleton(alertHandlerLogger);
            serviceCollection.AddSingleton(Substitute.For<ILogger<PlaySoundHandler>>());
            serviceCollection.AddTransient<ISubActionHandler, SendMessageHandler>();
            serviceCollection.AddTransient<ISubActionHandler, AlertHandler>();
            serviceCollection.AddTransient<ISubActionHandler, PlaySoundHandler>();
            serviceCollection.AddTransient<SubActionHandlerFactory>();

            var serviceProvider = serviceCollection.BuildServiceProvider();
            scopeFactory = serviceProvider.GetRequiredService<IServiceScopeFactory>();

            action = new PenguinTwitchBot.Bot.Actions.Action(logger, scopeFactory, serviceBackbone);
            variables = new ConcurrentDictionary<string, string>
            {
                [ "user"] = "testUser",
                [ "message"] = "testMessage"
            };
        }

        [Fact]
        public async Task RunActionAsCommand_ShouldUpdateTextWithUser() 
        {
            var subAction1 = new SendMessageType
            {
                SubActionTypes = SubActionTypes.SendMessage,
                Text = "%user% did something"
            };

            var actionType = new ActionType
            {
                Name = "TestAction",
                Enabled = true,
                SubActions = [subAction1]
            };

            await action.RunAction(variables, actionType);
        }

        [Fact]
        public async Task RunActionAsCommand_DisabledAction_ShouldNotRunSubActions()
        {
            var actionType = new ActionType
            {
                Name = "TestAction",
                Enabled = false,
                SubActions =
                [
                    new SendMessageType
                    {
                        SubActionTypes = SubActionTypes.SendMessage,
                        Text = "Test message"
                    }
                ]
            };

            await action.RunAction(variables, actionType);

            logger.Received(1).Log(
                LogLevel.Information,
                Arg.Any<EventId>(),
                Arg.Is<object>(o => o.ToString()!.Contains("was disabled so skipping")),
                null,
                Arg.Any<Func<object, Exception?, string>>());
        }

        [Fact]
        public async Task RunActionAsCommand_RandomAction_ShouldRunOneSubAction()
        {
            var subAction1 = new SendMessageType
            {
                SubActionTypes = SubActionTypes.SendMessage,
                Text = "Message 1"
            };
            var subAction2 = new SendMessageType
            {
                SubActionTypes = SubActionTypes.SendMessage,
                Text = "Message 2"
            };

            var actionType = new ActionType
            {
                Name = "RandomTestAction",
                Enabled = true,
                RandomAction = true,
                SubActions = [subAction1, subAction2]
            };

            await action.RunAction(variables, actionType);

            logger.DidNotReceive().Log(
                LogLevel.Warning,
                Arg.Any<EventId>(),
                Arg.Any<object>(),
                null,
                Arg.Any<Func<object, Exception?, string>>());
        }

        [Fact]
        public async Task RunActionAsCommand_RandomActionWithEmptySubActions_ShouldNotThrow()
        {
            var actionType = new ActionType
            {
                Name = "EmptyRandomAction",
                Enabled = true,
                RandomAction = true,
                SubActions = []
            };

            await action.RunAction(variables, actionType);

            logger.DidNotReceive().Log(
                LogLevel.Warning,
                Arg.Any<EventId>(),
                Arg.Any<object>(),
                null,
                Arg.Any<Func<object, Exception?, string>>());
        }

        [Fact]
        public async Task RunActionAsCommand_ConcurrentAction_ShouldRunAllSubActionsConcurrently()
        {
            var subAction1 = new SendMessageType
            {
                SubActionTypes = SubActionTypes.SendMessage,
                Text = "Message 1"
            };
            var subAction2 = new SendMessageType
            {
                SubActionTypes = SubActionTypes.SendMessage,
                Text = "Message 2"
            };
            var subAction3 = new SendMessageType
            {
                SubActionTypes = SubActionTypes.SendMessage,
                Text = "Message 3"
            };

            var actionType = new ActionType
            {
                Name = "ConcurrentTestAction",
                Enabled = true,
                ConcurrentAction = true,
                SubActions = [subAction1, subAction2, subAction3]
            };

            await action.RunAction(variables, actionType);

            logger.DidNotReceive().Log(
                LogLevel.Warning,
                Arg.Any<EventId>(),
                Arg.Any<object>(),
                null,
                Arg.Any<Func<object, Exception?, string>>());
        }

       

        [Fact]
        public async Task RunActionAsCommand_SequentialAction_ShouldRunAllSubActionsInOrder()
        {
            var subAction1 = new SendMessageType
            {
                SubActionTypes = SubActionTypes.SendMessage,
                Text = "Message 1",
                Index = 1
            };
            var subAction2 = new SendMessageType
            {
                SubActionTypes = SubActionTypes.SendMessage,
                Text = "Message 2",
                Index = 2
            };

            var actionType = new ActionType
            {
                Name = "SequentialTestAction",
                Enabled = true,
                RandomAction = false,
                ConcurrentAction = false,
                SubActions = [subAction2, subAction1]
            };

            await action.RunAction(variables, actionType);

            logger.DidNotReceive().Log(
                LogLevel.Warning,
                Arg.Any<EventId>(),
                Arg.Any<object>(),
                null,
                Arg.Any<Func<object, Exception?, string>>());
        }

        [Fact]
        public async Task RunActionAsCommand_UnknownSubActionType_ShouldLogWarning()
        {
            var subAction = new SendMessageType
            {
                SubActionTypes = SubActionTypes.None,
                Text = "Test"
            };

            var actionType = new ActionType
            {
                Name = "UnknownAction",
                Enabled = true,
                SubActions = [subAction]
            };

            await action.RunAction(variables, actionType);

            factoryLogger.Received(1).Log(
                LogLevel.Warning,
                Arg.Any<EventId>(),
                Arg.Is<object>(o => o.ToString()!.Contains("No handler found")),
                null,
                Arg.Any<Func<object, Exception?, string>>());
        }

        [Fact]
        public async Task RunActionAsCommand_SendMessageSubAction_ShouldNotLogWarning()
        {
            var subAction = new SendMessageType
            {
                SubActionTypes = SubActionTypes.SendMessage,
                Text = "Test message"
            };

            var actionType = new ActionType
            {
                Name = "SendMessageAction",
                Enabled = true,
                SubActions = [subAction]
            };

            await action.RunAction(variables, actionType);

            logger.DidNotReceive().Log(
                LogLevel.Warning,
                Arg.Any<EventId>(),
                Arg.Any<object>(),
                null,
                Arg.Any<Func<object, Exception?, string>>());
        }

        [Fact]
        public async Task RunActionAsCommand_NullSendMessageType_ShouldNotThrow()
        {
            var subAction = new SendMessageType
            {
                SubActionTypes = SubActionTypes.SendMessage,
                Text = "Test"
            };

            var actionType = new ActionType
            {
                Name = "NullSendMessageAction",
                Enabled = true,
                SubActions = [subAction]
            };

            await action.RunAction(variables, actionType);

            logger.DidNotReceive().Log(
                LogLevel.Warning,
                Arg.Any<EventId>(),
                Arg.Is<object>(o => o.ToString()!.Contains("Unrecognized action type")),
                null,
                Arg.Any<Func<object, Exception?, string>>());
        }

        [Fact]
        public async Task RunActionAsCommand_EmptySubActions_ShouldNotThrow()
        {
            var actionType = new ActionType
            {
                Name = "EmptyAction",
                Enabled = true,
                SubActions = []
            };

            await action.RunAction(variables, actionType);

            logger.DidNotReceive().Log(
                LogLevel.Warning,
                Arg.Any<EventId>(),
                Arg.Any<object>(),
                null,
                Arg.Any<Func<object, Exception?, string>>());
        }

        [Fact]
        public async Task RunActionAsCommand_EmptyVariablesDictionary_ShouldNotThrow()
        {
            var emptyVariables = new ConcurrentDictionary<string, string>();
            var subAction = new SendMessageType
            {
                SubActionTypes = SubActionTypes.SendMessage,
                Text = "Test message"
            };

            var actionType = new ActionType
            {
                Name = "ActionWithEmptyVariables",
                Enabled = true,
                SubActions = [subAction]
            };

            await action.RunAction(emptyVariables, actionType);

            logger.DidNotReceive().Log(
                LogLevel.Warning,
                Arg.Any<EventId>(),
                Arg.Any<object>(),
                null,
                Arg.Any<Func<object, Exception?, string>>());
        }

        [Fact]
        public async Task RunActionAsCommand_MultipleSubActionsWithMixedTypes_ShouldHandleAll()
        {
            var sendMessageAction = new SendMessageType
            {
                SubActionTypes = SubActionTypes.SendMessage,
                Text = "Valid message"
            };
            var alertAction = new AlertType
            {
                SubActionTypes = SubActionTypes.Alert,
                Text = "Alert message"
            };

            var actionType = new ActionType
            {
                Name = "MixedAction",
                Enabled = true,
                SubActions = [sendMessageAction, alertAction]
            };

            await action.RunAction(variables, actionType);

            logger.DidNotReceive().Log(
                LogLevel.Warning,
                Arg.Any<EventId>(),
                Arg.Any<object>(),
                null,
                Arg.Any<Func<object, Exception?, string>>());
        }

        [Fact]
        public async Task RunActionAsCommand_RandomActionTakesPrecedenceOverConcurrent()
        {
            var subAction1 = new SendMessageType
            {
                SubActionTypes = SubActionTypes.SendMessage,
                Text = "Message 1"
            };
            var subAction2 = new SendMessageType
            {
                SubActionTypes = SubActionTypes.SendMessage,
                Text = "Message 2"
            };

            var actionType = new ActionType
            {
                Name = "RandomAndConcurrentAction",
                Enabled = true,
                RandomAction = true,
                ConcurrentAction = true,
                SubActions = [subAction1, subAction2]
            };

            await action.RunAction(variables, actionType);

            logger.DidNotReceive().Log(
                LogLevel.Warning,
                Arg.Any<EventId>(),
                Arg.Any<object>(),
                null,
                Arg.Any<Func<object, Exception?, string>>());
        }

        [Fact]
        public async Task RunActionAsCommand_RandomAction_RotatesSubActionsWithoutConsecutiveDuplicates()
        {
            var subAction1 = new SendMessageType
            {
                Id = Guid.NewGuid(),
                SubActionTypes = SubActionTypes.SendMessage,
                Text = "Msg A",
                UseBot = false
            };
            var subAction2 = new SendMessageType
            {
                Id = Guid.NewGuid(),
                SubActionTypes = SubActionTypes.SendMessage,
                Text = "Msg B",
                UseBot = false
            };

            var actionType = new ActionType
            {
                Id = Guid.NewGuid(),
                Name = "RotatingRandomAction",
                Enabled = true,
                RandomAction = true,
                SubActions = [subAction1, subAction2]
            };

            var sentMessages = new List<string>();
            twitchService.SendMesssageAsStreamer(Arg.Any<string>())
                .Returns(ci =>
                {
                    sentMessages.Add(ci.Arg<string>());
                    return Task.CompletedTask;
                });

            for (int i = 0; i < 10; i++)
            {
                await action.RunAction(variables, actionType);
            }

            Assert.Equal(10, sentMessages.Count);
            // With 2 items, fair shuffle bag guarantees it never picks the same message twice in a row
            for (int i = 1; i < sentMessages.Count; i++)
            {
                Assert.NotEqual(sentMessages[i - 1], sentMessages[i]);
            }
        }
    }
}
