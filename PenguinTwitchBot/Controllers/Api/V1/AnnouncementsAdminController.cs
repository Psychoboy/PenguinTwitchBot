using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record AnnouncementAdminDto(
    Guid Id,
    Guid Revision,
    string Message,
    string MessageHtml,
    string Severity,
    string? StartDate,
    string? EndDate,
    string Status);

public sealed record SaveAnnouncementRequest(
    string? Message,
    string? Severity,
    string? StartDate,
    string? EndDate,
    Guid? ExpectedRevision);

[ApiController]
[Route("api/v1/admin/announcements")]
[Produces("application/json")]
[Authorize(Roles = "Streamer")]
public sealed class AnnouncementsAdminController(IAnnouncementAdminService announcements) : ControllerBase
{
    public const int MaxMessageLength = 4000;
    private const string DateFormat = "yyyy-MM-dd";

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AnnouncementAdminDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AnnouncementAdminDto>>> GetAll()
    {
        var today = DateTime.Now.Date;
        var items = (await announcements.GetAnnouncementsAsync())
            .OrderBy(a => a.StartDate ?? DateTime.MinValue)
            .ThenBy(a => a.Id)
            .Select(a => Map(a, today))
            .ToList();
        return Ok(items);
    }

    [HttpPost]
    [ProducesResponseType(typeof(AnnouncementAdminDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AnnouncementAdminDto>> Create([FromBody] SaveAnnouncementRequest? request)
    {
        var (announcement, error) = Parse(request, Guid.CreateVersion7());
        if (error is not null) return BadRequestProblem(error);

        await announcements.SaveAsync(User, announcement!);
        return Created($"/api/v1/admin/announcements/{announcement!.Id}", Map(announcement, DateTime.Now.Date));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(AnnouncementAdminDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AnnouncementAdminDto>> Update(Guid id, [FromBody] SaveAnnouncementRequest? request)
    {
        if (request?.ExpectedRevision is not { } expected || expected == Guid.Empty)
        {
            return BadRequestProblem("The announcement revision being edited is required.");
        }

        var (announcement, error) = Parse(request, id);
        if (error is not null) return BadRequestProblem(error);

        try
        {
            await announcements.SaveAsync(User, announcement!, expected);
        }
        catch (KeyNotFoundException)
        {
            return NotFoundProblem();
        }
        catch (AnnouncementConflictException ex)
        {
            return Problem(title: "Announcement changed", detail: ex.Message, statusCode: StatusCodes.Status409Conflict);
        }

        return Ok(Map(announcement!, DateTime.Now.Date));
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id) =>
        await announcements.DeleteAsync(User, id) ? NoContent() : NotFoundProblem();

    private static (Announcement? Announcement, string? Error) Parse(SaveAnnouncementRequest? request, Guid id)
    {
        if (request is null) return (null, "A request body is required.");

        var message = request.Message?.Trim() ?? string.Empty;
        if (message.Length == 0) return (null, "Message is required.");
        if (message.Length > MaxMessageLength) return (null, $"Messages are limited to {MaxMessageLength} characters.");

        if (!Enum.TryParse<AnnouncementSeverity>(request.Severity, ignoreCase: true, out var severity) || !Enum.IsDefined(severity))
        {
            return (null, "Severity must be Info, Success, Warning, or Error.");
        }

        if (!TryParseDate(request.StartDate, out var start)) return (null, "Start date must be in yyyy-MM-dd format.");
        if (!TryParseDate(request.EndDate, out var end)) return (null, "End date must be in yyyy-MM-dd format.");
        if (start.HasValue && end.HasValue && start.Value > end.Value) return (null, "End date must be on or after the start date.");

        return (new Announcement { Id = id, Message = message, Severity = severity, StartDate = start, EndDate = end }, null);
    }

    private static bool TryParseDate(string? value, out DateTime? date)
    {
        date = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (!DateTime.TryParseExact(value.Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) return false;
        date = parsed.Date;
        return true;
    }

    internal static string StatusOf(Announcement announcement, DateTime today) =>
        announcement.StartDate?.Date > today ? "Scheduled"
        : announcement.EndDate?.Date < today ? "Expired"
        : "Active";

    private static AnnouncementAdminDto Map(Announcement a, DateTime today) => new(
        a.Id,
        a.Revision,
        a.Message,
        GitHubMarkdownRenderer.RenderToHtml(a.Message, safe: true),
        a.Severity.ToString(),
        a.StartDate?.ToString(DateFormat, CultureInfo.InvariantCulture),
        a.EndDate?.ToString(DateFormat, CultureInfo.InvariantCulture),
        StatusOf(a, today));

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);

    private ObjectResult NotFoundProblem() =>
        Problem(title: "Not found", detail: "That announcement no longer exists.", statusCode: StatusCodes.Status404NotFound);
}
