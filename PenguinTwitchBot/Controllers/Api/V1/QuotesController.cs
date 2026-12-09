using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/quotes")]
[Produces("application/json")]
public sealed class QuotesController(
    QuoteSystem quoteSystem,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator) : ControllerBase
{
    private const int MaxPageSize = 200;

    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(QuotesResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<QuotesResponseDto>> GetQuotes(
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var enabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.QuoteSystem);
        if (!enabled)
        {
            return Ok(new QuotesResponseDto([], 0, page, pageSize, FeatureEnabled: false));
        }

        var quotes = (await quoteSystem.GetQuotes())
            .OrderByDescending(x => x.Number > 0 ? x.Number : int.MaxValue)
            .AsEnumerable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            quotes = quotes.Where(q =>
                q.Quote.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                q.CreatedBy.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                q.Game.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                q.Number.ToString().Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var matched = quotes.ToList();
        var paged = matched
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(q => new QuoteDto(
                Id: q.Id,
                Number: q.Number,
                Quote: q.Quote,
                Game: q.Game,
                CreatedBy: q.CreatedBy,
                CreatedOn: q.CreatedOn))
            .ToList();

        return Ok(new QuotesResponseDto(paged, matched.Count, page, pageSize, FeatureEnabled: true));
    }
}
