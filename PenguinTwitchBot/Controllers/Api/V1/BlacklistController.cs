using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Moderation;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record WordFilterDto(
    Guid Id,
    string Phrase,
    bool IsRegex,
    bool PermaBan,
    int TimeOutLength,
    string BanReason,
    bool IsSilent,
    string Message,
    bool ExcludeRegulars,
    bool ExcludeSubscribers,
    bool ExcludeVips);

public sealed record SaveWordFilterRequest(
    string Phrase,
    bool IsRegex,
    bool PermaBan,
    int TimeOutLength,
    string BanReason,
    bool IsSilent,
    string? Message,
    bool ExcludeRegulars,
    bool ExcludeSubscribers,
    bool ExcludeVips);

public sealed record WordFilterTestPattern(string Phrase, bool IsRegex);

public sealed record TestWordFilterRequest(string Message, WordFilterTestPattern? Pattern);

public sealed record TestWordFilterResponse(bool Matched, IReadOnlyList<WordFilterDto> Matches, string? Error);

[ApiController]
[Route("api/v1/blacklist")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class BlacklistController(IBlacklistService blacklist) : ControllerBase
{
    public const int MaxTimeoutSeconds = 1209600;
    public const int MaxPhraseLength = 500;
    public const int MaxTestMessageLength = 1000;
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(500);

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<WordFilterDto>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<WordFilterDto>> GetAll() =>
        Ok(blacklist.GetBlackList().Select(Map).ToList());

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(WordFilterDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WordFilterDto>> Get(Guid id)
    {
        var filter = await blacklist.GetWordFilter(id);
        return filter is null ? NotFoundProblem() : Ok(Map(filter));
    }

    [HttpPost]
    [ProducesResponseType(typeof(WordFilterDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WordFilterDto>> Create([FromBody] SaveWordFilterRequest? request)
    {
        var error = Validate(request);
        if (error is not null)
        {
            return BadRequestProblem(error);
        }

        var filter = new WordFilter();
        Apply(filter, request!);
        await blacklist.AddBlacklist(filter);
        return Created($"/api/v1/blacklist/{filter.Id}", Map(filter));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(WordFilterDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WordFilterDto>> Update(Guid id, [FromBody] SaveWordFilterRequest? request)
    {
        var error = Validate(request);
        if (error is not null)
        {
            return BadRequestProblem(error);
        }

        var filter = await blacklist.GetWordFilter(id);
        if (filter is null)
        {
            return NotFoundProblem();
        }

        Apply(filter, request!);
        await blacklist.UpdateBlacklist(filter);
        return Ok(Map(filter));
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var filter = await blacklist.GetWordFilter(id);
        if (filter is null)
        {
            return NotFoundProblem();
        }

        await blacklist.DeleteBlacklist(filter);
        return NoContent();
    }

    [HttpPost("test")]
    [ProducesResponseType(typeof(TestWordFilterResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public ActionResult<TestWordFilterResponse> Test([FromBody] TestWordFilterRequest? request)
    {
        if (request is null || request.Message is null)
        {
            return BadRequestProblem("A test message is required.");
        }

        if (request.Message.Length > MaxTestMessageLength)
        {
            return BadRequestProblem($"Test messages are limited to {MaxTestMessageLength} characters.");
        }

        if (string.IsNullOrWhiteSpace(request.Message))
        {
            return Ok(new TestWordFilterResponse(false, [], null));
        }

        if (request.Pattern is not null)
        {
            if (string.IsNullOrWhiteSpace(request.Pattern.Phrase))
            {
                return Ok(new TestWordFilterResponse(false, [], null));
            }

            var matched = Evaluate(request.Pattern.Phrase.Trim(), request.Pattern.IsRegex, request.Message, out var patternError);
            return Ok(new TestWordFilterResponse(matched, [], patternError));
        }

        var matches = new List<WordFilterDto>();
        string? firstError = null;
        foreach (var filter in blacklist.GetBlackList())
        {
            if (Evaluate(filter.Phrase, filter.IsRegex, request.Message, out var error))
            {
                matches.Add(Map(filter));
            }
            else if (error is not null)
            {
                firstError ??= error;
            }
        }

        return Ok(new TestWordFilterResponse(matches.Count > 0, matches, firstError));
    }

    private static bool Evaluate(string phrase, bool isRegex, string message, out string? error)
    {
        error = null;
        if (!isRegex)
        {
            return message.Contains(phrase, StringComparison.OrdinalIgnoreCase);
        }

        try
        {
            return new Regex(phrase, RegexOptions.None, RegexTimeout).IsMatch(message);
        }
        catch (RegexMatchTimeoutException)
        {
            error = $"Evaluation timed out for regex '{phrase}'.";
        }
        catch (ArgumentException ex)
        {
            error = ex.Message;
        }

        return false;
    }

    private static string? Validate(SaveWordFilterRequest? request)
    {
        if (request is null)
        {
            return "A word filter payload is required.";
        }

        var phrase = request.Phrase?.Trim();
        if (string.IsNullOrEmpty(phrase))
        {
            return "A phrase or pattern is required.";
        }

        if (phrase.Length > MaxPhraseLength)
        {
            return $"Phrases are limited to {MaxPhraseLength} characters.";
        }

        if (request.IsRegex)
        {
            try
            {
                _ = new Regex(phrase, RegexOptions.None, RegexTimeout);
            }
            catch (ArgumentException ex)
            {
                return $"Invalid regular expression: {ex.Message}";
            }
        }

        if (request.TimeOutLength < 1 || request.TimeOutLength > MaxTimeoutSeconds)
        {
            return $"Timeout length must be between 1 and {MaxTimeoutSeconds} seconds.";
        }

        if (string.IsNullOrWhiteSpace(request.BanReason))
        {
            return "A ban or timeout reason is required.";
        }

        if (!request.IsSilent && string.IsNullOrWhiteSpace(request.Message))
        {
            return "A chat response message is required unless the filter is silent.";
        }

        return null;
    }

    private static void Apply(WordFilter filter, SaveWordFilterRequest request)
    {
        filter.Phrase = request.Phrase.Trim();
        filter.IsRegex = request.IsRegex;
        filter.PermaBan = request.PermaBan;
        filter.TimeOutLength = request.TimeOutLength;
        filter.BanReason = request.BanReason.Trim();
        filter.IsSilent = request.IsSilent;
        filter.Message = request.IsSilent ? string.Empty : request.Message!.Trim();
        filter.ExcludeRegulars = request.ExcludeRegulars;
        filter.ExcludeSubscribers = request.ExcludeSubscribers;
        filter.ExcludeVips = request.ExcludeVips;
    }

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);

    private ObjectResult NotFoundProblem() =>
        Problem(title: "Not found", detail: "That word filter no longer exists.", statusCode: StatusCodes.Status404NotFound);

    private static WordFilterDto Map(WordFilter x) => new(
        x.Id,
        x.Phrase,
        x.IsRegex,
        x.PermaBan,
        x.TimeOutLength,
        x.BanReason,
        x.IsSilent,
        x.Message,
        x.ExcludeRegulars,
        x.ExcludeSubscribers,
        x.ExcludeVips);
}
