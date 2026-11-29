using Microsoft.Extensions.Logging;
using PenguinTwitchBot.Bot.Actions.SubActions.Handlers;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using Moq;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Test.Bot.Actions.SubActions
{
    public class ExternalApiHandlerTests
    {
        [Fact]
        public async Task WrongType_ThrowsException()
        {
            // Arrange
            var mockContextAccessor = new Mock<ISubActionExecutionContextAccessor>();
            var mockHttpClientFactory = new Mock<IHttpClientFactory>();
            mockHttpClientFactory.Setup(x => x.CreateClient(It.IsAny<string>()))
                .Returns(new HttpClient());
            var logger = new Mock<ILogger<ExternalApiHandler>>();

            var handler = new ExternalApiHandler(mockHttpClientFactory.Object, logger.Object);

            var wrongType = new SendMessageType();
            var variables = new ConcurrentDictionary<string, string>();

            // Act
            var result = await handler.ExecuteAsync(wrongType, variables);

            // Assert
            Assert.True(result.IsFailure);
        }

        [Fact]
        public async Task InvalidUrl_ThrowsException()
        {
            // Arrange
            var mockContextAccessor = new Mock<ISubActionExecutionContextAccessor>();
            var mockHttpClientFactory = new Mock<IHttpClientFactory>();
            mockHttpClientFactory.Setup(x => x.CreateClient(It.IsAny<string>()))
                .Returns(new HttpClient());
            var logger = new Mock<ILogger<ExternalApiHandler>>();

            var handler = new ExternalApiHandler(mockHttpClientFactory.Object, logger.Object);

            var externalApiType = new ExternalApiType
            {
                Text = "invalid-url",
                HttpMethod = "GET"
            };

            var variables = new ConcurrentDictionary<string, string>();

            // Act
            var result = await handler.ExecuteAsync(externalApiType, variables);

            // Assert
            Assert.True(result.IsFailure);
        }
    }
}
