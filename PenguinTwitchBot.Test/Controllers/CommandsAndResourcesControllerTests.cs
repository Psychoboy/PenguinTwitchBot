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

    [Theory]
    [InlineData(5, global::PenguinTwitchBot.Database.Bot.Actions.SubActions.Types.CounterOperation.Increment, 5)]
    [InlineData(-3, global::PenguinTwitchBot.Database.Bot.Actions.SubActions.Types.CounterOperation.Decrement, 3)]
    public async Task ActionResourcesController_AdjustCounterUsesLockedServiceAdjust(
        int delta,
        global::PenguinTwitchBot.Database.Bot.Actions.SubActions.Types.CounterOperation expectedOperation,
        int expectedValue)
    {
        var counterId = Guid.NewGuid();
        var counterSvc = Substitute.For<ICounterService>();
        counterSvc.GetCounterByIdAsync(counterId).Returns(
            new Counter { Id = counterId, CounterName = "deaths", Amount = 9, Min = 0, Max = 10, Step = 1 },
            new Counter { Id = counterId, CounterName = "deaths", Amount = 10, Min = 0, Max = 10, Step = 1 });
        counterSvc.AdjustCounterAsync("deaths", expectedOperation, expectedValue).Returns(new CounterResult { Success = true });

        var controller = new ActionResourcesController(
            Substitute.For<IAutoTimers>(),
            counterSvc,
            Substitute.For<IServiceScopeFactory>(),
            Substitute.For<IQueueManager>());

        var result = await controller.AdjustCounter(counterId, new AdjustCounterRequest(delta));

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(10, Assert.IsType<CounterAdminDto>(ok.Value).Amount);
        await counterSvc.Received(1).AdjustCounterAsync("deaths", expectedOperation, expectedValue);
        await counterSvc.DidNotReceive().UpdateCounterAsync(Arg.Any<Counter>());
    }

    [Fact]
    public async Task ActionResourcesController_AdjustCounterRejectsMinValueDelta()
    {
        var controller = new ActionResourcesController(
            Substitute.For<IAutoTimers>(),
            Substitute.For<ICounterService>(),
            Substitute.For<IServiceScopeFactory>(),
            Substitute.For<IQueueManager>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    RequestServices = new ServiceCollection().AddLogging().AddMvcCore().Services.BuildServiceProvider(),
                },
            },
        };

        var result = await controller.AdjustCounter(Guid.NewGuid(), new AdjustCounterRequest(int.MinValue));

        var problem = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(400, problem.StatusCode);
    }
}
