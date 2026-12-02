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
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Database.Bot.Models.Fishing;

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
    bool SupportsPowerInput);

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
    LiveStarshipSnapshot? Starship);

public sealed record ViewerGameActionResult(bool Success, string Message, bool RequiresRiskConfirmation = false, long? MaximumRiskLoss = null, string? RiskPointTypeName = null);

public interface IViewerGameActionService
{
    bool HasAnyInteractiveGameFeatureEnabled();
    Task<LiveGamesSnapshot> GetLiveGamesSnapshotAsync(string? userId, string? username, CancellationToken ct = default);
    Task<ViewerFishingCastResult> CastFishingLineAsync(string userId, string username, string displayName, CancellationToken ct = default);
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
    IStarshipExpeditionService? starshipExpeditionService = null) : IViewerGameActionService
{
    public bool HasAnyInteractiveGameFeatureEnabled() =>
        featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing) ||
        featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames);

    public async Task<LiveGamesSnapshot> GetLiveGamesSnapshotAsync(string? userId, string? username, CancellationToken ct = default)
    {
        var fishingEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing);
        if (fishingEnabled)
        {
            var fishSettings = await fishingService.GetSettings();
            fishingEnabled = fishSettings?.Enabled == true;
        }

        var dropGamesEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames);

        FishingCooldownStatus? fishingCooldown = null;
        if (fishingEnabled && !string.IsNullOrWhiteSpace(userId))
        {
            fishingCooldown = await fishingCooldownService.GetStatusAsync(userId);
        }

        var activeDropGames = new List<LiveDropGameItem>();
        if (dropGamesEnabled)
        {
            AddIfActive(activeDropGames, parachuteDropService.GetCurrentSession(), "parachute", "Parachute Drop", "!drop", supportsEmote: true, supportsPower: false);
            AddIfActive(activeDropGames, plinkoDropService.GetCurrentSession(), "plinko", "Plinko", "!plinko", supportsEmote: true, supportsPower: false);
            AddIfActive(activeDropGames, balloonAscentService?.GetCurrentSession(), "balloon", "Balloon Ascent", "!balloon", supportsEmote: true, supportsPower: false);
            AddIfActive(activeDropGames, golfGameService?.GetCurrentSession(), "golf", "Golf Chip & Putt", "!golf", supportsEmote: false, supportsPower: true);
            AddIfActive(activeDropGames, curlingGameService?.GetCurrentSession(), "curling", "Curling", "!curl", supportsEmote: false, supportsPower: true);
            AddIfActive(activeDropGames, racingGameService?.GetCurrentSession(), "racing", "Racing Lobby", "!grid", supportsEmote: true, supportsPower: false);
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
            Starship: starship);
    }

    public async Task<ViewerFishingCastResult> CastFishingLineAsync(string userId, string username, string displayName, CancellationToken ct = default)
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing))
        {
            return new ViewerFishingCastResult(false, false, 0, 0, "Fishing is currently disabled.");
        }

        var settings = await fishingService.GetSettings();
        if (settings?.Enabled != true)
        {
            return new ViewerFishingCastResult(false, false, 0, 0, "Fishing is currently disabled.");
        }

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(username))
        {
            return new ViewerFishingCastResult(false, false, 0, 0, "Please log in with Twitch to cast your line.");
        }

        // Enforce shared fishing cooldown split (keyed by Twitch userId)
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

        // Fallback: if split cooldowns are both 0, still honor the !fish chat command cooldown so users can't double-dip
        if (cdStatus.ActiveCooldownSeconds == 0 && !await commandHandler.IsCoolDownExpired(username, "fish"))
        {
            return new ViewerFishingCastResult(
                Success: false,
                OnCooldown: true,
                RemainingCooldownSeconds: 10,
                NextCooldownSeconds: 0,
                Message: "Fishing is currently on cooldown.");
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
                    RemainingCooldownSeconds: cdStatus.ActiveCooldownSeconds,
                    NextCooldownSeconds: cdStatus.ActiveCooldownSeconds,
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
                RemainingCooldownSeconds: cdStatus.ActiveCooldownSeconds,
                NextCooldownSeconds: cdStatus.ActiveCooldownSeconds,
                Message: accidentMsg,
                IsAccident: true);
        }
        catch (Exception ex)
        {
            fishingCooldownService.ClearUserCooldown(userId);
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

        var trimmedParam = inputParam?.Trim() ?? string.Empty;
        var eventArgs = new CommandEventArgs
        {
            UserId = userId,
            Name = username,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? username : displayName,
            Arg = trimmedParam,
            Args = string.IsNullOrWhiteSpace(trimmedParam) ? [] : [.. trimmedParam.Split(' ', StringSplitOptions.RemoveEmptyEntries)]
        };

        try
        {
            string? resultId = gameType.ToLowerInvariant() switch
            {
                "parachute" => await parachuteDropService.TriggerParachuteDropAsync(eventArgs, string.IsNullOrWhiteSpace(trimmedParam) ? null : trimmedParam),
                "plinko" => await plinkoDropService.TriggerPlinkoDropAsync(eventArgs, string.IsNullOrWhiteSpace(trimmedParam) ? null : trimmedParam),
                "balloon" when balloonAscentService != null => await balloonAscentService.TriggerBalloonAscentAsync(eventArgs, string.IsNullOrWhiteSpace(trimmedParam) ? null : trimmedParam),
                "golf" when golfGameService != null => await golfGameService.TriggerGolfShotAsync(eventArgs, ParseOptionalPower(trimmedParam)),
                "curling" when curlingGameService != null => await curlingGameService.TriggerCurlingSlideAsync(eventArgs, ParseOptionalPower(trimmedParam)),
                "racing" when racingGameService != null => await racingGameService.TriggerJoinRaceAsync(eventArgs, string.IsNullOrWhiteSpace(trimmedParam) ? null : trimmedParam),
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

    private static void AddIfActive(
        List<LiveDropGameItem> list,
        DropGameSessionDto? session,
        string gameType,
        string displayName,
        string commandHint,
        bool supportsEmote,
        bool supportsPower)
    {
        if (session is { IsActive: true } && session.RemainingSeconds > 0)
        {
            list.Add(new LiveDropGameItem(
                gameType,
                displayName,
                commandHint,
                session.RemainingSeconds,
                session.TotalDrops,
                supportsEmote,
                supportsPower));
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
