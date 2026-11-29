using PenguinTwitchBot.Bot.Actions.SubActions.Handlers;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using Moq;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Test.Bot.Actions.SubActions
{
    public class BreakHandlerTests
    {
        [Fact]
        public async Task ValidBreakType_ReturnsBreakResult()
        {
            // Arrange
            var handler = new BreakHandler();

            var breakType = new BreakType();
            var variables = new ConcurrentDictionary<string, string>();

            // Act
            var result = await handler.ExecuteAsync(breakType, variables);

            // Assert
            Assert.Equal(SubActionOutcome.Break, result.Outcome);
            Assert.True(result.IsBreak);
            Assert.True(result.ShouldStopAction);
        }

        [Fact]
        public async Task WrongType_ReturnsFailureResult()
        {
            // Arrange
            var handler = new BreakHandler();

            var wrongType = new SendMessageType();
            var variables = new ConcurrentDictionary<string, string>();

            // Act
            var result = await handler.ExecuteAsync(wrongType, variables);

            // Assert
            Assert.Equal(SubActionOutcome.Failure, result.Outcome);
            Assert.True(result.IsFailure);
        }
    }
}
