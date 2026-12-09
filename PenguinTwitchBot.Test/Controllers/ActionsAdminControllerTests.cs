using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Services;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Actions;

namespace PenguinTwitchBot.Test.Controllers;

public class ActionsAdminControllerTests
{
    private static ActionsAdminController CreateController(IActionManagementService? actionSvc = null) =>
        new(
            actionSvc ?? Substitute.For<IActionManagementService>(),
            Substitute.For<IAction>(),
            Substitute.For<IQueueManager>(),
            Substitute.For<IActionCommandService>(),
            Substitute.For<ICommandHandler>(),
            Substitute.For<IActionKeywordService>(),
            Substitute.For<IAutoTimers>(),
            Substitute.For<IPointsSystem>(),
            Substitute.For<ICounterService>(),
            null!);

    [Fact]
    public async Task CreateAction_RejectsBlankName()
    {
        var controller = CreateController();
        var result = await controller.CreateAction(new SaveActionRequest(" ", "", true, false, false, false, "default"));
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task CreateTrigger_RejectsUnknownType()
    {
        var controller = CreateController();
        var result = await controller.CreateTrigger(Guid.NewGuid(), new SaveTriggerRequest("Test", "NotARealTrigger", "", true));
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task ImportActions_RejectsMalformedJson()
    {
        var controller = CreateController();
        var result = await controller.ImportActions(new ImportActionsRequest("{bad json"));
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task DuplicateAction_CopiesActionAndSubActions()
    {
        var actionId = Guid.NewGuid();
        var svc = Substitute.For<IActionManagementService>();
        svc.GetActionByIdAsync(actionId).Returns(new ActionType { Id = actionId, Name = "Greeting", Group = "Chat", QueueName = "default" });
        svc.CreateActionAsync(Arg.Any<ActionType>()).Returns(call => call.Arg<ActionType>());

        var controller = CreateController(svc);
        var result = await controller.DuplicateAction(actionId);

        var created = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        var dto = Assert.IsType<ActionDetailDto>(created.Value);
        Assert.Equal("Greeting (Copy)", dto.Name);
    }
}
