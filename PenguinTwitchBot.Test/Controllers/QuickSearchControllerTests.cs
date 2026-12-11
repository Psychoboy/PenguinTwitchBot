using PenguinTwitchBot.Models.Api.V1;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public class QuickSearchControllerTests
{
    [Fact]
    public async Task Search_ReturnsEmptyListForBlankQuery()
    {
        var service = Substitute.For<IQuickSearchService>();
        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        var controller = new QuickSearchController(service, features);

        var result = await controller.Search("   ", CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<QuickSearchResponseDto>(ok.Value);
        Assert.Empty(dto.Results);
        await service.DidNotReceiveWithAnyArgs().SearchAsync(default!, default!, default);
    }

    [Fact]
    public async Task Search_PassesFullPageCatalogIncludingAnnouncementsForStreamer()
    {
        IEnumerable<QuickSearchResult>? capturedPages = null;
        var service = Substitute.For<IQuickSearchService>();
        service.SearchAsync("announce", Arg.Do<IEnumerable<QuickSearchResult>>(p => capturedPages = p.ToList()), Arg.Any<CancellationToken>())
            .Returns([
                new QuickSearchResult("Announcements", "/settings/announcements", "", "Pages", QuickSearchResultType.Page, "Configuration")
            ]);

        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Streamer")], "Cookies"))
        };
        var controller = new QuickSearchController(service, features)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        var result = await controller.Search(" announce ", CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<QuickSearchResponseDto>(ok.Value);
        Assert.Single(dto.Results);
        Assert.NotNull(capturedPages);
        Assert.Contains(capturedPages!, p => p.Href == "/settings/announcements");
        Assert.Contains(capturedPages!, p => p.Href == "/overlay/fireworks-queue");
    }
}
