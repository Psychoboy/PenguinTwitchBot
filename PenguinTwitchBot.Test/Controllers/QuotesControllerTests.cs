using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Test.Controllers;

public class QuotesControllerTests
{
    [Fact]
    public async Task GetQuotes_ReturnsDisabledFlagAndEmptyListWhenFeatureDisabled()
    {
        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        features.IsEnabled(FeatureKeys.QuoteSystem).Returns(false);

        var controller = new QuotesController(null!, features)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.GetQuotes();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<QuotesResponseDto>(ok.Value);
        Assert.False(dto.FeatureEnabled);
        Assert.Empty(dto.Items);
        Assert.Equal(0, dto.TotalCount);
    }
}
