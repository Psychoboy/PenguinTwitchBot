using PenguinTwitchBot.Bot.Models.Commands;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Application.Alert.Notification;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.PastyGames;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Database.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Points;
using Microsoft.Extensions.Logging;
using NSubstitute;
using System.Security.Cryptography;
using PenguinTwitchBot.Bot;
namespace PenguinTwitchBot.Tests.Bot.Commands.PastyGames
{
    public class DefuseTests
    {
        private readonly IPointsSystem _pointsSystem;
        private readonly IServiceBackbone _serviceBackbone;
        private readonly IGameSettingsService _gameSettingsService;
        private readonly IViewerFeature _viewerFeature;
        private readonly PenguinTwitchBot.Application.Notifications.IPenguinDispatcher _dispatcher;
        private readonly ILogger<Defuse> _logger;
        private readonly ICommandHandler _commandHandler;
        private readonly IDefaultCommandTriggerService _defaultCommandTriggerService;
        private readonly RandomNumberGenerator _randomNumberGenerator;
        private readonly Defuse _defuse;

        public DefuseTests()
        {
            _pointsSystem = Substitute.For<IPointsSystem>();
            _serviceBackbone = Substitute.For<IServiceBackbone>();
            _gameSettingsService = Substitute.For<IGameSettingsService>();
            _viewerFeature = Substitute.For<IViewerFeature>();
            _dispatcher = Substitute.For<PenguinTwitchBot.Application.Notifications.IPenguinDispatcher>();
            _logger = Substitute.For<ILogger<Defuse>>();
            _commandHandler = Substitute.For<ICommandHandler>();
            _defaultCommandTriggerService = Substitute.For<IDefaultCommandTriggerService>();
            _randomNumberGenerator = Substitute.For<RandomNumberGenerator>();

            _pointsSystem.GetPointTypeForGame("Defuse").Returns(new PenguinTwitchBot.Database.Bot.Models.Points.PointType { Name = "Points"});

            _defuse = new Defuse(_pointsSystem, _serviceBackbone, _gameSettingsService, _viewerFeature, _dispatcher, _logger, _commandHandler, _defaultCommandTriggerService);
        }

        [Fact]
        public async Task Register_ShouldRegisterDefaultCommand()
        {
            // Act
            await _defuse.Register();

            // Assert
            await _commandHandler.Received(1).AddDefaultCommand(Arg.Any<DefaultCommand>());
            await _pointsSystem.Received(1).RegisterDefaultPointForGame(Defuse.GAMENAME);
        }

        [Fact]
        public async Task OnCommand_ShouldSendNoArgsMessage_WhenNoArgsProvided()
        {
            // Arrange
            var commandEventArgs = new CommandEventArgs
            {
                Command = "defuse",
                Arg = "",
                Name = "testuser",
                DisplayName = "TestUser"
            };
            _commandHandler.GetCommand("defuse").Returns(new Command(new BaseCommandProperties { CommandName = "defuse" }, _defuse));
            _gameSettingsService.GetStringSetting(Defuse.GAMENAME, Defuse.NO_ARGS, Arg.Any<string>()).Returns("you need to choose one of these wires to cut: {Wires}");
            _gameSettingsService.GetStringListSetting(Defuse.GAMENAME, Defuse.WIRES, Arg.Any<List<string>>()).Returns(Task.FromResult(new List<string> { "red", "blue", "yellow" }));

            // Act
            var result = await _defuse.OnCommand(null, commandEventArgs);

            // Assert
            Assert.Equal(CommandOutcome.SkippedCooldown, result.Outcome);
            Assert.False(result.ShouldApplyCooldown);
            await _serviceBackbone.Received(1).ResponseWithMessage(commandEventArgs, "you need to choose one of these wires to cut: red, blue, yellow");
        }

        [Fact]
        public async Task OnCommand_ShouldSendNotEnoughMessage_WhenUserHasInsufficientPoints()
        {
            // Arrange
            var commandEventArgs = new CommandEventArgs
            {
                Command = "defuse",
                Arg = "red",
                Name = "testuser",
                DisplayName = "TestUser",
                UserId = "123"
            };
            _commandHandler.GetCommand("defuse").Returns(new Command(new BaseCommandProperties { CommandName = "defuse" }, _defuse));
            _gameSettingsService.GetStringSetting(Defuse.GAMENAME, Defuse.NOT_ENOUGH, Arg.Any<string>()).Returns("Sorry it costs {Cost} {PointType} to defuse the bomb which you do not have.");
            _gameSettingsService.GetIntSetting(Defuse.GAMENAME, Defuse.COST, Arg.Any<int>()).Returns(Task.FromResult(500));
            _pointsSystem.RemovePointsFromUserByUserIdAndGame("123", Defuse.GAMENAME, 500).Returns(Task.FromResult(false));
            _gameSettingsService.GetStringListSetting(Defuse.GAMENAME, Defuse.WIRES, Arg.Any<List<string>>()).Returns(Task.FromResult(new List<string> { "red", "blue", "yellow" }));

            // Act
            var result = await _defuse.OnCommand(null, commandEventArgs);

            // Assert
            Assert.Equal(CommandOutcome.SkippedCooldown, result.Outcome);
            Assert.False(result.ShouldApplyCooldown);
            await _serviceBackbone.Received(1).ResponseWithMessage(commandEventArgs, "Sorry it costs 500 Points to defuse the bomb which you do not have.");
        }

