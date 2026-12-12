using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public class QuickSearchControllerTests
{
    [Fact]
    public async Task Search_ReturnsEmptyListForBlankQuery()
    {
        var service = Substitute.For<IQuickSearchService>();
        var controller = new QuickSearchController(service);

        var result = await controller.Search("   ", CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<QuickSearchResponseDto>(ok.Value);
        Assert.Empty(dto.Results);
        await service.DidNotReceiveWithAnyArgs().SearchAsync(default!, default);
    }

    [Fact]
    public async Task Search_TrimsQueryAndMapsResults()
    {
        var service = Substitute.For<IQuickSearchService>();
        service.SearchAsync("hydrate", Arg.Any<CancellationToken>())
            .Returns([new QuickSearchResult("Hydrate", "/actions/manage?actionId=a1", "Tune", "Actions", QuickSearchResultType.Action, "Action")]);
        var controller = new QuickSearchController(service);

        var result = await controller.Search(" hydrate ", CancellationToken.None);

        var dto = Assert.IsType<QuickSearchResponseDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        var item = Assert.Single(dto.Results);
        Assert.Equal(("Hydrate", "/actions/manage?actionId=a1", "Actions", "Action"), (item.Title, item.Href, item.Category, item.ResultType));
    }
}
