using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Alias;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Services;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Models;
using Microsoft.Extensions.DependencyInjection;

namespace PenguinTwitchBot.Test.Controllers;

public class CommandsAndResourcesControllerTests
{
    [Fact]
    public async Task CommandsAdminController_CreateAliasRejectsBlankInput()
    {
        var controller = new CommandsAdminController(
            Substitute.For<ICommandHandler>(),
            Substitute.For<IAlias>(),
            Substitute.For<IActionCommandService>(),
            Substitute.For<IActionKeywordService>(),
            null!,
            Substitute.For<IPointsSystem>(),
            null!);

        var result = await controller.CreateAlias(new SaveAliasRequest("", "test"));

        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task ActionResourcesController_CreateTimerRejectsBlankName()
    {
        var controller = new ActionResourcesController(
            Substitute.For<IAutoTimers>(),
            Substitute.For<ICounterService>(),
            Substitute.For<IServiceScopeFactory>(),
            Substitute.For<IQueueManager>());

        var result = await controller.CreateTimer(new SaveTimerGroupRequest(" ", true, true, true, 60, 120, 5, true));

        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task ActionResourcesController_AdjustCounterClampsToMinMax()
    {
        var counterId = Guid.NewGuid();
        var counterSvc = Substitute.For<ICounterService>();
        counterSvc.GetCounterByIdAsync(counterId).Returns(new Counter
        {
            Id = counterId,
            CounterName = "deaths",
            Amount = 9,
            Min = 0,
            Max = 10,
            Step = 1
        });

        var controller = new ActionResourcesController(
            Substitute.For<IAutoTimers>(),
            counterSvc,
            Substitute.For<IServiceScopeFactory>(),
            Substitute.For<IQueueManager>());

        var result = await controller.AdjustCounter(counterId, new AdjustCounterRequest(5));

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<CounterAdminDto>(ok.Value);
        Assert.Equal(10, dto.Amount);
        await counterSvc.Received(1).UpdateCounterAsync(Arg.Is<Counter>(c => c.Amount == 10));
    }
}
