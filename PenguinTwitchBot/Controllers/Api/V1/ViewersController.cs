using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot;
using PenguinTwitchBot.Bot.Admin;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Fishing.PeopleFish;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Models;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/viewers")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Moderator")]
public sealed class ViewersController(
    IViewerFeature viewerFeature,
    ILoyaltyFeature loyaltyFeature,
    IPointsSystem pointsSystem,
    ISubscriptionTracker subscriptionTracker,
    IChatHistory chatHistory,
    IIpLogFeature ipLogFeature,
    IGiveawayFeature giveawayFeature,
    ITwitchService twitchService,
    IPeopleFishService peopleFish,
    ILogger<ViewersController> logger) : ControllerBase
{
    public const int MinSearchLength = 3;
    public const int MaxSearchLength = 25;
    public const int MaxSearchResults = 200;
    public const int MaxTitleLength = 100;
    public const int MaxChatPageSize = 100;

    [HttpGet("search")]
    [ProducesResponseType(typeof(ViewerSearchResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ViewerSearchResponse>> Search([FromQuery] string? q)
    {
        var term = q?.Trim().TrimStart('@') ?? string.Empty;
        if (term.Length < MinSearchLength || term.Length > MaxSearchLength)
        {
            return BadRequestProblem($"Search must be between {MinSearchLength} and {MaxSearchLength} characters.");
        }

        var current = await viewerFeature.SearchForViewer(term);
        var currentIds = current.Select(v => v.Id).ToHashSet();
        var previous = (await viewerFeature.SearchPreviousNames(term)).Where(m => !currentIds.Contains(m.Viewer.Id));
        var matches = current.Select(MapSummary)
            .Concat(previous.Select(m => MapSummary(m.Viewer) with { MatchedPreviousName = m.PreviousName }))
            .OrderByDescending(v => v.LastSeenUtc)
            .ToList();
        return Ok(new ViewerSearchResponse(
            matches.Take(MaxSearchResults).ToList(),
            matches.Count > MaxSearchResults));
    }

    [HttpGet("roles")]
    [ProducesResponseType(typeof(IReadOnlyList<ViewerSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ViewerSummaryDto>>> GetViewersWithRoles() =>
        Ok((await viewerFeature.GetViewersWithRoles())
            .Where(v => !v.isBroadcaster)
            .OrderByDescending(v => v.LastSeen)
            .Select(MapSummary)
            .ToList());

    [HttpPost("roles/update")]
    [Authorize(Roles = "Streamer, Editor")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> UpdateRoles()
    {
        var failed = await viewerFeature.UpdateRoles();
        var fishSynced = await SyncPeopleFishAsync();
        if (failed.Count == 0 && fishSynced) return NoContent();

        var detail = failed.Count > 0
            ? $"Couldn't get {string.Join(", ", failed)} from Twitch, so those weren't changed. The other roles were updated."
            : "Roles were updated, but people fish weren't. The hourly sync will try again.";
        return Problem(title: "Roles partly updated", detail: detail, statusCode: StatusCodes.Status502BadGateway);
    }

    [HttpDelete("{id:guid}/vip")]
    [Authorize(Roles = "Streamer, Editor")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> RemoveVip(Guid id)
    {
        var viewer = await viewerFeature.GetViewerById(id);
        if (viewer is null)
        {
            return NotFoundProblem();
        }
        if (!await twitchService.RemoveVip(viewer.UserId))
        {
            return Problem(title: "Twitch refused", detail: "Twitch didn't remove the VIP. Check the bot's streamer account is connected and try again.", statusCode: StatusCodes.Status502BadGateway);
        }

        // Re-read so changes saved during the Twitch call (e.g. last seen) aren't overwritten.
        viewer = await viewerFeature.GetViewerById(id) ?? viewer;
        viewer.isVip = false;
        await viewerFeature.SaveViewer(viewer);
        await SyncPeopleFishAsync();
        return NoContent();
    }

    private async Task<bool> SyncPeopleFishAsync()
    {
        try
        {
            await peopleFish.SyncAsync(refreshAvatars: false);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "People fish sync after a role change failed; the hourly sync will catch up.");
            return false;
        }
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ViewerProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ViewerProfileDto>> GetById(Guid id)
    {
        var viewer = await viewerFeature.GetViewerById(id);
        return viewer is null ? NotFoundProblem() : Ok(await BuildProfile(viewer));
    }

    [HttpGet("by-name/{name}")]
    [ProducesResponseType(typeof(ViewerProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ViewerProfileDto>> GetByName(string name)
    {
        var normalized = UsernameNormalizer.Normalize(name.Trim().TrimStart('@'));
        var viewer = string.IsNullOrEmpty(normalized) ? null : await viewerFeature.GetViewerByUserName(normalized);
        return viewer is null ? NotFoundProblem() : Ok(await BuildProfile(viewer));
    }

    [HttpPut("{id:guid}/title")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateTitle(Guid id, [FromBody] UpdateViewerTitleRequest? request)
    {
        if (request is null)
        {
            return BadRequestProblem("A request body is required.");
        }

        var title = request.Title?.Trim() ?? string.Empty;
        if (title.Length > MaxTitleLength)
        {
            return BadRequestProblem($"Titles are limited to {MaxTitleLength} characters.");
        }

        var viewer = await viewerFeature.GetViewerById(id);
        if (viewer is null)
        {
            return NotFoundProblem();
        }

        viewer.Title = title;
        await viewerFeature.SaveViewer(viewer);
        return NoContent();
    }

    [HttpGet("{id:guid}/chat")]
    [ProducesResponseType(typeof(ViewerChatPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ViewerChatPageDto>> GetChat(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] bool includeCommands = false)
    {
        var viewer = await viewerFeature.GetViewerById(id);
        if (viewer is null)
        {
            return NotFoundProblem();
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxChatPageSize);
        var response = await chatHistory.GetViewerChatMessages(
            viewer.UserId,
            new PaginationFilter { Page = page - 1, Count = pageSize, Filter = viewer.Username },
            includeCommands);
        return Ok(new ViewerChatPageDto(
            response.Data.Select(m => new ViewerChatMessageDto(m.Id, m.Message, AsUtc(m.CreatedAt))).ToList(),
            response.TotalItems,
            page,
            pageSize));
    }

    [HttpGet("{id:guid}/ip-logs")]
    [Authorize(Roles = "Streamer, Editor")]
    [ProducesResponseType(typeof(ViewerIpLogsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ViewerIpLogsDto>> GetIpLogs(Guid id)
    {
        var viewer = await viewerFeature.GetViewerById(id);
        if (viewer is null)
        {
            return NotFoundProblem();
        }

        var connections = await ipLogFeature.GetIpLogsForUser(viewer.Username, viewer.UserId);
        var shared = await ipLogFeature.GetDuplicateIpsForUser(viewer.Username, viewer.UserId);
        return Ok(new ViewerIpLogsDto(
            connections.OrderByDescending(x => x.ConnectedDate).Select(MapIpLog).ToList(),
            shared.OrderByDescending(x => x.ConnectedDate).Select(MapIpLog).ToList()));
    }

    [HttpGet("shared-ips")]
    [Authorize(Roles = "Streamer, Editor")]
    [ProducesResponseType(typeof(IReadOnlyList<SharedIpPairDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SharedIpPairDto>>> GetSharedIps()
    {
        var pairs = (await ipLogFeature.GetAllDuplicateIps()).Data;
        var excluded = (await giveawayFeature.GetAllExclusions())
            .Select(x => x.UserId)
            .Where(x => x.Length > 0)
            .ToHashSet();

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<SharedIpPairDto>();
        foreach (var pair in pairs)
        {
            var isNew = !seen.Contains(pair.User1) || !seen.Contains(pair.User2);
            seen.Add(pair.User1);
            seen.Add(pair.User2);
            if (isNew)
            {
                result.Add(new SharedIpPairDto(pair.User1, pair.User2, excluded.Contains(pair.User1Id), excluded.Contains(pair.User2Id)));
            }
        }

        return Ok(result);
    }

    private async Task<ViewerProfileDto> BuildProfile(Viewer viewer)
    {
        var follower = await viewerFeature.GetFollowerByUserIdAsync(viewer.UserId);
        var points = new List<ViewerPointRankDto>();
        foreach (var pointType in await pointsSystem.GetPointTypes())
        {
            var rank = await pointsSystem.GetPointsWithRankByUserId(viewer.UserId, pointType.Id);
            points.Add(new ViewerPointRankDto(pointType.Id, pointType.Name, rank?.Points ?? 0, rank?.Ranking ?? 0));
        }

        var messages = await loyaltyFeature.GetUserMessagesAndRank(viewer.Username);
        var time = await loyaltyFeature.GetUserTimeAndRank(viewer.Username);
        var created = await viewerFeature.GetUserCreatedAsync(viewer.Username);
        var subHistory = await subscriptionTracker.GetSubHistoryAsync(viewer.Username, viewer.UserId);
        var lastSub = subHistory?.LastSub ?? await subscriptionTracker.LastSub(viewer.Username);

        var nameHistory = await viewerFeature.GetNameHistory(viewer.UserId);

        return new ViewerProfileDto(
            viewer.Id,
            viewer.UserId,
            viewer.Username,
            string.IsNullOrWhiteSpace(viewer.DisplayName) ? viewer.Username : viewer.DisplayName,
            viewer.Title,
            viewer.isBroadcaster,
            viewer.isMod,
            viewer.isVip,
            viewer.isSub,
            AsUtc(viewer.LastSeen),
            follower is null ? null : AsUtc(follower.FollowDate),
            AsUtc(created),
            messages is null ? null : new ViewerRankDto(messages.MessageCount, messages.Ranking),
            time is null ? null : new ViewerRankDto(time.Time, time.Ranking),
            time is null || time.Time <= 0 ? "0s" : StaticTools.ConvertToCompoundDuration(time.Time),
            points,
            subHistory is null && lastSub is null
                ? null
                : new ViewerSubscriptionDto(
                    subHistory?.IsActive ?? false,
                    subHistory?.Tier ?? string.Empty,
                    subHistory?.IsGift ?? false,
                    subHistory?.GifterName,
                    subHistory?.TotalMonths ?? 0,
                    subHistory?.ConsecutiveMonths ?? 0,
                    AsUtc(lastSub),
                    AsUtc(subHistory?.EndedAtUtc)),
            nameHistory.Select(c => new ViewerNameChangeDto(
                c.Id,
                c.OldUsername,
                c.NewUsername,
                c.OldDisplayName,
                c.NewDisplayName,
                DateTime.SpecifyKind(c.ChangedAt, DateTimeKind.Utc))).ToList());
    }

    private static ViewerSummaryDto MapSummary(Viewer v) => new(
        v.Id,
        v.Username,
        string.IsNullOrWhiteSpace(v.DisplayName) ? v.Username : v.DisplayName,
        v.Title,
        v.isSub,
        v.isMod,
        v.isVip,
        AsUtc(v.LastSeen));

    private static IpLogDto MapIpLog(Database.Bot.Models.IpLogs.IpLogEntry x) =>
        new(x.Username, x.Ip, x.Count, AsUtc(x.ConnectedDate) ?? DateTime.MinValue);

    private static DateTime? AsUtc(DateTime? value) =>
        value is null || value.Value == DateTime.MinValue || value.Value == default
            ? null
            : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);

    private ObjectResult NotFoundProblem() =>
        Problem(title: "Not found", detail: "That viewer could not be found.", statusCode: StatusCodes.Status404NotFound);
}
