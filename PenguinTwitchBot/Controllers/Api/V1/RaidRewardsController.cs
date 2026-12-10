using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record RaidRewardSettingsDto(
    bool Enabled,
    Guid? PointTypeId,
    long PointsToAward,
    int TimeWindowMinutes,
    string Message,
    string SubscriberMessage,
    string AnnouncementTemplate,
    string SubscriberExtendedTemplate,
    bool PostAnnouncement,
    bool PostReminders);

public sealed record RaidRewardsStateDto(RaidRewardSettingsDto Settings, IReadOnlyList<RafflePointTypeOptionDto> PointTypes);

public sealed record RaidRewardPreviewRequest(string? Text);

public sealed record PreviewSegmentDto(string Text, string? EmoteUrl);

[ApiController]
[Route("api/v1/admin/raid-rewards")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed partial class RaidRewardsController(
    IRaidRewardSettingsService raidRewardSettings,
    IPointsSystem pointsSystem,
    IEmoteService emoteService) : ControllerBase
{
    public const int MinTimeWindowMinutes = 1;
    public const int MaxTimeWindowMinutes = 120;
    public const int MaxMessageLength = 500;
    public const int MaxTemplateLength = 500;
    public const int MaxPreviewLength = 2000;

    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    [GeneratedRegex(@"(\s+)")]
    private static partial Regex WhitespaceSplit();

    [HttpGet]
    [ProducesResponseType(typeof(RaidRewardsStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RaidRewardsStateDto>> Get()
    {
        var pointTypes = await GetPointTypeOptionsAsync();
        var config = await raidRewardSettings.GetConfigAsync();
        var pointTypeId = pointTypes.Any(p => p.Id == config.PointTypeId) ? config.PointTypeId : (Guid?)null;
        return Ok(new RaidRewardsStateDto(
            new RaidRewardSettingsDto(
                config.Enabled,
                pointTypeId,
                config.PointsToAward,
                config.TimeWindowMinutes,
                config.Message,
                config.SubscriberMessage ?? string.Empty,
                config.AnnouncementTemplate,
                config.SubscriberExtendedTemplate,
                config.PostAnnouncement,
                config.PostReminders),
            pointTypes));
    }

    [HttpPut]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Save([FromBody] RaidRewardSettingsDto? request)
    {
        if (request is null) return BadRequestProblem("A request body is required.");
        if (request.PointTypeId is not { } pointTypeId || pointTypeId == Guid.Empty) return BadRequestProblem("Select a point type.");
        if (request.PointsToAward < 1) return BadRequestProblem("Points to award must be at least 1.");
        if (request.PointsToAward > PointSettingsController.MaxSafeAmount) return BadRequestProblem($"Points to award cannot exceed {PointSettingsController.MaxSafeAmount}.");
        if (request.TimeWindowMinutes is < MinTimeWindowMinutes or > MaxTimeWindowMinutes)
        {
            return BadRequestProblem($"Time window must be between {MinTimeWindowMinutes} and {MaxTimeWindowMinutes} minutes.");
        }

        var message = request.Message?.Trim() ?? string.Empty;
        var subscriberMessage = request.SubscriberMessage?.Trim() ?? string.Empty;
        var announcementTemplate = request.AnnouncementTemplate ?? string.Empty;
        var subscriberExtendedTemplate = request.SubscriberExtendedTemplate ?? string.Empty;
        if (message.Length == 0) return BadRequestProblem("The message viewers must send is required.");
        if (message.Length > MaxMessageLength || subscriberMessage.Length > MaxMessageLength)
        {
            return BadRequestProblem($"Messages are limited to {MaxMessageLength} characters.");
        }
        if (announcementTemplate.Length > MaxTemplateLength || subscriberExtendedTemplate.Length > MaxTemplateLength)
        {
            return BadRequestProblem($"Templates are limited to {MaxTemplateLength} characters.");
        }

        if (!(await GetPointTypeOptionsAsync()).Any(p => p.Id == pointTypeId))
        {
            return BadRequestProblem("The selected point type no longer exists.");
        }

        await WriteLock.WaitAsync();
        try
        {
            await raidRewardSettings.SaveConfigAsync(new RaidRewardConfig(
                Enabled: request.Enabled,
                PointTypeId: pointTypeId,
                PointsToAward: request.PointsToAward,
                TimeWindowMinutes: request.TimeWindowMinutes,
                Message: message,
                SubscriberMessage: subscriberMessage.Length == 0 ? null : subscriberMessage,
                AnnouncementTemplate: announcementTemplate,
                SubscriberExtendedTemplate: subscriberExtendedTemplate,
                PostAnnouncement: request.PostAnnouncement,
                PostReminders: request.PostAnnouncement && request.PostReminders));
        }
        finally
        {
            WriteLock.Release();
        }

        return NoContent();
    }

    [HttpPost("preview")]
    [ProducesResponseType(typeof(IReadOnlyList<PreviewSegmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<PreviewSegmentDto>>> Preview([FromBody] RaidRewardPreviewRequest? request)
    {
        var text = request?.Text ?? string.Empty;
        if (text.Length > MaxPreviewLength) return BadRequestProblem($"Preview text is limited to {MaxPreviewLength} characters.");

        var emotes = await emoteService.GetEmotesAsync();
        return Ok(Tokenize(text, emotes));
    }

    internal static IReadOnlyList<PreviewSegmentDto> Tokenize(string text, IReadOnlyDictionary<string, string> emotes)
    {
        var segments = new List<PreviewSegmentDto>();
        var buffer = new System.Text.StringBuilder();
        foreach (var token in WhitespaceSplit().Split(text))
        {
            if (token.Length == 0) continue;
            if (emotes.TryGetValue(token, out var url))
            {
                if (buffer.Length > 0)
                {
                    segments.Add(new PreviewSegmentDto(buffer.ToString(), null));
                    buffer.Clear();
                }
                segments.Add(new PreviewSegmentDto(token, url));
            }
            else
            {
                buffer.Append(token);
            }
        }
        if (buffer.Length > 0) segments.Add(new PreviewSegmentDto(buffer.ToString(), null));
        return segments;
    }

    private async Task<List<RafflePointTypeOptionDto>> GetPointTypeOptionsAsync() =>
        (await pointsSystem.GetPointTypes())
            .OrderBy(pt => pt.Name, StringComparer.OrdinalIgnoreCase)
            .Select(pt => new RafflePointTypeOptionDto(pt.Id, pt.Name))
            .ToList();

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);
}
