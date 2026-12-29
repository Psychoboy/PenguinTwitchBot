using PenguinTwitchBot.Bot.Commands.Games.Common;
using System.Collections.Concurrent;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Games.Balloon;
using PenguinTwitchBot.Bot.Commands.Games.Platform;
using PenguinTwitchBot.Bot.Commands.Games.Golf;
using PenguinTwitchBot.Bot.Commands.Games.Parachute;
using PenguinTwitchBot.Bot.Commands.Games.Plinko;
using PenguinTwitchBot.Bot.Commands.Games.Racing;
using PenguinTwitchBot.Bot.Commands.Games.Starship;
using PenguinTwitchBot.Bot.Commands.TicketGames;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Helpers;

namespace PenguinTwitchBot.Services;

public sealed record ViewerFishingCastResult(
    bool Success,
    bool OnCooldown,
    int RemainingCooldownSeconds,
    int NextCooldownSeconds,
    string Message,
    string? FishName = null,
    double? WeightKg = null,
    int? Stars = null,
    int? GoldEarned = null,
    bool IsAccident = false);

public sealed record LiveDropGameItem(
    string GameType,
    string DisplayName,
    string CommandHint,
    int RemainingSeconds,
    int TotalEntries,
    bool SupportsEmoteInput,
    bool SupportsPowerInput,
    int UserEntries = 0,
    int MaxEntriesPerUser = 1,
    bool CanEnter = true,
    string? ContextSummary = null,
    bool IsClosed = false,
    int CloseRemainingSeconds = 0,
    string? EntryBlockedReason = null,
    int ChoiceCount = 0);

public sealed record LiveStarshipChoiceItem(
    string ChoiceId,
    string Label,
    bool IsRisky,
    string Hint,
    int VoteCount,
    string? ShipEffectSummary = null);

public sealed record LiveStarshipCrewRole(
    string RoleId,
    string Name,
    string ShortTag,
    string? HolderDisplayName,
    bool IsViewer);

public sealed record LiveStarshipSnapshot(
    bool IsActive,
    string Status,
    int CurrentLeg,
    int LegCount,
    int CrewCount,
    bool CanBoard,
    int BoardingRemainingSeconds,
    bool HasJoined,
    bool HasActiveVote,
    string? EventTitle,
    string? EventDescription,
    int VoteRemainingSeconds,
    bool HasVoted,
    string? VotedChoiceId,
    bool HasPendingRisk,
    string? PendingRiskChoiceId,
    long? MaximumRiskLoss,
    string? RiskPointTypeName,
    IReadOnlyList<LiveStarshipChoiceItem> Choices,
    int NextEventRemainingSeconds = 0,
    string? ShipName = null,
    string? CurrentSector = null,
    string? CurrentRoute = null,
    int? Hull = null,
    int? MaxHull = null,
    int? Supplies = null,
    IReadOnlyList<string>? PersistentModifiers = null,
    IReadOnlyList<string>? ActiveEventModifiers = null,
    int EventStepNumber = 1,
    string? EventPathSummary = null,
    string? RevealedRarity = null,
    string? ViewerUnbankedSummary = null,
    string? LastEventSummary = null,
    string? LastEventStory = null,
    bool IsCompleted = false,
    int CloseRemainingSeconds = 0,
    string? VoyageOutcome = null,
    string? ReturnReason = null,
    string? ViewerBankedSummary = null,
    string? TotalBankedSummary = null,
    IReadOnlyList<LiveStarshipCrewRole>? CrewRoles = null);

public sealed record LiveGamesSnapshot(
    bool AnyInteractiveFeatureEnabled,
    bool FishingEnabled,
    bool DropGamesEnabled,
    FishingCooldownStatus? FishingCooldown,
    IReadOnlyList<LiveDropGameItem> ActiveDropGames,
    IReadOnlyList<ActiveRaffleSummary> ActiveRaffles,
    LiveStarshipSnapshot? Starship,
    bool FishingCanCast = true,
    string? FishingUnavailableReason = null);

public sealed record ViewerGameActionResult(bool Success, string Message, bool RequiresRiskConfirmation = false, long? MaximumRiskLoss = null, string? RiskPointTypeName = null);

public interface IViewerGameActionService
{
    bool HasAnyInteractiveGameFeatureEnabled();
    Task<LiveGamesSnapshot> GetLiveGamesSnapshotAsync(string? userId, string? username, CancellationToken ct = default);
    Task<ViewerFishingCastResult> CastFishingLineAsync(string userId, string username, string displayName, CancellationToken ct = default);
    Task<FishingCooldownStatus> GetEffectiveFishingCooldownStatusAsync(string userId, string? username);
    Task<(bool CanCast, string? UnavailableReason)> GetFishingAvailabilityAsync();
    Task<ViewerGameActionResult> JoinDropGameAsync(string gameType, string userId, string username, string displayName, string? inputParam = null, int? choice = null, CancellationToken ct = default);
    Task<ViewerGameActionResult> EnterRaffleAsync(string raffleKey, string userId, string username, CancellationToken ct = default);
    Task<ViewerGameActionResult> JoinStarshipAsync(string userId, string username, string displayName, CancellationToken ct = default);
    Task<ViewerGameActionResult> VoteStarshipAsync(string userId, string username, string displayName, string choiceId, bool confirmRisk = false, CancellationToken ct = default);
}

