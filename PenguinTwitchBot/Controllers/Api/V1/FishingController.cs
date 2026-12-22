using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/fishing")]
[Produces("application/json")]
public sealed class FishingController(
    IFishingService fishingService,
    IFishingLeaderboardService leaderboardService,
    IFishingInventoryService inventoryService,
    IFishingHelpDataService helpDataService,
    IFishingFrenzyService frenzyService,
    IViewerGameActionService viewerGameActionService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    ICommandHandler commandHandler,
    IDisplayNameResolver? displayNameResolver = null) : ControllerBase
{
    [HttpGet("status")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(FishingStatusDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingStatusDto>> GetStatus()
    {
        var featureEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing);
        var activeFrenzy = frenzyService.GetActiveFrenzy();
        var frenzyDto = activeFrenzy == null
            ? null
            : new FishingActiveFrenzyDto(activeFrenzy.Name, FishingFrenzyService.BuildBonusSummary(activeFrenzy));

        var tournaments = await fishingService.GetCurrentFishingTournaments();
        var activeTournamentCount = tournaments.Count(t => t.Status == FishingTournamentStatus.Active);

        var userId = User.GetTwitchUserId();
        var username = User.Identity?.Name;
        var isAuthenticated = User.Identity?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(userId);

        var fishingEnabled = featureEnabled;
        var fishingCanCast = false;
        var castCooldownRemaining = 0;
        var userGold = 0;
        var repairCost = 0;
        var hasBrokenGear = false;

        if (isAuthenticated && !string.IsNullOrWhiteSpace(userId))
        {
            var goldTask = fishingService.GetUserGold(userId);
            var settingsTask = fishingService.GetSettings();
            var equippedTask = inventoryService.GetUserEquippedItems(userId);
            var cooldownTask = viewerGameActionService.GetEffectiveFishingCooldownStatusAsync(userId, username);
            var availabilityTask = viewerGameActionService.GetFishingAvailabilityAsync();
            await Task.WhenAll(goldTask, settingsTask, equippedTask, cooldownTask, availabilityTask);

            fishingEnabled = settingsTask.Result?.Enabled == true;
            fishingCanCast = availabilityTask.Result.CanCast;
            castCooldownRemaining = cooldownTask.Result.RemainingSeconds;
            userGold = goldTask.Result?.TotalGold ?? 0;

            var multiplier = settingsTask.Result?.RepairCostMultiplier ?? 0.0;
            var equipped = equippedTask.Result;
            hasBrokenGear = equipped.Any(e => e.IsBroken);
            repairCost = multiplier > 0
                ? equipped
                    .Where(e => e.ShopItem?.MaxDurability.HasValue == true && (e.CurrentDurability ?? e.ShopItem.MaxDurability.Value) < e.ShopItem.MaxDurability.Value)
                    .Sum(e => inventoryService.CalculateRepairCost(e.ShopItem!, e.CurrentDurability ?? e.ShopItem!.MaxDurability!.Value, multiplier))
                : 0;
        }

        return Ok(new FishingStatusDto(
            FeatureEnabled: featureEnabled,
            FishingEnabled: fishingEnabled,
            FishingCanCast: fishingCanCast,
            CastCooldownRemaining: castCooldownRemaining,
            UserGold: userGold,
            RepairCost: repairCost,
            HasBrokenGear: hasBrokenGear,
            ActiveTournamentCount: activeTournamentCount,
            ActiveFrenzy: frenzyDto));
    }

    [HttpGet("leaderboard")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(FishingLeaderboardOverviewDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingLeaderboardOverviewDto>> GetLeaderboard(
        [FromQuery] bool personalRecent = false,
        [FromQuery] Guid? fishTypeId = null)
    {
        var featureEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing);
        if (!featureEnabled)
        {
            return Ok(new FishingLeaderboardOverviewDto(
                FeatureEnabled: false,
                MyDexSummary: null,
                FishTypesWithCatches: [],
                SelectedFishTypeId: null,
                SelectedFishTopCatches: [],
                ValuableCatches: [],
                GoldLeaderboard: [],
                SnapLossLeaderboard: [],
                RecentCatches: [],
                Dex: null));
        }

        var userId = User.GetTwitchUserId();
        var isAuthenticated = User.Identity?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(userId);

        var allFishTask = fishingService.GetAllFishTypes();
        var leaderboardFishTask = fishingService.GetFishTypesWithCatches();
        var goldTask = leaderboardService.GetTotalGoldLeaderboard(50);
        var snapTask = leaderboardService.GetSnapLossLeaderboard(50);
        var valuableTask = leaderboardService.GetMostValuableCatchesLeaderboard(50);
        var recentTask = personalRecent && isAuthenticated && !string.IsNullOrWhiteSpace(userId)
            ? leaderboardService.GetUserRecentCatches(userId, 50)
            : leaderboardService.GetRecentCatches(50);

        await Task.WhenAll(allFishTask, leaderboardFishTask, goldTask, snapTask, valuableTask, recentTask);

        var allFish = allFishTask.Result;
        var leaderboardFish = leaderboardFishTask.Result;
        var selectedId = fishTypeId.HasValue && leaderboardFish.Any(f => f.Id == fishTypeId.Value)
            ? fishTypeId.Value
            : leaderboardFish.FirstOrDefault()?.Id;

        var topCatches = selectedId.HasValue
            ? await fishingService.GetTopCatchesForFishType(selectedId.Value, 100)
            : [];

        FishingDexSummaryDto? dexSummaryDto = null;
        FishingDexDto? dexDto = null;
        var names = await ResolveNamesAsync(topCatches.Concat(valuableTask.Result).Concat(recentTask.Result));

        if (isAuthenticated && !string.IsNullOrWhiteSpace(userId))
        {
            var summaryTask = fishingService.GetUserDexSummaryAsync(userId);
            var bestCatchesTask = fishingService.GetUserBestCatchesForAllFishTypes(userId);
            var catchCountsTask = fishingService.GetUserCatchCountsForAllFishTypes(userId);
            await Task.WhenAll(summaryTask, bestCatchesTask, catchCountsTask);

            var summary = summaryTask.Result;
            if (summary != null)
            {
                dexSummaryDto = new FishingDexSummaryDto(
                    summary.CaughtSpeciesCount,
                    summary.TotalSpeciesCount,
                    summary.CompletionPercent,
                    summary.TotalCatches,
                    summary.TotalGold,
                    summary.BestCatchFishName,
                    summary.BestCatchStars,
                    summary.BestCatchGold,
                    summary.PeopleGroups.Select(MapDexGroup).ToList());
            }

            var bestByFish = bestCatchesTask.Result;
            var bestNames = await ResolveNamesAsync(bestByFish.Values);
            var countsByFish = catchCountsTask.Result;
            // Someone who lost their role keeps their fish in the dex only if you caught it.
            var entries = allFish.Where(fish => fish.PersonUserId == null || fish.Enabled || bestByFish.ContainsKey(fish.Id)).Select(fish =>
            {
                bestByFish.TryGetValue(fish.Id, out var best);
                return new FishingDexEntryDto(
                    Fish: MapFishType(fish),
                    HasCaught: best != null,
                    CatchCount: countsByFish.GetValueOrDefault(fish.Id, 0),
                    UserBest: best == null ? null : MapCatch(best, bestNames));
            }).ToList();

            var speciesFish = allFish.Where(f => f.PersonUserId == null).ToList();
            var caughtCount = speciesFish.Count(f => bestByFish.ContainsKey(f.Id));
            var pct = speciesFish.Count == 0 ? 0 : (int)Math.Round((double)caughtCount / speciesFish.Count * 100);
            var peopleGroups = FishingDexGroup.ForPeople(allFish.Where(f => f.Enabled), bestByFish.Keys.ToHashSet());
            dexDto = new FishingDexDto(caughtCount, speciesFish.Count, pct, entries, peopleGroups.Select(MapDexGroup).ToList());
        }

        return Ok(new FishingLeaderboardOverviewDto(
            FeatureEnabled: true,
            MyDexSummary: dexSummaryDto,
            FishTypesWithCatches: leaderboardFish.Select(MapFishType).ToList(),
            SelectedFishTypeId: selectedId,
            SelectedFishTopCatches: topCatches.Select(c => MapCatch(c, names)).ToList(),
            ValuableCatches: valuableTask.Result.Select(c => MapCatch(c, names)).ToList(),
            GoldLeaderboard: goldTask.Result.Select(g => new FishingGoldLeaderDto(g.Rank, g.Name, g.Amount)).ToList(),
            SnapLossLeaderboard: snapTask.Result.Select(s => new FishingSnapLossLeaderDto(s.Rank, s.Name, s.TotalGoldLost, s.TotalItemsLost, s.SnapCount)).ToList(),
            RecentCatches: recentTask.Result.Select(c => MapCatch(c, names)).ToList(),
            Dex: dexDto));
    }

    [HttpGet("leaderboard/fish/{fishTypeId:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(FishingFishTopCatchesDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingFishTopCatchesDto>> GetFishTopCatches(Guid fishTypeId)
    {
        var allFishTask = fishingService.GetFishTypesWithCatches();
        var catchesTask = fishingService.GetTopCatchesForFishType(fishTypeId, 100);
        await Task.WhenAll(allFishTask, catchesTask);

        var fish = allFishTask.Result.FirstOrDefault(f => f.Id == fishTypeId);
        var names = await ResolveNamesAsync(catchesTask.Result);
        return Ok(new FishingFishTopCatchesDto(
            FishType: fish == null ? null : MapFishType(fish),
            Catches: catchesTask.Result.Select(c => MapCatch(c, names)).ToList()));
    }

    [HttpGet("tournaments")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(FishingTournamentsResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingTournamentsResponseDto>> GetTournaments()
    {
        var featureEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing);
        if (!featureEnabled)
        {
            return Ok(new FishingTournamentsResponseDto(false, [], []));
        }

        var currentTask = fishingService.GetCurrentFishingTournaments();
        var pastTask = fishingService.GetPastFishingTournaments();
        var allFishTask = fishingService.GetAllFishTypes();
        await Task.WhenAll(currentTask, pastTask, allFishTask);

        var allFish = allFishTask.Result;
        var current = await MapTournamentsAsync(currentTask.Result, allFish);
        var past = await MapTournamentsAsync(pastTask.Result, allFish);

        return Ok(new FishingTournamentsResponseDto(true, current, past));
    }

    [HttpGet("help")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(FishingHelpResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingHelpResponseDto>> GetHelp()
    {
        var featureEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing);
        var data = await helpDataService.GetHelpDataAsync();
        var cmd = commandHandler.GetCommand("fish");
        var fishCmdName = cmd?.CommandProperties is PenguinTwitchBot.Database.Bot.Models.Commands.DefaultCommand dc &&
                          !string.IsNullOrWhiteSpace(dc.CustomCommandName)
            ? "!" + dc.CustomCommandName.TrimStart('!')
            : "!fish";

        return Ok(new FishingHelpResponseDto(featureEnabled, fishCmdName, data));
    }

    private static FishingFishTypeDto MapFishType(FishType fish) =>
        new(
            Id: fish.Id,
            Name: fish.Name,
            Rarity: fish.Rarity.ToString(),
            RarityValue: (int)fish.Rarity,
            BaseWeight: fish.BaseWeight,
            ThumbnailUrl: string.IsNullOrWhiteSpace(fish.ImageFileName) ? null : FishImageHelper.GetImagePath(fish.ImageFileName, ImageSize.Thumbnail),
            MediumImageUrl: string.IsNullOrWhiteSpace(fish.ImageFileName) ? null : FishImageHelper.GetImagePath(fish.ImageFileName, ImageSize.Medium),
            Categories: fish.Categories.Select(c => c.Category).ToList(),
            IsPerson: fish.PersonUserId != null);

    private static FishingDexGroupDto MapDexGroup(FishingDexGroup group) =>
        new(group.Category, group.CaughtCount, group.TotalCount);

    private async Task<IReadOnlyDictionary<string, string>> ResolveNamesAsync(IEnumerable<FishCatch> catches) =>
        displayNameResolver == null ? new Dictionary<string, string>() : await displayNameResolver.ByUserIdsAsync(catches.Select(c => c.UserId));

    private static FishingCatchRowDto MapCatch(FishCatch fishCatch, IReadOnlyDictionary<string, string> names) =>
        new(
            UserId: fishCatch.UserId,
            Username: names.Get(fishCatch.UserId, fishCatch.Username),
            FishTypeId: fishCatch.FishTypeId,
            FishName: fishCatch.FishType?.Name ?? "Unknown",
            FishRarity: (fishCatch.FishType?.Rarity ?? FishRarity.Common).ToString(),
            ThumbnailUrl: string.IsNullOrWhiteSpace(fishCatch.FishType?.ImageFileName)
                ? null
                : FishImageHelper.GetImagePath(fishCatch.FishType!.ImageFileName!, ImageSize.Thumbnail),
            Stars: fishCatch.Stars,
            Weight: fishCatch.Weight,
            GoldEarned: fishCatch.GoldEarned,
            CaughtAtUtc: DateTime.SpecifyKind(fishCatch.CaughtAt, DateTimeKind.Utc));

    private async Task<List<FishingTournamentDto>> MapTournamentsAsync(
        List<FishingTournament> tournaments,
        List<FishType> allFish)
    {
        var results = new List<FishingTournamentDto>(tournaments.Count);
        foreach (var tournament in tournaments)
        {
            var standingsTask = fishingService.GetFishingTournamentStandings(tournament.Id);
            var rewardStandingsTask = fishingService.GetFishingTournamentRewardStandings(tournament.Id);
            await Task.WhenAll(standingsTask, rewardStandingsTask);

            var rewardStandings = rewardStandingsTask.Result;
            var eligibleNames = ResolveEligibleFishNames(tournament, allFish);
            var rules = tournament.RewardRules
                .OrderBy(r => r.Placement)
                .Select(rule =>
                {
                    rewardStandings.TryGetValue(rule.Id, out var holder);
                    return new FishingTournamentRewardRuleDto(
                        Id: rule.Id,
                        Placement: rule.Placement,
                        Label: FormatRewardRule(rule),
                        Enabled: rule.Enabled,
                        HolderUsername: holder?.DisplayName,
                        HolderScore: holder?.Score);
                })
                .ToList();

            results.Add(new FishingTournamentDto(
                Id: tournament.Id,
                Name: tournament.Name,
                Description: tournament.Description,
                Status: tournament.Status.ToString(),
                PrimaryScoreCategory: tournament.PrimaryScoreCategory.ToString(),
                EligibleFishNames: eligibleNames,
                Standings: standingsTask.Result
                    .Select(s => new FishingTournamentStandingDto(s.Rank, s.DisplayName, s.Score, s.CatchCount))
                    .ToList(),
                RewardRules: rules,
                EntryFeeAmount: tournament.EntryFeeAmount,
                EntryFeePointTypeName: tournament.EntryFeePointType?.Name,
                StartsAtUtc: tournament.StartsAtUtc,
                EndsAtUtc: tournament.EndsAtUtc));
        }

        return results;
    }

    private static List<string> ResolveEligibleFishNames(FishingTournament tournament, List<FishType> allFish)
    {
        var categorySet = tournament.EligibleCategories
            .Select(c => c.Category)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var names = tournament.EligibleFish
            .Select(fish => fish.FishType?.Name)
            .OfType<string>()
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (categorySet.Count > 0)
        {
            foreach (var fish in allFish)
            {
                if (fish.Categories.Any(c => categorySet.Contains(c.Category)))
                {
                    names.Add(fish.Name);
                }
            }
        }

        return [.. names.OrderBy(name => name)];
    }

    private static string FormatRewardRule(FishingTournamentRewardRule rewardRule)
    {
        var placementLabel = rewardRule.Placement switch
        {
            1 => "1st place",
            2 => "2nd place",
            3 => "3rd place",
            >= 4 and <= 10 => $"{rewardRule.Placement}th place",
            _ => $"Top {rewardRule.Placement}"
        };

        var rewardLabel = rewardRule.RewardKind == FishingTournamentRewardKind.EntryFeePercentage
            ? $"{rewardRule.EntryFeePercentage ?? 0}% of entry fees"
            : $"{rewardRule.Points:N0} {rewardRule.PointType?.Name ?? "points"}";

        if (rewardRule.GoldAmount is > 0)
        {
            rewardLabel += $" + {rewardRule.GoldAmount:N0} gold";
        }

        var categoryLabel = rewardRule.ScoreCategory == FishingTournamentScoreCategory.SpecificFish && rewardRule.TargetFishType != null
            ? rewardRule.TargetFishType.Name
            : rewardRule.ScoreCategory.ToString();

        return $"{placementLabel} - {categoryLabel} - {rewardLabel}";
    }
}
