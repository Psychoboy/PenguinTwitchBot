using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Helpers;
using static PenguinTwitchBot.Controllers.Api.V1.FishingAdminHelpers;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/fishing")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class FishingTournamentsAdminController(
    IFishingService fishingService,
    IFishingFrenzyService frenzyService,
    IFishingMessageSettingsService messageSettingsService,
    IServiceBackbone serviceBackbone,
    ILogger<FishingTournamentsAdminController> logger) : ControllerBase
{
    [HttpGet("tournaments")]
    [ProducesResponseType(typeof(List<FishingTournamentAdminDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<FishingTournamentAdminDto>>> GetTournaments()
    {
        var fishTypes = await fishingService.GetAllFishTypes();
        var tournaments = await fishingService.GetAllFishingTournaments(100);
        return Ok(tournaments.Select(t => MapTournamentDto(t, fishTypes)).ToList());
    }

    [HttpPut("tournaments/quick-template")]
    [ProducesResponseType(typeof(List<QuickTournamentRewardEntry>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<QuickTournamentRewardEntry>>> SaveQuickTournamentTemplate(
        [FromBody] SaveQuickTournamentTemplateRequest? request,
        CancellationToken cancellationToken)
    {
        if (request?.Entries == null)
        {
            return Problem(title: "Invalid template", detail: "Entries cannot be null.", statusCode: StatusCodes.Status400BadRequest);
        }

        var templateError = ValidateQuickRewardEntries(request.Entries);
        if (templateError != null)
        {
            return Problem(title: "Invalid template entry", detail: templateError, statusCode: StatusCodes.Status400BadRequest);
        }

        await SettingsWriteLock.WaitAsync(cancellationToken);
        try
        {
            var current = await fishingService.GetSettings() ?? new FishingSettings();
            current.QuickTournamentRewardsJson = FishingCatchRewardCalculator.SerializeQuickTournamentRewards(request.Entries);
            await fishingService.UpdateSettings(current);
        }
        finally
        {
            SettingsWriteLock.Release();
        }

        return Ok(request.Entries);
    }

    [HttpPost("tournaments/quick")]
    [ProducesResponseType(typeof(QuickTournamentLaunchResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<QuickTournamentLaunchResultDto>> LaunchQuickTournament([FromBody] LaunchQuickTournamentApiRequest? request)
    {
        if (request == null)
        {
            return Problem(title: "Invalid request", detail: "Quick tournament payload is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.RewardOverrides != null)
        {
            var overrideError = ValidateQuickRewardEntries(request.RewardOverrides);
            if (overrideError != null)
            {
                return Problem(title: "Invalid payout override", detail: overrideError, statusCode: StatusCodes.Status400BadRequest);
            }
        }

        FishingTournamentScoreCategory? scoreOverride = null;
        if (request.ScoreCategoryOverride.HasValue)
        {
            if (!Enum.IsDefined(typeof(FishingTournamentScoreCategory), request.ScoreCategoryOverride.Value))
            {
                return Problem(title: "Invalid score category", detail: "Unknown score category.", statusCode: StatusCodes.Status400BadRequest);
            }
            scoreOverride = (FishingTournamentScoreCategory)request.ScoreCategoryOverride.Value;
        }

        var duration = Math.Clamp(request.DurationMinutes, 1, 240);
        var req = new QuickTournamentRequest(
            string.IsNullOrWhiteSpace(request.Theme) ? "Random" : request.Theme.Trim(),
            duration,
            string.IsNullOrWhiteSpace(request.CustomName) ? null : request.CustomName.Trim(),
            request.RewardOverrides,
            scoreOverride,
            request.ThemeIsCategory && !string.IsNullOrWhiteSpace(request.Theme));

        var tournament = await fishingService.StartQuickTournamentAsync(req);

        string? warning = null;
        var frenzyActivated = false;
        var frenzyNote = string.Empty;
        if (request.PairWithFrenzy)
        {
            try
            {
                var mult = double.IsFinite(request.FrenzyMultiplier) ? Math.Clamp(request.FrenzyMultiplier, 1.1, 10.0) : 1.75;
                var targetCat = tournament.EligibleCategories?.FirstOrDefault()?.Category;
                var frenzyState = await frenzyService.StartFrenzyAsync(
                    $"{tournament.Name} Frenzy",
                    tournament.RunDurationMinutes > 0 ? tournament.RunDurationMinutes : duration,
                    mult,
                    targetCat,
                    string.IsNullOrWhiteSpace(targetCat) ? 0.0 : 0.45,
                    announceInChat: false,
                    linkedTournamentId: tournament.Id);
                frenzyActivated = frenzyState.IsActiveAt(DateTime.UtcNow);
                if (frenzyActivated)
                {
                    frenzyNote = $" Paired with {mult:0.##}x Frenzy!";
                }
                else
                {
                    warning = "Tournament launched, but the paired Frenzy was skipped because the tournament had already ended.";
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Quick tournament {TournamentId} launched, but the paired Frenzy failed to start.", tournament.Id);
                warning = "Tournament launched, but the paired Frenzy failed to start.";
            }
        }

        try
        {
            var msgs = await messageSettingsService.GetAsync();
            var formatted = FishingMessageSettings.Format(
                msgs.QuickTournamentStart,
                ("name", tournament.Name),
                ("minutes", (tournament.RunDurationMinutes > 0 ? tournament.RunDurationMinutes : duration).ToString()),
                ("category", FishingFormatHelper.FormatScoreCategory(tournament.PrimaryScoreCategory)),
                ("frenzyNote", frenzyNote));
            if (!string.IsNullOrWhiteSpace(formatted))
            {
                await serviceBackbone.SendChatMessage(formatted);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Quick tournament launched, but sending chat announcement failed.");
            warning ??= "Tournament launched, but the chat announcement failed to send.";
        }

        var fishTypes = await fishingService.GetAllFishTypes();
        return Ok(new QuickTournamentLaunchResultDto(MapTournamentDto(tournament, fishTypes), frenzyActivated, warning));
    }

    [HttpPost("tournaments/{id:guid}/clone-start")]
    [ProducesResponseType(typeof(FishingTournamentAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingTournamentAdminDto>> CloneAndStartTournament(Guid id, [FromBody] CloneStartTournamentRequest? request)
    {
        var dur = request?.DurationOverrideMinutes.HasValue == true
            ? Math.Clamp(request.DurationOverrideMinutes.Value, 1, 240)
            : (int?)null;
        var started = await fishingService.CloneAndStartFishingTournament(id, dur);
        if (started == null)
        {
            return Problem(title: "Not found", detail: "Source tournament not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var fishTypes = await fishingService.GetAllFishTypes();
        return Ok(MapTournamentDto(started, fishTypes));
    }

    [HttpPost("tournaments/{id:guid}/duplicate")]
    [ProducesResponseType(typeof(FishingTournamentAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingTournamentAdminDto>> DuplicateTournament(Guid id)
    {
        var source = await fishingService.GetFishingTournamentById(id);
        if (source == null)
        {
            return Problem(title: "Not found", detail: "Source tournament not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var newId = Guid.NewGuid();
        var copy = new FishingTournament
        {
            Id = newId,
            Name = $"{source.Name} (Copy)",
            Description = source.Description,
            Status = FishingTournamentStatus.Draft,
            PrimaryScoreCategory = source.PrimaryScoreCategory,
            RunDurationMinutes = Math.Max(1, source.RunDurationMinutes),
            Enabled = source.Enabled,
            EntryFeeAmount = source.EntryFeeAmount,
            EntryFeePointTypeId = source.EntryFeePointTypeId,
            EligibleFish = (source.EligibleFish ?? [])
                .Select(f => new FishingTournamentFishType { Id = Guid.NewGuid(), FishingTournamentId = newId, FishTypeId = f.FishTypeId })
                .ToList(),
            EligibleCategories = (source.EligibleCategories ?? [])
                .Select(c => new FishingTournamentEligibleCategory { Id = Guid.NewGuid(), FishingTournamentId = newId, Category = c.Category })
                .ToList(),
            RewardRules = (source.RewardRules ?? [])
                .Select(r => new FishingTournamentRewardRule
                {
                    Id = Guid.NewGuid(),
                    FishingTournamentId = newId,
                    ScoreCategory = r.ScoreCategory,
                    TargetFishTypeId = r.TargetFishTypeId,
                    Placement = r.Placement,
                    RewardKind = r.RewardKind,
                    Points = r.Points,
                    EntryFeePercentage = r.EntryFeePercentage,
                    PointTypeId = r.PointTypeId,
                    GoldAmount = r.GoldAmount,
                    Enabled = r.Enabled
                }).ToList()
        };

        var saved = await fishingService.SaveFishingTournament(copy);
        var fishTypes = await fishingService.GetAllFishTypes();
        return Ok(MapTournamentDto(saved, fishTypes));
    }

    [HttpPost("tournaments/{id:guid}/start")]
    [ProducesResponseType(typeof(FishingTournamentAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingTournamentAdminDto>> StartTournament(Guid id)
    {
        var started = await fishingService.StartFishingTournament(id);
        if (started == null)
        {
            return Problem(title: "Not found", detail: "Tournament not found.", statusCode: StatusCodes.Status404NotFound);
        }
        if (started.Status != FishingTournamentStatus.Active)
        {
            return Problem(
                title: "Tournament not started",
                detail: $"This tournament is {started.Status} and cannot be started. Reopen it first.",
                statusCode: StatusCodes.Status409Conflict);
        }
        var fishTypes = await fishingService.GetAllFishTypes();
        return Ok(MapTournamentDto(started, fishTypes));
    }

    [HttpPost("tournaments/{id:guid}/end")]
    [ProducesResponseType(typeof(FishingTournamentAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingTournamentAdminDto>> EndTournament(Guid id)
    {
        var ended = await fishingService.EndFishingTournament(id);
        if (ended == null)
        {
            return Problem(title: "Not found", detail: "Tournament not found or already ended.", statusCode: StatusCodes.Status404NotFound);
        }
        var fishTypes = await fishingService.GetAllFishTypes();
        return Ok(MapTournamentDto(ended, fishTypes));
    }

    [HttpPost("tournaments/{id:guid}/reopen")]
    [ProducesResponseType(typeof(FishingTournamentAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingTournamentAdminDto>> ReopenTournament(Guid id)
    {
        var reopened = await fishingService.ReopenFishingTournament(id);
        if (reopened == null)
        {
            return Problem(title: "Not found", detail: "Tournament not found or could not be reopened.", statusCode: StatusCodes.Status404NotFound);
        }
        var fishTypes = await fishingService.GetAllFishTypes();
        return Ok(MapTournamentDto(reopened, fishTypes));
    }

    [HttpDelete("tournaments/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteTournament(Guid id)
    {
        await fishingService.DeleteFishingTournament(id);
        return NoContent();
    }

    [HttpPost("tournaments/clean-orphaned")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> CleanOrphanedCategories()
    {
        var removedCount = await fishingService.CleanOrphanedTournamentCategories();
        return Ok(new { removedCount });
    }

    internal static string? ValidateQuickRewardEntries(List<QuickTournamentRewardEntry> entries)
    {
        if (entries.Any(e => e == null))
            return "Payout rows cannot be null.";
        if (entries.Any(e => e.PointTypeId == Guid.Empty || e.Placement < 1 || e.Placement > 10 || e.Points < 0 || (e.GoldAmount.HasValue && e.GoldAmount.Value < 0)))
            return "Each payout row must specify a valid placement (1-10), point type, and non-negative amounts.";
        var duplicate = entries.GroupBy(e => (e.Placement, e.PointTypeId)).FirstOrDefault(g => g.Count() > 1);
        if (duplicate != null)
            return $"Placement #{duplicate.Key.Placement} has more than one row for the same point type. Combine them into one row.";
        return null;
    }
}
