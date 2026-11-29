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
    public class ObsSetColorSourceColorHandlerTests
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
        public async Task ValidType_SetsColor()
        {
            var connectionManager = Substitute.For<IOBSConnectionManager>();
            var logger = Substitute.For<ILogger<ObsSetColorSourceColorHandler>>();
            var handler = new ObsSetColorSourceColorHandler(connectionManager, logger);

            var connectionId = Guid.CreateVersion7();
            var connection = CreateConnectedConnection(connectionId, "Main");
            connectionManager.GetManagedConnection(connectionId).Returns(connection);

            var type = new ObsSetColorSourceColorType { OBSConnectionId = connectionId, InputName = "Color", Color = "#FF0000" };
            var variables = new ConcurrentDictionary<string, string>();

            await handler.ExecuteAsync(type, variables);

            connectionManager.Received(1).GetManagedConnection(connectionId);
        }

        [Fact]
        public async Task WrongType_ThrowsException()
        {
            var connectionManager = Substitute.For<IOBSConnectionManager>();
            var logger = Substitute.For<ILogger<ObsSetColorSourceColorHandler>>();
            var handler = new ObsSetColorSourceColorHandler(connectionManager, logger);

            var wrongType = new SendMessageType();
            var variables = new ConcurrentDictionary<string, string>();

            var subResult = await handler.ExecuteAsync(wrongType, variables);
            Assert.True(subResult.IsFailure);
        }

        [Fact]
        public async Task InvalidColorFormat_ThrowsException()
        {
            var connectionManager = Substitute.For<IOBSConnectionManager>();
            var logger = Substitute.For<ILogger<ObsSetColorSourceColorHandler>>();
            var handler = new ObsSetColorSourceColorHandler(connectionManager, logger);

            var connectionId = Guid.CreateVersion7();
            var connection = CreateConnectedConnection(connectionId, "Main");
            connectionManager.GetManagedConnection(connectionId).Returns(connection);

            var type = new ObsSetColorSourceColorType { OBSConnectionId = connectionId, InputName = "Color", Color = "invalid" };
            var variables = new ConcurrentDictionary<string, string>();

            var subResult = await handler.ExecuteAsync(type, variables);
            Assert.True(subResult.IsFailure);
        }
    }
}
