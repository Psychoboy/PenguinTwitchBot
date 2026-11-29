using PenguinTwitchBot.Bot;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.PastyGames;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Models;
using PenguinTwitchBot.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Points;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.Core;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.Commands.PastyGames
{
    public class HeistTests
    {
        private readonly IPointsSystem _pointsSystem;
        private readonly IGameSettingsService _gameSettingsService;
        private readonly IServiceBackbone _serviceBackbone;
        private readonly ILogger<Heist> _logger;
        private readonly ICommandHandler _commandHandler;
        private readonly FakeTimeProvider _timeProvider;
        private readonly Heist _heist;
        private readonly ITools _tools;
        private readonly PenguinTwitchBot.Application.Notifications.IPenguinDispatcher dispatcherSubstitute;
        private readonly IDefaultCommandTriggerService _defaultCommandTriggerService;

        public HeistTests()
        {
            _pointsSystem = Substitute.For<IPointsSystem>();
            _gameSettingsService = Substitute.For<IGameSettingsService>();
            _gameSettingsService.GetLongSetting(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<long>())
                .Returns(call => call.ArgAt<long>(2));
            _gameSettingsService.GetLongSetting(MaxBetSettings.LegacyGameName, MaxBetSettings.LegacySettingName, MaxBetSettings.DefaultMaxBet)
                .Returns(MaxBetSettings.DefaultMaxBet);
            _serviceBackbone = Substitute.For<IServiceBackbone>();
            _logger = Substitute.For<ILogger<Heist>>();
            _commandHandler = Substitute.For<ICommandHandler>();
            _timeProvider = new FakeTimeProvider();
            _tools = Substitute.For<ITools>();
            dispatcherSubstitute = Substitute.For<PenguinTwitchBot.Application.Notifications.IPenguinDispatcher>();
            _defaultCommandTriggerService = Substitute.For<IDefaultCommandTriggerService>();

            _heist = new Heist(
                _pointsSystem,
                _gameSettingsService,
                _serviceBackbone,
                _logger,
                _commandHandler,
                _timeProvider,
                dispatcherSubstitute,
                _tools,
                _defaultCommandTriggerService
            );
        }

        [Fact]
        public async Task Register_ShouldRegisterCommandAndDefaultPoint()
        {
            await _heist.Register();

            await _commandHandler.Received(1).AddDefaultCommand(Arg.Is<DefaultCommand>(cmd =>
                cmd.CommandName == "heist"));
            await _pointsSystem.Received(1).RegisterDefaultPointForGame(Heist.GAMENAME);
        }

        [Fact]
        public async Task OnCommand_WhenGameFinishing_ShouldSkipCooldown()
        {
            // Arrange
            _commandHandler.GetCommand("heist").Returns(new Command(new BaseCommandProperties { CommandName = "heist" }, _heist));
            _gameSettingsService.GetStringSetting(Heist.GAMENAME, Heist.GAMEFINISHING, Arg.Any<string>())
                .Returns("you can not join the heist now.");

            // Set game state to Finishing using reflection
            var gameStateField = typeof(Heist).GetField("GameState",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            gameStateField?.SetValue(_heist, Heist.State.Finishing);

            var eventArgs = new CommandEventArgs { Command = "heist", DisplayName = "TestUser" };

            // Act & Assert
            var result = await _heist.OnCommand(this, eventArgs);
            Assert.Equal(CommandOutcome.SkippedCooldown, result.Outcome);
            Assert.False(result.ShouldApplyCooldown);
            await _serviceBackbone.Received(1).ResponseWithMessage(eventArgs, "you can not join the heist now.");
        }

        [Fact]
        public async Task OnCommand_WithNoArgs_ShouldSkipCooldown()
        {
            // Arrange
            _commandHandler.GetCommand("heist").Returns(new Command(new BaseCommandProperties { CommandName = "heist" }, _heist));
            _gameSettingsService.GetStringSetting(Heist.GAMENAME, Heist.INVALIDARGS, Arg.Any<string>())
                .Returns("To Enter/Start a heist do !{Command} AMOUNT/ALL/MAX/%");

            var eventArgs = new CommandEventArgs
            {
                Command = "heist",
                DisplayName = "TestUser",
                Args = new List<string>()
            };

            // Act & Assert
            var result = await _heist.OnCommand(this, eventArgs);
            Assert.Equal(CommandOutcome.SkippedCooldown, result.Outcome);
            Assert.False(result.ShouldApplyCooldown);
        }

        [Theory]
        [InlineData("0%")]
        [InlineData("101%")]
        public async Task OnCommand_WithOutOfRangePercent_ShouldRejectBeforeBalanceLookup(string amount)
        {
            _commandHandler.GetCommand("heist").Returns(new Command(new BaseCommandProperties { CommandName = "heist" }, _heist));
            _pointsSystem.GetPointTypeForGame(Heist.GAMENAME)
                .Returns(new PointType { Id = Guid.NewGuid(), Name = "Points" });
            _gameSettingsService.GetStringSetting(Heist.GAMENAME, Heist.INVALIDARGS, Arg.Any<string>())
                .Returns("To Enter/Start a heist do !{Command} AMOUNT/ALL/MAX/%");

            var eventArgs = new CommandEventArgs
            {
                Command = "heist",
                DisplayName = "TestUser",
                UserId = "user123",
                Name = "testuser",
                Args = [amount]
            };

            var result = await _heist.OnCommand(this, eventArgs);
            Assert.Equal(CommandOutcome.SkippedCooldown, result.Outcome);
            Assert.False(result.ShouldApplyCooldown);

            await _serviceBackbone.Received(1).ResponseWithMessage(
                eventArgs,
                "To Enter/Start a heist do !heist AMOUNT/ALL/MAX/%");
            await _pointsSystem.DidNotReceive()
                .GetMaxPointsByUserIdAndGame(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<long>());
            await _pointsSystem.DidNotReceive()
                .RemovePointsFromUserByUserIdAndGame(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<long>());
        }

        [Fact]
        public async Task OnCommand_WithValidAllBet_ShouldJoinHeist()
        {
            // Arrange
            _commandHandler.GetCommand("heist").Returns(new Command(new BaseCommandProperties { CommandName = "heist" }, _heist));
            _pointsSystem.GetMaxPointsByUserIdAndGame("user123", Heist.GAMENAME, MaxBetSettings.DefaultMaxBet)
                .Returns(1000L);
            _pointsSystem.GetPointTypeForGame(Heist.GAMENAME)
                .Returns(new PointType { Name = "Points" });
            _gameSettingsService.GetIntSetting(Heist.GAMENAME, Heist.MINBET, 10)
                .Returns(10);
            _gameSettingsService.GetDoubleSetting(Heist.GAMENAME, Heist.WIN_MULTIPLIER, 1.5)
                .Returns(1.5);
            _pointsSystem.RemovePointsFromUserByUserIdAndGame("user123", Heist.GAMENAME, 1000L)
                .Returns(true);

            _gameSettingsService.GetStringSetting(Heist.GAMENAME, Heist.STAGEONE, Arg.Any<string>())
                .Returns("Stage One");
            _gameSettingsService.GetStringSetting(Heist.GAMENAME, Heist.STAGETWO, Arg.Any<string>())
                .Returns("Stage Two");
            _gameSettingsService.GetStringSetting(Heist.GAMENAME, Heist.STAGETHREE, Arg.Any<string>())
                .Returns("Stage Three");
            _gameSettingsService.GetStringSetting(Heist.GAMENAME, Heist.STAGEFOUR, Arg.Any<string>())
                .Returns("{Survivors} managed to sneak past Charlie sptvCharlie and grab some of those precious pasties!");
            _tools.RandomRange(1, 100).Returns(50, 1);

            var eventArgs = new CommandEventArgs
            {
                Command = "heist",
                DisplayName = "TestUser",
                UserId = "user123",
                Name = "testuser",
                Args = new List<string> { "all" }
            };

            // Act
            await _heist.OnCommand(this, eventArgs);

            // Assert
            await _serviceBackbone.Received(5).SendChatMessage(Arg.Any<string>());
        }

        [Theory]
        [InlineData("50%")]
        [InlineData("100")]
        public async Task OnCommand_WithValidBet_ShouldStartHeist(string betAmount)
        {
            // Arrange
            _commandHandler.GetCommand("heist").Returns(new Command(new BaseCommandProperties { CommandName = "heist" }, _heist));
            _pointsSystem.GetMaxPointsByUserIdAndGame(Arg.Any<string>(), Heist.GAMENAME, MaxBetSettings.DefaultMaxBet)
                .Returns(1000L);
            _pointsSystem.GetPointTypeForGame(Heist.GAMENAME)
                .Returns(new PointType { Name = "Points" });
            _gameSettingsService.GetIntSetting(Heist.GAMENAME, Heist.MINBET, 10)
                .Returns(10);
            _pointsSystem.RemovePointsFromUserByUserIdAndGame(Arg.Any<string>(), Heist.GAMENAME, Arg.Any<long>())
                .Returns(true);

            var eventArgs = new CommandEventArgs
            {
                Command = "heist",
                DisplayName = "TestUser",
                UserId = "user123",
                Name = "testuser",
                Args = new List<string> { betAmount }
            };

            // Act
            await _heist.OnCommand(this, eventArgs);

            // Assert
            await _serviceBackbone.Received(5).SendChatMessage(Arg.Any<string>());
        }

        [Fact]
        public async Task OnCommand_WithInsufficientPoints_ShouldSkipCooldown()
        {
            // Arrange
            _commandHandler.GetCommand("heist").Returns(new Command(new BaseCommandProperties { CommandName = "heist" }, _heist));
            _pointsSystem.GetPointTypeForGame(Heist.GAMENAME)
                .Returns(new PointType { Name = "Points" });
            _gameSettingsService.GetIntSetting(Heist.GAMENAME, Heist.MINBET, 10)
                .Returns(10);
            _pointsSystem.RemovePointsFromUserByUserIdAndGame(Arg.Any<string>(), Heist.GAMENAME, Arg.Any<long>())
                .Returns(false);

            var eventArgs = new CommandEventArgs
            {
                Command = "heist",
                DisplayName = "TestUser",
                UserId = "user123",
                Args = new List<string> { "100" }
            };

            // Act & Assert
            var result = await _heist.OnCommand(this, eventArgs);
            Assert.Equal(CommandOutcome.SkippedCooldown, result.Outcome);
            Assert.False(result.ShouldApplyCooldown);
        }

        [Fact]
        public async Task RunStory_ShouldCompleteCycle()
        {
            // Arrange
            _commandHandler.GetCommand("heist").Returns(new Command(new BaseCommandProperties { CommandName = "heist" }, _heist));

            // Add a participant
            var eventArgs = new CommandEventArgs
            {
                Command = "heist",
                DisplayName = "TestUser",
                UserId = "user123",
                Name = "testuser",
                Args = new List<string> { "100" }
            };

            _pointsSystem.GetPointTypeForGame(Heist.GAMENAME)
                .Returns(new PointType { Name = "Points" });
            _gameSettingsService.GetIntSetting(Heist.GAMENAME, Heist.MINBET, 10)
                .Returns(10);
            _gameSettingsService.GetDoubleSetting(Heist.GAMENAME, Heist.WIN_MULTIPLIER, 1.5)
                .Returns(1.5);
            _pointsSystem.GetMaxPointsByUserIdAndGame(Arg.Any<string>(), Heist.GAMENAME, MaxBetSettings.DefaultMaxBet)
                .Returns(1000L);
            _pointsSystem.RemovePointsFromUserByUserIdAndGame(Arg.Any<string>(), Heist.GAMENAME, Arg.Any<long>())
                .Returns(true);

            _gameSettingsService.GetStringSetting(Heist.GAMENAME, Heist.GAMESTARTING, Arg.Any<string>())
                .Returns("TestUser is trying to get a team together for some serious heist business! use \"!heist AMOUNT/ALL/MAX\" to join!");
            _gameSettingsService.GetStringSetting(Heist.GAMENAME, Heist.SURVIVORS, Arg.Any<string>())
                .Returns("The heist ended! Survivors are: {Payouts}.");
            _gameSettingsService.GetStringSetting(Heist.GAMENAME, Heist.STAGEONE, Arg.Any<string>())
                .Returns("Stage One");
            _gameSettingsService.GetStringSetting(Heist.GAMENAME, Heist.STAGETWO, Arg.Any<string>())
                .Returns("Stage Two");
            _gameSettingsService.GetStringSetting(Heist.GAMENAME, Heist.STAGETHREE, Arg.Any<string>())
                .Returns("Stage Three");
            _gameSettingsService.GetStringSetting(Heist.GAMENAME, Heist.STAGEFOUR, Arg.Any<string>())
                .Returns("{Survivors} managed to sneak past Charlie sptvCharlie and grab some of those precious pasties!");
            _tools.RandomRange(1, 100).Returns(50, 1);

            //Act
            await _heist.OnCommand(this, eventArgs);
            _timeProvider.Advance(TimeSpan.FromSeconds(300));

            // Assert
            await _serviceBackbone.Received(1).SendChatMessage("TestUser is trying to get a team together for some serious heist business! use \"!heist AMOUNT/ALL/MAX\" to join!");
            await _serviceBackbone.Received(1).SendChatMessage("Stage One");
            await _serviceBackbone.Received(1).SendChatMessage("Stage Two");
            await _serviceBackbone.Received(1).SendChatMessage("TestUser managed to sneak past Charlie sptvCharlie and grab some of those precious pasties!");
            await _serviceBackbone.Received(1).SendChatMessage("The heist ended! Survivors are: TestUser (250).");
        }
    }
}
