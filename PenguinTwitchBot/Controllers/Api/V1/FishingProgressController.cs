using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/fishing")]
[Produces("application/json")]
[AllowAnonymous]
public sealed class FishingProgressController(
    IFishingSeasonService seasons,
    IFishingGoalService goals,
    IFishingChannelGoalService channelGoal) : ControllerBase
{
    [HttpGet("seasons")]
    [ProducesResponseType(typeof(FishingSeasonsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingSeasonsDto>> GetSeasons()
    {
        var userId = User.GetTwitchUserId();
        var mine = string.IsNullOrWhiteSpace(userId) ? [] : await seasons.GetPlayerSeasonsAsync(userId);
        return Ok(new FishingSeasonsDto(
            [.. (await seasons.GetSeasonsAsync()).Select(FishingSeasonDto.From)],
            [.. mine.Select(x => new MyFishingSeasonDto(
                x.FishingSeasonId, x.FishingSeason!.Name, x.GoldRank, x.Gold, x.Catches, x.Species, x.HeaviestWeight, x.HeaviestFishName))]));
    }

    [HttpGet("seasons/{id:guid}")]
    [ProducesResponseType(typeof(FishingSeasonDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FishingSeasonDetailDto>> GetSeason(Guid id) =>
        await seasons.GetSeasonAsync(id) is { } season
            ? Ok(FishingSeasonDetailDto.From(season))
            : Problem(title: "Season not found", statusCode: StatusCodes.Status404NotFound);

    [HttpGet("goals")]
    [ProducesResponseType(typeof(MyFishingGoalsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MyFishingGoalsDto>> GetGoals()
    {
        var userId = User.GetTwitchUserId();
        var signedIn = !string.IsNullOrWhiteSpace(userId);
        var progress = new List<FishingGoalProgressDto>();
        foreach (var x in signedIn ? await goals.GetProgressAsync(userId!) : [])
        {
            progress.Add(new FishingGoalProgressDto(x.Goal.Id, x.Goal.Name, x.Goal.Period, x.Current, x.Goal.Target, x.Goal.GoldReward,
                await goals.DescribePointRewardsAsync(x.Goal), x.Completed));
        }
        return Ok(new MyFishingGoalsDto(
            (await goals.GetGoalsAsync()).Any(x => x.Enabled),
            signedIn ? await goals.GetStreakAsync(userId!) : 0,
            progress,
            await channelGoal.GetStatusAsync()));
    }
}
