using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/quick-search")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class QuickSearchController(IQuickSearchService quickSearchService) : ControllerBase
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

        try
        {
            var results = await quickSearchService.SearchAsync(q.Trim(), cancellationToken);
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
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return StatusCode(499);
        }
    }
}
