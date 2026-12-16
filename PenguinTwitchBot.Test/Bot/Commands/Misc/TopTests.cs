using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Database.Bot.Models.Commands;

namespace PenguinTwitchBot.Test.Bot.Commands.Misc;

public class TopTests
{
    [Fact]
    public async Task Register_RemovesTopTicketsFromExistingInstalls()
    {
        var commands = Substitute.For<ICommandHandler>();
        commands.AddDefaultCommand(Arg.Any<DefaultCommand>()).Returns(x => x.Arg<DefaultCommand>());
        var top = new Top(
            Substitute.For<ILogger<Top>>(),
            Substitute.For<IServiceScopeFactory>(),
            Substitute.For<IServiceBackbone>(),
            commands,
            Substitute.For<PenguinTwitchBot.Application.Notifications.IPenguinDispatcher>(),
            Substitute.For<IPointsSystem>(),
            Substitute.For<IFishingService>(),
            Substitute.For<IGameSettingsService>());

        await top.Register();

        await commands.Received(1).DeleteDefaultCommand("toptickets");
        await commands.DidNotReceive().AddDefaultCommand(Arg.Is<DefaultCommand>(x => x.CommandName == "toptickets"));
        await commands.Received(1).AddDefaultCommand(Arg.Is<DefaultCommand>(x => x.CommandName == "top10"));
    }
}
