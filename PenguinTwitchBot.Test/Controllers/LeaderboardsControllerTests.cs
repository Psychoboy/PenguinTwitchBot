using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Test.Controllers;

public class LeaderboardsControllerTests
{
    [Fact]
    public async Task GetEntries_ReturnsBadRequestForUnsupportedType()
    {
        var points = Substitute.For<IPointsSystem>();
        var subTracker = Substitute.For<ISubscriptionTracker>();
        var controller = new LeaderboardsController(null!, points, null!, subTracker)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.GetEntries(type: "UnknownType");

        var objectResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, objectResult.StatusCode);
        Assert.IsType<ProblemDetails>(objectResult.Value);
    }

    [Fact]
    public async Task GetSubscribers_ReturnsMappedSubscriberEntries()
    {
        var points = Substitute.For<IPointsSystem>();
        var subTracker = Substitute.For<ISubscriptionTracker>();
        subTracker.GetTopCurrentSubscribersAsync(SubscriberLeaderboardMetric.ConsecutiveMonths, 5)
            .Returns(
            [
                new SubscriberLeaderboardEntry(
                    Rank: 1,
                    UserId: "u1",
                    Username: "topsub",
                    DisplayName: "TopSub",
                    Tier: "2000",
                    TotalMonths: 18,
                    ConsecutiveMonths: 10)
            ]);

        var controller = new LeaderboardsController(null!, points, null!, subTracker)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.GetSubscribers(metric: "consecutive", limit: 5);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<SubscriberLeaderboardResponseDto>(ok.Value);
        Assert.Equal("consecutive", dto.Metric);
        Assert.Single(dto.Items);
        Assert.Equal("TopSub", dto.Items[0].DisplayName);
        Assert.Equal(10, dto.Items[0].ConsecutiveMonths);
    }
}
