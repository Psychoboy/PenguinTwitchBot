using Microsoft.Extensions.Logging;
using NSubstitute;
using OBSWebsocketDotNet;
using PenguinTwitchBot.Bot.Actions.SubActions.Handlers;
using PenguinTwitchBot.Bot.ObsConnector;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models.Obs;
using System.Collections.Concurrent;
using System.Reflection;

namespace PenguinTwitchBot.Test.Bot.Actions.SubActions
{
    public class ObsSetBrowserSourceUrlHandlerTests
    {
        private static ManagedOBSConnection CreateConnectedConnection(Guid id, string name)
        {
            var config = new OBSConnection { Id = id, Name = name, Url = "ws://localhost:4455", Password = "test", Enabled = true };
            var mockObs = Substitute.For<IOBSWebsocket>();
            var mockLogger = Substitute.For<ILogger<ManagedOBSConnection>>();
            var connection = new ManagedOBSConnection(config, mockObs, mockLogger);
            typeof(ManagedOBSConnection).GetProperty("IsConnected")?.SetValue(connection, true);
            return connection;
        }

        [Fact]
        public async Task ValidType_SetsBrowserSourceUrl()
        {
            var connectionManager = Substitute.For<IOBSConnectionManager>();
            var logger = Substitute.For<ILogger<ObsSetBrowserSourceUrlHandler>>();
            var handler = new ObsSetBrowserSourceUrlHandler(connectionManager, logger);

            var connectionId = Guid.CreateVersion7();
            var connection = CreateConnectedConnection(connectionId, "Main");
            connectionManager.GetManagedConnection(connectionId).Returns(connection);

            var type = new ObsSetBrowserSourceUrlType { OBSConnectionId = connectionId, InputName = "Browser", Url = "https://example.com" };
            var variables = new ConcurrentDictionary<string, string>();

            await handler.ExecuteAsync(type, variables);

            connectionManager.Received(1).GetManagedConnection(connectionId);
        }

        [Fact]
        public async Task WrongType_ThrowsException()
        {
            var connectionManager = Substitute.For<IOBSConnectionManager>();
            var logger = Substitute.For<ILogger<ObsSetBrowserSourceUrlHandler>>();
            var handler = new ObsSetBrowserSourceUrlHandler(connectionManager, logger);

            var wrongType = new SendMessageType();
            var variables = new ConcurrentDictionary<string, string>();

            var subResult = await handler.ExecuteAsync(wrongType, variables);
            Assert.True(subResult.IsFailure);
        }

        [Fact]
        public async Task MissingConnectionId_ThrowsException()
        {
            var connectionManager = Substitute.For<IOBSConnectionManager>();
            var logger = Substitute.For<ILogger<ObsSetBrowserSourceUrlHandler>>();
            var handler = new ObsSetBrowserSourceUrlHandler(connectionManager, logger);

            var type = new ObsSetBrowserSourceUrlType { OBSConnectionId = null, InputName = "Browser", Url = "https://example.com" };
            var variables = new ConcurrentDictionary<string, string>();

            var subResult = await handler.ExecuteAsync(type, variables);
            Assert.True(subResult.IsFailure);
        }

        [Theory]
        [InlineData("javascript:alert(1)")]
        [InlineData("data:text/html;base64,PHNjcmlwdD4=")]
        [InlineData("vbscript:msgbox(1)")]
        [InlineData("file:///etc/passwd")]
        [InlineData("about:blank")]
        [InlineData("chrome://settings")]
        [InlineData("not-a-valid-url")]
        public async Task InvalidScheme_ThrowsException(string invalidUrl)
        {
            var connectionManager = Substitute.For<IOBSConnectionManager>();
            var logger = Substitute.For<ILogger<ObsSetBrowserSourceUrlHandler>>();
            var handler = new ObsSetBrowserSourceUrlHandler(connectionManager, logger);

            var connectionId = Guid.CreateVersion7();
            var connection = CreateConnectedConnection(connectionId, "Main");
            connectionManager.GetManagedConnection(connectionId).Returns(connection);

            var type = new ObsSetBrowserSourceUrlType { OBSConnectionId = connectionId, InputName = "Browser", Url = invalidUrl };
            var variables = new ConcurrentDictionary<string, string>();

            var subResult = await handler.ExecuteAsync(type, variables);
            Assert.True(subResult.IsFailure);
        }

        [Theory]
        [InlineData("java\tscript:alert(1)")]
        [InlineData("java\nscript:alert(1)")]
        [InlineData("java\rscript:alert(1)")]
        [InlineData("http://example.com/\0test")]
        [InlineData("http://example.com/\x7Ftest")]
        [InlineData("https://example\t.com")]
        public async Task ControlCharactersInUrl_ThrowsException(string urlWithControls)
        {
            var connectionManager = Substitute.For<IOBSConnectionManager>();
            var logger = Substitute.For<ILogger<ObsSetBrowserSourceUrlHandler>>();
            var handler = new ObsSetBrowserSourceUrlHandler(connectionManager, logger);

            var connectionId = Guid.CreateVersion7();
            var connection = CreateConnectedConnection(connectionId, "Main");
            connectionManager.GetManagedConnection(connectionId).Returns(connection);

            var type = new ObsSetBrowserSourceUrlType { OBSConnectionId = connectionId, InputName = "Browser", Url = urlWithControls };
            var variables = new ConcurrentDictionary<string, string>();

            var subResult = await handler.ExecuteAsync(type, variables);
            Assert.True(subResult.IsFailure);
        }

        [Theory]
        [InlineData("http://example.com")]
        [InlineData("https://example.com/overlay?key=value")]
        public async Task ValidHttpScheme_Succeeds(string validUrl)
        {
            var connectionManager = Substitute.For<IOBSConnectionManager>();
            var logger = Substitute.For<ILogger<ObsSetBrowserSourceUrlHandler>>();
            var handler = new ObsSetBrowserSourceUrlHandler(connectionManager, logger);

            var connectionId = Guid.CreateVersion7();
            var connection = CreateConnectedConnection(connectionId, "Main");
            connectionManager.GetManagedConnection(connectionId).Returns(connection);

            var type = new ObsSetBrowserSourceUrlType { OBSConnectionId = connectionId, InputName = "Browser", Url = validUrl };
            var variables = new ConcurrentDictionary<string, string>();

            await handler.ExecuteAsync(type, variables);

            connectionManager.Received(1).GetManagedConnection(connectionId);
        }
    }
}