        [Fact]
        public async Task OnCommand_ShouldSendSuccessMessage_WhenUserChoosesCorrectWire()
        {
            // Arrange
            var commandEventArgs = new CommandEventArgs
            {
                Command = "defuse",
                Arg = "red",
                Name = "testuser",
                DisplayName = "TestUser",
                UserId = "123"
            };

            _commandHandler.GetCommand("defuse").Returns(new Command(new BaseCommandProperties { CommandName = "defuse" }, _defuse));
            _gameSettingsService.GetStringSetting(Defuse.GAMENAME, Defuse.STARTING, Arg.Any<string>()).Returns("The bomb is beeping and {Name} cuts the {Wire} wire... ");
            _gameSettingsService.GetStringSetting(Defuse.GAMENAME, Defuse.SUCCESS, Arg.Any<string>()).Returns("The bomb goes silent. As a thank for saving the day you got awarded {Points} {PointType}");
            _gameSettingsService.GetIntSetting(Defuse.GAMENAME, Defuse.COST, Arg.Any<int>()).Returns(Task.FromResult(500));
            _pointsSystem.RemovePointsFromUserByUserIdAndGame("123", Defuse.GAMENAME, 500).Returns(Task.FromResult(true));
            _pointsSystem.AddPointsByUserIdAndGame("123", Defuse.GAMENAME, Arg.Any<long>()).Returns(Task.FromResult(1500L));
            _gameSettingsService.GetStringListSetting(Defuse.GAMENAME, Defuse.WIRES, Arg.Any<List<string>>()).Returns(Task.FromResult(new List<string> { "red", "blue", "green"}));
            _viewerFeature.GetNameWithTitle("testuser").Returns(Task.FromResult("TestUser"));

            // Act
            await _defuse.RunGame(commandEventArgs, ["red"], 500);

            // Assert
            await _serviceBackbone.Received(1).SendChatMessage(Arg.Is<string>(x => x.StartsWith("The bomb is beeping and TestUser cuts the red wire... The bomb goes silent.")));
            await _dispatcher.Received(1).Publish(Arg.Any<QueueAlert>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task OnCommand_ShouldSendFailureMessage_WhenUserChoosesIncorrectWire()
        {
            // Arrange
            var commandEventArgs = new CommandEventArgs
            {
                Command = "defuse",
                Arg = "red",
                Name = "testuser",
                DisplayName = "TestUser",
                UserId = "123"
            };

            var mockTools = Substitute.For<ITools>();
            _defuse.Tools = mockTools;
            mockTools.Next(0, 2).Returns(1);

            _commandHandler.GetCommand("defuse").Returns(new Command(new BaseCommandProperties { CommandName = "defuse" }, _defuse));
            _gameSettingsService.GetStringSetting(Defuse.GAMENAME, Defuse.STARTING, Arg.Any<string>()).Returns("The bomb is beeping and {Name} cuts the {Wire} wire... ");
            _gameSettingsService.GetStringSetting(Defuse.GAMENAME, Defuse.FAIL, Arg.Any<string>()).Returns("BOOM!!! The bomb explodes, you lose {Points} {PointType}.");
            _gameSettingsService.GetIntSetting(Defuse.GAMENAME, Defuse.COST, Arg.Any<int>()).Returns(Task.FromResult(500));
            _pointsSystem.RemovePointsFromUserByUserIdAndGame("123", Defuse.GAMENAME, 500).Returns(Task.FromResult(true));
            _gameSettingsService.GetStringListSetting(Defuse.GAMENAME, Defuse.WIRES, Arg.Any<List<string>>()).Returns(Task.FromResult(new List<string> {"blue","red","yellow"}));
            _viewerFeature.GetNameWithTitle("testuser").Returns(Task.FromResult("TestUser"));

            // Act
            await _defuse.RunGame(commandEventArgs, ["blue"], 500);

            // Assert
            await _serviceBackbone.Received(1).SendChatMessage("The bomb is beeping and TestUser cuts the red wire... BOOM!!! The bomb explodes, you lose 500 Points.");
            await _dispatcher.Received(1).Publish(Arg.Any<QueueAlert>(), Arg.Any<CancellationToken>());
        }

        [Theory]
        [InlineData(500, 3.0, 1334, 1666)]
        [InlineData(500, 2.0, 750, 1250)]
        [InlineData(500, 2.5, 1050, 1450)]
        [InlineData(int.MaxValue, 5.0, int.MaxValue - 1, int.MaxValue - 1)]
        public void GetPayoutRange_UsesCostAndMultiplier(int cost, double multiplier, int min, int max)
        {
            Assert.Equal((min, max), Defuse.GetPayoutRange(cost, multiplier));
        }

        [Theory]
        [InlineData(5.0, 2400, 2601)]
        [InlineData(0.5, 750, 1251)]
        public async Task RunGame_PaysUsingTheMultiplierSetting(double setting, int expectedMin, int expectedMax)
        {
            var tools = Substitute.For<ITools>();
            tools.Next(expectedMin, expectedMax).Returns(1234);
            _defuse.Tools = tools;
            _gameSettingsService.GetStringSetting(Defuse.GAMENAME, Arg.Any<string>(), Arg.Any<string>()).Returns(x => x.ArgAt<string>(2));
            _gameSettingsService.GetDoubleSetting(Defuse.GAMENAME, Defuse.WIN_MULTIPLIER, 3.0).Returns(setting);
            _viewerFeature.GetNameWithTitle("testuser").Returns("TestUser");

            await _defuse.RunGame(new CommandEventArgs { Command = "defuse", Arg = "red", Name = "testuser", UserId = "123" }, ["red"], 500);

            await _pointsSystem.Received(1).AddPointsByUserIdAndGame("123", Defuse.GAMENAME, 1234);
        }
    }
}
