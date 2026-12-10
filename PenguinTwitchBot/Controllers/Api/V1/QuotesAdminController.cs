using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record QuoteManagementStateDto(bool FeatureEnabled, IReadOnlyList<QuoteDto> Items);

public sealed record CreateQuoteRequest(string? Quote, string? Game, string? CreatedBy);

public sealed record UpdateQuoteRequest(string? Quote, string? Game);

[ApiController]
[Route("api/v1/quotes/manage")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor, Moderator")]
public sealed class QuotesAdminController(
    IQuoteManagementService quotes,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator) : ControllerBase
{
    public const int MaxQuoteLength = 1000;
    public const int MaxGameLength = 200;
    public const int MaxCreatedByLength = 100;

    [HttpGet]
    [ProducesResponseType(typeof(QuoteManagementStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<QuoteManagementStateDto>> GetAll()
    {
        if (!FeatureEnabled)
        {
            return Ok(new QuoteManagementStateDto(false, []));
        }

        var items = (await quotes.GetAllQuotesForManagement())
            .OrderByDescending(x => x.Number > 0 ? x.Number : int.MaxValue)
            .Select(Map)
            .ToList();
        return Ok(new QuoteManagementStateDto(true, items));
    }

    [HttpPost]
    [ProducesResponseType(typeof(QuoteDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<QuoteDto>> Create([FromBody] CreateQuoteRequest? request)
    {
        if (!FeatureEnabled) return FeatureDisabledProblem();

        var quoteText = request?.Quote?.Trim() ?? string.Empty;
        var game = request?.Game?.Trim() ?? string.Empty;
        var createdBy = string.IsNullOrWhiteSpace(request?.CreatedBy) ? User.Identity?.Name?.Trim() ?? string.Empty : request.CreatedBy.Trim();
        var error = Validate(quoteText, game) ?? (createdBy.Length switch
        {
            0 => "Enter who recorded this quote.",
            > MaxCreatedByLength => $"Created By is limited to {MaxCreatedByLength} characters.",
            _ => null,
        });
        if (error is not null) return BadRequestProblem(error);

        var created = await quotes.AddQuote(new QuoteType
        {
            Quote = quoteText,
            Game = game,
            CreatedBy = createdBy,
            CreatedOn = DateTime.UtcNow,
        });
        var number = (await quotes.GetAllQuotesForManagement()).FirstOrDefault(q => q.Id == created.Id)?.Number ?? 0;
        return Created(
            $"/api/v1/quotes/manage/{created.Id}",
            new QuoteDto(created.Id, number, created.Quote, created.Game, created.CreatedBy, AsUtc(created.CreatedOn)));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(QuoteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<QuoteDto>> Update(Guid id, [FromBody] UpdateQuoteRequest? request)
    {
        if (!FeatureEnabled) return FeatureDisabledProblem();

        var quoteText = request?.Quote?.Trim() ?? string.Empty;
        var game = request?.Game?.Trim() ?? string.Empty;
        var error = Validate(quoteText, game);
        if (error is not null) return BadRequestProblem(error);

        if (!await quotes.UpdateQuote(id, quoteText, game)) return NotFoundProblem();

        var updated = (await quotes.GetAllQuotesForManagement()).FirstOrDefault(q => q.Id == id);
        return updated is null ? NotFoundProblem() : Ok(Map(updated));
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id)
    {
        if (!FeatureEnabled) return FeatureDisabledProblem();
        return await quotes.DeleteQuote(id) ? NoContent() : NotFoundProblem();
    }

    private bool FeatureEnabled => featureRuntimeCoordinator.IsEnabled(FeatureKeys.QuoteSystem);

    private static string? Validate(string quoteText, string game)
    {
        if (quoteText.Length == 0) return "Quote text is required.";
        if (quoteText.Length > MaxQuoteLength) return $"Quotes are limited to {MaxQuoteLength} characters.";
        if (game.Length > MaxGameLength) return $"Game is limited to {MaxGameLength} characters.";
        return null;
    }

    private static QuoteDto Map(FilteredQuoteType q) =>
        new(q.Id, q.Number, q.Quote, q.Game, q.CreatedBy, AsUtc(q.CreatedOn));

    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private ObjectResult FeatureDisabledProblem() =>
        Problem(title: "Quotes disabled", detail: "The Quote System feature is disabled.", statusCode: StatusCodes.Status409Conflict);

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);

    private ObjectResult NotFoundProblem() =>
        Problem(title: "Not found", detail: "That quote no longer exists.", statusCode: StatusCodes.Status404NotFound);
}
