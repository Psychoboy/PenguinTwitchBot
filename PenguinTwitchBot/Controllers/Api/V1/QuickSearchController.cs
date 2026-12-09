using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record QuickSearchItemDto(
    string Title,
    string Href,
    string Category,
    string ResultType,
    string? Subtitle);

public sealed record QuickSearchResponseDto(
    IReadOnlyList<QuickSearchItemDto> Results);

[ApiController]
[Route("api/v1/quick-search")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class QuickSearchController(
    IQuickSearchService quickSearchService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(QuickSearchResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<QuickSearchResponseDto>> Search(
        [FromQuery] string? q,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return Ok(new QuickSearchResponseDto([]));
        }

        var isStreamer = User?.IsInRole("Streamer") == true;
        var pageLinks = QuickSearchPageCatalog.BuildPageLinks(featureRuntimeCoordinator, isStreamer);
        var results = await quickSearchService.SearchAsync(q.Trim(), pageLinks, cancellationToken);
        var items = results
            .Select(r => new QuickSearchItemDto(
                Title: r.Title,
                Href: r.Href,
                Category: r.Category,
                ResultType: r.ResultType.ToString(),
                Subtitle: r.Subtitle))
            .ToList();

        return Ok(new QuickSearchResponseDto(items));
    }
}
