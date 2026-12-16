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

        private sealed class RecordingHandler : HttpMessageHandler
        {
            public HttpRequestMessage? Request { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Request = request;
                return Task.FromResult(new HttpResponseMessage { Content = new StringContent("ok") });
            }
        }

        private static async Task<HttpRequestMessage> SendAsync(string url, string headers = "")
        {
            var recorder = new RecordingHandler();
            var factory = new Mock<IHttpClientFactory>();
            factory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(new HttpClient(recorder));
            var handler = new ExternalApiHandler(factory.Object, new Mock<ILogger<ExternalApiHandler>>().Object);
            var variables = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["user"] = "viewer",
                ["args"] = "a b&admin=1/../x",
                ["base"] = "https://example.com/api",
            };

            var result = await handler.ExecuteAsync(new ExternalApiType { Text = url, HttpMethod = "GET", Headers = headers }, variables);

            Assert.False(result.IsFailure);
            return recorder.Request!;
        }

        [Theory]
        [InlineData("https://example.com/%USER%", "https://example.com/viewer")]
        [InlineData("https://example.com/?q=%args%", "https://example.com/?q=a%20b%26admin%3D1%2F..%2Fx")]
        [InlineData("%base%/users/%user%", "https://example.com/api/users/viewer")]
        [InlineData("https://example.com/?q=a%20b", "https://example.com/?q=a%20b")]
        public async Task Url_FillsInVariablesEscaped(string template, string expected)
        {
            var request = await SendAsync(template);

            Assert.Equal(expected, request.RequestUri!.AbsoluteUri);
        }

        [Fact]
        public async Task Headers_FillInVariablesAndKeepColonsInValues()
        {
            var request = await SendAsync("https://example.com", "X-User: %user%\nX-Link: https://example.com:8080/a");

            Assert.Equal("viewer", request.Headers.GetValues("X-User").Single());
            Assert.Equal("https://example.com:8080/a", request.Headers.GetValues("X-Link").Single());
        }
    }
}
