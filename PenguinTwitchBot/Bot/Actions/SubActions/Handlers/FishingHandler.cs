using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Services;
using System.Collections.Concurrent;
using System.Text.Json;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class FishingHandler : SubActionHandlerBase<FishingType>
    {
        private readonly ILogger<FishingHandler> _logger;
        private readonly IFishingService _fishingService;
        private readonly IFishingGameplayService _fishingGameplayService;
        private readonly IWebSocketMessenger _webSocketMessenger;
        private readonly IServiceScopeFactory _serviceScopeFactory;
        private readonly IFishingAudioResolver? _audioResolver;
        private readonly IFishingOverlayAckService? _overlayAckService;
        private readonly IFishingOverlayDisplaySettingsService? _overlayDisplaySettingsService;
        private readonly IFishingCooldownService? _fishingCooldownService;
        private readonly IChatNoiseSettingsService? _chatNoiseSettingsService;
        private readonly IServiceBackbone? _serviceBackbone;
        private readonly IFishingGoalService? _goalService;
        private readonly IFishingChannelGoalService? _channelGoalService;
        public const string FishingTournamentCatchTriggerName = "FishingTournament.EligibleCatch";
        public const string FishCatchTriggerName = "Fishing.FishCaught";
        public const string FishingItemBrokenTriggerName = "Fishing.ItemBroken";
        public const string FishingAccidentTriggerName = "Fishing.Accident";
        public const string CooldownAlreadyAcquiredKey = "__FishingCooldownAlreadyAcquired";

        public override SubActionTypes SupportedType => SubActionTypes.Fishing;

        public FishingHandler(
            ILogger<FishingHandler> logger,
            IFishingService fishingService,
            IFishingGameplayService fishingGameplayService,
            IWebSocketMessenger webSocketMessenger,
            IServiceScopeFactory serviceScopeFactory,
            IFishingAudioResolver? audioResolver = null,
            IFishingOverlayAckService? overlayAckService = null,
            IFishingOverlayDisplaySettingsService? overlayDisplaySettingsService = null,
            IFishingCooldownService? fishingCooldownService = null,
            IChatNoiseSettingsService? chatNoiseSettingsService = null,
            IServiceBackbone? serviceBackbone = null,
            IFishingGoalService? goalService = null,
            IFishingChannelGoalService? channelGoalService = null)
        {
            _logger = logger;
            _fishingService = fishingService;
            _fishingGameplayService = fishingGameplayService;
            _webSocketMessenger = webSocketMessenger;
            _serviceScopeFactory = serviceScopeFactory;
            _audioResolver = audioResolver;
            _overlayAckService = overlayAckService;
            _overlayDisplaySettingsService = overlayDisplaySettingsService;
            _fishingCooldownService = fishingCooldownService;
            _chatNoiseSettingsService = chatNoiseSettingsService;
            _serviceBackbone = serviceBackbone;
            _goalService = goalService;
            _channelGoalService = channelGoalService;
        }

        protected override async Task<SubActionResult> ExecuteTypedAsync(FishingType fishingAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var settings = await _fishingService.GetSettings();
            if (settings?.Enabled != true)
            {
                _logger.LogWarning("Fishing is currently disabled");
                return SubActionResult.Completed();
            }

            if (_overlayDisplaySettingsService != null && _overlayDisplaySettingsService.GetCached() == null)
            {
                await _overlayDisplaySettingsService.GetAsync();
            }

            if (!variables.TryGetValue("user", out var username) || string.IsNullOrEmpty(username))
            {
                return SubActionResult.Failure(fishingAction, "User variable is required for fishing");
            }

            var login = variables.TryGetValue("name", out var nameValue) && !string.IsNullOrWhiteSpace(nameValue) ? nameValue
                : variables.TryGetValue("Name", out nameValue) && !string.IsNullOrWhiteSpace(nameValue) ? nameValue
                : username;

            if (!variables.TryGetValue("userid", out var userId) || string.IsNullOrEmpty(userId))
            {
                return SubActionResult.Failure(fishingAction, "UserId variable is required for fishing");
            }

            var attemptsText = VariableReplacer.ReplaceVariables(fishingAction.Text, variables)?.Trim();
            var attempts = Math.Clamp(fishingAction.Attempts, 1, 15);

            if (!string.IsNullOrWhiteSpace(attemptsText) &&
                int.TryParse(attemptsText, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var parsedAttempts))
            {
                attempts = Math.Clamp(parsedAttempts, 1, 15);
            }

            // Enforce shared normal/tournament fishing cooldown on single-attempt chat casts
            // (Channel Point redemptions and multi-attempt casts always bypass chat cooldown).
            var isChannelPointRedemption =
                variables.ContainsKey("RewardTitle") ||
                variables.ContainsKey("reward_title") ||
                variables.ContainsKey("RedemptionId") ||
                variables.ContainsKey("redemption_id");

            if (settings.OnlineOnly && !isChannelPointRedemption && _serviceBackbone?.IsOnline == false)
            {
                return SubActionResult.Break("Fishing is only available while the stream is live.");
            }

            var cooldownAlreadyAcquired =
                variables.TryGetValue(CooldownAlreadyAcquiredKey, out var acquiredFlag) &&
                string.Equals(acquiredFlag, "true", StringComparison.OrdinalIgnoreCase);

            if (!cooldownAlreadyAcquired && _fishingCooldownService != null && attempts == 1 && !isChannelPointRedemption)
            {
                var cooldownStatus = await _fishingCooldownService.TryAcquireCastAsync(userId);
                if (cooldownStatus.IsOnCooldown)
                {
                    if (settings.AnnounceCooldownInChat &&
                        _serviceBackbone != null &&
                        (_chatNoiseSettingsService == null || !await _chatNoiseSettingsService.GetSuppressCooldownChatMessagesAsync()))
                    {
                        var displayName = variables.TryGetValue("displayname", out var dn) && !string.IsNullOrWhiteSpace(dn) ? dn : username;
                        var cmdName = variables.TryGetValue(ActionExecutionVariableKeys.CooldownCommandName, out var cn) && !string.IsNullOrWhiteSpace(cn)
                            ? cn.TrimStart('!')
                            : "fish";
                        await _serviceBackbone.SendChatMessage(displayName, $"!{cmdName} is still on cooldown ({cooldownStatus.RemainingSeconds}s remaining).");
                    }

                    return SubActionResult.Break($"Fishing is on cooldown ({cooldownStatus.RemainingSeconds}s remaining).");
                }
            }

            var totalGold = 0;
            var totalWeight = 0.0;
            var catchCount = 0;
            var extraCatchCount = 0;
            var accidentCount = 0;
            FishCatch? bestCatch = null;
            var summaryParts = new List<string>();
            var aggregatePoints = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

            var anyAttemptUsedOverlay = false;
            var overlayTimedOut = false;

            for (int i = 0; i < attempts; i++)
            {
                var useRegisteredOverlay = !overlayTimedOut
                    && _overlayAckService != null
                    && _overlayAckService.HasActiveRegisteredOverlay()
                    && await HasConnectedFishingOverlayAsync();

                if (useRegisteredOverlay)
                {
                    anyAttemptUsedOverlay = true;
                }

                var attemptRevealId = useRegisteredOverlay ? Guid.CreateVersion7() : Guid.Empty;
                if (attemptRevealId != Guid.Empty)
                {
                    _overlayAckService!.Register(attemptRevealId);
                }

                FishingAttemptResult? attemptResult = null;
                var pendingDeferred = new List<FishingAttemptResult>();

                try
                {
                    attemptResult = useRegisteredOverlay
                        ? await _fishingGameplayService.PerformFishingAttempt(userId, login, deferRewards: true)
                        : await _fishingGameplayService.PerformFishingAttempt(userId, login);

                    if (useRegisteredOverlay && attemptResult.Outcome == FishingAttemptOutcome.CaughtFish)
                    {
                        if (attemptResult.FishCatch != null) pendingDeferred.Add(attemptResult);
                        if (attemptResult.ExtraCatch?.FishCatch != null) pendingDeferred.Add(attemptResult.ExtraCatch);
                    }

                    if (attemptResult.Outcome != FishingAttemptOutcome.CaughtFish)
                    {
                        accidentCount++;
                        var (failText, isRodSnap, isLineSnap, isReelJam, isTackleBoxLost, isNetBreak, logItem) = attemptResult.Outcome switch
                        {
                            FishingAttemptOutcome.RodSnapped => ("ROD SNAPPED", true, false, false, false, false, "rod"),
                            FishingAttemptOutcome.ReelJammed => ("REEL JAMMED", false, false, true, false, false, "reel"),
                            FishingAttemptOutcome.TackleBoxLost => ("TACKLE BOX LOST", false, false, false, true, false, "tackle box"),
                            FishingAttemptOutcome.NetBroken => ("NET BROKEN", false, false, false, false, true, "net"),
                            _ => ("LINE SNAPPED", false, true, false, false, false, "line")
                        };

                        var lostItemNames = attemptResult.SnapEvent?.LostItemsJson != null
                            ? DeserializeLostItemNames(attemptResult.SnapEvent.LostItemsJson)
                            : string.Empty;

                        var audio = _audioResolver?.ResolveForCatch(settings, FishRarity.Common, null);

                        var snappedMessage = new
                        {
                            fishing = new
                            {
                                username = username,
                                fishName = failText,
                                rarity = "Accident",
                                stars = 0,
                                weight = 0.0,
                                gold = 0,
                                imageFileName = "",
                                lineSnapped = isLineSnap,
                                rodSnapped = isRodSnap,
                                reelJammed = isReelJam,
                                tackleBoxLost = isTackleBoxLost,
                                netBroken = isNetBreak,
                                isAccident = true,
                                accidentReason = failText,
                                lostItems = lostItemNames,
                                totalGoldLost = attemptResult.SnapEvent?.TotalGoldLost ?? 0,
                                batchIndex = i + 1,
                                batchTotal = attempts,
                                revealId = attemptRevealId != Guid.Empty ? attemptRevealId.ToString() : "",
                                enableCastAnimation = settings.EnableCastAnimation,
                                castAnimationMs = settings.CastAnimationMs,
                                soundEnabled = audio?.SoundEnabled ?? settings.SoundEnabled,
                                soundVolume = audio?.SoundVolume ?? settings.SoundVolume,
                                castSoundUrl = audio?.CastSoundUrl ?? FishingAudioResolver.DefaultCastSoundUrl,
                                castSoundVolume = audio?.CastSoundVolume ?? audio?.SoundVolume ?? settings.SoundVolume,
                                biteSoundUrl = audio?.BiteSoundUrl ?? FishingAudioResolver.DefaultBiteSoundUrl,
                                biteSoundVolume = audio?.BiteSoundVolume ?? audio?.SoundVolume ?? settings.SoundVolume,
                                catchSoundUrl = audio?.AccidentSoundUrl ?? FishingAudioResolver.DefaultAccidentSoundUrl,
                                catchSoundVolume = audio?.AccidentSoundVolume ?? audio?.SoundVolume ?? settings.SoundVolume,
                                accidentSoundUrl = audio?.AccidentSoundUrl ?? FishingAudioResolver.DefaultAccidentSoundUrl,
                                accidentSoundVolume = audio?.AccidentSoundVolume ?? audio?.SoundVolume ?? settings.SoundVolume,
                                duration = settings.DisplayDurationMs
                            }
                        };

                        await _webSocketMessenger.AddToQueue(WsTopics.Fishing, JsonSerializer.Serialize(snappedMessage));

                        if (attemptRevealId != Guid.Empty)
                        {
                            var revealed = await WaitForAttemptRevealAsync(attemptRevealId, context);
                            if (!revealed)
                            {
                                overlayTimedOut = true;
                                _overlayAckService?.ClearRegisteredOverlay();
                            }
                        }

                        _logger.LogInformation("User {Username} had an accident ({Accident}) and caught nothing", username, logItem);
                        variables["fish_type"] = failText;
                        variables["fish_type_id"] = "0";
                        variables["fish_rarity"] = "Accident";
                        variables["fish_stars"] = "0";
                        variables["fish_person_user_id"] = string.Empty;
                        variables["fish_person_role"] = string.Empty;
                        variables["fish_weight"] = "0";
                        variables["fish_gold"] = "0";
                        variables["fish_points_awarded"] = string.Empty;
                        variables["fish_is_new_species"] = "false";
                        variables["fish_is_pb"] = "false";
                        variables["fish_is_server_record"] = "false";
                        variables["fish_is_extra_catch"] = "false";
                        variables["fish_eaten_name"] = string.Empty;
                        variables["fish_eaten_rarity"] = string.Empty;
                        summaryParts.Add(failText);

                        var accidentVariables = new ConcurrentDictionary<string, string>(variables);
                        accidentVariables["accident_type"] = attemptResult.Outcome.ToString();
                        accidentVariables["accident_name"] = failText;
                        accidentVariables["accident_reason"] = failText;
                        accidentVariables["accident_items_lost"] = lostItemNames;
                        accidentVariables["accident_gear"] = attemptResult.SnapEvent?.SnapType ?? string.Empty;
                        accidentVariables["accident_gold_lost"] = (attemptResult.SnapEvent?.TotalGoldLost ?? 0).ToString();
                        await TriggerFishingAccidentActionsAsync(accidentVariables, attemptResult.Outcome);

                        continue;
                    }

                    var fishCatch = attemptResult.FishCatch;
                    if (fishCatch == null)
                    {
                        throw new InvalidOperationException("Fishing attempt completed without catch data.");
                    }

                    async Task RevealCatchAsync(FishingAttemptResult catchResult, Guid revealId)
                    {
                        var fishCatch = catchResult.FishCatch!;
                        catchCount++;
                        if (catchResult.IsExtraCatch) extraCatchCount++;
                        totalGold += fishCatch.GoldEarned;
                        totalWeight += fishCatch.Weight;
                        if (bestCatch == null || fishCatch.GoldEarned > bestCatch.GoldEarned)
                        {
                            bestCatch = fishCatch;
                        }

                        var completedGoals = _goalService == null ? [] : await _goalService.CompleteGoalsAsync(userId, login);
                        var rarity = fishCatch.FishType?.Rarity ?? FishRarity.Common;
                        var audioUrls = _audioResolver is FishingAudioResolver concreteAudioResolver
                            ? concreteAudioResolver.ResolveForCatch(settings, rarity, fishCatch.FishType?.ImageFileName, fishCatch.FishType?.Name)
                            : _audioResolver?.ResolveForCatch(settings, rarity, fishCatch.FishType?.ImageFileName);

                        var pointRewardsPayload = catchResult.PointRewardsAwarded.Select(r => new
                        {
                            pointTypeName = r.PointTypeName,
                            amount = r.Amount,
                            formatted = $"+{FishingFormatHelper.FormatCompactNumber(r.Amount)} {r.PointTypeName}"
                        }).ToList();

                        var message = new
                        {
                            fishing = new
                            {
                                username = username,
                                fishName = fishCatch.FishType?.Name ?? "Unknown",
                                rarity = rarity.ToString(),
                                stars = fishCatch.Stars,
                                weight = fishCatch.Weight,
                                gold = fishCatch.GoldEarned,
                                imageFileName = fishCatch.FishType?.ImageFileName ?? "",
                                isNewSpecies = catchResult.IsNewSpecies,
                                isPersonalBest = catchResult.IsPersonalBest,
                                previousBestWeight = catchResult.PreviousBestWeight,
                                isServerRecord = catchResult.IsServerRecord,
                                isExtraCatch = catchResult.IsExtraCatch,
                                eatenFishName = catchResult.EatenFish?.Name ?? "",
                                eatenFishImageFileName = catchResult.EatenFish?.ImageFileName ?? "",
                                eatenFishRarity = catchResult.EatenFish?.Rarity.ToString() ?? "",
                                isFrenzyBonus = catchResult.IsFrenzyBonus,
                                frenzyName = catchResult.ActiveFrenzyName ?? "",
                                triggeredBoosts = catchResult.TriggeredBoosts.Select(b => new
                                {
                                    itemName = b.ItemName,
                                    reason = b.Reason,
                                    remainingUses = b.RemainingUses,
                                    maxUses = b.MaxUses
                                }).ToList(),
                                tournamentMatches = catchResult.MatchedTournaments.Select(t => new
                                {
                                    tournamentName = t.TournamentName,
                                    rank = t.NewRank,
                                    isLeader = t.IsLeader,
                                    tookLead = t.TookLead
                                }).ToList(),
                                completedGoals = completedGoals.Select(g => g.Name).ToList(),
                                pointRewards = pointRewardsPayload,
                                brokenItems = catchResult.BrokenItems.Select(b => b.ItemName).ToList(),
                                batchIndex = i + 1,
                                batchTotal = attempts,
                                revealId = revealId != Guid.Empty ? revealId.ToString() : "",
                                enableCastAnimation = settings.EnableCastAnimation,
                                castAnimationMs = settings.CastAnimationMs,
                                soundEnabled = audioUrls?.SoundEnabled ?? settings.SoundEnabled,
                                soundVolume = audioUrls?.SoundVolume ?? settings.SoundVolume,
                                castSoundUrl = audioUrls?.CastSoundUrl ?? FishingAudioResolver.DefaultCastSoundUrl,
                                castSoundVolume = audioUrls?.CastSoundVolume ?? audioUrls?.SoundVolume ?? settings.SoundVolume,
                                biteSoundUrl = audioUrls?.BiteSoundUrl ?? FishingAudioResolver.DefaultBiteSoundUrl,
                                biteSoundVolume = audioUrls?.BiteSoundVolume ?? audioUrls?.SoundVolume ?? settings.SoundVolume,
                                catchSoundUrl = audioUrls?.CatchSoundUrl ?? FishingAudioResolver.DefaultCatchCommonSoundUrl,
                                catchSoundVolume = audioUrls?.CatchSoundVolume ?? audioUrls?.SoundVolume ?? settings.SoundVolume,
                                accidentSoundUrl = audioUrls?.AccidentSoundUrl ?? FishingAudioResolver.DefaultAccidentSoundUrl,
                                accidentSoundVolume = audioUrls?.AccidentSoundVolume ?? audioUrls?.SoundVolume ?? settings.SoundVolume,
                                duration = settings.DisplayDurationMs
                            }
                        };

                        await _webSocketMessenger.AddToQueue(WsTopics.Fishing, JsonSerializer.Serialize(message));

                        // Wait for the FIRST authenticated overlay with the valid secure key to display this fish
                        // BEFORE crediting gold/points or firing any specific-fish / any-catch / tournament triggers.
                        if (revealId != Guid.Empty)
                        {
                            var revealed = await WaitForAttemptRevealAsync(revealId, context);
                            if (!revealed)
                            {
                                overlayTimedOut = true;
                                _overlayAckService?.ClearRegisteredOverlay();
                            }
                        }

                        var awardedPoints = useRegisteredOverlay
                            ? await _fishingGameplayService.AwardDeferredCatchRewardsAsync(fishCatch.Id, userId, login, fishCatch.GoldEarned, catchResult.PointRewardsAwarded)
                            : catchResult.PointRewardsAwarded;
                        pendingDeferred.Remove(catchResult);

                        foreach (var r in awardedPoints)
                        {
                            aggregatePoints[r.PointTypeName] = aggregatePoints.GetValueOrDefault(r.PointTypeName) + r.Amount;
                        }

                        _logger.LogInformation("User {Username} caught a {Stars} star {FishName} weighing {Weight}kg for {Gold} gold",
                            username, fishCatch.Stars, fishCatch.FishType?.Name, fishCatch.Weight, fishCatch.GoldEarned);
                        variables["fish_type"] = fishCatch.FishType?.Name ?? "Unknown";
                        variables["fish_type_id"] = fishCatch.FishTypeId.ToString();
                        variables["fish_rarity"] = rarity.ToString();
                        variables["fish_stars"] = fishCatch.Stars.ToString();
                        variables["fish_person_user_id"] = fishCatch.FishType?.PersonUserId ?? string.Empty;
                        variables["fish_person_role"] = fishCatch.FishType?.PersonRole ?? string.Empty;
                        variables["fish_weight"] = fishCatch.Weight.ToString();
                        variables["fish_gold"] = fishCatch.GoldEarned.ToString();
                        variables["fish_is_new_species"] = catchResult.IsNewSpecies ? "true" : "false";
                        variables["fish_is_pb"] = catchResult.IsPersonalBest ? "true" : "false";
                        variables["fish_is_server_record"] = catchResult.IsServerRecord ? "true" : "false";
                        variables["fish_is_extra_catch"] = catchResult.IsExtraCatch ? "true" : "false";
                        variables["fish_eaten_name"] = catchResult.EatenFish?.Name ?? string.Empty;
                        variables["fish_eaten_rarity"] = catchResult.EatenFish?.Rarity.ToString() ?? string.Empty;
                        variables["fish_points_awarded"] = string.Join(", ", awardedPoints.Select(p => $"+{FishingFormatHelper.FormatCompactNumber(p.Amount)} {p.PointTypeName}"));
                        summaryParts.Add(catchResult.EatenFish == null
                            ? $"{fishCatch.Stars}★ {fishCatch.FishType?.Name} ({fishCatch.GoldEarned}g)"
                            : $"{fishCatch.Stars}★ {fishCatch.FishType?.Name} ({fishCatch.GoldEarned}g, ate a {catchResult.EatenFish.Name})");

                        var fishCategoryNames = fishCatch.FishType?.Categories?.Select(c => c.Category).ToList() ?? [];
                        variables["fish_categories"] = string.Join(", ", fishCategoryNames);
                        var catchTimeTournamentIds = catchResult.MatchedTournaments.Select(t => t.TournamentId).ToHashSet();
                        await TriggerFishingTournamentCatchActionsAsync(variables, fishCatch.FishTypeId, fishCategoryNames, catchTimeTournamentIds);
                        await TriggerFishCatchActionsAsync(variables, fishCatch, fishCategoryNames);

                        foreach (var goal in completedGoals)
                        {
                            await _goalService!.TriggerCompletedAsync(userId, login, username, goal);
                        }
                        if (_channelGoalService != null)
                        {
                            await _channelGoalService.OnCatchAsync(userId, login, username);
                        }

                        if (catchResult.BrokenItems.Count > 0)
                        {
                            await TriggerFishingItemBrokenActionsAsync(variables, catchResult.BrokenItems);
                        }
                    }

                    await RevealCatchAsync(attemptResult, attemptRevealId);

                    if (attemptResult.ExtraCatch is { FishCatch: not null } extraCatch)
                    {
                        var extraRevealId = useRegisteredOverlay && !overlayTimedOut ? Guid.CreateVersion7() : Guid.Empty;
                        if (extraRevealId != Guid.Empty) _overlayAckService!.Register(extraRevealId);
                        try
                        {
                            await RevealCatchAsync(extraCatch, extraRevealId);
                        }
                        finally
                        {
                            if (extraRevealId != Guid.Empty) _overlayAckService!.Unregister(extraRevealId);
                        }
                    }
                }
                catch (Exception ex)
                {
                    // Delivery-failure fallback: if a catch was already persisted with deferred rewards,
                    // settle those rewards idempotently so the player never loses earned gold/points.
                    foreach (var pending in pendingDeferred)
                    {
                        try
                        {
                            await _fishingGameplayService.AwardDeferredCatchRewardsAsync(
                                pending.FishCatch!.Id,
                                userId,
                                login,
                                pending.FishCatch.GoldEarned,
                                pending.PointRewardsAwarded);
                        }
                        catch (Exception rewardEx)
                        {
                            _logger.LogError(rewardEx, "Failed fallback settlement of deferred rewards for catch {CatchId}", pending.FishCatch!.Id);
                        }
                    }

                    _logger.LogError(ex, "Error performing fishing attempt for user {Username}", username);
                    return SubActionResult.Failure(fishingAction, $"Failed to perform fishing attempt: {ex.Message}");
                }
                finally
                {
                    if (attemptRevealId != Guid.Empty)
                    {
                        _overlayAckService!.Unregister(attemptRevealId);
                    }
                }
            }

            // Populate aggregate summary variables for multi-cast (and single-cast) recipes
            variables["fish_total_gold"] = totalGold.ToString();
            variables["fish_total_weight"] = Math.Round(totalWeight, 2).ToString("0.##");
            variables["fish_catch_count"] = catchCount.ToString();
            variables["fish_extra_catch_count"] = extraCatchCount.ToString();
            variables["fish_accident_count"] = accidentCount.ToString();
            variables["fish_best_name"] = bestCatch?.FishType?.Name ?? string.Empty;
            variables["fish_best_rarity"] = bestCatch?.FishType?.Rarity.ToString() ?? string.Empty;
            variables["fish_best_stars"] = (bestCatch?.Stars ?? 0).ToString();
            variables["fish_best_gold"] = (bestCatch?.GoldEarned ?? 0).ToString();
            variables["fish_summary"] = string.Join(", ", summaryParts);
            variables["fish_total_points_awarded"] = string.Join(", ", aggregatePoints.Select(kvp => $"+{FishingFormatHelper.FormatCompactNumber(kvp.Value)} {kvp.Key}"));

            // Fallback delay only when no registered overlay handled reveal sync and WaitForReveal is enabled
            if (!anyAttemptUsedOverlay && fishingAction.WaitForReveal && settings.EnableCastAnimation)
            {
                var delay = TimeSpan.FromMilliseconds(Math.Clamp(settings.CastAnimationMs, 300, 5000));
                context?.BeginIntentionalDelay(delay);
                var waitSw = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    await Task.Delay(delay);
                }
                finally
                {
                    waitSw.Stop();
                    context?.AddCompletedIntentionalDelay(waitSw.Elapsed);
                    context?.EndIntentionalDelay();
                }
            }
            return SubActionResult.Completed();
        }

        private async Task<bool> WaitForAttemptRevealAsync(Guid revealId, ActionExecutionContext? context)
        {
            if (_overlayAckService == null || revealId == Guid.Empty) return false;
            var maxWait = TimeSpan.FromSeconds(120);
            context?.BeginIntentionalDelay(maxWait);
            var waitSw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var revealed = await _overlayAckService.WaitForRevealAsync(revealId, maxWait);
                if (!revealed)
                {
                    _logger.LogWarning("Timed out waiting for registered fishing overlay to confirm reveal {RevealId}", revealId);
                }
                return revealed;
            }
            finally
            {
                waitSw.Stop();
                context?.AddCompletedIntentionalDelay(waitSw.Elapsed);
                context?.EndIntentionalDelay();
            }
        }

        private async Task<bool> HasConnectedFishingOverlayAsync()
        {
            try
            {
                var status = await _webSocketMessenger.GetStatusAsync();
                return status?.Connections?.Any(c =>
                    c.State == System.Net.WebSockets.WebSocketState.Open &&
                    c.Topics.Any(t => string.Equals(t, WsTopics.Fishing, StringComparison.OrdinalIgnoreCase))) == true;
            }
            catch
            {
                return false;
            }
        }

        private async Task TriggerFishingTournamentCatchActionsAsync(
            ConcurrentDictionary<string, string> variables,
            Guid fishTypeId,
            IEnumerable<string> fishCategoryNames,
            IReadOnlyCollection<Guid>? catchTimeTournamentIds = null)
        {
            try
            {
                await using var scope = _serviceScopeFactory.CreateAsyncScope();
                var actionManagement = scope.ServiceProvider.GetRequiredService<IActionManagementService>();
                var actionService = scope.ServiceProvider.GetRequiredService<IAction>();

                var actions = await actionManagement.GetActionsByTriggerTypeAndNameEnabledAsync(
                    TriggerTypes.FishingTournamentCatch,
                    FishingTournamentCatchTriggerName);

                if (actions.Count == 0)
                {
                    return;
                }

                var tournaments = await _fishingService.GetCurrentFishingTournaments();
                var matchingTournaments = tournaments
                    .Where(tournament => tournament.Enabled && tournament.Status == FishingTournamentStatus.Active)
                    .Where(tournament => FishingCalculations.IsFishEligible(tournament, fishTypeId, fishCategoryNames))
                    .ToList();

                // Preserve catch-time tournament eligibility if a tournament ended while waiting for the overlay reveal
                if (catchTimeTournamentIds != null && catchTimeTournamentIds.Count > 0)
                {
                    var existingIds = matchingTournaments.Select(t => t.Id).ToHashSet();
                    foreach (var tournamentId in catchTimeTournamentIds)
                    {
                        if (existingIds.Contains(tournamentId)) continue;
                        var endedTournament = await _fishingService.GetFishingTournamentById(tournamentId);
                        if (endedTournament != null)
                        {
                            matchingTournaments.Add(endedTournament);
                            existingIds.Add(tournamentId);
                        }
                    }
                }

                matchingTournaments = matchingTournaments
                    .OrderBy(tournament => tournament.StartsAtUtc)
                    .ThenBy(tournament => tournament.Name)
                    .ToList();

                var userId = GetCurrentUserId(variables);

                foreach (var action in actions)
                {
                    var triggers = action.Triggers
                        .Where(trigger => trigger.Type == TriggerTypes.FishingTournamentCatch && trigger.Enabled && trigger.Name == FishingTournamentCatchTriggerName)
                        .ToList();

                    if (triggers.Count == 0)
                    {
                        continue;
                    }

                    bool shouldExecute = false;
                    List<(FishingTournament Tournament, int Rank, int MaxPlace)>? qualifyingMatches = null;

                    foreach (var trigger in triggers)
                    {
                        var config = DeserializeFishingTournamentCatchConfiguration(trigger.Configuration);

                        if (config.RequireEligibleTournamentFish && matchingTournaments.Count == 0)
                        {
                            continue;
                        }

                        qualifyingMatches = await GetQualifyingMatchesAsync(matchingTournaments, userId, config.QualifyingPlacementOverride);
                        if (config.RequireQualifyingPosition && !qualifyingMatches.Any(m => m.MaxPlace > 0 && m.Rank <= m.MaxPlace))
                        {
                            continue;
                        }

                        shouldExecute = true;
                        break;
                    }

                    if (!shouldExecute)
                    {
                        continue;
                    }

                    var actionVariables = new ConcurrentDictionary<string, string>(variables);
                    PopulateTournamentVariables(actionVariables, matchingTournaments, qualifyingMatches ?? []);
                    await actionService.EnqueueAction(actionVariables, action);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error triggering fishing tournament catch actions");
            }
        }

        private static FishingTournamentCatchTriggerConfiguration DeserializeFishingTournamentCatchConfiguration(string configuration)
        {
            if (string.IsNullOrWhiteSpace(configuration))
            {
                return new FishingTournamentCatchTriggerConfiguration();
            }

            try
            {
                return JsonSerializer.Deserialize<FishingTournamentCatchTriggerConfiguration>(configuration)
                    ?? new FishingTournamentCatchTriggerConfiguration();
            }
            catch
            {
                return new FishingTournamentCatchTriggerConfiguration();
            }
        }

        private async Task<List<(FishingTournament Tournament, int Rank, int MaxPlace)>> GetQualifyingMatchesAsync(
            List<FishingTournament> matchingTournaments,
            string? userId,
            int qualifyingPlacementOverride)
        {
            var qualifyingMatches = new List<(FishingTournament Tournament, int Rank, int MaxPlace)>();
            if (string.IsNullOrWhiteSpace(userId))
            {
                return qualifyingMatches;
            }

            foreach (var tournament in matchingTournaments)
            {
                // Rank is always based on the tournament's PrimaryScoreCategory standings.
                var standings = await _fishingService.GetFishingTournamentStandings(tournament.Id, 100);
                var standing = standings.FirstOrDefault(item => string.Equals(item.UserId, userId, StringComparison.OrdinalIgnoreCase));

                if (standing == null)
                {
                    continue;
                }

                // MaxPlace is used only to determine whether the user is in a reward-qualifying position.
                var maxPlace = qualifyingPlacementOverride > 0
                    ? qualifyingPlacementOverride
                    : tournament.RewardRules.Where(rule => rule.Enabled).Select(rule => rule.Placement).DefaultIfEmpty(0).Max();

                qualifyingMatches.Add((tournament, standing.Rank, maxPlace));
            }

            return qualifyingMatches;
        }

        private static void PopulateTournamentVariables(
            ConcurrentDictionary<string, string> variables,
            List<FishingTournament> matchingTournaments,
            List<(FishingTournament Tournament, int Rank, int MaxPlace)> qualifyingMatches)
        {
            variables["fishing_tournament_eligible"] = matchingTournaments.Count > 0 ? "true" : "false";
            variables["fishing_tournament_match_count"] = matchingTournaments.Count.ToString();
            variables["fishing_tournament_ids"] = string.Join(",", matchingTournaments.Select(tournament => tournament.Id));
            variables["fishing_tournament_names"] = string.Join(", ", matchingTournaments.Select(tournament => tournament.Name));
            variables["fishing_tournament_primary_score_categories"] = string.Join(", ", matchingTournaments.Select(tournament => tournament.PrimaryScoreCategory.ToString()));

            var firstTournament = matchingTournaments.FirstOrDefault();
            variables["fishing_tournament_id"] = firstTournament?.Id.ToString() ?? string.Empty;
            variables["fishing_tournament_name"] = firstTournament?.Name ?? string.Empty;
            variables["fishing_tournament_status"] = firstTournament?.Status.ToString() ?? string.Empty;
            variables["fishing_tournament_enabled"] = firstTournament != null ? firstTournament.Enabled.ToString().ToLowerInvariant() : "false";
            variables["fishing_tournament_primary_score_category"] = firstTournament?.PrimaryScoreCategory.ToString() ?? string.Empty;

            // "qualifying" = user has a rank in the tournament by PrimaryScoreCategory.
            variables["fishing_tournament_qualifying"] = qualifyingMatches.Count > 0 ? "true" : "false";
            variables["fishing_tournament_qualifying_rank"] = qualifyingMatches.Count > 0 ? qualifyingMatches[0].Rank.ToString() : string.Empty;
            variables["fishing_tournament_qualifying_match_count"] = qualifyingMatches.Count.ToString();
            variables["fishing_tournament_qualifying_ids"] = string.Join(",", qualifyingMatches.Select(item => item.Tournament.Id));
            variables["fishing_tournament_qualifying_names"] = string.Join(", ", qualifyingMatches.Select(item => item.Tournament.Name));

            // "reward_qualifying" = user would receive a reward if the tournament ended right now
            // (rank is within the enabled reward rule placement cutoff).
            var rewardQualifying = qualifyingMatches.Where(m => m.MaxPlace > 0 && m.Rank <= m.MaxPlace).ToList();
            variables["fishing_tournament_reward_qualifying"] = rewardQualifying.Count > 0 ? "true" : "false";
            variables["fishing_tournament_reward_qualifying_match_count"] = rewardQualifying.Count.ToString();
            variables["fishing_tournament_reward_qualifying_ids"] = string.Join(",", rewardQualifying.Select(item => item.Tournament.Id));
            variables["fishing_tournament_reward_qualifying_names"] = string.Join(", ", rewardQualifying.Select(item => item.Tournament.Name));
            variables["fishing_tournament_reward_qualifying_max_place"] = rewardQualifying.Count > 0 ? rewardQualifying[0].MaxPlace.ToString() : string.Empty;
        }

        private static string? GetCurrentUserId(ConcurrentDictionary<string, string> variables)
        {
            if (variables.TryGetValue("userid", out var userId) && !string.IsNullOrWhiteSpace(userId))
            {
                return userId;
            }

            if (variables.TryGetValue("user_id", out userId) && !string.IsNullOrWhiteSpace(userId))
            {
                return userId;
            }

            return null;
        }

        private async Task TriggerFishCatchActionsAsync(
            ConcurrentDictionary<string, string> variables,
            FishCatch fishCatch,
            IReadOnlyList<string> fishCategoryNames)
        {
            try
            {
                await using var scope = _serviceScopeFactory.CreateAsyncScope();
                var actionManagement = scope.ServiceProvider.GetRequiredService<IActionManagementService>();
                var actionService = scope.ServiceProvider.GetRequiredService<IAction>();

                var actions = await actionManagement.GetActionsByTriggerTypeAndNameEnabledAsync(
                    TriggerTypes.FishCatch,
                    FishCatchTriggerName);

                if (actions.Count == 0)
                {
                    return;
                }

                List<FishingTournament>? activeTournaments = null;

                foreach (var action in actions)
                {
                    var triggers = action.Triggers
                        .Where(t => t.Type == TriggerTypes.FishCatch && t.Enabled && t.Name == FishCatchTriggerName)
                        .ToList();

                    if (triggers.Count == 0)
                    {
                        continue;
                    }

                    bool shouldExecute = false;

                    foreach (var trigger in triggers)
                    {
                        var config = DeserializeFishCatchConfiguration(trigger.Configuration);

                        if (config.FishTypeIds.Count > 0 && !config.FishTypeIds.Contains(fishCatch.FishTypeId))
                        {
                            continue;
                        }

                        if (config.Categories.Count > 0 &&
                            !fishCategoryNames.Any(c => config.Categories.Any(cc =>
                                string.Equals(cc, c, StringComparison.OrdinalIgnoreCase))))
                        {
                            continue;
                        }

                        var rarityName = fishCatch.FishType?.Rarity.ToString() ?? string.Empty;
                        if (config.Rarities.Count > 0 &&
                            !config.Rarities.Any(r => string.Equals(r, rarityName, StringComparison.OrdinalIgnoreCase)))
                        {
                            continue;
                        }

                        if (config.LuckyCasts.Count > 0 &&
                            !(fishCatch.IsExtraCatch == true && config.LuckyCasts.Contains("DoubleCatch")) &&
                            !(fishCatch.EatenFishTypeId.HasValue && config.LuckyCasts.Contains("Predator")))
                        {
                            continue;
                        }

                        if (config.MinStars > 0 && fishCatch.Stars < config.MinStars)
                        {
                            continue;
                        }

                        if (config.MinWeight > 0 && fishCatch.Weight < config.MinWeight)
                        {
                            continue;
                        }

                        if (config.MinGold > 0 && fishCatch.GoldEarned < config.MinGold)
                        {
                            continue;
                        }

                        if (config.RequireActiveTournament)
                        {
                            activeTournaments ??= await _fishingService.GetCurrentFishingTournaments();
                            var hasEligibleTournament = activeTournaments.Any(t =>
                                t.Enabled &&
                                t.Status == FishingTournamentStatus.Active &&
                                FishingCalculations.IsFishEligible(t, fishCatch.FishTypeId, fishCategoryNames));
                            if (!hasEligibleTournament)
                            {
                                continue;
                            }
                        }

                        shouldExecute = true;
                        break;
                    }

                    if (!shouldExecute)
                    {
                        continue;
                    }

                    await actionService.EnqueueAction(new ConcurrentDictionary<string, string>(variables), action);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error triggering fish catch actions");
            }
        }

        private static FishCatchTriggerConfiguration DeserializeFishCatchConfiguration(string configuration)
        {
            if (string.IsNullOrWhiteSpace(configuration))
            {
                return new FishCatchTriggerConfiguration();
            }

            try
            {
                var config = JsonSerializer.Deserialize<FishCatchTriggerConfiguration>(configuration)
                    ?? new FishCatchTriggerConfiguration();
                config.FishTypeIds ??= [];
                config.Categories ??= [];
                config.Rarities ??= [];
                config.LuckyCasts ??= [];
                return config;
            }
            catch
            {
                return new FishCatchTriggerConfiguration();
            }
        }

        private async Task TriggerFishingAccidentActionsAsync(
            ConcurrentDictionary<string, string> variables,
            FishingAttemptOutcome outcome)
        {
            try
            {
                await using var scope = _serviceScopeFactory.CreateAsyncScope();
                var actionManagement = scope.ServiceProvider.GetRequiredService<IActionManagementService>();
                var actionService = scope.ServiceProvider.GetRequiredService<IAction>();

                var actions = await actionManagement.GetActionsByTriggerTypeAndNameEnabledAsync(
                    TriggerTypes.FishingAccident,
                    FishingAccidentTriggerName);

                if (actions.Count == 0)
                {
                    return;
                }

                foreach (var action in actions)
                {
                    var triggers = action.Triggers
                        .Where(t => t.Type == TriggerTypes.FishingAccident && t.Enabled && t.Name == FishingAccidentTriggerName)
                        .ToList();

                    if (triggers.Count == 0)
                    {
                        continue;
                    }

                    bool shouldExecute = false;

                    foreach (var trigger in triggers)
                    {
                        var config = DeserializeFishingAccidentConfiguration(trigger.Configuration);

                        if (config.AccidentTypes.Count > 0 && !config.AccidentTypes.Contains(outcome))
                        {
                            continue;
                        }

                        shouldExecute = true;
                        break;
                    }

                    if (!shouldExecute)
                    {
                        continue;
                    }

                    await actionService.EnqueueAction(new ConcurrentDictionary<string, string>(variables), action);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error triggering fishing accident actions");
            }
        }

        private async Task TriggerFishingItemBrokenActionsAsync(
            ConcurrentDictionary<string, string> variables,
            IReadOnlyList<FishingBrokenItemInfo> brokenItems)
        {
            try
            {
                await using var scope = _serviceScopeFactory.CreateAsyncScope();
                var actionManagement = scope.ServiceProvider.GetRequiredService<IActionManagementService>();
                var actionService = scope.ServiceProvider.GetRequiredService<IAction>();

                var actions = await actionManagement.GetActionsByTriggerTypeAndNameEnabledAsync(
                    TriggerTypes.FishingItemBroken,
                    FishingItemBrokenTriggerName);

                if (actions.Count == 0)
                {
                    return;
                }

                foreach (var action in actions)
                {
                    var triggers = action.Triggers
                        .Where(t => t.Type == TriggerTypes.FishingItemBroken && t.Enabled && t.Name == FishingItemBrokenTriggerName)
                        .ToList();

                    if (triggers.Count == 0)
                    {
                        continue;
                    }

                    foreach (var item in brokenItems)
                    {
                        var slotName = item.EquipmentSlot?.ToString() ?? string.Empty;
                        bool shouldExecute = false;

                        foreach (var trigger in triggers)
                        {
                            var config = DeserializeFishingItemBrokenConfiguration(trigger.Configuration);

                            if (config.EquipmentSlots.Count > 0 &&
                                !config.EquipmentSlots.Any(s => string.Equals(s, slotName, StringComparison.OrdinalIgnoreCase)))
                            {
                                continue;
                            }

                            if (config.ShopItemIds.Count > 0 && !config.ShopItemIds.Contains(item.ShopItemId))
                            {
                                continue;
                            }

                            shouldExecute = true;
                            break;
                        }

                        if (!shouldExecute)
                        {
                            continue;
                        }

                        var itemVariables = new ConcurrentDictionary<string, string>(variables)
                        {
                            ["broken_item_name"] = item.ItemName,
                            ["broken_item_slot"] = slotName,
                            ["broken_item_shop_id"] = item.ShopItemId.ToString(),
                            ["broken_item_boost_id"] = item.UserBoostId.ToString(),
                            ["broken_item_cost"] = item.ItemCost.ToString(),
                            ["broken_item_replaced"] = item.WasReplaced ? "true" : "false",
                            ["broken_items_count"] = brokenItems.Count.ToString()
                        };

                        await actionService.EnqueueAction(itemVariables, action);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error triggering fishing item broken actions");
            }
        }

        private static FishingAccidentTriggerConfiguration DeserializeFishingAccidentConfiguration(string configuration)
        {
            if (string.IsNullOrWhiteSpace(configuration))
            {
                return new FishingAccidentTriggerConfiguration();
            }

            try
            {
                var config = JsonSerializer.Deserialize<FishingAccidentTriggerConfiguration>(configuration)
                    ?? new FishingAccidentTriggerConfiguration();
                config.AccidentTypes ??= [];
                return config;
            }
            catch
            {
                return new FishingAccidentTriggerConfiguration();
            }
        }

        private static FishingItemBrokenTriggerConfiguration DeserializeFishingItemBrokenConfiguration(string configuration)
        {
            if (string.IsNullOrWhiteSpace(configuration))
            {
                return new FishingItemBrokenTriggerConfiguration();
            }

            try
            {
                var config = JsonSerializer.Deserialize<FishingItemBrokenTriggerConfiguration>(configuration)
                    ?? new FishingItemBrokenTriggerConfiguration();
                config.EquipmentSlots ??= [];
                config.ShopItemIds ??= [];
                return config;
            }
            catch
            {
                return new FishingItemBrokenTriggerConfiguration();
            }
        }

        private static string DeserializeLostItemNames(string lostItemsJson)
        {
            try
            {
                var items = JsonSerializer.Deserialize<List<FishingSnapLostItem>>(lostItemsJson);
                if (items == null || items.Count == 0)
                {
                    return string.Empty;
                }

                return string.Join(", ", items.Select(i => i.ItemName));
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
