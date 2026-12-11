using PenguinTwitchBot.Bot.Actions.SubActions.Handlers;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.TwitchApi.Models.Chat;
using NSubstitute;
using System.Collections.Concurrent;
using System.Text.Json;

namespace PenguinTwitchBot.Test.Bot.Actions.SubActions
{
    public class ReplyToMessageHandlerTests
    {
        private readonly ITwitchChatBot _chatBot = Substitute.For<ITwitchChatBot>();
        private readonly ITwitchService _twitchService = Substitute.For<ITwitchService>();

        private ReplyToMessageHandler CreateHandler() => new(_chatBot, _twitchService);

        private static ConcurrentDictionary<string, string> WithOriginalMessage() => new()
        {
            ["OriginalEventArgs"] = JsonSerializer.Serialize(new ChatMessageEventArgs { Name = "testuser", MessageId = "msg123", Message = "hello" })
        };

        [Fact]
        public async Task WithOriginalMessage_RepliesToMessage()
        {
            _chatBot.ReplyToMessage(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>()).Returns(true);

            await CreateHandler().ExecuteAsync(new ReplyToMessageType { Text = "hi there", StreamOnly = false }, WithOriginalMessage());

            await _chatBot.Received(1).ReplyToMessage("testuser", "msg123", "hi there", false);
            await _twitchService.DidNotReceive().SendMesssageAsStreamer(Arg.Any<string>());
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task ReplyFails_FallsBackToBroadcasterMentionOnlyWhenEnabled(bool fallBack)
        {
            _chatBot.ReplyToMessage(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>()).Returns(false);

            await CreateHandler().ExecuteAsync(new ReplyToMessageType { Text = "hi there", FallBack = fallBack }, WithOriginalMessage());

            await _twitchService.Received(fallBack ? 1 : 0).SendMesssageAsStreamer("@testuser hi there");
        }

        [Fact]
        public async Task NoOriginalMessage_UseBot_SendsAsBotAndFallsBack()
        {
            _chatBot.SendMessage(Arg.Any<string>(), Arg.Any<bool>()).Returns((SendChatMessageResult?)null);

            await CreateHandler().ExecuteAsync(new ReplyToMessageType { Text = "bot reply", UseBot = true, FallBack = true, StreamOnly = false }, new ConcurrentDictionary<string, string>());

            await _chatBot.Received(1).SendMessage("bot reply", false);
            await _twitchService.Received(1).SendMesssageAsStreamer("bot reply");
        }

        [Fact]
        public async Task WrongType_ReturnsFailure()
        {
            var result = await CreateHandler().ExecuteAsync(new SendMessageType(), new ConcurrentDictionary<string, string>());
            Assert.True(result.IsFailure);
        }
    }
}
