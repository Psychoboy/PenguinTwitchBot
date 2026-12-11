using System.Globalization;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands.Games.Starship;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Overlay;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed class StarshipAdminStateBuilder(
    IStarshipExpeditionService expeditionService,
    IActionManagementService actionManagement,
    IPointsSystem pointsSystem,
    IOverlaySecurityService overlaySecurityService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    ILogger<StarshipAdminStateBuilder> logger)
{

    public async Task<StarshipAdminStateDto> BuildStateAfterCommitAsync(
        StarshipExpeditionSettings settings,
        string? warning,
        CancellationToken cancellationToken)
    {
        try
        {
            return await BuildStateAsync(settings, warning, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Starship settings committed, but refreshing admin state failed.");
            var refreshWarn = "Changes were saved, but refreshing live admin metadata failed. Reload to refresh.";
            var combinedWarning = string.IsNullOrWhiteSpace(warning) ? refreshWarn : $"{warning} {refreshWarn}";
            return BuildFallbackState(settings, combinedWarning);
        }
    }

    public StarshipAdminStateDto BuildFallbackState(StarshipExpeditionSettings settings, string? warning)
    {
        var builtInEventTypes = settings.EventCatalog
            .Select(e => e.EventType)
            .Where(StarshipEventCatalog.IsBuiltIn)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var structuralEventTypes = settings.EventCatalog
            .Select(e => e.EventType)
            .Where(StarshipEventCatalog.IsStructural)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var defaultFailures = settings.EventCatalog
            .ToDictionary(
                e => e.EventType,
                e => StarshipEventCatalog.GetDefaultShipFailureEffect(e.EventType),
                StringComparer.OrdinalIgnoreCase);

        var metadata = new StarshipMetadataDto(
            StarshipExpeditionSettings.BuiltInRoutes,
            StarshipExpeditionSettings.BuiltInSectors,
            StarshipExpeditionSettings.RewardEventTypes,
            StarshipEventCatalog.SubjectStyles,
            StarshipEventCatalog.ObjectKinds,
            StarshipAppearanceSettings.FontFamilies,
            StarshipAppearanceSettings.OverlayDisplayModes,
            builtInEventTypes,
            structuralEventTypes,
            StarshipExpeditionNarrative.AllOutcomes,
            defaultFailures,
            StarshipExpeditionSettings.MaximumLegCount,
            StarshipExpeditionSettings.MaximumEventIntervalLimitMinutes,
            StarshipExpeditionSettings.MaximumCustomRoutes,
            StarshipExpeditionSettings.MaximumCustomSectors,
            StarshipEventCatalog.MaximumChoices,
            StarshipEventGraphValidator.MaximumTotalSteps,
            StarshipEventGraphValidator.MaximumPathSteps);

        return new StarshipAdminStateDto(
            featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames),
            string.Empty,
            settings,
            new StarshipMessageSettings(),
            null,
            [],
            [],
            metadata,
            warning);
    }

    public async Task<StarshipAdminStateDto> BuildStateAsync(
        StarshipExpeditionSettings settings,
        string? warning,
        CancellationToken cancellationToken)
    {
        var liveSnapshot = await expeditionService.GetSnapshotAsync(cancellationToken);
        var overlayKey = await GetOverlayKeySafeAsync();
        var pointTypes = (await pointsSystem.GetPointTypes())
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(p => new StarshipOptionDto(p.Id.ToString(), p.Name))
            .ToList();
        var actions = (await actionManagement.GetActionSummariesAsync())
            .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .Select(a => new StarshipOptionDto(a.Id.ToString(), a.Name))
            .ToList();

        var builtInEventTypes = settings.EventCatalog
            .Select(e => e.EventType)
            .Where(StarshipEventCatalog.IsBuiltIn)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var structuralEventTypes = settings.EventCatalog
            .Select(e => e.EventType)
            .Where(StarshipEventCatalog.IsStructural)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var defaultFailures = settings.EventCatalog
            .ToDictionary(
                e => e.EventType,
                e => StarshipEventCatalog.GetDefaultShipFailureEffect(e.EventType),
                StringComparer.OrdinalIgnoreCase);

        var metadata = new StarshipMetadataDto(
            StarshipExpeditionSettings.BuiltInRoutes,
            StarshipExpeditionSettings.BuiltInSectors,
            StarshipExpeditionSettings.RewardEventTypes,
            StarshipEventCatalog.SubjectStyles,
            StarshipEventCatalog.ObjectKinds,
            StarshipAppearanceSettings.FontFamilies,
            StarshipAppearanceSettings.OverlayDisplayModes,
            builtInEventTypes,
            structuralEventTypes,
            StarshipExpeditionNarrative.AllOutcomes,
            defaultFailures,
            StarshipExpeditionSettings.MaximumLegCount,
            StarshipExpeditionSettings.MaximumEventIntervalLimitMinutes,
            StarshipExpeditionSettings.MaximumCustomRoutes,
            StarshipExpeditionSettings.MaximumCustomSectors,
            StarshipEventCatalog.MaximumChoices,
            StarshipEventGraphValidator.MaximumTotalSteps,
            StarshipEventGraphValidator.MaximumPathSteps);

        return new StarshipAdminStateDto(
            featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames),
            overlayKey,
            settings,
            new StarshipMessageSettings(),
            liveSnapshot,
            pointTypes,
            actions,
            metadata,
            warning,
            DescribeLiveEventRewards(liveSnapshot));
    }

    internal static string? DescribeLiveEventRewards(StarshipExpeditionSnapshot? snapshot)
    {
        if (snapshot?.CurrentEvent is not { } currentEvent) return null;
        var profile = StarshipRewardProfile.FindForEvent(snapshot.RewardProfiles, snapshot.EventRewardProfileIds, currentEvent.EventType);
        if (profile == null) return null;
        var tiers = profile.GetTiers().Where(tier => tier.Enabled && tier.Weight > 0).ToList();
        var total = Math.Max(1, tiers.Sum(tier => tier.Weight));
        var odds = tiers.Select(tier => $"{tier.Name} {(100d * tier.Weight / total).ToString("0.#", CultureInfo.InvariantCulture)}%: " +
            string.Join(", ", tier.Rewards.Select(reward => $"{reward.Minimum}-{reward.Maximum} {profile.GetPointTypeName(reward.PointTypeId)} ({reward.ChancePercent}%)")));
        var loss = profile.GetLossRules().Select(rule =>
            $"{profile.GetPointTypeName(rule.PointTypeId)}: up to {rule.Percent}%, maximum {rule.MaximumPerEvent?.ToString(CultureInfo.InvariantCulture) ?? "Unlimited"}");
        return $"Success {profile.SuccessChancePercent}% / failure {100 - profile.SuccessChancePercent}%. " + string.Join("; ", odds) +
            ". Unbanked loss: " + string.Join("; ", loss) + ".";
    }

    public async Task<string?> RefreshAppearanceSafeAsync(CancellationToken cancellationToken)
    {
        try
        {
            await expeditionService.RefreshAppearanceAsync(cancellationToken);
            return null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Saved Starship settings, but refreshing overlay appearance failed.");
            return "Saved, but the overlay appearance refresh failed. Check server logs for details.";
        }
    }

    public async Task<string> GetOverlayKeySafeAsync()
    {
        try
        {
            return await overlaySecurityService.GetOverlayKeyAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to fetch overlay security key.");
            return string.Empty;
        }
    }
}
