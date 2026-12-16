using Microsoft.Extensions.Logging;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.PastyGames;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Points;

namespace PenguinTwitchBot.Test.Bot.Commands.PastyGames;

public class StealTests
{
    private const int Amount = 500;
    private readonly IPointsSystem _points = Substitute.For<IPointsSystem>();
    private readonly IServiceBackbone _backbone = Substitute.For<IServiceBackbone>();
    private readonly IGameSettingsService _settings = Substitute.For<IGameSettingsService>();
    private readonly ICommandHandler _commandHandler = Substitute.For<ICommandHandler>();
    private readonly Steal _steal;

    public StealTests()
    {
        _backbone.IsOnline.Returns(true);
        _points.GetPointTypeForGame("Steal").Returns(new PointType { Id = Guid.NewGuid(), Name = "Points" });
        _points.GetUserPointsByUserIdAndGame("1", "Steal").Returns(new UserPoints { Points = 10_000 });
        _points.RemovePointsFromUserByUsernameAndGame(Arg.Any<string>(), "Steal", Arg.Any<long>()).Returns(true);
        _settings.GetIntSetting("Steal", StealGameOptions.MinimumTransferSetting, Arg.Any<int>()).Returns(Amount);
        _settings.GetIntSetting("Steal", StealGameOptions.MaximumTransferSetting, Arg.Any<int>()).Returns(Amount);

        _steal = new Steal(
            Substitute.For<ILogger<Steal>>(),
            _points,
            Substitute.For<IViewerFeature>(),
            _backbone,
            Substitute.For<PenguinTwitchBot.Application.Notifications.IPenguinDispatcher>(),
            _commandHandler,
            Substitute.For<IDefaultCommandTriggerService>(),
            _settings);
        _commandHandler.GetCommand("steal").Returns(new Command(new BaseCommandProperties { CommandName = "steal" }, _steal));
    }

    [Theory]
    [InlineData(100d, 10_000, "victim", "thief")]
    [InlineData(0d, 10_000, "thief", "victim")]
    [InlineData(100d, 10, "thief", "victim")]
    public async Task Steal_MovesPointsFromOnePersonToTheOther(double successChance, long victimPoints, string from, string to)
    {
        GivenVictim(victimPoints, successChance);

        await _steal.OnCommand(null, StealFrom("victim"));

        await _points.Received(1).RemovePointsFromUserByUsernameAndGame(from, "Steal", Amount);
        await _points.Received(1).AddPointsByUsernameAndGame(to, "Steal", Amount);
        await _points.DidNotReceive().RemovePointsFromUserByUsernameAndGame(to, "Steal", Arg.Any<long>());
    }

    [Fact]
    public async Task Steal_GivesNothing_WhenThePointsCouldNotBeTaken()
    {
        GivenVictim(10_000, 100d);
        _points.RemovePointsFromUserByUsernameAndGame("victim", "Steal", Arg.Any<long>()).Returns(false);

        await _steal.OnCommand(null, StealFrom("victim"));

        await _points.DidNotReceiveWithAnyArgs().AddPointsByUsernameAndGame(default!, default!, default);
    }

    [Fact]
    public async Task Steal_RejectsStealingFromYourself_WhateverTheCasing()
    {
        var result = await _steal.OnCommand(null, StealFrom("Thief"));

        Assert.Equal(CommandResult.SkipCooldown("Invalid target user"), result);
        await _points.DidNotReceiveWithAnyArgs().RemovePointsFromUserByUsernameAndGame(default!, default!, default);
    }

    private void GivenVictim(long points, double successChance)
    {
        _points.GetUserPointsByUsernameAndGame("victim", "Steal").Returns(new UserPoints { Points = points });
        _settings.GetDoubleSetting("Steal", StealGameOptions.SuccessChanceSetting, Arg.Any<double>()).Returns(successChance);
    }

    private static CommandEventArgs StealFrom(string target) =>
        new() { Command = "steal", Name = "thief", DisplayName = "Thief", UserId = "1", TargetUser = target };
}
