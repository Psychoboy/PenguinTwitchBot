using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record RaidHistoryRowDto(
    Guid? Id,
    string UserId,
    string Name,
    string DisplayName,
    int TotalIncomingRaids,
    int TotalIncomingRaidViewers,
    int TotalOutgoingRaids,
    int TotalOutgoingRaidViewers,
    bool IsOnline,
    DateTime? LastIncomingRaidUtc,
    DateTime? LastOutgoingRaidUtc,
    string LastGame,
    bool IsStreamTeamMember,
    IReadOnlyList<string> StreamTeamNames,
    bool IsHistoryEntry);

public sealed record RaidHistoryStateDto(bool ShowLiveTeamMembers, IReadOnlyList<RaidHistoryRowDto> Items);

public sealed record UpdateRaidHistorySettingsRequest(bool ShowLiveTeamMembers);

public sealed record PruneRaidHistoryRequest(int Days);

public sealed record PruneRaidHistoryResponse(int Removed);

public sealed record StartRaidRequest(string Name);

[ApiController]
[Route("api/v1/raid-history")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class RaidHistoryController(
    IRaidTracker raidTracker,
    IRaidHistorySettingsService settingsService) : ControllerBase
{
    public const int MaxPruneDays = 3650;

    [HttpGet]
    [ProducesResponseType(typeof(RaidHistoryStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RaidHistoryStateDto>> Get()
    {
        var showLiveTeamMembers = await settingsService.GetShowLiveTeamMembersAsync();
        var items = await raidTracker.GetDisplayHistoryAsync(showLiveTeamMembers);
        return Ok(new RaidHistoryStateDto(showLiveTeamMembers, items.Select(Map).ToList()));
    }

    [HttpPut("settings")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateSettings([FromBody] UpdateRaidHistorySettingsRequest? request)
    {
        if (request is null)
        {
            return Problem(title: "Invalid request", detail: "A settings payload is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        await settingsService.SetShowLiveTeamMembersAsync(request.ShowLiveTeamMembers);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Remove(Guid id)
    {
        var items = await raidTracker.GetDisplayHistoryAsync(includeLiveTeamMembers: false);
        var entry = items.Select(x => x.HistoryEntry).FirstOrDefault(x => x is not null && x.Id == id);
        if (entry is null)
        {
            return Problem(title: "Not found", detail: "That raid history entry no longer exists.", statusCode: StatusCodes.Status404NotFound);
        }

        await raidTracker.RemoveRaidHistory(entry);
        return NoContent();
    }

    [HttpPost("prune")]
    [ProducesResponseType(typeof(PruneRaidHistoryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PruneRaidHistoryResponse>> Prune([FromBody] PruneRaidHistoryRequest? request)
    {
        if (request is null || request.Days < 1 || request.Days > MaxPruneDays)
        {
            return Problem(
                title: "Invalid request",
                detail: $"Days must be between 1 and {MaxPruneDays}.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var removed = await raidTracker.PruneRaidHistory(DateTime.UtcNow.AddDays(-request.Days));
        return Ok(new PruneRaidHistoryResponse(removed));
    }

    [HttpPost("raid")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Raid([FromBody] StartRaidRequest? request)
    {
        var name = request?.Name?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return Problem(title: "Invalid request", detail: "A channel name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var result = await raidTracker.Raid(name);
        if (!result.IsSuccess)
        {
            return Problem(
                title: "Raid not started",
                detail: string.IsNullOrWhiteSpace(result.Message) ? "The raid could not be started." : result.Message,
                statusCode: StatusCodes.Status409Conflict);
        }

        return NoContent();
    }

    private static RaidHistoryRowDto Map(RaidHistoryItem item) => new(
        item.HistoryEntry?.Id,
        item.UserId,
        item.Name,
        item.DisplayName,
        item.TotalIncomingRaids,
        item.TotalIncomingRaidViewers,
        item.TotalOutgoingRaids,
        item.TotalOutGoingRaidViewers,
        item.IsOnline,
        ToUtc(item.LastIncomingRaid),
        ToUtc(item.LastOutgoingRaid),
        item.LastGame,
        item.IsStreamTeamMember,
        item.StreamTeamNames,
        item.IsHistoryEntry);

    private static DateTime? ToUtc(DateTime value) =>
        value == DateTime.MinValue ? null : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
