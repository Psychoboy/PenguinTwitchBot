using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/fishing/goals")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class FishingGoalsAdminController(
    IFishingGoalService goals,
    IFishingChannelGoalService channelGoal,
    IFishingService fishing,
    IChannelStreamService streams,
    IPointsSystem pointsSystem) : ControllerBase
{
    private const int MaxGold = 1_000_000;
    private const long MaxPoints = 1_000_000_000;

    [HttpGet]
    [ProducesResponseType(typeof(FishingGoalsAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingGoalsAdminDto>> Get()
    {
        var categories = (await fishing.GetAllFishTypes())
            .SelectMany(x => x.Categories.Select(c => c.Category))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase);
        var pointTypes = (await pointsSystem.GetPointTypes()).OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var known = pointTypes.Select(x => x.Id).ToHashSet();
        return Ok(new FishingGoalsAdminDto(
            [.. (await goals.GetGoalsAsync()).Select(x => new FishingGoalDto(
                x.Id, x.Name, x.Type, x.Period, x.Target, x.MinRarity?.ToString(), x.Category, x.MinStars, x.GoldReward,
                [.. x.PointRewards.Where(r => known.Contains(r.PointTypeId))], x.Enabled, x.SortOrder))],
            [.. categories],
            [.. pointTypes.Select(x => new FishingOptionDto(x.Id.ToString(), x.Name))],
            await channelGoal.GetSettingsAsync(),
            await channelGoal.GetStatusAsync(),
            await streams.GetNewStreamGapHoursAsync()));
    }

    /// <summary>Adds a goal, or changes one when the id is set.</summary>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Save([FromBody] FishingGoalDto request)
    {
        FishRarity? rarity = null;
        if (!string.IsNullOrWhiteSpace(request.MinRarity))
        {
            if (!Enum.TryParse<FishRarity>(request.MinRarity, ignoreCase: true, out var parsed)) return Invalid("Pick a rarity from the list.");
            rarity = parsed;
        }
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > 100) return Invalid("Name the goal, using up to 100 characters.");
        if (!double.IsFinite(request.Target) || request.Target <= 0 || request.Target > 1_000_000_000) return Invalid("The target must be above 0.");
        if (request.Type == FishingGoalType.Streak && request.Target > FishingGoalService.MaxStreak)
            return Invalid($"A streak can be up to {FishingGoalService.MaxStreak} streams.");
        if (request.GoldReward is < 0 or > MaxGold) return Invalid($"Gold must be 0 to {MaxGold:N0}.");
        var pointRewards = request.PointRewards ?? [];
        if (pointRewards.Any(x => x.Amount is < 1 or > MaxPoints)) return Invalid($"Points must be 1 to {MaxPoints:N0}.");
        if (pointRewards.DistinctBy(x => x.PointTypeId).Count() != pointRewards.Count) return Invalid("Use each point type once.");
        if (pointRewards.Count > 0)
        {
            var known = (await pointsSystem.GetPointTypes()).Select(x => x.Id).ToHashSet();
            if (pointRewards.Any(x => !known.Contains(x.PointTypeId))) return Invalid("Pick a point type from the list.");
        }
        if (request.MinStars is < 1 or > 5) return Invalid("Stars must be 1 to 5.");
        if (request.Category?.Length > 128) return Invalid("Pick a category from the list.");
        if (request.Id != Guid.Empty && (await goals.GetGoalsAsync()).All(x => x.Id != request.Id))
            return Problem(title: "Goal not found", statusCode: StatusCodes.Status404NotFound);

        await goals.SaveGoalAsync(new FishingGoal
        {
            Id = request.Id,
            Name = name,
            Type = request.Type,
            Period = request.Period,
            Target = request.Target,
            MinRarity = rarity,
            Category = request.Category,
            MinStars = request.MinStars,
            GoldReward = request.GoldReward,
            PointRewards = [.. pointRewards],
            Enabled = request.Enabled,
            SortOrder = request.SortOrder
        });
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id)
    {
        await goals.DeleteGoalAsync(id);
        return NoContent();
    }

    [HttpPost("starter")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> AddStarterGoals()
    {
        await goals.AddStarterGoalsAsync();
        return NoContent();
    }

    [HttpPut("channel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SaveChannelGoal([FromBody] FishingChannelGoalSettings request)
    {
        await channelGoal.SaveSettingsAsync(request);
        return NoContent();
    }

    [HttpPost("channel/reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResetChannelGoal()
    {
        await channelGoal.ResetAsync();
        return NoContent();
    }

    [HttpPut("stream-gap")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SaveStreamGap([FromBody] UpdateStreamGapRequest request)
    {
        if (!double.IsFinite(request.Hours) || request.Hours is < 0 or > ChannelStreamService.MaxGapHours)
            return Invalid($"Use 0 to {ChannelStreamService.MaxGapHours} hours.");
        await streams.SetNewStreamGapHoursAsync(request.Hours);
        return NoContent();
    }

    private ObjectResult Invalid(string detail) =>
        Problem(title: "Check the form", detail: detail, statusCode: StatusCodes.Status400BadRequest);
}