public sealed class ViewerGameActionService(
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    IFishingService fishingService,
    IFishingGameplayService fishingGameplayService,
    IFishingCooldownService fishingCooldownService,
    ICommandHandler commandHandler,
    IParachuteDropService parachuteDropService,
    IPlinkoDropService plinkoDropService,
    IRaffleRuntimeService raffleRuntimeService,
    ILogger<ViewerGameActionService> logger,
    IBalloonAscentService? balloonAscentService = null,
    IGolfGameService? golfGameService = null,
    IRacingGameService? racingGameService = null,
    IStarshipExpeditionService? starshipExpeditionService = null,
    IEmoteService? emoteService = null,
    IServiceScopeFactory? scopeFactory = null,
    IServiceBackbone? serviceBackbone = null,
    ILiveGamesNotifier? liveGamesNotifier = null,
    Bot.Analytics.IUsageTracker? usageTracker = null,
    IPlatformRouletteService? platformRouletteService = null) : IViewerGameActionService
{
    private static readonly KeyedSemaphore FishingCastLocks = new(StringComparer.OrdinalIgnoreCase);
    private static readonly KeyedSemaphore DropJoinLocks = new(StringComparer.OrdinalIgnoreCase);
    private static readonly TimeSpan SharedStateTtl = TimeSpan.FromMilliseconds(1500);
    private static readonly TimeSpan StarshipCompletedLingerDuration = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan DropGameClosedLingerDuration = TimeSpan.FromSeconds(20);
    private readonly SemaphoreSlim _sharedStateLock = new(1, 1);
    private volatile SharedLiveState? _cachedSharedState;
    private readonly ConcurrentDictionary<string, DropGameLingerState> _lastSeenActiveDropGames = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, DropGameLingerState> _recentlyClosedDropGames = new(StringComparer.OrdinalIgnoreCase);

    private sealed record DropGameLingerState(
        string GameType,
        string DisplayName,
        string CommandHint,
        int TotalEntries,
        bool SupportsEmoteInput,
        bool SupportsPowerInput,
        string? ContextSummary,
        DateTimeOffset ClosedAtUtc);

    private sealed record SharedLiveState(
        DateTime FetchedAtUtc,
        bool FishingEnabled,
        bool FishingCanCast,
        string? FishingUnavailableReason,
        bool DropGamesEnabled,
        StarshipExpeditionSnapshot? RawStarship);

    private void InvalidateSharedState() => _cachedSharedState = null;

    private sealed record DropGameAdapter(
        string GameType,
        string DisplayName,
        string DefaultCommandName,
        bool SupportsEmote,
        bool SupportsPower,
        Func<DropGameSessionDto?> GetSession,
        Func<string, string, Task<(int UsedEntries, int MaxEntries, bool CanEnter, string? BlockedReason)>> GetEntryStatusAsync,
        Func<CommandEventArgs, string?, string, Task<string>> TriggerAsync,
        Func<string, string, Task<string?>>? GetLiveContextAsync = null,
        Func<Task<int>>? GetChoiceCountAsync = null);

    private IReadOnlyDictionary<string, DropGameAdapter> BuildDropGameAdapters()
    {
        var map = new Dictionary<string, DropGameAdapter>(StringComparer.OrdinalIgnoreCase)
        {
            ["parachute"] = new(
                "parachute", "Parachute Drop", "drop", true, false,
                () => parachuteDropService.GetCurrentSession(),
                (uid, uname) => parachuteDropService.GetUserSessionEntryStatusAsync(uid, uname),
                (e, safeEmote, _) => parachuteDropService.TriggerParachuteDropAsync(e, safeEmote)),
            ["plinko"] = new(
                "plinko", "Plinko", "plinko", true, false,
                () => plinkoDropService.GetCurrentSession(),
                (uid, uname) => plinkoDropService.GetUserSessionEntryStatusAsync(uid, uname),
                (e, safeEmote, _) => plinkoDropService.TriggerPlinkoDropAsync(e, safeEmote))
        };

        if (balloonAscentService != null)
        {
            map["balloon"] = new(
                "balloon", "Balloon Ascent", "balloon", true, false,
                () => balloonAscentService.GetCurrentSession(),
                (uid, uname) => balloonAscentService.GetUserSessionEntryStatusAsync(uid, uname),
                (e, safeEmote, _) => balloonAscentService.TriggerBalloonAscentAsync(e, safeEmote));
        }

        if (golfGameService != null)
        {
            map["golf"] = new(
                "golf", "Golf Chip & Putt", "golf", false, true,
                () => golfGameService.GetCurrentSession(),
                (uid, uname) => golfGameService.GetUserSessionEntryStatusAsync(uid, uname),
                (e, _, rawParam) => golfGameService.TriggerGolfShotAsync(e, ParseOptionalPower(rawParam)),
                (uid, uname) => golfGameService.GetViewerLiveContextAsync(uid, uname));
        }

        if (racingGameService != null)
        {
            map["racing"] = new(
                "racing", "Racing Lobby", "grid", true, false,
                () => racingGameService.GetCurrentSession(),
                (uid, uname) => racingGameService.GetUserSessionEntryStatusAsync(uid, uname),
                (e, safeEmote, _) => racingGameService.TriggerJoinRaceAsync(e, safeEmote),
                (uid, uname) => racingGameService.GetViewerLiveContextAsync(uid, uname));
        }

        if (platformRouletteService != null)
        {
            map["platform"] = new(
                "platform", "Platforms Roulette", PlatformRouletteService.CommandName, true, false,
                () => platformRouletteService.GetCurrentSession(),
                (uid, uname) => platformRouletteService.GetUserSessionEntryStatusAsync(uid, uname),
                async (e, safeEmote, _) => await platformRouletteService.JoinAsync(e, safeEmote) ? e.UserId : string.Empty,
                GetChoiceCountAsync: platformRouletteService.GetPadChoiceCountAsync);
        }

        return map;
    }

    public bool HasAnyInteractiveGameFeatureEnabled() =>
        featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing) ||
        featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames);

    public async Task<LiveGamesSnapshot> GetLiveGamesSnapshotAsync(string? userId, string? username, CancellationToken ct = default)
    {
        var shared = await GetSharedLiveStateAsync(ct);

        FishingCooldownStatus? fishingCooldown = null;
        if (shared.FishingEnabled && !string.IsNullOrWhiteSpace(userId))
        {
            fishingCooldown = await GetEffectiveFishingCooldownStatusAsync(userId, username);
        }

        var activeDropGames = new List<LiveDropGameItem>();
        if (shared.DropGamesEnabled)
        {
            var uid = userId ?? string.Empty;
            var uname = username ?? string.Empty;
            foreach (var adapter in BuildDropGameAdapters().Values)
            {
                await AddIfActiveAsync(
                    activeDropGames,
                    adapter.GetSession(),
                    adapter.GameType,
                    adapter.DisplayName,
                    ResolveCommandHint(adapter.DefaultCommandName),
                    adapter.SupportsEmote,
                    adapter.SupportsPower,
                    userId,
                    username,
                    () => adapter.GetEntryStatusAsync(uid, uname),
                    adapter.GetLiveContextAsync != null ? () => adapter.GetLiveContextAsync(uid, uname) : null,
                    adapter.GetChoiceCountAsync);
            }
        }

        var activeRaffles = raffleRuntimeService.GetActiveRaffles(username, includeRecentlyCompleted: true);
        var starship = shared.DropGamesEnabled && shared.RawStarship != null
            ? ProjectStarshipForViewer(shared.RawStarship, userId)
            : null;
        if (starship is { IsCompleted: true, CloseRemainingSeconds: <= 0 })
        {
            starship = null;
        }

        return new LiveGamesSnapshot(
            AnyInteractiveFeatureEnabled: shared.FishingEnabled || shared.DropGamesEnabled || activeRaffles.Count > 0,
            FishingEnabled: shared.FishingEnabled,
            DropGamesEnabled: shared.DropGamesEnabled,
            FishingCooldown: fishingCooldown,
            ActiveDropGames: activeDropGames,
            ActiveRaffles: activeRaffles,
            Starship: starship,
            FishingCanCast: shared.FishingCanCast,
            FishingUnavailableReason: shared.FishingUnavailableReason);
    }

    private async Task<SharedLiveState> GetSharedLiveStateAsync(CancellationToken ct)
    {
        var cached = _cachedSharedState;
        if (cached != null && (DateTime.UtcNow - cached.FetchedAtUtc) < SharedStateTtl)
        {
            return cached;
        }

        await _sharedStateLock.WaitAsync(ct);
        try
        {
            cached = _cachedSharedState;
            if (cached != null && (DateTime.UtcNow - cached.FetchedAtUtc) < SharedStateTtl)
            {
                return cached;
            }

            var fishingFeatureEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing);
            var dropGamesEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames);

            var fishingTask = fishingFeatureEnabled
                ? ResolveSharedFishingStateAsync()
                : Task.FromResult<(bool Enabled, bool CanCast, string? Reason)>((false, false, null));

            var starshipTask = dropGamesEnabled && starshipExpeditionService != null
                ? FetchRawStarshipSnapshotAsync()
                : Task.FromResult<StarshipExpeditionSnapshot?>(null);

            await Task.WhenAll(fishingTask, starshipTask);
            var (fishingEnabled, fishingCanCast, fishingUnavailableReason) = fishingTask.Result;

            var fresh = new SharedLiveState(
                DateTime.UtcNow,
                fishingEnabled,
                fishingCanCast,
                fishingUnavailableReason,
                dropGamesEnabled,
                starshipTask.Result);

            _cachedSharedState = fresh;
            return fresh;
        }
        finally
        {
            _sharedStateLock.Release();
        }
    }

    private async Task<(bool Enabled, bool CanCast, string? Reason)> ResolveSharedFishingStateAsync()
    {
        var fishSettings = await fishingService.GetSettings();
        if (fishSettings?.Enabled != true)
        {
            return (false, false, null);
        }

        var (canCast, reason) = await GetFishingAvailabilityCoreAsync(fishSettings);
        return (true, canCast, reason);
    }

    private async Task<StarshipExpeditionSnapshot?> FetchRawStarshipSnapshotAsync()
    {
        if (starshipExpeditionService == null)
        {
            return null;
        }

        try
        {
            // The result is cached for every viewer, so one viewer's aborted request must not cancel it.
            var snap = await starshipExpeditionService.GetSnapshotAsync(CancellationToken.None);
            if (snap == null)
            {
                return null;
            }

            if (snap.Status is StarshipExpeditionStatus.Returned or StarshipExpeditionStatus.Aborted)
            {
                var endedAtUtc = GetStarshipEndedAtUtc(snap);
                if (!endedAtUtc.HasValue || (DateTimeOffset.UtcNow - endedAtUtc.Value) >= StarshipCompletedLingerDuration)
                {
                    return null;
                }
            }

            return snap;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to read Starship snapshot for Live Games view.");
            return null;
        }
    }

    private static DateTimeOffset? GetStarshipEndedAtUtc(StarshipExpeditionSnapshot snap) =>
        snap.ActivityFeed.LastOrDefault(item => item.Kind == StarshipActivityKinds.VoyageEnded)?.AtUtc
        ?? snap.CompletedEvents.LastOrDefault()?.ResolvedAtUtc;

    internal static LiveStarshipSnapshot ProjectStarshipForViewer(StarshipExpeditionSnapshot snap, string? userId, DateTimeOffset? nowUtc = null)
    {
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        var crewMember = !string.IsNullOrWhiteSpace(userId)
            ? snap.Crew.FirstOrDefault(m => string.Equals(m.UserId, userId, StringComparison.OrdinalIgnoreCase))
            : null;
        var hasJoined = crewMember != null;

        var boardingRemaining = snap.BoardingClosesAtUtc.HasValue
            ? Math.Max(0, (int)Math.Ceiling((snap.BoardingClosesAtUtc.Value - now).TotalSeconds))
            : 0;
        var canBoard = snap.Status == StarshipExpeditionStatus.Boarding || boardingRemaining > 0;

        var nextEventRemaining = snap.Status == StarshipExpeditionStatus.Cruising && snap.NextEventAtUtc.HasValue
            ? Math.Max(0, (int)Math.Ceiling((snap.NextEventAtUtc.Value - now).TotalSeconds))
            : 0;

        var ev = snap.CurrentEvent;
        var voteRemaining = ev != null && ev.ResolvedAtUtc == null
            ? Math.Max(0, (int)Math.Ceiling((ev.ClosesAtUtc - now).TotalSeconds))
            : 0;
        var hasActiveVote = ev != null && ev.ResolvedAtUtc == null && ev.Choices.Count > 0 && voteRemaining > 0;

        var currentVote = !string.IsNullOrWhiteSpace(userId)
            ? ev?.Votes.FirstOrDefault(v => string.Equals(v.UserId, userId, StringComparison.OrdinalIgnoreCase))
            : null;
        var pendingRisk = !string.IsNullOrWhiteSpace(userId)
            ? ev?.PendingRiskConfirmations.FirstOrDefault(r => string.Equals(r.UserId, userId, StringComparison.OrdinalIgnoreCase))
            : null;

        var profile = ev != null
            ? StarshipRewardProfile.FindForEvent(snap.RewardProfiles, snap.EventRewardProfileIds, ev.EventType)
            : null;
        var shipDisclosure = hasActiveVote && ev != null
            ? StarshipShipEventDisclosure.From(snap, ev, profile)
            : null;

        var choices = hasActiveVote && ev != null
            ? ev.Choices.Select(c =>
            {
                var effectHint = StarshipExpeditionNarrative.DescribeEffects(c);
                var choiceDisclosure = shipDisclosure?.Choices.FirstOrDefault(d =>
                    string.Equals(d.ChoiceId, c.ChoiceId, StringComparison.OrdinalIgnoreCase));
                var shipEffectText = choiceDisclosure != null
                    ? choiceDisclosure.Describe()
                    : null;
                if (string.Equals(shipEffectText, "No shared resource effect", StringComparison.OrdinalIgnoreCase))
                {
                    shipEffectText = null;
                }

                return new LiveStarshipChoiceItem(
                    c.ChoiceId,
                    c.Label,
                    c.IsRisky,
                    effectHint,
                    ev.Votes.Count(v => string.Equals(v.ChoiceId, c.ChoiceId, StringComparison.OrdinalIgnoreCase)),
                    shipEffectText);
            }).ToList()
            : new List<LiveStarshipChoiceItem>();

        var shipSystems = snap.ShipSystems is { IntegrationEnabled: true } s ? s : null;

        var persistentModifiers = new List<string>();
        if (shipSystems != null)
        {
            foreach (var upgrade in shipSystems.ActiveUpgrades)
            {
                persistentModifiers.Add(upgrade.Describe());
            }

            if (shipSystems.ActiveSuccessBonusPercent > 0)
            {
                persistentModifiers.Add($"Active ship bonus: +{shipSystems.ActiveSuccessBonusPercent}% success");
            }

            if (shipSystems.PendingSuccessBonusPercent > 0)
            {
                persistentModifiers.Add($"Next event bonus: +{shipSystems.PendingSuccessBonusPercent}% success");
            }

            if (shipSystems.Supplies <= 0 && shipSystems.Rules.EmptySuppliesSuccessPenaltyPercent > 0)
            {
                persistentModifiers.Add($"Empty supplies: -{shipSystems.Rules.EmptySuppliesSuccessPenaltyPercent}% success");
            }
        }

        var activeEventModifiers = new List<string>();
        if (hasActiveVote && ev != null)
        {
            var effectiveChance = profile == null && (ev.ShipContext == null || StarshipEventCatalog.IsStructural(ev.EventType))
                ? (int?)null
                : StarshipRewardResolver.GetEffectiveSuccessChance(profile, ev);
            if (effectiveChance.HasValue)
            {
                activeEventModifiers.Add($"{effectiveChance.Value}% effective success");
            }

            if (ev.SuccessChanceModifierPercent != 0)
            {
                activeEventModifiers.Add($"Event modifier: {ev.SuccessChanceModifierPercent:+#;-#}% success");
            }

            var resourceMod = ev.ShipContext?.ResourceSuccessModifierPercent ?? 0;
            if (resourceMod != 0)
            {
                activeEventModifiers.Add($"Ship systems: {resourceMod:+#;-#}% success");
            }

            if (ev.RewardMultiplierPercent != 100)
            {
                activeEventModifiers.Add($"Rewards x{StarshipExpeditionNarrative.FormatMultiplier(ev.RewardMultiplierPercent)}");
            }

            if (ev.RiskMultiplierPercent != 100)
            {
                activeEventModifiers.Add($"Risk x{StarshipExpeditionNarrative.FormatMultiplier(ev.RiskMultiplierPercent)}");
            }
        }

        string? viewerUnbankedSummary = null;
        if (crewMember != null && crewMember.UnbankedBalances.Count > 0)
        {
            var nonZero = crewMember.UnbankedBalances
                .Where(b => b.Amount > 0)
                .Select(b => $"{b.Amount:N0} {b.PointTypeName}")
                .ToList();
            if (nonZero.Count > 0)
            {
                viewerUnbankedSummary = string.Join(", ", nonZero);
            }
        }

        var lastCompleted = snap.CompletedEvents.LastOrDefault();
        var lastEventSummary = lastCompleted != null
            ? $"Leg {lastCompleted.Sequence}: {lastCompleted.Title} ({lastCompleted.OutcomeResult})"
            : null;
        var lastEventStory = lastCompleted != null && !string.IsNullOrWhiteSpace(lastCompleted.OutcomeStory)
            ? lastCompleted.OutcomeStory
            : null;

        var pathSummary = hasActiveVote && ev != null && ev.Path.Count > 0
            ? StarshipExpeditionNarrative.FormatPath(ev)
            : null;

        var isCompleted = snap.Status is StarshipExpeditionStatus.Returned or StarshipExpeditionStatus.Aborted;
        var endedAtUtc = isCompleted ? GetStarshipEndedAtUtc(snap) : null;
        var closeRemaining = isCompleted && endedAtUtc.HasValue
            ? Math.Max(0, (int)Math.Ceiling((endedAtUtc.Value + StarshipCompletedLingerDuration - now).TotalSeconds))
            : 0;

        string? viewerBankedSummary = null;
        string? totalBankedSummary = null;
        if (isCompleted && snap.BankedPayouts.Count > 0)
        {
            if (!string.IsNullOrWhiteSpace(userId))
            {
                var viewerTotals = snap.BankedPayouts
                    .Where(p => string.Equals(p.UserId, userId, StringComparison.OrdinalIgnoreCase) && p.Amount > 0)
                    .GroupBy(p => p.PointTypeName, StringComparer.OrdinalIgnoreCase)
                    .Select(g => $"{g.Sum(p => p.Amount):N0} {g.Key}")
                    .ToList();
                if (viewerTotals.Count > 0)
                {
                    viewerBankedSummary = string.Join(", ", viewerTotals);
                }
            }

            var allTotals = snap.BankedPayouts
                .Where(p => p.Amount > 0)
                .GroupBy(p => p.PointTypeName, StringComparer.OrdinalIgnoreCase)
                .Select(g => $"{g.Sum(p => p.Amount):N0} {g.Key}")
                .ToList();
            if (allTotals.Count > 0)
            {
                totalBankedSummary = string.Join(", ", allTotals);
            }
        }

        return new LiveStarshipSnapshot(
            IsActive: true,
            Status: snap.Status.ToString(),
            CurrentLeg: snap.CurrentLeg,
            LegCount: snap.LegCount,
            CrewCount: snap.Crew.Count,
            CanBoard: !isCompleted && canBoard,
            BoardingRemainingSeconds: isCompleted ? 0 : boardingRemaining,
            HasJoined: hasJoined,
            HasActiveVote: !isCompleted && hasActiveVote,
            EventTitle: ev?.Title,
            EventDescription: !string.IsNullOrWhiteSpace(ev?.StepNote) ? ev.StepNote : ev?.Description,
            VoteRemainingSeconds: isCompleted ? 0 : voteRemaining,
            HasVoted: currentVote != null,
            VotedChoiceId: currentVote?.ChoiceId,
            HasPendingRisk: pendingRisk != null,
            PendingRiskChoiceId: pendingRisk?.ChoiceId,
            MaximumRiskLoss: pendingRisk?.MaximumLoss,
            RiskPointTypeName: pendingRisk?.PointTypeName,
            Choices: isCompleted ? [] : choices,
            NextEventRemainingSeconds: isCompleted ? 0 : nextEventRemaining,
            ShipName: string.IsNullOrWhiteSpace(snap.Ship.Name) ? null : snap.Ship.Name,
            CurrentSector: string.IsNullOrWhiteSpace(snap.CurrentSector) ? null : snap.CurrentSector,
            CurrentRoute: string.IsNullOrWhiteSpace(snap.CurrentRoute) ? null : snap.CurrentRoute,
            Hull: shipSystems?.Hull,
            MaxHull: shipSystems?.Rules.MaximumHull,
            Supplies: shipSystems?.Supplies,
            PersistentModifiers: persistentModifiers,
            ActiveEventModifiers: isCompleted ? [] : activeEventModifiers,
            EventStepNumber: ev?.StepNumber ?? 1,
            EventPathSummary: pathSummary,
            RevealedRarity: !isCompleted && hasActiveVote ? ev?.RevealedRarity : null,
            ViewerUnbankedSummary: isCompleted ? null : viewerUnbankedSummary,
            LastEventSummary: lastEventSummary,
            LastEventStory: lastEventStory,
            IsCompleted: isCompleted,
            CloseRemainingSeconds: closeRemaining,
            VoyageOutcome: string.IsNullOrWhiteSpace(snap.VoyageOutcome) ? null : snap.VoyageOutcome,
            ReturnReason: string.IsNullOrWhiteSpace(snap.ReturnReason) ? null : snap.ReturnReason,
            ViewerBankedSummary: viewerBankedSummary,
            TotalBankedSummary: totalBankedSummary,
            CrewRoles: ProjectCrewRoles(snap, userId));
    }

    private static IReadOnlyList<LiveStarshipCrewRole>? ProjectCrewRoles(StarshipExpeditionSnapshot snap, string? userId)
    {
        if (snap.CrewRoles is not { } roles) return null;
        return StarshipCrewRoles.AvailableRoles(snap).Select(roleId =>
        {
            var holder = StarshipCrewRoles.GetHolder(snap, roleId);
            return new LiveStarshipCrewRole(
                roleId,
                roles.Rules.GetName(roleId),
                roles.Rules.GetShortTag(roleId),
                holder == null ? null : StarshipCrewRoles.GetDisplayName(snap, holder.UserId),
                holder != null && !string.IsNullOrWhiteSpace(userId) &&
                    string.Equals(holder.UserId, userId, StringComparison.OrdinalIgnoreCase));
        }).ToList();
    }

    public Task<(bool CanCast, string? UnavailableReason)> GetFishingAvailabilityAsync() =>
        GetFishingAvailabilityCoreAsync(preloadedSettings: null);

    private async Task<(bool CanCast, string? UnavailableReason)> GetFishingAvailabilityCoreAsync(Database.Bot.Models.Fishing.FishingSettings? preloadedSettings)
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing))
        {
            return (false, "Fishing is currently disabled.");
        }

        var settings = preloadedSettings ?? await fishingService.GetSettings();
        if (settings?.Enabled != true)
        {
            return (false, "Fishing is currently disabled.");
        }

        if (settings.OnlineOnly && serviceBackbone != null && !serviceBackbone.IsOnline)
        {
            return (false, "Fishing is only available while the stream is live.");
        }

        var fishDefaultCommand = await ResolveDefaultCommandAsync("fish");
        if (fishDefaultCommand?.Disabled == true)
        {
            return (false, "Fishing is currently disabled.");
        }

        return (true, null);
    }

    public async Task<ViewerFishingCastResult> CastFishingLineAsync(string userId, string username, string displayName, CancellationToken ct = default)
    {
        var (canCast, unavailableReason) = await GetFishingAvailabilityAsync();
        if (!canCast)
        {
            return new ViewerFishingCastResult(false, false, 0, 0, unavailableReason ?? "Fishing is currently unavailable.");
        }

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(username))
        {
            return new ViewerFishingCastResult(false, false, 0, 0, "Please log in with Twitch to cast your line.");
        }

        const string fishingCommandName = "fish";
        var nextCooldownSeconds = 0;
        var appliedDefaultUserCooldown = false;
        var appliedDefaultGlobalCooldown = false;
        var acquiredSplitCooldown = false;
        Guid? acquiredSplitCooldownId = null;

        // Serialize per-user cooldown check + stamp so concurrent clicks cannot both slip through
        using (await FishingCastLocks.AcquireAsync(userId, ct))
        {
            var cdStatus = await fishingCooldownService.TryAcquireCastAsync(userId);
            if (cdStatus.IsOnCooldown)
            {
                return new ViewerFishingCastResult(
                    Success: false,
                    OnCooldown: true,
                    RemainingCooldownSeconds: cdStatus.RemainingSeconds,
                    NextCooldownSeconds: cdStatus.ActiveCooldownSeconds,
                    Message: $"Fishing is on cooldown ({cdStatus.RemainingSeconds}s remaining).");
            }

            nextCooldownSeconds = cdStatus.ActiveCooldownSeconds;

            if (cdStatus.ActiveCooldownSeconds == 0)
            {
                if (!await commandHandler.IsCoolDownExpired(username, fishingCommandName))
                {
                    var remaining = await GetCommandCooldownRemainingSecondsAsync(username, fishingCommandName);
                    return new ViewerFishingCastResult(
                        Success: false,
                        OnCooldown: true,
                        RemainingCooldownSeconds: remaining,
                        NextCooldownSeconds: remaining,
                        Message: $"Fishing is on cooldown ({remaining}s remaining).");
                }

                (nextCooldownSeconds, appliedDefaultUserCooldown, appliedDefaultGlobalCooldown) =
                    await ApplyDefaultCommandCooldownAsync(username, fishingCommandName);
            }
            else
            {
                acquiredSplitCooldown = true;
                acquiredSplitCooldownId = cdStatus.AcquisitionId;
            }
        }

        try
        {
            usageTracker?.Record(Bot.Analytics.UsageCategories.Minigame, Bot.Analytics.UsageGameNames.Resolve("fishing"), userId);
            var shownName = string.IsNullOrWhiteSpace(displayName) ? username : displayName;
            if (scopeFactory != null)
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var fishingHandler = scope.ServiceProvider.GetService<Bot.Actions.SubActions.Handlers.FishingHandler>();
                if (fishingHandler != null)
                {
                    var variables = new System.Collections.Concurrent.ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["user"] = shownName,
                        ["name"] = username,
                        ["userid"] = userId,
                        ["displayname"] = shownName,
                        [Bot.Actions.SubActions.Handlers.FishingHandler.CooldownAlreadyAcquiredKey] = "true"
                    };

                    var subAction = new Database.Bot.Actions.SubActions.Types.FishingType
                    {
                        Attempts = 1,
                        WaitForReveal = true,
                        Enabled = true
                    };

                    var subResult = await fishingHandler.ExecuteAsync(subAction, variables, context: null);
                    if (subResult.Outcome == Bot.Common.Results.SubActionOutcome.Failure)
                    {
                        throw new InvalidOperationException(subResult.Message ?? "Fishing attempt failed.");
                    }

                    var catchCount = variables.TryGetValue("fish_catch_count", out var cc) && int.TryParse(cc, out var parsedCc) ? parsedCc : 0;
                    if (catchCount > 0)
                    {
                        var fishName = variables.TryGetValue("fish_best_name", out var fn) && !string.IsNullOrWhiteSpace(fn) ? fn : "Fish";
                        var stars = variables.TryGetValue("fish_best_stars", out var st) && int.TryParse(st, out var parsedSt) ? parsedSt : 0;
                        var weight = variables.TryGetValue("fish_total_weight", out var wt) && double.TryParse(wt, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsedWt) ? parsedWt : 0;
                        var gold = variables.TryGetValue("fish_total_gold", out var gd) && int.TryParse(gd, out var parsedGd) ? parsedGd : 0;
                        var extraCount = variables.TryGetValue("fish_extra_catch_count", out var ec) && int.TryParse(ec, out var parsedEc) ? parsedEc : 0;
                        var eatenName = variables.TryGetValue("fish_eaten_name", out var en) ? en : null;
                        var msg = extraCount > 0 && variables.TryGetValue("fish_summary", out var bonusSummary) && !string.IsNullOrWhiteSpace(bonusSummary)
                            ? $"Double catch! {bonusSummary} for {gold:N0} gold!"
                            : DescribeCatch(stars, fishName, weight, gold, eatenName);
                        logger.LogInformation("WebUI game action: {Action} ({Game}) by {User} ({UserId}) - Outcome: {Outcome} ({FishName}, {Stars}*, {Gold}g)",
                            "FishingCast", "fishing", username, userId, "Catch", fishName, stars, gold);
                        return new ViewerFishingCastResult(
                            Success: true,
                            OnCooldown: false,
                            RemainingCooldownSeconds: nextCooldownSeconds,
                            NextCooldownSeconds: nextCooldownSeconds,
                            Message: msg,
                            FishName: fishName,
                            WeightKg: weight,
                            Stars: stars,
                            GoldEarned: gold);
                    }

                    var summary = variables.TryGetValue("fish_summary", out var sm) && !string.IsNullOrWhiteSpace(sm)
                        ? sm
                        : "Nothing bit this time!";
                    logger.LogInformation("WebUI game action: {Action} ({Game}) by {User} ({UserId}) - Outcome: {Outcome} ({Summary})",
                        "FishingCast", "fishing", username, userId, "Accident", summary);
                    return new ViewerFishingCastResult(
                        Success: true,
                        OnCooldown: false,
                        RemainingCooldownSeconds: nextCooldownSeconds,
                        NextCooldownSeconds: nextCooldownSeconds,
                        Message: summary,
                        IsAccident: true);
                }
            }

            var result = await fishingGameplayService.PerformFishingAttempt(userId, username);
            if (result.IsSuccessfulCatch && result.FishCatch != null)
            {
                var fishName = result.FishCatch.FishType?.Name ?? "Fish";
                var stars = result.FishCatch.Stars;
                var weight = result.FishCatch.Weight;
                var gold = result.FishCatch.GoldEarned;
                var msg = DescribeCatch(stars, fishName, weight, gold, result.EatenFish?.Name);
                if (result.ExtraCatch?.FishCatch is { } extra)
                {
                    msg += $" Bonus: also caught a {extra.Stars}★ {extra.FishType?.Name ?? "Fish"} ({extra.GoldEarned:N0}g)!";
                }
                logger.LogInformation("WebUI game action: {Action} ({Game}) by {User} ({UserId}) - Outcome: {Outcome} ({FishName}, {Stars}*, {Gold}g)",
                    "FishingCast", "fishing", username, userId, "Catch", fishName, stars, gold);
                return new ViewerFishingCastResult(
                    Success: true,
                    OnCooldown: false,
                    RemainingCooldownSeconds: nextCooldownSeconds,
                    NextCooldownSeconds: nextCooldownSeconds,
                    Message: msg,
                    FishName: fishName,
                    WeightKg: weight,
                    Stars: stars,
                    GoldEarned: gold);
            }

            var accidentMsg = result.Outcome switch
            {
                FishingAttemptOutcome.LineSnapped => "Your line snapped! Better luck on the next cast.",
                FishingAttemptOutcome.RodSnapped => "Oh no, your rod snapped!",
                FishingAttemptOutcome.ReelJammed => "Your reel jammed and the fish got away!",
                FishingAttemptOutcome.TackleBoxLost => "Your tackle box slipped overboard!",
                FishingAttemptOutcome.NetBroken => "Your net broke and the fish escaped!",
                _ => "Nothing bit this time!"
            };

            logger.LogInformation("WebUI game action: {Action} ({Game}) by {User} ({UserId}) - Outcome: {Outcome}",
                "FishingCast", "fishing", username, userId, result.Outcome.ToString());
            return new ViewerFishingCastResult(
                Success: true,
                OnCooldown: false,
                RemainingCooldownSeconds: nextCooldownSeconds,
                NextCooldownSeconds: nextCooldownSeconds,
                Message: accidentMsg,
                IsAccident: true);
        }
        catch (Exception ex)
        {
            var catchPersisted = ex.Data.Contains(FishingGameplayService.CatchPersistedErrorKey) &&
                ex.Data[FishingGameplayService.CatchPersistedErrorKey] is true;
            if (!catchPersisted)
            {
                if (acquiredSplitCooldown)
                {
                    fishingCooldownService.ClearUserCooldown(userId, acquiredSplitCooldownId);
                }
                if (appliedDefaultUserCooldown || appliedDefaultGlobalCooldown)
                {
                    try
                    {
                        await commandHandler.ResetCooldownsForCommand(fishingCommandName, username, appliedDefaultUserCooldown, appliedDefaultGlobalCooldown);
                    }
                    catch (Exception rollbackEx)
                    {
                        logger.LogDebug(rollbackEx, "Failed to roll back fishing cooldown for {User}", username);
                    }
                }
            }
            logger.LogError(ex, "Error performing web fishing cast for {User}", username);
            return new ViewerFishingCastResult(false, false, 0, 0, "Could not cast line right now. Please try again.");
        }
    }

    public async Task<ViewerGameActionResult> JoinDropGameAsync(string gameType, string userId, string username, string displayName, string? inputParam = null, int? choice = null, CancellationToken ct = default)
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames))
        {
            return new ViewerGameActionResult(false, "Overlay games are currently disabled.");
        }

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(username))
        {
            return new ViewerGameActionResult(false, "Please log in with Twitch to join games.");
        }

        if (!BuildDropGameAdapters().TryGetValue(gameType?.Trim() ?? string.Empty, out var adapter))
        {
            return new ViewerGameActionResult(false, "That game is not currently available.");
        }

        var lockKey = $"{adapter.GameType}:{userId.Trim()}";
        using (await DropJoinLocks.AcquireAsync(lockKey, ct))
        {
            // Enforce the exact same per-user round entry limit as chat commands
            var (usedEntries, maxEntries, canEnter, blockedReason) = await adapter.GetEntryStatusAsync(userId, username);
            if (!canEnter)
            {
                var limitMsg = blockedReason switch
                {
                    DropGameEntryBlock.Closing => "Entries for this round are closing.",
                    DropGameEntryBlock.LastCall => "Last call has passed for this round.",
                    DropGameEntryBlock.BallInMotion => "Wait for your ball to stop before your next stroke.",
                    DropGameEntryBlock.BallSunk => "Your ball is already in the hole.",
                    _ => maxEntries == 1
                        ? "You have already joined this round."
                        : $"You have already used all {usedEntries}/{maxEntries} entries for this round."
                };
                return new ViewerGameActionResult(false, limitMsg);
            }

            if (choice is > 0 && adapter.GetChoiceCountAsync != null && choice > await adapter.GetChoiceCountAsync())
            {
                return new ViewerGameActionResult(false, "That platform isn't available this round. Pick another one.");
            }

            var trimmedParam = inputParam?.Trim() ?? string.Empty;
            string? resolvedEmoteUrl = null;
            if (adapter.SupportsEmote && !string.IsNullOrWhiteSpace(trimmedParam) && emoteService != null)
            {
                resolvedEmoteUrl = await emoteService.ResolveEmoteUrlForViewerAsync(userId, trimmedParam);
            }

            // Only pass through an emote URL the viewer is authorized to use (never let unverified names fall back to another viewer's sub emotes)
            var safeEmoteArg = adapter.SupportsEmote ? resolvedEmoteUrl : trimmedParam;
            if (choice is > 0 && adapter.GetChoiceCountAsync != null)
                safeEmoteArg = $"{choice} {safeEmoteArg}".Trim();
            var eventArgs = new CommandEventArgs
            {
                UserId = userId,
                Name = username,
                DisplayName = string.IsNullOrWhiteSpace(displayName) ? username : displayName,
                Arg = adapter.SupportsEmote ? string.Empty : trimmedParam,
                Args = adapter.SupportsEmote || string.IsNullOrWhiteSpace(trimmedParam) ? [] : [.. trimmedParam.Split(' ', StringSplitOptions.RemoveEmptyEntries)],
                EmoteUrl = resolvedEmoteUrl
            };

            try
            {
                var resultId = await adapter.TriggerAsync(eventArgs, safeEmoteArg, trimmedParam);
                if (string.IsNullOrWhiteSpace(resultId))
                {
                    logger.LogInformation("WebUI game action: {Action} ({Game}) by {User} ({UserId}) - Outcome: {Outcome}",
                        "DropGameJoin", adapter.GameType, username, userId, "Rejected");
                    return new ViewerGameActionResult(false, "Unable to join right now (round may be closed or you've reached the entry limit).");
                }

                logger.LogInformation("WebUI game action: {Action} ({Game}) by {User} ({UserId}) - Outcome: {Outcome}, Param: {Param}",
                    "DropGameJoin", adapter.GameType, LogSanitizer.Clean(username), LogSanitizer.Clean(userId), "Joined", string.IsNullOrWhiteSpace(trimmedParam) ? "(none)" : LogSanitizer.Clean(trimmedParam));
                usageTracker?.Record(Bot.Analytics.UsageCategories.Minigame, Bot.Analytics.UsageGameNames.Resolve(adapter.GameType), userId);
                liveGamesNotifier?.NotifyStateChanged();
                return new ViewerGameActionResult(true, "You're in! Watch the stream overlay.");
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Viewer {User} failed to join {GameType} via web UI", username, adapter.GameType);
                return new ViewerGameActionResult(false, "Could not join that round right now.");
            }
        }
    }

    public async Task<ViewerGameActionResult> EnterRaffleAsync(string raffleKey, string userId, string username, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return new ViewerGameActionResult(false, "Please log in with Twitch to enter raffles.");
        }

        var result = await raffleRuntimeService.EnterAsync(raffleKey, username);
        if (result.Success)
        {
            logger.LogInformation("WebUI game action: {Action} ({Game}) by {User} - Outcome: {Outcome}",
                "RaffleEnter", result.RaffleName, username, "Entered");
            usageTracker?.Record(Bot.Analytics.UsageCategories.Minigame, Bot.Analytics.UsageGameNames.Resolve("raffle"), userId);
            liveGamesNotifier?.NotifyStateChanged();
            return new ViewerGameActionResult(true, $"Entered {result.RaffleName}!");
        }

        logger.LogInformation("WebUI game action: {Action} ({Game}) by {User} - Outcome: {Outcome}",
            "RaffleEnter", LogSanitizer.Clean(raffleKey), LogSanitizer.Clean(username), LogSanitizer.Clean(result.Status));
        return result.Status switch
        {
            "already_entered" => new ViewerGameActionResult(false, $"You're already entered in {result.RaffleName}."),
            "not_running" => new ViewerGameActionResult(false, "That raffle has already closed."),
            _ => new ViewerGameActionResult(false, "Could not enter raffle right now.")
        };
    }

    public async Task<ViewerGameActionResult> JoinStarshipAsync(string userId, string username, string displayName, CancellationToken ct = default)
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames) || starshipExpeditionService == null)
        {
            return new ViewerGameActionResult(false, "Starship Expedition is not currently available.");
        }

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(username))
        {
            return new ViewerGameActionResult(false, "Please log in with Twitch to board the Starship.");
        }

        var eventArgs = new CommandEventArgs
        {
            UserId = userId,
            Name = username,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? username : displayName
        };

        try
        {
            await starshipExpeditionService.JoinCrewAsync(eventArgs, ct);
            InvalidateSharedState();
            liveGamesNotifier?.NotifyStateChanged();
            logger.LogInformation("WebUI game action: {Action} ({Game}) by {User} ({UserId}) - Outcome: {Outcome}",
                "StarshipJoin", "starship", username, userId, "Joined");
            usageTracker?.Record(Bot.Analytics.UsageCategories.Minigame, Bot.Analytics.UsageGameNames.Resolve("starship"), userId);
            return new ViewerGameActionResult(true, "Welcome aboard the Starship crew!");
        }
        catch (InvalidOperationException ex)
        {
            return new ViewerGameActionResult(false, ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Viewer {User} failed to board Starship via web UI", username);
            return new ViewerGameActionResult(false, "Could not board the Starship right now.");
        }
    }

    public async Task<ViewerGameActionResult> VoteStarshipAsync(string userId, string username, string displayName, string choiceId, bool confirmRisk = false, CancellationToken ct = default)
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames) || starshipExpeditionService == null)
        {
            return new ViewerGameActionResult(false, "Starship Expedition is not currently available.");
        }

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(username))
        {
            return new ViewerGameActionResult(false, "Please log in with Twitch to vote on Starship events.");
        }

        var eventArgs = new CommandEventArgs
        {
            UserId = userId,
            Name = username,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? username : displayName
        };

        try
        {
            if (confirmRisk)
            {
                await starshipExpeditionService.ConfirmRiskActionAsync(eventArgs, ct);
                InvalidateSharedState();
                liveGamesNotifier?.NotifyStateChanged();
                logger.LogInformation("WebUI game action: {Action} ({Game}) by {User} ({UserId}) - Outcome: {Outcome}, Choice: {ChoiceId}",
                    "StarshipVote", "starship", LogSanitizer.Clean(username), LogSanitizer.Clean(userId), "RiskConfirmed", LogSanitizer.Clean(choiceId));
                return new ViewerGameActionResult(true, "Risky action confirmed!");
            }

            var snapshot = await starshipExpeditionService.VoteAsync(eventArgs, choiceId, ct);
            InvalidateSharedState();
            liveGamesNotifier?.NotifyStateChanged();
            var pending = snapshot.CurrentEvent?.PendingRiskConfirmations.FirstOrDefault(r =>
                string.Equals(r.UserId, userId, StringComparison.OrdinalIgnoreCase));

            if (pending != null)
            {
                logger.LogInformation("WebUI game action: {Action} ({Game}) by {User} ({UserId}) - Outcome: {Outcome}, Choice: {ChoiceId}",
                    "StarshipVote", "starship", LogSanitizer.Clean(username), LogSanitizer.Clean(userId), "PendingRiskConfirmation", LogSanitizer.Clean(choiceId));
                return new ViewerGameActionResult(
                    Success: true,
                    Message: $"Confirm risky choice (up to {pending.MaximumLoss:N0} {pending.PointTypeName} at risk).",
                    RequiresRiskConfirmation: true,
                    MaximumRiskLoss: pending.MaximumLoss,
                    RiskPointTypeName: pending.PointTypeName);
            }

            logger.LogInformation("WebUI game action: {Action} ({Game}) by {User} ({UserId}) - Outcome: {Outcome}, Choice: {ChoiceId}",
                "StarshipVote", "starship", LogSanitizer.Clean(username), LogSanitizer.Clean(userId), "Voted", LogSanitizer.Clean(choiceId));
            return new ViewerGameActionResult(true, $"Vote recorded for choice {choiceId}!");
        }
        catch (InvalidOperationException ex)
        {
            return new ViewerGameActionResult(false, ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Viewer {User} failed to vote on Starship via web UI", username);
            return new ViewerGameActionResult(false, "Could not submit your vote right now.");
        }
    }

    private async Task AddIfActiveAsync(
        List<LiveDropGameItem> list,
        DropGameSessionDto? session,
        string gameType,
        string displayName,
        string commandHint,
        bool supportsEmote,
        bool supportsPower,
        string? userId,
        string? username,
        Func<Task<(int UsedEntries, int MaxEntries, bool CanEnter, string? BlockedReason)>> entryStatusFactory,
        Func<Task<string?>>? contextFactory = null,
        Func<Task<int>>? choiceCountFactory = null)
    {
        if (session is { IsActive: true } && session.RemainingSeconds > 0)
        {
            var (used, max, canEnter, blockedReason) = !string.IsNullOrWhiteSpace(userId) || !string.IsNullOrWhiteSpace(username)
                ? await entryStatusFactory()
                : (0, 1, true, null);
            var contextSummary = contextFactory != null ? await contextFactory() : null;

            _recentlyClosedDropGames.TryRemove(gameType, out _);
            _lastSeenActiveDropGames[gameType] = new DropGameLingerState(
                gameType,
                displayName,
                commandHint,
                session.TotalDrops,
                supportsEmote,
                supportsPower,
                contextSummary,
                DateTimeOffset.UtcNow);

            list.Add(new LiveDropGameItem(
                gameType,
                displayName,
                commandHint,
                session.RemainingSeconds,
                session.TotalDrops,
                supportsEmote,
                supportsPower,
                used,
                max,
                canEnter,
                contextSummary,
                EntryBlockedReason: blockedReason,
                ChoiceCount: choiceCountFactory != null ? await choiceCountFactory() : 0));
            return;
        }

        if (_lastSeenActiveDropGames.TryRemove(gameType, out var ended))
        {
            _recentlyClosedDropGames[gameType] = ended with { ClosedAtUtc = DateTimeOffset.UtcNow };
        }

        if (_recentlyClosedDropGames.TryGetValue(gameType, out var closed))
        {
            var closeRemaining = (int)Math.Ceiling((closed.ClosedAtUtc + DropGameClosedLingerDuration - DateTimeOffset.UtcNow).TotalSeconds);
            if (closeRemaining <= 0)
            {
                _recentlyClosedDropGames.TryRemove(gameType, out _);
                return;
            }

            list.Add(new LiveDropGameItem(
                closed.GameType,
                closed.DisplayName,
                closed.CommandHint,
                0,
                closed.TotalEntries,
                closed.SupportsEmoteInput,
                closed.SupportsPowerInput,
                0,
                1,
                false,
                closed.ContextSummary,
                IsClosed: true,
                CloseRemainingSeconds: closeRemaining));
        }
    }

    private string ResolveCommandHint(string defaultCommandName)
    {
        var cmd = commandHandler.GetCommand(defaultCommandName);
        if (cmd?.CommandProperties is PenguinTwitchBot.Database.Bot.Models.Commands.DefaultCommand dc &&
            !string.IsNullOrWhiteSpace(dc.CustomCommandName))
        {
            return "!" + dc.CustomCommandName.TrimStart('!');
        }

        return "!" + defaultCommandName.TrimStart('!');
    }

    public async Task<FishingCooldownStatus> GetEffectiveFishingCooldownStatusAsync(string userId, string? username)
    {
        var splitStatus = await fishingCooldownService.GetStatusAsync(userId);
        if (splitStatus.ActiveCooldownSeconds > 0 || string.IsNullOrWhiteSpace(username))
        {
            return splitStatus;
        }

        var cmdRemaining = await GetCommandCooldownRemainingSecondsAsync(username, "fish");
        if (cmdRemaining > 0)
        {
            return splitStatus with
            {
                IsOnCooldown = true,
                RemainingSeconds = cmdRemaining,
                ExpiresAtUtc = DateTime.UtcNow.AddSeconds(cmdRemaining)
            };
        }

        return splitStatus;
    }

    private async Task<int> GetCommandCooldownRemainingSecondsAsync(string username, string commandName)
    {
        try
        {
            var cooldowns = await commandHandler.GetCurrentCooldowns();
            var now = DateTime.UtcNow;
            var maxRemaining = 0.0;
            foreach (var cd in cooldowns)
            {
                if (!string.Equals(cd.CommandName, commandName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (cd.NextGlobalCooldownTime > now)
                {
                    maxRemaining = Math.Max(maxRemaining, (cd.NextGlobalCooldownTime - now).TotalSeconds);
                }

                if (!string.IsNullOrWhiteSpace(cd.UserName) &&
                    string.Equals(cd.UserName, username, StringComparison.OrdinalIgnoreCase) &&
                    cd.NextUserCooldownTime > now)
                {
                    maxRemaining = Math.Max(maxRemaining, (cd.NextUserCooldownTime - now).TotalSeconds);
                }
            }

            return maxRemaining > 0 ? (int)Math.Ceiling(maxRemaining) : 0;
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not query remaining cooldown for command '{CommandName}'", commandName);
            return 0;
        }
    }

    private async Task<Database.Bot.Models.Commands.BaseCommandProperties?> ResolveDefaultCommandAsync(string defaultCommandName)
    {
        var dbDefault = await commandHandler.GetDefaultCommandByDefaultCommandName(defaultCommandName);
        if (dbDefault != null)
        {
            return dbDefault;
        }

        return commandHandler.GetCommand(defaultCommandName)?.CommandProperties;
    }

    private async Task<(int AppliedMaxSeconds, bool AppliedUser, bool AppliedGlobal)> ApplyDefaultCommandCooldownAsync(string username, string commandName)
    {
        try
        {
            var props = await ResolveDefaultCommandAsync(commandName);
            if (props == null)
            {
                return (0, false, false);
            }

            var appliedMax = 0;
            var appliedUser = false;
            var appliedGlobal = false;
            if (props.GlobalCooldown > 0)
            {
                var globalCd = CooldownHelper.CalculateCooldown(props.GlobalCooldown, props.GlobalCooldownMax);
                await commandHandler.AddGlobalCooldown(props.CommandName, globalCd);
                appliedMax = Math.Max(appliedMax, globalCd);
                appliedGlobal = true;
            }

            if (props.UserCooldown > 0)
            {
                var userCd = CooldownHelper.CalculateCooldown(props.UserCooldown, props.UserCooldownMax);
                await commandHandler.AddCoolDown(username, props.CommandName, userCd);
                appliedMax = Math.Max(appliedMax, userCd);
                appliedUser = true;
            }

            return (appliedMax, appliedUser, appliedGlobal);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not apply DefaultCommand cooldown for '{CommandName}'", commandName);
            return (0, false, false);
        }
    }

    private static string DescribeCatch(int stars, string fishName, double weight, int gold, string? eatenName) =>
        string.IsNullOrWhiteSpace(eatenName)
            ? $"Caught a {stars}★ {fishName} ({weight:0.##}kg) for {gold:N0} gold!"
            : $"A {fishName} ate your {eatenName}! Landed a {stars}★ {fishName} ({weight:0.##}kg) for {gold:N0} gold!";

    private static double? ParseOptionalPower(string input)
    {
        if (double.TryParse(input, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var power))
        {
            return Math.Clamp(power, 1, 100);
        }

        return null;
    }
}
