using Microsoft.Extensions.Logging;
using NSubstitute;
using PenguinTwitchBot.Bot;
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

public class FFATests
{
    [Fact]
    public async Task Finish_CanPickTheLastPersonWhoJoined()
    {
        var points = Substitute.For<IPointsSystem>();
        points.GetPointTypeForGame(FFA.GAMENAME).Returns(new PointType { Name = "Points" });
        points.RemovePointsFromUserByUserIdAndGame(Arg.Any<string>(), FFA.GAMENAME, Arg.Any<long>()).Returns(true);
        points.AddPointsByUsernameAndGame(Arg.Any<string>(), FFA.GAMENAME, Arg.Any<long>()).Returns(300);
        var settings = Substitute.For<IGameSettingsService>();
        settings.GetIntSetting(FFA.GAMENAME, FFA.COST, Arg.Any<int>()).Returns(100);
        settings.GetIntSetting(FFA.GAMENAME, FFA.JOIN_TIME, Arg.Any<int>()).Returns(3600);
        settings.GetStringSetting(FFA.GAMENAME, Arg.Any<string>(), Arg.Any<string>()).Returns(x => x.ArgAt<string>(2));
        var commands = Substitute.For<ICommandHandler>();
        // The upper bound of Next is exclusive, so the highest possible result is max - 1.
        var tools = Substitute.For<ITools>();
        tools.Next(Arg.Any<int>(), Arg.Any<int>()).Returns(x => x.ArgAt<int>(1) - 1);
        var ffa = new FFA(
            points,
            Substitute.For<IServiceBackbone>(),
            Substitute.For<ILogger<FFA>>(),
            Substitute.For<IViewerFeature>(),
            commands,
            Substitute.For<PenguinTwitchBot.Application.Notifications.IPenguinDispatcher>(),
            settings,
            Substitute.For<IDefaultCommandTriggerService>())
        { Tools = tools };
        commands.GetCommand("ffa").Returns(new Command(new BaseCommandProperties { CommandName = "ffa" }, ffa));

        foreach (var name in new[] { "first", "second", "last" })
        {
            await ffa.OnCommand(null, new CommandEventArgs { Command = "ffa", Name = name, DisplayName = name, UserId = name });
        }
        await ffa.Finish();

        await points.Received(1).AddPointsByUsernameAndGame("last", FFA.GAMENAME, 300);
    }
}
