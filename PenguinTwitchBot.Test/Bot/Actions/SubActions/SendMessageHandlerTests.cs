using PenguinTwitchBot.Bot.Actions.SubActions.Handlers;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.TwitchApi.Models.Chat;
using NSubstitute;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Test.Bot.Actions.SubActions
{
    public class SendMessageHandlerTests
    {
        private readonly ITwitchChatBot _chatBot = Substitute.For<ITwitchChatBot>();
        private readonly ITwitchService _twitchService = Substitute.For<ITwitchService>();

        private SendMessageHandler CreateHandler() => new(_chatBot, _twitchService);

        [Fact]
        public async Task UseBot_SendsAsBotWithSourceOnlyFlag()
        {
            _chatBot.SendMessage(Arg.Any<string>(), Arg.Any<bool>()).Returns(new SendChatMessageResult("1", true, null));
            var type = new SendMessageType { Text = "Hello %user%!", UseBot = true, StreamOnly = false };

            await CreateHandler().ExecuteAsync(type, new ConcurrentDictionary<string, string> { ["user"] = "TestUser" });

            await _chatBot.Received(1).SendMessage("Hello TestUser!", false);
            await _twitchService.DidNotReceive().SendMesssageAsStreamer(Arg.Any<string>());
        }

        [Fact]
        public async Task UseBotFalse_SendsAsBroadcaster()
        {
            var type = new SendMessageType { Text = "Test", UseBot = false };

            await CreateHandler().ExecuteAsync(type, new ConcurrentDictionary<string, string>());

            await _chatBot.DidNotReceive().SendMessage(Arg.Any<string>(), Arg.Any<bool>());
            await _twitchService.Received(1).SendMesssageAsStreamer("Test");
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task BotSendFails_FallsBackToBroadcasterOnlyWhenEnabled(bool fallBack)
        {
            _chatBot.SendMessage(Arg.Any<string>(), Arg.Any<bool>()).Returns(new SendChatMessageResult("1", false, new SendChatMessageDropReason("msg_rejected", "Rejected")));
            var type = new SendMessageType { Text = "Hi", UseBot = true, FallBack = fallBack };

            await CreateHandler().ExecuteAsync(type, new ConcurrentDictionary<string, string>());

            await _twitchService.Received(fallBack ? 1 : 0).SendMesssageAsStreamer("Hi");
        }

        [Fact]
        public async Task BotUnavailable_FallsBackToBroadcaster()
        {
            _chatBot.SendMessage(Arg.Any<string>(), Arg.Any<bool>()).Returns((SendChatMessageResult?)null);
            var type = new SendMessageType { Text = "Hi", UseBot = true, FallBack = true };

            await CreateHandler().ExecuteAsync(type, new ConcurrentDictionary<string, string>());

            await _twitchService.Received(1).SendMesssageAsStreamer("Hi");
        }

        [Fact]
        public async Task WrongType_ReturnsFailure()
        {
            var result = await CreateHandler().ExecuteAsync(new CurrentTimeType(), new ConcurrentDictionary<string, string>());

            Assert.True(result.IsFailure);
            Assert.Contains("is not of SendMessageType class", result.Message);
        }
    }
}
