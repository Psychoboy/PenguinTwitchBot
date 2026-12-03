using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Games.Balloon;
using PenguinTwitchBot.Bot.Commands.Games.Curling;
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
    string? ContextSummary = null);

public sealed record LiveStarshipChoiceItem(
    string ChoiceId,
    string Label,
    bool IsRisky,
    string Hint,
    int VoteCount);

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
    IReadOnlyList<LiveStarshipChoiceItem> Choices);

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
    Task<ViewerGameActionResult> JoinDropGameAsync(string gameType, string userId, string username, string displayName, string? inputParam = null, CancellationToken ct = default);
    Task<ViewerGameActionResult> EnterRaffleAsync(string raffleKey, string username, CancellationToken ct = default);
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
    ICurlingGameService? curlingGameService = null,
    IRacingGameService? racingGameService = null,
    IStarshipExpeditionService? starshipExpeditionService = null,
    IEmoteService? emoteService = null,
    IServiceScopeFactory? scopeFactory = null,
    IChatNoiseSettingsService? chatNoiseSettings = null,
    IServiceBackbone? serviceBackbone = null) : IViewerGameActionService
{
    private static readonly KeyedSemaphore FishingCastLocks = new(StringComparer.OrdinalIgnoreCase);

    public bool HasAnyInteractiveGameFeatureEnabled() =>
        featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing) ||
        featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames);

    public async Task<LiveGamesSnapshot> GetLiveGamesSnapshotAsync(string? userId, string? username, CancellationToken ct = default)
    {
        var fishingEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing);
        var fishingCanCast = false;
        string? fishingUnavailableReason = null;
        if (fishingEnabled)
        {
            var fishSettings = await fishingService.GetSettings();
            fishingEnabled = fishSettings?.Enabled == true;
            if (fishingEnabled)
            {
                (fishingCanCast, fishingUnavailableReason) = await GetFishingAvailabilityAsync();
            }
        }

        var dropGamesEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames);

        FishingCooldownStatus? fishingCooldown = null;
        if (fishingEnabled && !string.IsNullOrWhiteSpace(userId))
        {
            fishingCooldown = await GetEffectiveFishingCooldownStatusAsync(userId, username);
        }

        var activeDropGames = new List<LiveDropGameItem>();
        if (dropGamesEnabled)
        {
            await AddIfActiveAsync(activeDropGames, parachuteDropService.GetCurrentSession(), "parachute", "Parachute Drop", ResolveCommandHint("drop"), supportsEmote: true, supportsPower: false, userId, username, () => parachuteDropService.GetUserSessionEntryStatusAsync(userId ?? string.Empty, username ?? string.Empty));
            await AddIfActiveAsync(activeDropGames, plinkoDropService.GetCurrentSession(), "plinko", "Plinko", ResolveCommandHint("plinko"), supportsEmote: true, supportsPower: false, userId, username, () => plinkoDropService.GetUserSessionEntryStatusAsync(userId ?? string.Empty, username ?? string.Empty));
            if (balloonAscentService != null)
                await AddIfActiveAsync(activeDropGames, balloonAscentService.GetCurrentSession(), "balloon", "Balloon Ascent", ResolveCommandHint("balloon"), supportsEmote: true, supportsPower: false, userId, username, () => balloonAscentService.GetUserSessionEntryStatusAsync(userId ?? string.Empty, username ?? string.Empty));
            if (golfGameService != null)
                await AddIfActiveAsync(activeDropGames, golfGameService.GetCurrentSession(), "golf", "Golf Chip & Putt", ResolveCommandHint("golf"), supportsEmote: false, supportsPower: true, userId, username, () => golfGameService.GetUserSessionEntryStatusAsync(userId ?? string.Empty, username ?? string.Empty), () => golfGameService.GetViewerLiveContextAsync(userId ?? string.Empty, username ?? string.Empty));
            if (curlingGameService != null)
                await AddIfActiveAsync(activeDropGames, curlingGameService.GetCurrentSession(), "curling", "Curling", ResolveCommandHint("curl"), supportsEmote: false, supportsPower: true, userId, username, () => curlingGameService.GetUserSessionEntryStatusAsync(userId ?? string.Empty, username ?? string.Empty));
            if (racingGameService != null)
                await AddIfActiveAsync(activeDropGames, racingGameService.GetCurrentSession(), "racing", "Racing Lobby", ResolveCommandHint("grid"), supportsEmote: true, supportsPower: false, userId, username, () => racingGameService.GetUserSessionEntryStatusAsync(userId ?? string.Empty, username ?? string.Empty), () => racingGameService.GetViewerLiveContextAsync(userId ?? string.Empty, username ?? string.Empty));
        }

        var activeRaffles = raffleRuntimeService.GetActiveRaffles(username);

        LiveStarshipSnapshot? starship = null;
        if (dropGamesEnabled && starshipExpeditionService != null)
        {
            try
            {
                var snap = await starshipExpeditionService.GetSnapshotAsync(ct);
                if (snap != null && snap.Status is not StarshipExpeditionStatus.Returned and not StarshipExpeditionStatus.Aborted)
                {
                    var now = DateTimeOffset.UtcNow;
                    var hasJoined = !string.IsNullOrWhiteSpace(userId) &&
                        snap.Crew.Any(m => string.Equals(m.UserId, userId, StringComparison.OrdinalIgnoreCase));

                    var boardingRemaining = snap.BoardingClosesAtUtc.HasValue
                        ? Math.Max(0, (int)Math.Ceiling((snap.BoardingClosesAtUtc.Value - now).TotalSeconds))
                        : 0;
                    var canBoard = snap.Status == StarshipExpeditionStatus.Boarding || boardingRemaining > 0;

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

                    var choices = hasActiveVote && ev != null
                        ? ev.Choices.Select(c => new LiveStarshipChoiceItem(
                            c.ChoiceId,
                            c.Label,
                            c.IsRisky,
                            c.Hint,
                            ev.Votes.Count(v => string.Equals(v.ChoiceId, c.ChoiceId, StringComparison.OrdinalIgnoreCase)))).ToList()
                        : new List<LiveStarshipChoiceItem>();

                    starship = new LiveStarshipSnapshot(
                        IsActive: true,
                        Status: snap.Status.ToString(),
                        CurrentLeg: snap.CurrentLeg,
                        LegCount: snap.LegCount,
                        CrewCount: snap.Crew.Count,
                        CanBoard: canBoard,
                        BoardingRemainingSeconds: boardingRemaining,
                        HasJoined: hasJoined,
                        HasActiveVote: hasActiveVote,
                        EventTitle: ev?.Title,
                        EventDescription: !string.IsNullOrWhiteSpace(ev?.StepNote) ? ev.StepNote : ev?.Description,
                        VoteRemainingSeconds: voteRemaining,
                        HasVoted: currentVote != null,
                        VotedChoiceId: currentVote?.ChoiceId,
                        HasPendingRisk: pendingRisk != null,
                        PendingRiskChoiceId: pendingRisk?.ChoiceId,
                        MaximumRiskLoss: pendingRisk?.MaximumLoss,
                        RiskPointTypeName: pendingRisk?.PointTypeName,
                        Choices: choices);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to read Starship snapshot for Live Games view.");
            }
        }

        return new LiveGamesSnapshot(
            AnyInteractiveFeatureEnabled: fishingEnabled || dropGamesEnabled || activeRaffles.Count > 0,
            FishingEnabled: fishingEnabled,
            DropGamesEnabled: dropGamesEnabled,
            FishingCooldown: fishingCooldown,
            ActiveDropGames: activeDropGames,
            ActiveRaffles: activeRaffles,
            Starship: starship,
            FishingCanCast: fishingCanCast,
            FishingUnavailableReason: fishingUnavailableReason);
    }

    public async Task<(bool CanCast, string? UnavailableReason)> GetFishingAvailabilityAsync()
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing))
        {
            return (false, "Fishing is currently disabled.");
        }

        var settings = await fishingService.GetSettings();
        if (settings?.Enabled != true)
        {
            return (false, "Fishing is currently disabled.");
        }

        if (scopeFactory != null)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var actionCommandService = scope.ServiceProvider.GetService<IActionCommandService>();
                var actionManagement = scope.ServiceProvider.GetService<IActionManagementService>();
                if (actionCommandService != null)
                {
                    var commandName = await GetFishingCommandNameAsync();
                    var actionCommand = await actionCommandService.GetByCommandNameAsync(commandName);
                    if (actionCommand != null)
                    {
                        if (actionCommand.Disabled)
                        {
                            return (false, "Fishing is currently disabled.");
                        }

                        if (actionManagement != null)
                        {
                            var enabledActions = await actionManagement.GetActionsByCommandIdEnabledAsync(actionCommand.Id);
                            if (enabledActions.Count == 0)
                            {
                                return (false, "Fishing is currently disabled.");
                            }

                            if (serviceBackbone != null && !serviceBackbone.IsOnline && enabledActions.All(a => a.OnlineOnly))
                            {
                                return (false, "Fishing is only available while the stream is live.");
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not verify linked fishing action command availability");
            }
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

        var fishingCommandName = await GetFishingCommandNameAsync();
        var nextCooldownSeconds = 0;
        var appliedActionUserCooldown = false;
        var appliedActionGlobalCooldown = false;
        var acquiredSplitCooldown = false;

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

                (nextCooldownSeconds, appliedActionUserCooldown, appliedActionGlobalCooldown) =
                    await ApplyActionCommandCooldownAsync(username, fishingCommandName);
            }
            else
            {
                acquiredSplitCooldown = true;
                await commandHandler.AddCoolDown(username, fishingCommandName, cdStatus.ActiveCooldownSeconds);
                appliedActionUserCooldown = true;
            }
        }

        try
        {
            var result = await fishingGameplayService.PerformFishingAttempt(userId, username);
            if (result.IsSuccessfulCatch && result.FishCatch != null)
            {
                var fishName = result.FishCatch.FishType?.Name ?? "Fish";
                var stars = result.FishCatch.Stars;
                var weight = result.FishCatch.Weight;
                var gold = result.FishCatch.GoldEarned;
                var msg = $"Caught a {stars}★ {fishName} ({weight:0.##}kg) for {gold:N0} gold!";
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
            if (acquiredSplitCooldown)
            {
                fishingCooldownService.ClearUserCooldown(userId);
            }
            if (appliedActionUserCooldown || appliedActionGlobalCooldown)
            {
                try
                {
                    await commandHandler.ResetCooldownsForCommand(fishingCommandName, username, appliedActionUserCooldown, appliedActionGlobalCooldown);
                }
                catch
                {
                    // Ignore cooldown rollback failure
                }
            }
            logger.LogError(ex, "Error performing web fishing cast for {User}", username);
            return new ViewerFishingCastResult(false, false, 0, 0, "Could not cast line right now. Please try again.");
        }
    }

    public async Task<ViewerGameActionResult> JoinDropGameAsync(string gameType, string userId, string username, string displayName, string? inputParam = null, CancellationToken ct = default)
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames))
        {
            return new ViewerGameActionResult(false, "Overlay games are currently disabled.");
        }

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(username))
        {
            return new ViewerGameActionResult(false, "Please log in with Twitch to join games.");
        }

        // Enforce the exact same per-user round entry limit as chat commands
        var (usedEntries, maxEntries, canEnter) = await GetDropGameEntryStatusAsync(gameType, userId, username);
        if (!canEnter)
        {
            var limitMsg = maxEntries == 1
                ? "You have already joined this round."
                : $"You have already used all {usedEntries}/{maxEntries} entries for this round.";
            return new ViewerGameActionResult(false, limitMsg);
        }

        var trimmedParam = inputParam?.Trim() ?? string.Empty;
        string? resolvedEmoteUrl = null;
        if (!string.IsNullOrWhiteSpace(trimmedParam) && emoteService != null)
        {
            resolvedEmoteUrl = await emoteService.ResolveEmoteUrlForViewerAsync(userId, trimmedParam);
        }

        // Only pass through an emote URL the viewer is authorized to use (never let unverified names fall back to another viewer's sub emotes)
        var isEmoteGame = gameType.Equals("parachute", StringComparison.OrdinalIgnoreCase)
            || gameType.Equals("plinko", StringComparison.OrdinalIgnoreCase)
            || gameType.Equals("balloon", StringComparison.OrdinalIgnoreCase)
            || gameType.Equals("racing", StringComparison.OrdinalIgnoreCase);

        var safeEmoteArg = isEmoteGame ? resolvedEmoteUrl : trimmedParam;
        var eventArgs = new CommandEventArgs
        {
            UserId = userId,
            Name = username,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? username : displayName,
            Arg = isEmoteGame ? string.Empty : trimmedParam,
            Args = isEmoteGame || string.IsNullOrWhiteSpace(trimmedParam) ? [] : [.. trimmedParam.Split(' ', StringSplitOptions.RemoveEmptyEntries)],
            EmoteUrl = resolvedEmoteUrl
        };

        try
        {
            string? resultId = gameType.ToLowerInvariant() switch
            {
                "parachute" => await parachuteDropService.TriggerParachuteDropAsync(eventArgs, safeEmoteArg),
                "plinko" => await plinkoDropService.TriggerPlinkoDropAsync(eventArgs, safeEmoteArg),
                "balloon" when balloonAscentService != null => await balloonAscentService.TriggerBalloonAscentAsync(eventArgs, safeEmoteArg),
                "golf" when golfGameService != null => await golfGameService.TriggerGolfShotAsync(eventArgs, ParseOptionalPower(trimmedParam)),
                "curling" when curlingGameService != null => await curlingGameService.TriggerCurlingSlideAsync(eventArgs, ParseOptionalPower(trimmedParam)),
                "racing" when racingGameService != null => await racingGameService.TriggerJoinRaceAsync(eventArgs, safeEmoteArg),
                _ => null
            };

            if (string.IsNullOrWhiteSpace(resultId))
            {
                return new ViewerGameActionResult(false, "Unable to join right now (round may be closed or you've reached the entry limit).");
            }

            return new ViewerGameActionResult(true, "You're in! Watch the stream overlay.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Viewer {User} failed to join {GameType} via web UI", username, gameType);
            return new ViewerGameActionResult(false, "Could not join that round right now.");
        }
    }

    public async Task<ViewerGameActionResult> EnterRaffleAsync(string raffleKey, string username, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return new ViewerGameActionResult(false, "Please log in with Twitch to enter raffles.");
        }

        var result = await raffleRuntimeService.EnterAsync(raffleKey, username);
        if (result.Success)
        {
            return new ViewerGameActionResult(true, $"Entered {result.RaffleName}!");
        }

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

        var eventArgs = new CommandEventArgs
        {
            UserId = userId,
            Name = username,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? username : displayName
        };

        try
        {
            await starshipExpeditionService.JoinCrewAsync(eventArgs, ct);
            return new ViewerGameActionResult(true, "Welcome aboard the Starship crew!");
        }
        catch (InvalidOperationException ex)
        {
            return new ViewerGameActionResult(false, ex.Message);
        }
    }

    public async Task<ViewerGameActionResult> VoteStarshipAsync(string userId, string username, string displayName, string choiceId, bool confirmRisk = false, CancellationToken ct = default)
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames) || starshipExpeditionService == null)
        {
            return new ViewerGameActionResult(false, "Starship Expedition is not currently available.");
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
                return new ViewerGameActionResult(true, "Risky action confirmed!");
            }

            var snapshot = await starshipExpeditionService.VoteAsync(eventArgs, choiceId, ct);
            var pending = snapshot.CurrentEvent?.PendingRiskConfirmations.FirstOrDefault(r =>
                string.Equals(r.UserId, userId, StringComparison.OrdinalIgnoreCase));

            if (pending != null)
            {
                return new ViewerGameActionResult(
                    Success: true,
                    Message: $"Confirm risky choice (up to {pending.MaximumLoss:N0} {pending.PointTypeName} at risk).",
                    RequiresRiskConfirmation: true,
                    MaximumRiskLoss: pending.MaximumLoss,
                    RiskPointTypeName: pending.PointTypeName);
            }

            return new ViewerGameActionResult(true, $"Vote recorded for choice {choiceId}!");
        }
        catch (InvalidOperationException ex)
        {
            return new ViewerGameActionResult(false, ex.Message);
        }
    }

    private async Task<(int UsedEntries, int MaxEntries, bool CanEnter)> GetDropGameEntryStatusAsync(string gameType, string userId, string username)
    {
        return gameType.ToLowerInvariant() switch
        {
            "parachute" => await parachuteDropService.GetUserSessionEntryStatusAsync(userId, username),
            "plinko" => await plinkoDropService.GetUserSessionEntryStatusAsync(userId, username),
            "balloon" when balloonAscentService != null => await balloonAscentService.GetUserSessionEntryStatusAsync(userId, username),
            "golf" when golfGameService != null => await golfGameService.GetUserSessionEntryStatusAsync(userId, username),
            "curling" when curlingGameService != null => await curlingGameService.GetUserSessionEntryStatusAsync(userId, username),
            "racing" when racingGameService != null => await racingGameService.GetUserSessionEntryStatusAsync(userId, username),
            _ => (0, 0, true)
        };
    }

    private static async Task AddIfActiveAsync(
        List<LiveDropGameItem> list,
        DropGameSessionDto? session,
        string gameType,
        string displayName,
        string commandHint,
        bool supportsEmote,
        bool supportsPower,
        string? userId,
        string? username,
        Func<Task<(int UsedEntries, int MaxEntries, bool CanEnter)>> entryStatusFactory,
        Func<Task<string?>>? contextFactory = null)
    {
        if (session is { IsActive: true } && session.RemainingSeconds > 0)
        {
            var (used, max, canEnter) = !string.IsNullOrWhiteSpace(userId) || !string.IsNullOrWhiteSpace(username)
                ? await entryStatusFactory()
                : (0, 1, true);
            var contextSummary = contextFactory != null ? await contextFactory() : null;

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
                contextSummary));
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

    private async Task<string> GetFishingCommandNameAsync() =>
        chatNoiseSettings != null
            ? await chatNoiseSettings.GetFishingChatCommandNameAsync()
            : "fish";

    public async Task<FishingCooldownStatus> GetEffectiveFishingCooldownStatusAsync(string userId, string? username)
    {
        var splitStatus = await fishingCooldownService.GetStatusAsync(userId);
        if (splitStatus.ActiveCooldownSeconds > 0 || string.IsNullOrWhiteSpace(username))
        {
            return splitStatus;
        }

        var commandName = await GetFishingCommandNameAsync();
        var cmdRemaining = await GetCommandCooldownRemainingSecondsAsync(username, commandName);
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
        catch
        {
            return 0;
        }
    }

    private async Task<(int AppliedMaxSeconds, bool AppliedUser, bool AppliedGlobal)> ApplyActionCommandCooldownAsync(string username, string commandName)
    {
        if (scopeFactory == null)
        {
            return (0, false, false);
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var actionCommandService = scope.ServiceProvider.GetService<IActionCommandService>();
            if (actionCommandService == null)
            {
                return (0, false, false);
            }

            var actionCommand = await actionCommandService.GetByCommandNameAsync(commandName);
            if (actionCommand == null)
            {
                return (0, false, false);
            }

            var appliedMax = 0;
            var appliedUser = false;
            var appliedGlobal = false;
            if (actionCommand.GlobalCooldown > 0)
            {
                var globalCd = CooldownHelper.CalculateCooldown(actionCommand.GlobalCooldown, actionCommand.GlobalCooldownMax);
                await commandHandler.AddGlobalCooldown(actionCommand.CommandName, globalCd);
                appliedMax = Math.Max(appliedMax, globalCd);
                appliedGlobal = true;
            }

            if (actionCommand.UserCooldown > 0)
            {
                var userCd = CooldownHelper.CalculateCooldown(actionCommand.UserCooldown, actionCommand.UserCooldownMax);
                await commandHandler.AddCoolDown(username, actionCommand.CommandName, userCd);
                appliedMax = Math.Max(appliedMax, userCd);
                appliedUser = true;
            }

            return (appliedMax, appliedUser, appliedGlobal);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not apply ActionCommand cooldown for '{CommandName}'", commandName);
            return (0, false, false);
        }
    }

    private static double? ParseOptionalPower(string input)
    {
        if (double.TryParse(input, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var power))
        {
            return Math.Clamp(power, 1, 100);
        }

        return null;
    }
}
