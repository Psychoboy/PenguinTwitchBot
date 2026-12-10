using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.ChannelPoints;
using PenguinTwitchBot.TwitchApi.Models.ChannelPoints;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record ChannelPointRewardDto(
    string Id,
    string Title,
    int Cost,
    string? Prompt,
    bool IsEnabled,
    bool IsPaused,
    bool IsUserInputRequired,
    string? BackgroundColor,
    bool ShouldRedemptionsSkipQueue,
    bool IsMaxPerStreamEnabled,
    int? MaxPerStream,
    bool IsMaxPerUserPerStreamEnabled,
    int? MaxPerUserPerStream,
    bool IsGlobalCooldownEnabled,
    int? GlobalCooldownSeconds,
    bool IsOwned);

public sealed record SaveChannelPointRewardRequest(
    string Title,
    int Cost,
    string? Prompt,
    bool IsEnabled,
    bool IsPaused,
    bool IsUserInputRequired,
    bool ShouldRedemptionsSkipQueue,
    bool IsMaxPerStreamEnabled,
    int? MaxPerStream,
    bool IsMaxPerUserPerStreamEnabled,
    int? MaxPerUserPerStream,
    bool IsGlobalCooldownEnabled,
    int? GlobalCooldownSeconds,
    string? BackgroundColor);

