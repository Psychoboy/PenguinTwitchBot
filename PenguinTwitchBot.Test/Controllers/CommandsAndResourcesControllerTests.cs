using PenguinTwitchBot.Services;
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
            null!,
            Substitute.For<IUploadLimitSettingsService>());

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

    private static ActionResourcesController CounterController(ICounterService counters) =>
        new(Substitute.For<IAutoTimers>(), counters, Substitute.For<IServiceScopeFactory>(), Substitute.For<IQueueManager>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    RequestServices = new ServiceCollection().AddLogging().AddMvcCore().Services.BuildServiceProvider(),
                },
            },
        };

    private static SaveCounterRequest CounterRequest(CounterCommandOptionsDto? command = null) =>
        new("Deaths", null, 0, 0, 1, null, null, Command: command);

    [Fact]
    public async Task ActionResourcesController_CreateCounterWithoutCommandPassesNullOptions()
    {
        var counters = Substitute.For<ICounterService>();
        counters.CreateCounterWithActionAsync(Arg.Any<Counter>(), null).Returns(c => c.Arg<Counter>());

        var result = await CounterController(counters).CreateCounter(CounterRequest());

        Assert.Equal(StatusCodes.Status201Created, Assert.IsType<ObjectResult>(result.Result).StatusCode);
        await counters.Received(1).CreateCounterWithActionAsync(Arg.Is<Counter>(c => c.CounterName == "Deaths"), null);
    }

    [Fact]
    public async Task ActionResourcesController_CreateCounterWithCommandMapsOptions()
    {
        var counters = Substitute.For<ICounterService>();
        counters.CreateCounterWithActionAsync(Arg.Any<Counter>(), Arg.Any<CounterActionCreationOptions?>()).Returns(c => c.Arg<Counter>());

        var result = await CounterController(counters).CreateCounter(
            CounterRequest(new CounterCommandOptionsDto("!Dead", "%counter_value%", "Subscriber", -1, 10, " ")));

        Assert.Equal(StatusCodes.Status201Created, Assert.IsType<ObjectResult>(result.Result).StatusCode);
        await counters.Received(1).CreateCounterWithActionAsync(Arg.Any<Counter>(), Arg.Is<CounterActionCreationOptions?>(o =>
            o!.CreateActionAndCommand && o.CommandName == "dead" && o.ResponseMessage == "%counter_value%" &&
            o.MinimumRank == Rank.Subscriber && o.UserCooldown == 0 && o.GlobalCooldown == 10 && o.Group == "Counters"));
    }

    [Theory]
    [InlineData("two words", "Viewer")]
    [InlineData("deaths", "NotARank")]
    public async Task ActionResourcesController_CreateCounterRejectsInvalidCommand(string commandName, string rank)
    {
        var counters = Substitute.For<ICounterService>();

        var result = await CounterController(counters).CreateCounter(CounterRequest(new CounterCommandOptionsDto(commandName, null, rank)));

        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(result.Result).StatusCode);
        await counters.DidNotReceiveWithAnyArgs().CreateCounterWithActionAsync(default!, default);
    }

    [Fact]
    public async Task ActionResourcesController_CreateCounterReturnsConflictForDuplicates()
    {
        var counters = Substitute.For<ICounterService>();
        counters.CreateCounterWithActionAsync(Arg.Any<Counter>(), Arg.Any<CounterActionCreationOptions?>())
            .Returns<Counter>(_ => throw new InvalidOperationException("Command '!deaths' already exists."));

        var result = await CounterController(counters).CreateCounter(CounterRequest(new CounterCommandOptionsDto("deaths", null)));

        Assert.Equal(StatusCodes.Status409Conflict, Assert.IsType<ObjectResult>(result.Result).StatusCode);
    }

    [Fact]
    public async Task ActionResourcesController_GetCounterCommandReturnsLinkedCommandOrNoContent()
    {
        var counters = Substitute.For<ICounterService>();
        var linkedId = Guid.NewGuid();
        var unlinkedId = Guid.NewGuid();
        counters.GetCounterByIdAsync(linkedId).Returns(new Counter { Id = linkedId, CounterName = "deaths" });
        counters.GetCounterByIdAsync(unlinkedId).Returns(new Counter { Id = unlinkedId, CounterName = "wins" });
        var commands = Substitute.For<IActionCommandService>();
        var cmdId = Guid.NewGuid();
        commands.GetByCommandNameAsync("deaths").Returns(new PenguinTwitchBot.Database.Bot.Models.Commands.ActionCommand
        {
            Id = cmdId, CommandName = "deaths", MinimumRank = Rank.Moderator, UserCooldown = 7
        });
        var controller = CounterController(counters);

        var linked = Assert.IsType<OkObjectResult>((await controller.GetCounterCommand(linkedId, commands)).Result);
        Assert.Equal(new LinkedCounterCommandDto(cmdId, "deaths", "Moderator", 7), linked.Value);
        Assert.IsType<NoContentResult>((await controller.GetCounterCommand(unlinkedId, commands)).Result);
        Assert.IsType<NotFoundResult>((await controller.GetCounterCommand(Guid.NewGuid(), commands)).Result);
    }

    [Fact]
    public async Task ActionResourcesController_CreateCounterCommandHandlesMissingConflictAndSuccess()
    {
        var counters = Substitute.For<ICounterService>();
        var okId = Guid.NewGuid();
        var takenId = Guid.NewGuid();
        counters.GetCounterByIdAsync(okId).Returns(new Counter { Id = okId, CounterName = "deaths" });
        counters.GetCounterByIdAsync(takenId).Returns(new Counter { Id = takenId, CounterName = "wins" });
        counters.CreateActionForCounterAsync(Arg.Is<Counter>(c => c.Id == takenId), Arg.Any<CounterActionCreationOptions>())
            .Returns(_ => throw new InvalidOperationException("Command '!wins' already exists."));
        var controller = CounterController(counters);

        Assert.IsType<NotFoundResult>(await controller.CreateCounterCommand(Guid.NewGuid(), new CounterCommandOptionsDto("x", null)));
        Assert.Equal(StatusCodes.Status409Conflict,
            Assert.IsType<ObjectResult>(await controller.CreateCounterCommand(takenId, new CounterCommandOptionsDto("", null))).StatusCode);
        Assert.Equal(StatusCodes.Status201Created,
            Assert.IsType<StatusCodeResult>(await controller.CreateCounterCommand(okId, new CounterCommandOptionsDto("", null))).StatusCode);
        await counters.Received(1).CreateActionForCounterAsync(
            Arg.Is<Counter>(c => c.Id == okId), Arg.Is<CounterActionCreationOptions>(o => o.CommandName == "deaths"));
    }
}
