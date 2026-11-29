using Microsoft.Extensions.Logging;
using NSubstitute;
using Newtonsoft.Json.Linq;
using OBSWebsocketDotNet;
using PenguinTwitchBot.Bot.Actions.SubActions.Handlers;
using PenguinTwitchBot.Bot.ObsConnector;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models.Obs;
using System.Collections.Concurrent;
using System.Reflection;

namespace PenguinTwitchBot.Test.Bot.Actions.SubActions
{
    public class ObsSetMediaSourceFileHandlerTests
    {
        private static (ManagedOBSConnection Connection, IOBSWebsocket MockObs) CreateConnectedConnection(Guid id, string name)
        {
            var config = new OBSConnection { Id = id, Name = name, Url = "ws://localhost:4455", Password = "test", Enabled = true };
            var mockObs = Substitute.For<IOBSWebsocket>();
            var mockLogger = Substitute.For<ILogger<ManagedOBSConnection>>();
            var connection = new ManagedOBSConnection(config, mockObs, mockLogger);
            typeof(ManagedOBSConnection).GetProperty("IsConnected")?.SetValue(connection, true);
            return (connection, mockObs);
        }

        [Fact]
        public async Task ValidType_SetsMediaFile()
        {
            var connectionManager = Substitute.For<IOBSConnectionManager>();
            var logger = Substitute.For<ILogger<ObsSetMediaSourceFileHandler>>();
            var handler = new ObsSetMediaSourceFileHandler(connectionManager, logger);

            var connectionId = Guid.CreateVersion7();
            var (connection, mockObs) = CreateConnectedConnection(connectionId, "Main");
            connectionManager.GetManagedConnection(connectionId).Returns(connection);

            var type = new ObsSetMediaSourceFileType { OBSConnectionId = connectionId, InputName = "Media", FilePath = "C:\\test.mp4" };
            var variables = new ConcurrentDictionary<string, string>();

            await handler.ExecuteAsync(type, variables);

            connectionManager.Received(1).GetManagedConnection(connectionId);
            mockObs.Received(1).SetInputSettings("Media", Arg.Is<JObject>(o => o["local_file"]!.ToString() == "C:\\test.mp4"), false);
        }

        [Fact]
        public async Task WrongType_ThrowsException()
        {
            var connectionManager = Substitute.For<IOBSConnectionManager>();
            var logger = Substitute.For<ILogger<ObsSetMediaSourceFileHandler>>();
            var handler = new ObsSetMediaSourceFileHandler(connectionManager, logger);

            var wrongType = new SendMessageType();
            var variables = new ConcurrentDictionary<string, string>();

            var subResult = await handler.ExecuteAsync(wrongType, variables);
            Assert.True(subResult.IsFailure);
        }

        [Fact]
        public async Task MissingFilePath_ThrowsException()
        {
            var connectionManager = Substitute.For<IOBSConnectionManager>();
            var logger = Substitute.For<ILogger<ObsSetMediaSourceFileHandler>>();
            var handler = new ObsSetMediaSourceFileHandler(connectionManager, logger);

            var type = new ObsSetMediaSourceFileType { OBSConnectionId = Guid.CreateVersion7(), InputName = "Media", FilePath = "" };
            var variables = new ConcurrentDictionary<string, string>();

            var subResult = await handler.ExecuteAsync(type, variables);
            Assert.True(subResult.IsFailure);
        }
    }
}
