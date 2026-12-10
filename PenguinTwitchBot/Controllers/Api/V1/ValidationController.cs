using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Validation;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record ValidationStatusIssueDto(
    string Key,
    string Severity,
    string EntityType,
    string EntityName,
    string Message,
    string? Suggestion,
    string? Link,
    string? RelatedActionName,
    bool Ignored);

public sealed record ValidationStatusResultDto(
    DateTime ValidationDateUtc,
    int ErrorCount,
    int WarningCount,
    int InfoCount,
    int IgnoredCount,
    IReadOnlyDictionary<string, int> Stats,
    IReadOnlyList<ValidationStatusIssueDto> Issues);

public sealed record ValidationStatusStateDto(bool IsRunning, ValidationStatusResultDto? Result);

public sealed record SetValidationIssueIgnoredRequest(string? Key, bool Ignored);

[ApiController]
[Route("api/v1/admin/validation")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class ValidationController(IValidationService validationService) : ControllerBase
{
    private static readonly SemaphoreSlim RunLock = new(1, 1);

    [HttpGet]
    [ProducesResponseType(typeof(ValidationStatusStateDto), StatusCodes.Status200OK)]
    public ActionResult<ValidationStatusStateDto> Get()
    {
        var result = validationService.GetLastValidationResult();
        return Ok(new ValidationStatusStateDto(RunLock.CurrentCount == 0, result is null ? null : Map(result)));
    }

    [HttpPost("run")]
    [ProducesResponseType(typeof(ValidationStatusResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ValidationStatusResultDto>> Run()
    {
        if (!await RunLock.WaitAsync(0))
        {
            return Problem(title: "Validation running", detail: "A validation run is already in progress.", statusCode: StatusCodes.Status409Conflict);
        }

        try
        {
            return Ok(Map(await validationService.ValidateTriggersAndSubActionsAsync()));
        }
        finally
        {
            RunLock.Release();
        }
    }

    [HttpPut("ignored")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetIgnored([FromBody] SetValidationIssueIgnoredRequest? request)
    {
        if (string.IsNullOrWhiteSpace(request?.Key))
        {
            return Problem(title: "Invalid request", detail: "An issue key is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var known = validationService.GetLastValidationResult()?.Issues.Any(i => i.Key == request.Key) ?? false;
        if (!known)
        {
            return Problem(title: "Not found", detail: "That issue is not in the latest validation run. Run validation again.", statusCode: StatusCodes.Status404NotFound);
        }

        await validationService.SetIssueIgnoredAsync(request.Key, request.Ignored);
        return NoContent();
    }

    internal static string? LinkFor(ValidationIssue issue)
    {
        if (!string.IsNullOrWhiteSpace(issue.Link)) return issue.Link;

        return issue.EntityType switch
        {
            "Action" when issue.EntityId.HasValue => $"/actions/manage?actionId={issue.EntityId}",
            "Trigger" or "SubAction" when issue.RelatedActionId.HasValue => $"/actions/manage?actionId={issue.RelatedActionId}",
            "Command" => "/actions/commands",
            "Keyword" => "/actions/keywords",
            _ => null
        };
    }

    private static ValidationStatusResultDto Map(PenguinTwitchBot.Bot.Validation.ValidationResult result) => new(
        DateTime.SpecifyKind(result.ValidationDate, DateTimeKind.Utc),
        result.ErrorCount,
        result.WarningCount,
        result.InfoCount,
        result.IgnoredCount,
        new Dictionary<string, int>(result.Stats),
        result.Issues
            .Select(i => new ValidationStatusIssueDto(
                i.Key,
                i.Severity.ToString(),
                i.EntityType,
                i.EntityName,
                i.Message,
                i.Suggestion,
                LinkFor(i),
                i.EntityType != "Action" ? i.RelatedActionName : null,
                i.Ignored))
            .ToList());
}