[ApiController]
[Route("api/v1/channel-points")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed partial class ChannelPointsController(
    IChannelPoints channelPoints,
    ILogger<ChannelPointsController> logger) : ControllerBase
{
    public const int MaxTitleLength = 45;
    public const int MaxPromptLength = 200;
    public const int MaxGlobalCooldownSeconds = 604800;

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ChannelPointRewardDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ChannelPointRewardDto>>> GetAll()
    {
        var owned = (await channelPoints.GetOwnedChannelPoints()).ToList();
        var ownedIds = owned.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        var external = (await channelPoints.GetAllChannelPoints()).Where(x => !ownedIds.Contains(x.Id));

        var rewards = owned.Select(x => Map(x, true))
            .Concat(external.Select(x => Map(x, false)))
            .OrderBy(x => x.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return Ok(rewards);
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Create([FromBody] SaveChannelPointRewardRequest? request)
    {
        var error = Validate(request);
        if (error is not null)
        {
            return BadRequestProblem(error);
        }

        try
        {
            await channelPoints.CreateChannelPointReward(new CreateChannelPointRewardRequest
            {
                Title = request!.Title.Trim(),
                Cost = request.Cost,
                Prompt = NormalizePrompt(request.Prompt),
                IsEnabled = request.IsEnabled,
                IsUserInputRequired = request.IsUserInputRequired,
                ShouldRedemptionsSkipRequestQueue = request.ShouldRedemptionsSkipQueue,
                IsMaxPerStreamEnabled = request.IsMaxPerStreamEnabled,
                MaxPerStream = request.IsMaxPerStreamEnabled ? request.MaxPerStream : null,
                IsMaxPerUserPerStreamEnabled = request.IsMaxPerUserPerStreamEnabled,
                MaxPerUserPerStream = request.IsMaxPerUserPerStreamEnabled ? request.MaxPerUserPerStream : null,
                IsGlobalCooldownEnabled = request.IsGlobalCooldownEnabled,
                GlobalCooldownSeconds = request.IsGlobalCooldownEnabled ? request.GlobalCooldownSeconds : null,
                BackgroundColor = NormalizeColor(request.BackgroundColor),
            });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Twitch rejected channel point reward creation");
            return Problem(
                title: "Twitch rejected the reward",
                detail: "Twitch did not accept the reward. Check that the title is unique and the bot account is authorized for channel points.",
                statusCode: StatusCodes.Status502BadGateway);
        }

        return NoContent();
    }

    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(string id, [FromBody] SaveChannelPointRewardRequest? request)
    {
        var error = Validate(request);
        if (error is not null)
        {
            return BadRequestProblem(error);
        }

        var ownershipProblem = await CheckOwnershipAsync(id);
        if (ownershipProblem is not null)
        {
            return ownershipProblem;
        }

        await channelPoints.UpdateChannelPointReward(id, new UpdateCustomRewardRequest
        {
            Title = request!.Title.Trim(),
            Cost = request.Cost,
            Prompt = NormalizePrompt(request.Prompt) ?? string.Empty,
            IsEnabled = request.IsEnabled,
            IsPaused = request.IsPaused,
            IsUserInputRequired = request.IsUserInputRequired,
            ShouldRedemptionsSkipRequestQueue = request.ShouldRedemptionsSkipQueue,
            IsMaxPerStreamEnabled = request.IsMaxPerStreamEnabled,
            MaxPerStream = request.IsMaxPerStreamEnabled ? request.MaxPerStream : null,
            IsMaxPerUserPerStreamEnabled = request.IsMaxPerUserPerStreamEnabled,
            MaxPerUserPerStream = request.IsMaxPerUserPerStreamEnabled ? request.MaxPerUserPerStream : null,
            IsGlobalCooldownEnabled = request.IsGlobalCooldownEnabled,
            GlobalCooldownSeconds = request.IsGlobalCooldownEnabled ? request.GlobalCooldownSeconds : null,
            BackgroundColor = NormalizeColor(request.BackgroundColor),
        });
        return NoContent();
    }

    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(string id)
    {
        var ownershipProblem = await CheckOwnershipAsync(id);
        if (ownershipProblem is not null)
        {
            return ownershipProblem;
        }

        await channelPoints.DeleteChannelPointReward(id);
        return NoContent();
    }

    private async Task<ObjectResult?> CheckOwnershipAsync(string id)
    {
        var owned = await channelPoints.GetOwnedChannelPoints();
        if (owned.Any(x => x.Id == id))
        {
            return null;
        }

        var all = await channelPoints.GetAllChannelPoints();
        return all.Any(x => x.Id == id)
            ? Problem(
                title: "Reward not owned",
                detail: "This reward was not created by the bot and can only be changed from Twitch.",
                statusCode: StatusCodes.Status409Conflict)
            : Problem(title: "Not found", detail: "That reward no longer exists.", statusCode: StatusCodes.Status404NotFound);
    }

    private static string? Validate(SaveChannelPointRewardRequest? request)
    {
        if (request is null)
        {
            return "A reward payload is required.";
        }

        var title = request.Title?.Trim();
        if (string.IsNullOrEmpty(title))
        {
            return "A reward name is required.";
        }

        if (title.Length > MaxTitleLength)
        {
            return $"Reward names are limited to {MaxTitleLength} characters.";
        }

        if (request.Cost < 1)
        {
            return "Cost must be at least 1.";
        }

        if (request.Prompt is { Length: > MaxPromptLength })
        {
            return $"Prompts are limited to {MaxPromptLength} characters.";
        }

        if (request.IsMaxPerStreamEnabled && request.MaxPerStream is null or < 1)
        {
            return "Max per stream must be at least 1 when enabled.";
        }

        if (request.IsMaxPerUserPerStreamEnabled && request.MaxPerUserPerStream is null or < 1)
        {
            return "Max per user per stream must be at least 1 when enabled.";
        }

        if (request.IsGlobalCooldownEnabled && request.GlobalCooldownSeconds is null or < 1 or > MaxGlobalCooldownSeconds)
        {
            return $"Global cooldown must be between 1 and {MaxGlobalCooldownSeconds} seconds when enabled.";
        }

        if (!string.IsNullOrWhiteSpace(request.BackgroundColor) && !HexColorRegex().IsMatch(request.BackgroundColor.Trim()))
        {
            return "Background color must be a hex value such as #9146FF.";
        }

        return null;
    }

    private static string? NormalizePrompt(string? prompt) =>
        string.IsNullOrWhiteSpace(prompt) ? null : prompt.Trim();

    private static string? NormalizeColor(string? color) =>
        string.IsNullOrWhiteSpace(color) ? null : color.Trim().ToUpperInvariant();

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);

    private static ChannelPointRewardDto Map(ChannelPointReward x, bool isOwned) => new(
        x.Id,
        x.Title,
        x.Cost,
        x.Prompt,
        x.IsEnabled,
        x.IsPaused,
        x.IsUserInputRequired,
        x.BackgroundColor,
        x.ShouldRedemptionsSkipQueue,
        x.IsMaxPerStreamEnabled ?? false,
        x.MaxPerStream,
        x.IsMaxPerUserPerStreamEnabled ?? false,
        x.MaxPerUserPerStream,
        x.IsGlobalCooldownEnabled ?? false,
        x.GlobalCooldownSeconds,
        isOwned);

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColorRegex();
}
