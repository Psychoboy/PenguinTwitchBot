using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Alias;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Test.Controllers;

public class CommandsControllerTests
{
    [Fact]
    public async Task GetCommands_FiltersByRankCategorySearchAndPagination()
    {
        var commandHandler = Substitute.For<ICommandHandler>();
        commandHandler.GetDefaultCommandsFromDb().Returns(
        [
            new DefaultCommand
            {
                CustomCommandName = "uptime",
                ModuleName = "StreamInfo",
                Description = "Shows stream uptime",
                Category = "Info",
                MinimumRank = Rank.Viewer,
                Disabled = false,
                ExcludeFromUi = false
            },
            new DefaultCommand
            {
                CustomCommandName = "modonly",
                ModuleName = "Moderation",
                Description = "Moderator tool",
                Category = "Mod",
                MinimumRank = Rank.Moderator,
                Disabled = false,
                ExcludeFromUi = false
            }
        ]);
        commandHandler.GetExternalCommands().Returns([]);

        var aliases = Substitute.For<IAlias>();
        aliases.GetAliasesAsync().Returns([new AliasModel { AliasName = "up", CommandName = "uptime" }]);

        var points = Substitute.For<IPointsSystem>();
        points.GetPointTypes().Returns([]);

        var actions = Substitute.For<IActionCommandService>();
        actions.GetAllAsync().Returns([]);

        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        features.IsEnabled(FeatureKeys.Alias).Returns(true);

        var controller = new CommandsController(commandHandler, aliases, points, actions, features)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.GetCommands(search: "up", includeAliases: true, page: 1, pageSize: 10);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<ViewerCommandsResponseDto>(ok.Value);
        Assert.Equal(2, dto.TotalCount);
        Assert.Contains(dto.Items, i => i.Command == "!uptime" && !i.IsAlias);
        Assert.Contains(dto.Items, i => i.Command == "!up" && i.IsAlias);
        Assert.DoesNotContain(dto.Items, i => i.Command == "!modonly");
    }

    [Fact]
    public async Task GetCommands_ShowsModeratorCommandsForAuthenticatedModerator()
    {
        var commandHandler = Substitute.For<ICommandHandler>();
        commandHandler.GetDefaultCommandsFromDb().Returns(
        [
            new DefaultCommand
            {
                CustomCommandName = "modonly",
                ModuleName = "Moderation",
                Description = "Moderator tool",
                Category = "Mod",
                MinimumRank = Rank.Moderator,
                Disabled = false,
                ExcludeFromUi = false
            }
        ]);
        commandHandler.GetExternalCommands().Returns([]);

        var aliases = Substitute.For<IAlias>();
        aliases.GetAliasesAsync().Returns([]);

        var points = Substitute.For<IPointsSystem>();
        points.GetPointTypes().Returns([]);

        var actions = Substitute.For<IActionCommandService>();
        actions.GetAllAsync().Returns([]);

        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        features.IsEnabled(FeatureKeys.Alias).Returns(false);

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, "ModUser"), new Claim(ClaimTypes.Role, "Moderator")],
                "Cookies"))
        };

        var controller = new CommandsController(commandHandler, aliases, points, actions, features)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        var result = await controller.GetCommands();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<ViewerCommandsResponseDto>(ok.Value);
        Assert.Single(dto.Items);
        Assert.Equal("!modonly", dto.Items[0].Command);
    }

    [Fact]
    public async Task GetCommands_ResolvesAliasesTargetingActionCommands()
    {
        var commandHandler = Substitute.For<ICommandHandler>();
        commandHandler.GetDefaultCommandsFromDb().Returns([]);
        commandHandler.GetExternalCommands().Returns([]);

        var aliases = Substitute.For<IAlias>();
        aliases.GetAliasesAsync().Returns([new AliasModel { AliasName = "hype", CommandName = "celebrate" }]);

        var points = Substitute.For<IPointsSystem>();
        points.GetPointTypes().Returns([]);

        var actions = Substitute.For<IActionCommandService>();
        actions.GetAllAsync().Returns(
        [
            new ActionCommand
            {
                CommandName = "celebrate",
                Description = "Trigger celebration",
                Category = "Fun",
                MinimumRank = Rank.Viewer,
                Disabled = false,
                ExcludeFromUi = false
            }
        ]);

        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        features.IsEnabled(FeatureKeys.Alias).Returns(true);

        var controller = new CommandsController(commandHandler, aliases, points, actions, features)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.GetCommands(includeAliases: true);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<ViewerCommandsResponseDto>(ok.Value);
        Assert.Equal(2, dto.TotalCount);
        Assert.Contains(dto.Items, i => i.Command == "!celebrate" && !i.IsAlias);
        Assert.Contains(dto.Items, i => i.Command == "!hype" && i.IsAlias);
    }
}
