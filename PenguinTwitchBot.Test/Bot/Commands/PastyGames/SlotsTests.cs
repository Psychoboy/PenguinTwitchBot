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
using PenguinTwitchBot.Services.GameSettings.Providers;

namespace PenguinTwitchBot.Test.Bot.Commands.PastyGames;

public class SlotsTests
{
    private readonly IGameSettingsService _settings = Substitute.For<IGameSettingsService>();
    private readonly IServiceBackbone _backbone = Substitute.For<IServiceBackbone>();
    private readonly List<string> _sent = [];
    private readonly Slots _slots;

    public SlotsTests()
    {
        var points = Substitute.For<IPointsSystem>();
        points.GetPointTypeForGame(Arg.Any<string>()).Returns(new PointType { Name = "Points" });
        _settings.GetStringSetting(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(call => call.ArgAt<string>(2));
        _settings.GetStringListSetting(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<List<string>>()).Returns(call => call.ArgAt<List<string>>(2));
        _backbone.SendChatMessage(Arg.Do<string>(_sent.Add)).Returns(Task.CompletedTask);
        var commands = Substitute.For<ICommandHandler>();
        commands.GetCommand("slots").Returns(new Command(new DefaultCommand { CommandName = "slots" }, Substitute.For<IBaseCommandService>()));
        _slots = new Slots(Substitute.For<ILogger<Slots>>(), points, _backbone, commands, new MaxBetCalculator(points, _settings),
            Substitute.For<PenguinTwitchBot.Application.Notifications.IPenguinDispatcher>(), _settings, Substitute.For<IDefaultCommandTriggerService>());
    }

    private async Task<List<string>> SpinAsync(int times)
    {
        for (var i = 0; i < times; i++)
            await _slots.OnCommand(null, new CommandEventArgs { Command = "slots", Name = "viewer", DisplayName = "Viewer", UserId = "1" });
        return _sent;
    }

    [Fact]
    public async Task LosingMessagesPastTheWinningListLengthAreUsed()
    {
        var late = Slots.SplitMessages(Slots.DefaultLoseMessages).Skip(Slots.SplitMessages(Slots.DefaultWinMessages).Length).ToList();

        var sent = await SpinAsync(500);

        Assert.Contains(sent, message => late.Any(message.EndsWith));
    }

    [Fact]
    public async Task CustomMessagesKeepCommasAndReplaceBothNameVariables()
    {
        _settings.GetStringSetting(Slots.GAMENAME, Slots.GAMESETTING_WIN_MESSAGES, Arg.Any<string>()).Returns("Nice, {name}!");
        _settings.GetStringSetting(Slots.GAMENAME, Slots.GAMESETTING_LOSE_MESSAGES, Arg.Any<string>()).Returns("Sorry, {NAME_HERE}, no.\r\n\r\n");

        var sent = await SpinAsync(100);

        Assert.All(sent, message => Assert.True(message.EndsWith("Nice, Viewer!") || message.EndsWith("Sorry, Viewer, no.")));
    }

    [Fact]
    public async Task EmptyMessagesSendOnlyTheSpin()
    {
        _settings.GetStringSetting(Slots.GAMENAME, Slots.GAMESETTING_LOSE_MESSAGES, Arg.Any<string>()).Returns("");

        Assert.Contains(await SpinAsync(100), message => message.TrimEnd().EndsWith(']'));
    }

    [Fact]
    public void TooManyOrTooLongMessagesAreRejected()
    {
        Dictionary<string, object?> Values(string lose) => new()
        {
            [Slots.GAMESETTING_EMOTES] = "a,b,c", [Slots.GAMESETTING_3_OF_A_KIND] = 1d, [Slots.GAMESETTING_2_OF_A_KIND] = 1d,
            [Slots.GAMESETTING_FIRST_2_MULTIPLIER] = 1d, [Slots.GAMESETTING_LAST_2_MULTIPLIER] = 1d, [Slots.GAMESETTING_WIN_MESSAGES] = "", [Slots.GAMESETTING_LOSE_MESSAGES] = lose
        };
        var provider = new SlotsSettingsProvider();

        Assert.Null(provider.Validate(Values(Slots.DefaultLoseMessages)));
        Assert.NotNull(provider.Validate(Values(new string('x', 301))));
        Assert.NotNull(provider.Validate(Values(string.Join('\n', Enumerable.Repeat("x", 201)))));
    }
}
