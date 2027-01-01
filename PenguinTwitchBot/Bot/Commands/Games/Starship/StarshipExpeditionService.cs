using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Games.Starship;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Repository;
using Microsoft.EntityFrameworkCore;
using PenguinTwitchBot.Application.Notifications;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Bot.Commands.Games.Starship;

public sealed class StarshipExpeditionService(
    IServiceBackbone serviceBackbone,
    ICommandHandler commandHandler,
    IStarshipExpeditionStateStore stateStore,
    IStarshipExpeditionSettingsStore settingsStore,
    IWebSocketMessenger webSocketMessenger,
    ILogger<StarshipExpeditionService> logger,
    IPenguinDispatcher dispatcher,
    TimeProvider? timeProvider = null,
    IDefaultCommandTriggerService? defaultCommandTriggerService = null,
    IPointsSystem? pointsSystem = null,
    IViewerFeature? viewerFeature = null,
    IServiceScopeFactory? scopeFactory = null,
    MediaUploadService? mediaUploadService = null)
    : BaseCommandService(serviceBackbone, commandHandler, "StarshipExpedition", dispatcher), IHostedService, IStarshipExpeditionService
{
    public const string DefaultCommandName = "starship";
    public const string ShortVoteCommandName = "sv";
    public const string ShortJoinCommandName = "sj";
    public const int DefaultLegCount = 6;
    public const int DefaultMinimumEventIntervalMinutes = 15;
    public const int DefaultMaximumEventIntervalMinutes = 30;
    public const int DefaultStationIntervalLegs = 3;
    public const int DefaultVoteDurationSeconds = 60;
    public const int DefaultBoardingDurationSeconds = 60;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new PenguinTwitchBot.Database.Bot.DatabaseTools.LegacyIntCompatibleGuidJsonConverter(), new PenguinTwitchBot.Database.Bot.DatabaseTools.LegacyIntCompatibleNullableGuidJsonConverter() }
    };

    private readonly SemaphoreSlim _stateLock = new(1, 1);
    private readonly SemaphoreSlim _payoutLock = new(1, 1);
    private readonly SemaphoreSlim _actionLock = new(1, 1);
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    private readonly MediaUploadService? _mediaUploadService = mediaUploadService;
    private StarshipExpeditionSnapshot? _snapshot;
    private StarshipAppearanceSettings? _appearance;
    private StarshipMessageSettings? _messageSettings;
    private bool _hasLoaded;
    private CancellationTokenSource? _schedulerCancellation;
    private Task? _schedulerTask;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await Register();
        await EnsureLoadedAsync(cancellationToken);
        await ProcessPendingBankedPayoutsAsync(cancellationToken);
        _schedulerCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _schedulerTask = RunSchedulerAsync(_schedulerCancellation.Token);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_schedulerCancellation == null) return;

        await _schedulerCancellation.CancelAsync();
        if (_schedulerTask != null)
        {
            try
            {
                await _schedulerTask.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
            }
        }

        _schedulerCancellation.Dispose();
        _schedulerCancellation = null;
        _schedulerTask = null;
    }

    public override async Task Register()
    {
        await RegisterDefaultCommand(
            DefaultCommandName,
            this,
            ModuleName,
            Rank.Viewer,
                userCooldown: 2,
                description: "Join or vote in the shared Starship Expedition. Moderators can start, stop, and advance it.");
        await RegisterDefaultCommand(ShortVoteCommandName, this, ModuleName, Rank.Viewer, userCooldown: 2,
            description: "Shortcut for !starship vote <option number>.");
        await RegisterDefaultCommand(ShortJoinCommandName, this, ModuleName, Rank.Viewer, userCooldown: 2,
            description: "Shortcut for !starship join.");
    }

    public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs eventArgs)
    {
        var args = eventArgs.Args.Count > 0
            ? eventArgs.Args.ToList()
            : (eventArgs.Arg ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        var shortSubCommand = eventArgs.Command?.Trim().TrimStart('!').ToLowerInvariant() switch
        {
            ShortVoteCommandName => "vote",
            ShortJoinCommandName => "join",
            _ => null
        };
        if (shortSubCommand != null) args.Insert(0, shortSubCommand);
        var subCommand = args.FirstOrDefault()?.Trim().ToLowerInvariant();

        try
        {
            var messages = await GetMessageSettingsAsync();
            var expeditionSettings = await settingsStore.LoadAsync();
            var authReplacements = new Dictionary<string, string>
            {
                ["rank"] = expeditionSettings.ControlCommandMinimumRank.ToString(),
                ["requiredRank"] = expeditionSettings.ControlCommandMinimumRank.ToString()
            };

            switch (subCommand)
            {
                case "start":
                    if (!eventArgs.MeetsRank(expeditionSettings.ControlCommandMinimumRank))
                    {
                        await RespondFormattedAsync(eventArgs, messages.StartNotAuthorized, StarshipMessageSettings.DefaultStartNotAuthorized, authReplacements);
                        return CommandResult.Ok();
                    }

                    if (!expeditionSettings.GameEnabled)
                    {
                        logger.LogInformation("Ignored !starship start from {User} because Starship Expedition is disabled", eventArgs.DisplayName);
                        return CommandResult.Ok();
                    }

                    var legCount = ParseOptionalInteger(args, 1);
                    var minimumInterval = ParseOptionalInteger(args, 2);
                    var maximumInterval = ParseOptionalInteger(args, 3);
                    var started = await StartExpeditionAsync(eventArgs.DisplayName, legCount, minimumInterval, maximumInterval,
                        startedByUserId: eventArgs.UserId);
                    await RespondFormattedAsync(eventArgs, messages.StartSuccess, StarshipMessageSettings.DefaultStartSuccess, new()
                    {
                        ["duration"] = started.BoardingDurationSeconds.ToString(CultureInfo.InvariantCulture)
                    });
                    return CommandResult.Ok();

                case "stop":
                    if (!eventArgs.MeetsRank(expeditionSettings.ControlCommandMinimumRank))
                    {
                        await RespondFormattedAsync(eventArgs, messages.StopNotAuthorized, StarshipMessageSettings.DefaultStopNotAuthorized, authReplacements);
                        return CommandResult.Ok();
                    }

                    var stopped = await StopExpeditionAsync(eventArgs.DisplayName);
                    if (stopped == null)
                    {
                        await RespondFormattedAsync(eventArgs, messages.StopNoneActive, StarshipMessageSettings.DefaultStopNoneActive);
                    }
                    else
                    {
                        await RespondFormattedAsync(eventArgs, messages.StopAborted, StarshipMessageSettings.DefaultStopAborted);
                    }
                    return CommandResult.Ok();

                case "advance":
                    if (!eventArgs.MeetsRank(expeditionSettings.ControlCommandMinimumRank))
                    {
                        await RespondFormattedAsync(eventArgs, messages.AdvanceNotAuthorized, StarshipMessageSettings.DefaultAdvanceNotAuthorized, authReplacements);
                        return CommandResult.Ok();
                    }

                    var advanced = await AdvanceEventAsync();
                    await RespondWithMessage(eventArgs, FormatStatus(advanced));
                    return CommandResult.Ok();

                case "join":
                    var (joined, added) = await JoinCrewCoreAsync(eventArgs, CancellationToken.None);
                    var isEventOpen = joined.Status == StarshipExpeditionStatus.EventOpen && joined.CurrentEvent != null;
                    if (isEventOpen)
                    {
                        if (added)
                        {
                            await RespondFormattedAsync(eventArgs, messages.JoinSuccessEventOpen, StarshipMessageSettings.DefaultJoinSuccessEventOpen, new()
                            {
                                ["crewCount"] = joined.Crew.Count.ToString(CultureInfo.InvariantCulture),
                                ["count"] = joined.Crew.Count.ToString(CultureInfo.InvariantCulture)
                            });
                        }
                        else
                        {
                            if (joined.CurrentEvent!.Votes.Any(vote =>
                                string.Equals(vote.UserId, eventArgs.UserId, StringComparison.OrdinalIgnoreCase)))
                            {
                                await RespondFormattedAsync(eventArgs, messages.AlreadyVotedEventOpen, StarshipMessageSettings.DefaultAlreadyVotedEventOpen, new()
                                {
                                    ["crewCount"] = joined.Crew.Count.ToString(CultureInfo.InvariantCulture),
                                    ["count"] = joined.Crew.Count.ToString(CultureInfo.InvariantCulture)
                                });
                            }
                            else
                            {
                                await RespondFormattedAsync(eventArgs, messages.AlreadyAboardEventOpen, StarshipMessageSettings.DefaultAlreadyAboardEventOpen, new()
                                {
                                    ["crewCount"] = joined.Crew.Count.ToString(CultureInfo.InvariantCulture),
                                    ["count"] = joined.Crew.Count.ToString(CultureInfo.InvariantCulture)
                                });
                            }
                        }
                        return CommandResult.Ok();
                    }

                    if (!added)
                    {
                        await RespondFormattedAsync(eventArgs, messages.AlreadyAboard, StarshipMessageSettings.DefaultAlreadyAboard, new()
                        {
                            ["crewCount"] = joined.Crew.Count.ToString(CultureInfo.InvariantCulture),
                            ["count"] = joined.Crew.Count.ToString(CultureInfo.InvariantCulture)
                        });
                        return CommandResult.Ok();
                    }

                    await RespondFormattedAsync(eventArgs, messages.JoinSuccess, StarshipMessageSettings.DefaultJoinSuccess, new()
                    {
                        ["crewCount"] = joined.Crew.Count.ToString(CultureInfo.InvariantCulture),
                        ["count"] = joined.Crew.Count.ToString(CultureInfo.InvariantCulture),
                        ["shareNote"] = DescribePendingShare(joined, eventArgs.UserId)
                    });
                    return CommandResult.Ok();

                case "vote":
                    if (args.Count < 2)
                    {
                        await RespondFormattedAsync(eventArgs, messages.VotePrompt, StarshipMessageSettings.DefaultVotePrompt);
                        return CommandResult.Ok();
                    }

                    var (voted, enrolledByVote) = await VoteCoreAsync(eventArgs, args[1], CancellationToken.None);
                    var enrollNote = enrolledByVote
                        ? $" You joined the crew ({voted.Crew.Count} aboard).{DescribePendingShare(voted, eventArgs.UserId)}"
                        : string.Empty;
                    var votedChoice = voted.CurrentEvent?.Votes
                        .Where(vote => string.Equals(vote.UserId, eventArgs.UserId, StringComparison.OrdinalIgnoreCase))
                        .Select(vote => voted.CurrentEvent.Choices.FirstOrDefault(choice =>
                            string.Equals(choice.ChoiceId, vote.ChoiceId, StringComparison.OrdinalIgnoreCase)))
                        .FirstOrDefault();
                    var tally = voted.CurrentEvent?.Votes.Count ?? 0;
                    await RespondFormattedAsync(eventArgs, messages.VoteRecorded, StarshipMessageSettings.DefaultVoteRecorded, new()
                    {
                        ["choice"] = votedChoice?.Label ?? "your choice",
                        ["tally"] = tally.ToString(CultureInfo.InvariantCulture),
                        ["plural"] = tally == 1 ? string.Empty : "s",
                        ["enrollNote"] = enrollNote
                    });
                    return CommandResult.Ok();

                case "status":
                    await RespondWithMessage(eventArgs, FormatStatus(await GetSnapshotAsync()));
                    return CommandResult.Ok();

                case "roles":
                    var rolesSnapshot = await GetSnapshotAsync();
                    if (rolesSnapshot?.CrewRoles == null || IsTerminal(rolesSnapshot.Status))
                    {
                        await RespondWithMessage(eventArgs, "Crew roles are not active on this voyage.");
                        return CommandResult.Ok();
                    }
                    await RespondFormattedAsync(eventArgs, messages.RolesList, StarshipMessageSettings.DefaultRolesList, new()
                    {
                        ["roles"] = StarshipCrewRoles.DescribeHolders(rolesSnapshot)
                    });
                    return CommandResult.Ok();

                case "role":
                    if (!eventArgs.MeetsRank(expeditionSettings.ControlCommandMinimumRank))
                    {
                        await RespondFormattedAsync(eventArgs, messages.RoleNotAuthorized, StarshipMessageSettings.DefaultRoleNotAuthorized, authReplacements);
                        return CommandResult.Ok();
                    }
                    if (args.Count < 3)
                    {
                        await RespondWithMessage(eventArgs, "Usage: !starship role <role> <user|clear>");
                        return CommandResult.Ok();
                    }
                    await ChangeCrewRoleFromChatAsync(string.Join(' ', args.Skip(1).SkipLast(1)), args[^1]);
                    return CommandResult.Ok();

                default:
                    await RespondFormattedAsync(eventArgs, messages.Help, StarshipMessageSettings.DefaultHelp);
                    return CommandResult.Ok();
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            await RespondWithMessage(eventArgs, ex.Message);
        }
        return CommandResult.Ok();
    }

    private async Task<StarshipMessageSettings> GetMessageSettingsAsync(CancellationToken cancellationToken = default)
    {
        if (_snapshot?.Messages != null) return _snapshot.Messages;
        if (_messageSettings != null) return _messageSettings;
        try
        {
            var settings = await settingsStore.LoadAsync(cancellationToken);
            _messageSettings = StarshipMessageSettings.Normalize(settings.Messages);
            return _messageSettings;
        }
        catch
        {
            return new StarshipMessageSettings();
        }
    }

    private async Task RespondFormattedAsync(CommandEventArgs e, string? template, string fallback, Dictionary<string, string>? extraReplacements = null)
    {
        if (template != null && string.IsNullOrWhiteSpace(template))
        {
            return;
        }

        var replacements = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["user"] = e.DisplayName ?? e.Name,
            ["name"] = e.DisplayName ?? e.Name
        };
        if (extraReplacements != null)
        {
            foreach (var (k, v) in extraReplacements)
                replacements[k] = v;
        }
        var message = StarshipMessageSettings.Format(template, fallback, replacements);
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }
        await RespondWithMessage(e, message);
    }

    public async Task<StarshipExpeditionSnapshot?> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);
        await _stateLock.WaitAsync(cancellationToken);
        try
        {
            return _snapshot == null ? null : Clone(_snapshot);
        }
        finally
        {
            _stateLock.Release();
        }
    }

    public IReadOnlyList<StarshipExpeditionEventSnapshot> BuildPreview(StarshipExpeditionSettings settings, int seed) =>
        BuildPreview(settings, seed, StarshipPreviewVoterPolicy.Default);

    public IReadOnlyList<StarshipExpeditionEventSnapshot> BuildPreview(
        StarshipExpeditionSettings settings,
        int seed,
        StarshipPreviewVoterPolicy voterPolicy)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var previewSettings = StarshipExpeditionSettings.NormalizeAndValidate(
            JsonSerializer.Deserialize<StarshipExpeditionSettings>(JsonSerializer.Serialize(settings, JsonOptions), JsonOptions)
            ?? throw new InvalidOperationException("Could not copy Starship Expedition preview settings."));
        var sectors = previewSettings.GetEffectiveSectors();
        var start = DateTimeOffset.UnixEpoch;
        var previewState = new StarshipExpeditionSnapshot
        {
            ExpeditionId = CreateDeterministicPreviewId(seed),
            Seed = seed,
            StartedBy = "Preview",
            StartedAtUtc = start,
            UpdatedAtUtc = start,
            LegCount = previewSettings.LegCount,
            StationIntervalLegs = previewSettings.StationIntervalLegs,
            MinimumEventIntervalSeconds = previewSettings.MinimumEventIntervalMinutes * 60,
            MaximumEventIntervalSeconds = previewSettings.MaximumEventIntervalMinutes * 60,
            EventVoteDurationSeconds = previewSettings.EventVoteDurationSeconds,
            ActiveCrewRewardsOnly = previewSettings.ActiveCrewRewardsOnly,
            RewardProfiles = JsonSerializer.Deserialize<List<StarshipRewardProfile>>(
                JsonSerializer.Serialize(previewSettings.RewardProfiles, JsonOptions), JsonOptions) ?? [],
            EventRewardProfileIds = previewSettings.GetEffectiveRewardBindings(),
            EventCatalog = previewSettings.EventCatalog,
            ShipSystems = StarshipShipSystems.Create(previewSettings.ShipSystems),
            SectorPool = sectors,
            RoutePool = previewSettings.GetEffectiveRoutes(),
            CurrentSector = sectors[GetDeterministicIndex(seed, 0, "initial-sector", sectors.Count)],
            CurrentRoute = StarshipEventCatalog.StartRoute
        };

        var events = new List<StarshipExpeditionEventSnapshot>(previewSettings.LegCount);
        OpenNextEventLocked(previewState, start);
        while (previewState.CurrentEvent is { } currentEvent)
        {
            var previewEvent = Clone(currentEvent);
            var completedCount = previewState.CompletedEvents.Count;
            var previousStepId = string.Empty;
            var previousStepNumber = -1;
            while (previewState.CurrentEvent?.EventId == currentEvent.EventId && previewState.CompletedEvents.Count == completedCount)
            {
                var activeEvent = previewState.CurrentEvent;
                var stepId = activeEvent.CurrentStepId;
                var stepNumber = activeEvent.StepNumber;
                if (stepId == previousStepId && stepNumber == previousStepNumber)
                    throw new InvalidOperationException("Starship preview did not advance the current event graph.");
                previousStepId = stepId;
                previousStepNumber = stepNumber;
                if (voterPolicy != StarshipPreviewVoterPolicy.Default && !activeEvent.StepEntryFailed &&
                    activeEvent.StepDefinitions.FirstOrDefault(step => step.StepId == stepId)?.Type == StarshipEventStepType.Vote &&
                    ChoosePreviewVote(activeEvent, seed, voterPolicy) is { } selectedChoice)
                    activeEvent.Votes.Add(new() { UserId = "preview-voter", ChoiceId = selectedChoice.ChoiceId });
                ResolveCurrentEventAndRewardsLocked(previewState, activeEvent.ClosesAtUtc, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
            }
            var resolvedEvent = previewState.CompletedEvents.LastOrDefault(item => item.EventId == currentEvent.EventId)
                ?? throw new InvalidOperationException("Starship preview event did not reach an end step.");
            previewEvent.ShipContext = resolvedEvent.ShipContext;
            previewEvent.OutcomeResult = resolvedEvent.OutcomeResult;
            previewEvent.OutcomeStory = resolvedEvent.OutcomeStory;
            previewEvent.OutcomeRarity = resolvedEvent.OutcomeRarity;
            previewEvent.GrantedUpgrade = resolvedEvent.GrantedUpgrade;
            previewEvent.TransitionedToRoute = resolvedEvent.TransitionedToRoute;
            previewEvent.CompletedVoyageEarly = resolvedEvent.CompletedVoyageEarly;
            previewEvent.Path.Clear();
            previewEvent.Path.AddRange(resolvedEvent.Path);
            events.Add(previewEvent);
            if (previewState.Status != StarshipExpeditionStatus.Cruising) break;
            OpenNextEventLocked(previewState, previewState.NextEventAtUtc ?? currentEvent.ClosesAtUtc);
        }

        return events;
    }

    private static StarshipEventChoiceSnapshot? ChoosePreviewVote(
        StarshipExpeditionEventSnapshot expeditionEvent,
        int seed,
        StarshipPreviewVoterPolicy policy)
    {
        if (expeditionEvent.Choices.Count == 0) return null;
        return policy switch
        {
            StarshipPreviewVoterPolicy.SeededRandom => expeditionEvent.Choices[
                StarshipExpeditionStory.StableIndex(seed, expeditionEvent.Sequence,
                    $"preview-vote:{expeditionEvent.CurrentStepId}", expeditionEvent.Choices.Count)],
            StarshipPreviewVoterPolicy.RiskAverse => expeditionEvent.Choices
                .OrderBy(choice => choice.RiskMultiplierPercent)
                .ThenByDescending(choice => choice.SuccessChanceModifierPercent)
                .ThenByDescending(choice => choice.RewardMultiplierPercent)
                .ThenBy(choice => choice.ChoiceId, StringComparer.Ordinal)
                .First(),
            StarshipPreviewVoterPolicy.RiskSeeking => expeditionEvent.Choices
                .OrderByDescending(choice => choice.RewardMultiplierPercent)
                .ThenByDescending(choice => choice.RiskMultiplierPercent)
                .ThenByDescending(choice => choice.SuccessChanceModifierPercent)
                .ThenBy(choice => choice.ChoiceId, StringComparer.Ordinal)
                .First(),
            _ => expeditionEvent.Choices.FirstOrDefault(choice => choice.ChoiceId == expeditionEvent.DefaultChoiceId)
        };
    }

    public async Task<StarshipExpeditionSnapshot> AdvanceEventAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var observedSnapshot = await GetSnapshotAsync(cancellationToken);
            var profile = observedSnapshot?.CurrentEvent == null
                ? null
                : GetRewardProfile(observedSnapshot, observedSnapshot.CurrentEvent.EventType);
            var needsActiveCrew = observedSnapshot?.CurrentEvent != null && (profile != null || observedSnapshot.CrewRoles != null);
            var activeUserIds = needsActiveCrew
                ? await GetActiveCrewUserIdsAsync(observedSnapshot!, cancellationToken)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            StarshipExpeditionSnapshot? previousSnapshot = null;
            StarshipExpeditionSnapshot? advancedSnapshot = null;
            await _stateLock.WaitAsync(cancellationToken);
            try
            {
                var snapshot = GetActiveSnapshot();
                if (observedSnapshot == null || !IsSameTransitionPoint(snapshot, observedSnapshot))
                    continue;

                previousSnapshot = Clone(snapshot);
                var now = _timeProvider.GetUtcNow();
                if (snapshot.Status == StarshipExpeditionStatus.Boarding)
                {
                    if (snapshot.Crew.Count == 0)
                        throw new InvalidOperationException("No crew has joined yet. Viewers can join with !starship join before launch.");
                    snapshot.BoardingClosesAtUtc = null;
                    OpenNextEventLocked(snapshot, now);
                }
                else if (snapshot.CurrentEvent != null)
                    ResolveCurrentEventAndRewardsLocked(snapshot, now, activeUserIds);
                else
                    OpenNextEventLocked(snapshot, now);

                await PersistMutationWithRollbackAsync(previousSnapshot, cancellationToken);
                advancedSnapshot = Clone(snapshot);
            }
            finally
            {
                _stateLock.Release();
            }

            if (advancedSnapshot == null) continue;
            await NotifyTransitionAsync(previousSnapshot!, advancedSnapshot);
            await ProcessPendingBankedPayoutsAsync(cancellationToken);
            return await GetSnapshotAsync(cancellationToken) ?? advancedSnapshot;
        }

        throw new InvalidOperationException("The Starship state changed repeatedly while advancing. Please try again.");
    }

    public async Task<StarshipExpeditionSnapshot> StartExpeditionAsync(
        string? startedBy,
        int? legCount = null,
        int? minimumEventIntervalMinutes = null,
        int? maximumEventIntervalMinutes = null,
        int? seed = null,
        CancellationToken cancellationToken = default,
        string? startedByUserId = null)
    {
        var settings = await settingsStore.LoadAsync(cancellationToken);
        if (!settings.GameEnabled)
            throw new InvalidOperationException("Starship Expedition is disabled. Enable it in the game settings first.");
        var effectiveLegCount = legCount ?? settings.LegCount;
        var effectiveMinimumInterval = minimumEventIntervalMinutes ?? settings.MinimumEventIntervalMinutes;
        var effectiveMaximumInterval = maximumEventIntervalMinutes ?? settings.MaximumEventIntervalMinutes;
        ValidateStartOptions(effectiveLegCount, effectiveMinimumInterval, effectiveMaximumInterval);
        await EnsureLoadedAsync(cancellationToken);
        await ProcessPendingBankedPayoutsAsync(cancellationToken);
        var rewardProfiles = await SnapshotRewardProfilesAsync(settings.RewardProfiles, cancellationToken);
        var crewRoles = StarshipCrewRoles.Create(settings.CrewRoles, await ResolveRoleBonusPointTypeNameAsync(settings.CrewRoles));
        StarshipExpeditionSnapshot startedSnapshot;
        await _stateLock.WaitAsync(cancellationToken);
        try
        {
            if (_snapshot is { Status: StarshipExpeditionStatus.Boarding or StarshipExpeditionStatus.Cruising or StarshipExpeditionStatus.EventOpen })
                throw new InvalidOperationException("A Starship Expedition is already active.");
            if (_snapshot?.BankedPayouts.Any(payout => !payout.IsPaid) == true)
                throw new InvalidOperationException("The previous Starship Expedition still has an unbanked crew payout pending. Resolve the payout before starting another voyage.");

            var previousSnapshot = _snapshot == null ? null : Clone(_snapshot);
            if (previousSnapshot != null && IsTerminal(previousSnapshot.Status))
                await RecordExpeditionHistoryAsync(previousSnapshot, cancellationToken);
            var now = _timeProvider.GetUtcNow();
            var expeditionSeed = seed ?? RandomNumberGenerator.GetInt32(int.MaxValue);
            _snapshot = new StarshipExpeditionSnapshot
            {
                ExpeditionId = Guid.CreateVersion7(),
                Seed = expeditionSeed,
                StartedBy = startedBy?.Trim() ?? string.Empty,
                StartedByUserId = startedByUserId?.Trim() ?? string.Empty,
                Ship = StarshipExpeditionStory.GenerateShip(expeditionSeed),
                ShipSystems = StarshipShipSystems.Create(settings.ShipSystems),
                CrewRoles = crewRoles,
                EmergencyReturnSound = settings.EmergencyReturnSound == null ? null : new DropGameSoundConfig
                {
                    Enabled = settings.EmergencyReturnSound.Enabled,
                    AudioFile = settings.EmergencyReturnSound.AudioFile,
                    Volume = settings.EmergencyReturnSound.Volume,
                    VolumeDb = settings.EmergencyReturnSound.VolumeDb
                },
                BoardingOpenSound = new DropGameSoundConfig
                {
                    Enabled = settings.BoardingOpenSound.Enabled,
                    AudioFile = settings.BoardingOpenSound.AudioFile,
                    Volume = settings.BoardingOpenSound.Volume,
                    VolumeDb = settings.BoardingOpenSound.VolumeDb
                },
                EventTypeOpenSounds = settings.EventTypeOpenSounds.ToDictionary(pair => pair.Key, pair => new DropGameSoundConfig
                {
                    Enabled = pair.Value.Enabled,
                    AudioFile = pair.Value.AudioFile,
                    Volume = pair.Value.Volume,
                    VolumeDb = pair.Value.VolumeDb
                }, StringComparer.OrdinalIgnoreCase),
                Status = StarshipExpeditionStatus.Boarding,
                StartedAtUtc = now,
                UpdatedAtUtc = now,
                CurrentLeg = 0,
                LegCount = effectiveLegCount,
                MinimumEventIntervalSeconds = checked(effectiveMinimumInterval * 60),
                MaximumEventIntervalSeconds = checked(effectiveMaximumInterval * 60),
                StationIntervalLegs = settings.StationIntervalLegs,
                EventVoteDurationSeconds = settings.EventVoteDurationSeconds,
                BoardingDurationSeconds = settings.BoardingDurationSeconds,
                BoardingClosesAtUtc = now.AddSeconds(settings.BoardingDurationSeconds),
                ActiveCrewRewardsOnly = settings.ActiveCrewRewardsOnly,
                RewardProfiles = rewardProfiles,
                EventRewardProfileIds = settings.GetEffectiveRewardBindings(),
                EventCatalog = JsonSerializer.Deserialize<List<StarshipEventDefinition>>(
                    JsonSerializer.Serialize(settings.EventCatalog, JsonOptions), JsonOptions)!,
                AnnounceSessionStatusInChat = settings.AnnounceSessionStatusInChat,
                SessionStartChatMessageTemplate = settings.SessionStartChatMessageTemplate,
                SessionEndChatMessageTemplate = settings.SessionEndChatMessageTemplate,
                Messages = StarshipMessageSettings.Normalize(settings.Messages),
                SectorPool = settings.GetEffectiveSectors(),
                RoutePool = settings.GetEffectiveRoutes(),
                CurrentSector = settings.GetEffectiveSectors()[GetDeterministicIndex(expeditionSeed, 0, "initial-sector", settings.GetEffectiveSectors().Count)],
                CurrentRoute = StarshipEventCatalog.StartRoute
            };
            AppendActivityLocked(_snapshot, StarshipActivityKinds.BoardingOpened,
                $"Crew boarding is open for {_snapshot.BoardingDurationSeconds} seconds", string.Empty, now);

            await PersistMutationWithRollbackAsync(previousSnapshot, cancellationToken);
            startedSnapshot = Clone(_snapshot);
        }
        finally
        {
            _stateLock.Release();
        }

        var boardingMessage = await AnnounceBoardingAsync(startedSnapshot);
        await FireTriggerAsync(DefaultCommandEventTypes.StarshipBoardingOpened, startedSnapshot, new Dictionary<string, string>
        {
            ["ChatMessage"] = boardingMessage,
            ["TriggeredBy"] = startedSnapshot.StartedBy,
            ["Duration"] = startedSnapshot.BoardingDurationSeconds.ToString(CultureInfo.InvariantCulture)
        });
        return startedSnapshot;
    }

    public Task<StarshipExpeditionSnapshot> AssignCrewRoleAsync(string roleId, string userId, CancellationToken cancellationToken = default) =>
        ChangeCrewRoleAsync(snapshot => StarshipCrewRoles.AssignManually(snapshot, roleId, userId), cancellationToken);

    public Task<StarshipExpeditionSnapshot> ClearCrewRoleAsync(string roleId, bool keepVacant, CancellationToken cancellationToken = default) =>
        ChangeCrewRoleAsync(snapshot => StarshipCrewRoles.ClearManually(snapshot, roleId, keepVacant), cancellationToken);

    private async Task ChangeCrewRoleFromChatAsync(string roleText, string target)
    {
        var snapshot = await GetSnapshotAsync() ?? throw new InvalidOperationException("There is no active Starship Expedition.");
        if (snapshot.CrewRoles == null)
            throw new InvalidOperationException("Crew roles are not enabled for this voyage.");
        var roleId = StarshipCrewRoles.ResolveRoleId(snapshot, roleText)
            ?? throw new InvalidOperationException($"Unknown crew role '{roleText}'.");
        var name = target.Trim().TrimStart('@');
        if (string.Equals(name, "clear", StringComparison.OrdinalIgnoreCase))
        {
            await ClearCrewRoleAsync(roleId, keepVacant: false);
            return;
        }
        var member = snapshot.Crew.FirstOrDefault(item =>
                string.Equals(item.UserName, name, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(item.DisplayName, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"{name} is not part of the crew.");
        await AssignCrewRoleAsync(roleId, member.UserId);
    }

    private async Task<StarshipExpeditionSnapshot> ChangeCrewRoleAsync(
        Func<StarshipExpeditionSnapshot, StarshipCrewRoleChangeSnapshot> change,
        CancellationToken cancellationToken)
    {
        await EnsureLoadedAsync(cancellationToken);
        StarshipExpeditionSnapshot updatedSnapshot;
        StarshipCrewRoleChangeSnapshot applied;
        await _stateLock.WaitAsync(cancellationToken);
        try
        {
            var snapshot = GetActiveSnapshot();
            var previousSnapshot = Clone(snapshot);
            applied = change(snapshot);
            if (snapshot.CurrentEvent != null) StarshipCrewRoles.ApplyStepModifiers(snapshot, snapshot.CurrentEvent);
            AppendActivityLocked(snapshot, StarshipActivityKinds.RoleChanged, StarshipCrewRoles.DescribeChange(applied), applied.DisplayName,
                _timeProvider.GetUtcNow());
            await PersistMutationWithRollbackAsync(previousSnapshot, cancellationToken);
            updatedSnapshot = Clone(snapshot);
        }
        finally
        {
            _stateLock.Release();
        }

        await AnnounceRoleChangesAsync(updatedSnapshot, [applied], await GetMessageSettingsAsync(cancellationToken));
        return updatedSnapshot;
    }

    private async Task AnnounceRoleChangesAsync(
        StarshipExpeditionSnapshot snapshot,
        IReadOnlyList<StarshipCrewRoleChangeSnapshot> changes,
        StarshipMessageSettings? messages)
    {
        if (changes.Count == 0) return;
        var chatMessage = string.Join(" ", changes
            .Select(change => StarshipCrewRoles.DescribeChange(change, messages))
            .Where(message => message.Length > 0));
        if (chatMessage.Length > 0)
            await SendChatAnnouncementAsync(chatMessage);
        await FireTriggerAsync(DefaultCommandEventTypes.StarshipCrewRolesChanged, snapshot, new Dictionary<string, string>
        {
            ["ChatMessage"] = chatMessage,
            ["TtsMessage"] = StarshipCrewRoles.BuildTtsChangeMessage(changes)
        });
    }

    public async Task<StarshipExpeditionSnapshot?> StopExpeditionAsync(string? stoppedBy, CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);
        StarshipExpeditionSnapshot? stoppedSnapshot = null;
        await _stateLock.WaitAsync(cancellationToken);
        try
        {
            if (_snapshot is not { Status: StarshipExpeditionStatus.Boarding or StarshipExpeditionStatus.Cruising or StarshipExpeditionStatus.EventOpen }) return null;

            var previousSnapshot = Clone(_snapshot);
            _snapshot.Status = StarshipExpeditionStatus.Aborted;
            _snapshot.VoyageOutcome = DetermineVoyageOutcome(_snapshot);
            _snapshot.CurrentEvent = null;
            _snapshot.NextEventAtUtc = null;
            _snapshot.BoardingClosesAtUtc = null;
            QueuePayouts(_snapshot, _snapshot.ExpeditionId);
            AppendVoyageEndedActivity(_snapshot, _timeProvider.GetUtcNow());
            await PersistMutationWithRollbackAsync(previousSnapshot, cancellationToken);
            logger.LogInformation("Starship Expedition {ExpeditionId} stopped by {User}", _snapshot.ExpeditionId, stoppedBy ?? "System");
            stoppedSnapshot = Clone(_snapshot);
        }
        finally
        {
            _stateLock.Release();
        }

        if (stoppedSnapshot != null)
        {
            await AnnounceVoyageEndedAsync(stoppedSnapshot);
            await FireVoyageEndedTriggerAsync(stoppedSnapshot, stoppedBy);

            await _payoutLock.WaitAsync(cancellationToken);
            try
            {
                StarshipExpeditionSnapshot? historySnapshot;
                await _stateLock.WaitAsync(cancellationToken);
                try
                {
                    historySnapshot = _snapshot == null ? null : Clone(_snapshot);
                }
                finally
                {
                    _stateLock.Release();
                }

                if (historySnapshot != null)
                {
                    await RecordExpeditionHistoryAsync(historySnapshot, cancellationToken);
                }
            }
            finally
            {
                _payoutLock.Release();
            }

            await ProcessPendingBankedPayoutsAsync(cancellationToken);
        }
        return stoppedSnapshot == null ? null : await GetSnapshotAsync(cancellationToken) ?? stoppedSnapshot;
    }

    public async Task<StarshipExpeditionSnapshot> JoinCrewAsync(CommandEventArgs eventArgs, CancellationToken cancellationToken = default) =>
        (await JoinCrewCoreAsync(eventArgs, cancellationToken)).Snapshot;

    private async Task<(StarshipExpeditionSnapshot Snapshot, bool Added)> JoinCrewCoreAsync(CommandEventArgs eventArgs, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(eventArgs);
        var userId = RequireUserId(eventArgs);
        await EnsureLoadedAsync(cancellationToken);
        StarshipExpeditionSnapshot joinedSnapshot;
        bool added;
        await _stateLock.WaitAsync(cancellationToken);
        try
        {
            var snapshot = GetActiveSnapshot();
            if (snapshot.Status == StarshipExpeditionStatus.Boarding && snapshot.BoardingClosesAtUtc <= _timeProvider.GetUtcNow())
                throw new InvalidOperationException("The crew boarding window just closed - the voyage is about to launch. Join once it is under way.");
            var previousSnapshot = Clone(snapshot);
            added = AddCrewMember(snapshot, userId, eventArgs.Name, eventArgs.DisplayName, StarshipCrewEnrollmentMethod.ExplicitJoin,
                GetEffectiveFromSequence(snapshot));
            if (added)
                await PersistMutationWithRollbackAsync(previousSnapshot, cancellationToken);
            joinedSnapshot = Clone(snapshot);
        }
        finally
        {
            _stateLock.Release();
        }

        if (added)
        {
            await FireTriggerAsync(DefaultCommandEventTypes.StarshipCrewJoined, joinedSnapshot, new Dictionary<string, string>
            {
                ["User"] = eventArgs.DisplayName,
                ["CrewCount"] = joinedSnapshot.Crew.Count.ToString(CultureInfo.InvariantCulture)
            }, eventArgs);
        }
        return (joinedSnapshot, added);
    }

    public async Task<StarshipExpeditionSnapshot> VoteAsync(CommandEventArgs eventArgs, string choiceId, CancellationToken cancellationToken = default) =>
        (await VoteCoreAsync(eventArgs, choiceId, cancellationToken)).Snapshot;

    private async Task<(StarshipExpeditionSnapshot Snapshot, bool Enrolled)> VoteCoreAsync(CommandEventArgs eventArgs, string choiceId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(eventArgs);
        if (string.IsNullOrWhiteSpace(choiceId)) throw new ArgumentException("Choose one of the current event options.", nameof(choiceId));
        var userId = RequireUserId(eventArgs);
        await EnsureLoadedAsync(cancellationToken);
        StarshipExpeditionSnapshot result;
        var enrolled = false;
        await _stateLock.WaitAsync(cancellationToken);
        try
        {
            var snapshot = GetActiveSnapshot();
            if (snapshot.CurrentEvent == null || snapshot.Status != StarshipExpeditionStatus.EventOpen)
                throw new InvalidOperationException("There is no open Starship event to vote on.");

            var trimmedChoice = choiceId.Trim();
            var choice = snapshot.CurrentEvent.Choices.FirstOrDefault(option =>
                string.Equals(option.ChoiceId, trimmedChoice, StringComparison.OrdinalIgnoreCase));
            if (choice == null && snapshot.CurrentEvent.EventType == "RouteChoice")
            {
                if (string.Equals(trimmedChoice, "direct", StringComparison.OrdinalIgnoreCase))
                    choice = snapshot.CurrentEvent.Choices.FirstOrDefault(option => option.ChoiceId == "core");
                else if (string.Equals(trimmedChoice, "detour", StringComparison.OrdinalIgnoreCase))
                    choice = snapshot.CurrentEvent.Choices.FirstOrDefault(option => option.ChoiceId == "frontier");
            }
            if (choice == null && int.TryParse(trimmedChoice, NumberStyles.None, CultureInfo.InvariantCulture, out var choiceNumber) &&
                choiceNumber >= 1 && choiceNumber <= snapshot.CurrentEvent.Choices.Count)
                choice = snapshot.CurrentEvent.Choices[choiceNumber - 1];
            if (choice == null)
                throw new ArgumentException("That is not one of the current event options. Use the option number, e.g. !sv 1.", nameof(choiceId));
            if (snapshot.ShipSystems is { IntegrationEnabled: true } shipSystems && !CanAffordShipChoice(shipSystems, snapshot.CurrentEvent.EventType, choice))
                throw new InvalidOperationException("The ship does not have enough supplies for that choice.");

            var previousSnapshot = Clone(snapshot);
            enrolled = AddCrewMember(snapshot, userId, eventArgs.Name, eventArgs.DisplayName,
                StarshipCrewEnrollmentMethod.AutomaticAction, GetEffectiveFromSequence(snapshot));
            if (snapshot.CurrentEvent.Votes.Any(vote => string.Equals(vote.UserId, userId, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Your choice for this event has already been recorded.");

            var existingConfirmation = snapshot.CurrentEvent.PendingRiskConfirmations.FirstOrDefault(item =>
                string.Equals(item.UserId, userId, StringComparison.OrdinalIgnoreCase));
            if (existingConfirmation != null)
                snapshot.CurrentEvent.PendingRiskConfirmations.Remove(existingConfirmation);

            snapshot.CurrentEvent.Votes.Add(new StarshipEventVoteSnapshot { UserId = userId, ChoiceId = choice.ChoiceId });
            StarshipCrewRoles.ApplyStepModifiers(snapshot, snapshot.CurrentEvent);

            await PersistMutationWithRollbackAsync(previousSnapshot, cancellationToken);
            result = Clone(snapshot);
        }
        finally
        {
            _stateLock.Release();
        }

        if (enrolled)
        {
            await FireTriggerAsync(DefaultCommandEventTypes.StarshipCrewJoined, result, new Dictionary<string, string>
            {
                ["User"] = eventArgs.DisplayName,
                ["CrewCount"] = result.Crew.Count.ToString(CultureInfo.InvariantCulture)
            }, eventArgs);
        }

        return (result, enrolled);
    }

    /// <summary>
    /// Retained as a backwards-compatible skeleton for the Twitch extension (TwitchExtensionController.cs)
    /// until the extension update without confirm actions is reviewed and deployed.
    /// In this version, votes count immediately upon voting, so risk confirmation is no longer required
    /// and this method acts as a safe no-op that returns the active snapshot.
    /// Can be removed once the Twitch extension no longer sends risk confirmation requests.
    /// </summary>
    public async Task<StarshipExpeditionSnapshot> ConfirmRiskActionAsync(CommandEventArgs eventArgs, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventArgs);
        await EnsureLoadedAsync(cancellationToken);
        await _stateLock.WaitAsync(cancellationToken);
        try
        {
            var snapshot = GetActiveSnapshot();
            return Clone(snapshot);
        }
        finally
        {
            _stateLock.Release();
        }
    }

    public async Task<StarshipExpeditionSnapshot?> ShowStatusWidgetAsync(int durationSeconds, CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);
        await _stateLock.WaitAsync(cancellationToken);
        try
        {
            if (_snapshot == null) return null;
            var previousSnapshot = Clone(_snapshot);
            var seconds = Math.Clamp(durationSeconds, 1, 3600);
            _snapshot.StatusForcedUntilUtc = _timeProvider.GetUtcNow().AddSeconds(seconds);
            await PersistMutationWithRollbackAsync(previousSnapshot, cancellationToken);
            return Clone(_snapshot);
        }
        finally
        {
            _stateLock.Release();
        }
    }

    public async Task<StarshipExpeditionSnapshot?> ShowEventWidgetAsync(int durationSeconds, CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);
        await _stateLock.WaitAsync(cancellationToken);
        try
        {
            if (_snapshot == null || _snapshot.Status != StarshipExpeditionStatus.Boarding &&
                _snapshot.CurrentEvent == null && _snapshot.CompletedEvents.Count == 0) return null;
            var previousSnapshot = Clone(_snapshot);
            var seconds = Math.Clamp(durationSeconds, 1, 3600);
            _snapshot.EventForcedUntilUtc = _timeProvider.GetUtcNow().AddSeconds(seconds);
            await PersistMutationWithRollbackAsync(previousSnapshot, cancellationToken);
            return Clone(_snapshot);
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private async Task<string> AnnounceBoardingAsync(StarshipExpeditionSnapshot snapshot)
    {
        var defaultMessage = $"Starship Expedition boarding is open for {snapshot.BoardingDurationSeconds}s. Join before takeoff with !starship join.";
        var message = snapshot.AnnounceSessionStatusInChat
            ? snapshot.SessionStartChatMessageTemplate.Replace("{duration}", snapshot.BoardingDurationSeconds.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
            : defaultMessage;
        if (string.IsNullOrWhiteSpace(message)) message = defaultMessage;
        if (!message.Contains("!starship join", StringComparison.OrdinalIgnoreCase))
            message = $"{message.Trim()} Join before takeoff with !starship join.";
        await SendChatAnnouncementAsync(message);
        return message;
    }

    private async Task NotifyTransitionAsync(StarshipExpeditionSnapshot previous, StarshipExpeditionSnapshot current)
    {
        if (previous.CurrentEvent == null && current.CurrentEvent is { } openedEvent)
        {
            var message = BuildEventOpenedMessage(current, openedEvent);
            await SendChatAnnouncementAsync(message);
            var variables = StarshipEventVariables.ForEvent(openedEvent);
            variables["ChatMessage"] = message;
            variables["Duration"] = current.EventVoteDurationSeconds.ToString(CultureInfo.InvariantCulture);
            await FireTriggerAsync(DefaultCommandEventTypes.StarshipEventOpened, current, variables);
        }

        else if (previous.CurrentEvent != null && current.CurrentEvent != null &&
                 previous.CurrentEvent.EventId == current.CurrentEvent.EventId &&
                 current.CurrentEvent.StepNumber > previous.CurrentEvent.StepNumber)
        {
            var message = BuildEventStepMessage(current, current.CurrentEvent);
            await SendChatAnnouncementAsync(message);
            var variables = StarshipEventVariables.ForEvent(current.CurrentEvent);
            variables["ChatMessage"] = message;
            variables["Duration"] = current.EventVoteDurationSeconds.ToString(CultureInfo.InvariantCulture);
            await FireTriggerAsync(DefaultCommandEventTypes.StarshipEventStepAdvanced, current, variables);
        }

        if (current.CompletedEvents.Count > previous.CompletedEvents.Count)
        {
            var resolvedEvent = current.CompletedEvents[^1];
            var selectedChoice = StarshipRewardResolver.FindResolvedChoice(resolvedEvent);
            var chatMessage = StarshipEventCatalog.IsStructural(resolvedEvent.EventType)
                ? string.Empty
                : StarshipExpeditionNarrative.BuildChatEventMessage(resolvedEvent);
            if (current.Status == StarshipExpeditionStatus.Cruising)
                chatMessage = string.IsNullOrEmpty(chatMessage)
                    ? StarshipExpeditionNarrative.BuildCruisingStatusMessage(current.NextEventAtUtc, _timeProvider.GetUtcNow())
                    : $"{chatMessage} {StarshipExpeditionNarrative.BuildCruisingStatusMessage(current.NextEventAtUtc, _timeProvider.GetUtcNow())}";
            if (!string.IsNullOrEmpty(chatMessage))
                await SendChatAnnouncementAsync(chatMessage);
            var resolvedVariables = StarshipEventVariables.ForOutcome(resolvedEvent);
            resolvedVariables["Choice"] = selectedChoice?.Label ?? resolvedEvent.ResolvedChoiceId ?? string.Empty;
            resolvedVariables["VoteCount"] = resolvedEvent.Votes.Count.ToString(CultureInfo.InvariantCulture);
            resolvedVariables["Leg"] = resolvedEvent.Sequence.ToString(CultureInfo.InvariantCulture);
            resolvedVariables["Sector"] = resolvedEvent.Sector;
            resolvedVariables["RewardParticipantCount"] = resolvedEvent.RewardOutcomes.Where(outcome => outcome.EarnedAmount > 0)
                .Select(outcome => outcome.UserId).Distinct(StringComparer.OrdinalIgnoreCase).Count().ToString(CultureInfo.InvariantCulture);
            resolvedVariables["Summary"] = StarshipExpeditionNarrative.BuildEventMessage(resolvedEvent);
            resolvedVariables["ChatMessage"] = chatMessage;
            await FireTriggerAsync(DefaultCommandEventTypes.StarshipEventResolved, current, resolvedVariables);

            if (StarshipExpeditionNarrative.IsPositiveOutcome(resolvedEvent.OutcomeResult) ||
                StarshipExpeditionNarrative.IsNegativeOutcome(resolvedEvent.OutcomeResult))
            {
                var outcomeVariables = new Dictionary<string, string>(resolvedVariables, StringComparer.OrdinalIgnoreCase);
                outcomeVariables["AffectedCount"] = resolvedEvent.RewardOutcomes.Where(outcome => outcome.EarnedAmount > 0 || outcome.LostAmount > 0)
                    .Select(outcome => outcome.UserId).Distinct(StringComparer.OrdinalIgnoreCase).Count().ToString(CultureInfo.InvariantCulture);
                await FireTriggerAsync(
                    StarshipExpeditionNarrative.IsPositiveOutcome(resolvedEvent.OutcomeResult)
                        ? DefaultCommandEventTypes.StarshipEventSucceeded
                        : DefaultCommandEventTypes.StarshipEventFailed,
                    current,
                    outcomeVariables);
            }

            foreach (var userOutcomes in resolvedEvent.RewardOutcomes.Where(outcome =>
                         outcome.WasRiskyAction &&
                         (StarshipExpeditionNarrative.IsPositiveOutcome(outcome.Outcome) ||
                          StarshipExpeditionNarrative.IsNegativeOutcome(outcome.Outcome)))
                         .GroupBy(outcome => outcome.UserId, StringComparer.OrdinalIgnoreCase))
            {
                var outcome = userOutcomes.First();
                await FireTriggerAsync(
                    StarshipExpeditionNarrative.IsPositiveOutcome(outcome.Outcome)
                        ? DefaultCommandEventTypes.StarshipRiskSucceeded
                        : DefaultCommandEventTypes.StarshipRiskFailed,
                    current,
                    new Dictionary<string, string>
                    {
                        ["User"] = outcome.DisplayName,
                        ["EventTitle"] = resolvedEvent.Title,
                        ["EventType"] = resolvedEvent.EventType,
                        ["PointType"] = outcome.PointTypeName,
                        ["EarnedAmount"] = StarshipRewardResolver.SumSaturating(userOutcomes.Select(item => item.EarnedAmount)).ToString(CultureInfo.InvariantCulture),
                        ["LostAmount"] = StarshipRewardResolver.SumSaturating(userOutcomes.Select(item => item.LostAmount)).ToString(CultureInfo.InvariantCulture),
                        ["Rarity"] = outcome.Rarity,
                        ["Choice"] = selectedChoice?.Label ?? resolvedEvent.ResolvedChoiceId ?? string.Empty,
                        ["SuccessChancePercent"] = outcome.SuccessChancePercent.ToString(CultureInfo.InvariantCulture),
                        ["Outcome"] = outcome.Outcome
                    },
                    new CommandEventArgs
                    {
                        Command = DefaultCommandName,
                        Name = current.Crew.First(member => string.Equals(member.UserId, outcome.UserId, StringComparison.OrdinalIgnoreCase)).UserName,
                        DisplayName = outcome.DisplayName,
                        UserId = outcome.UserId
                    });
            }
        }

        if (current.CompletedEvents.Count > previous.CompletedEvents.Count)
            await AnnounceRoleChangesAsync(current, current.CompletedEvents[^1].RoleChanges, current.Messages);

        if (IsTerminal(current.Status) && !IsTerminal(previous.Status))
        {
            await AnnounceVoyageEndedAsync(current);
            await FireVoyageEndedTriggerAsync(current, current.Status == StarshipExpeditionStatus.Aborted ? current.StartedBy : null);
            await RecordExpeditionHistoryAsync(current, CancellationToken.None);
        }
    }

    private async Task ProcessPendingBankedPayoutsAsync(CancellationToken cancellationToken)
    {
        await SettlePendingPayoutsAsync(cancellationToken);
        await ProcessPendingActionsAsync(cancellationToken);
    }

    private async Task SettlePendingPayoutsAsync(CancellationToken cancellationToken)
    {
        if (pointsSystem == null) return;
        await _payoutLock.WaitAsync(cancellationToken);
        try
        {
            var failedOperations = new HashSet<string>(StringComparer.Ordinal);
            while (!cancellationToken.IsCancellationRequested)
            {
                StarshipExpeditionSnapshot? snapshot;
                StarshipBankedPayoutSnapshot? payout;
                await _stateLock.WaitAsync(cancellationToken);
                try
                {
                    payout = _snapshot?.BankedPayouts.FirstOrDefault(item => !item.IsPaid && !failedOperations.Contains(item.OperationId));
                    snapshot = _snapshot == null ? null : Clone(_snapshot);
                    if (payout != null)
                        payout = snapshot!.BankedPayouts.First(item => item.OperationId == payout.OperationId);
                }
                finally
                {
                    _stateLock.Release();
                }

                if (snapshot == null || payout == null) break;

                try
                {
                    var settled = await pointsSystem.AddPointsByUserIdOnce(payout.UserId, payout.PointTypeId, payout.Amount, payout.OperationId);
                    if (!settled)
                        throw new InvalidOperationException($"The banked award for {payout.UserId} was not settled.");
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to bank Starship payout {OperationId}; it will be retried", payout.OperationId);
                    failedOperations.Add(payout.OperationId);
                    continue;
                }

                StarshipExpeditionSnapshot? updatedSnapshot = null;
                await _stateLock.WaitAsync(cancellationToken);
                try
                {
                    var livePayout = _snapshot?.BankedPayouts.FirstOrDefault(item => item.OperationId == payout.OperationId);
                    if (livePayout != null && !livePayout.IsPaid)
                    {
                        var previousSnapshot = Clone(_snapshot!);
                        livePayout.IsPaid = true;
                        livePayout.PaidAtUtc = _timeProvider.GetUtcNow();
                        await PersistMutationWithRollbackAsync(previousSnapshot, cancellationToken);
                        updatedSnapshot = Clone(_snapshot!);
                    }
                }
                finally
                {
                    _stateLock.Release();
                }

                if (updatedSnapshot != null)
                {
                    await FireTriggerAsync(DefaultCommandEventTypes.StarshipCrewRewardBanked, updatedSnapshot, new Dictionary<string, string>
                    {
                        ["User"] = payout.DisplayName,
                        ["PointType"] = payout.PointTypeName,
                        ["PointTypeId"] = payout.PointTypeId.ToString(),
                        ["Amount"] = payout.Amount.ToString(CultureInfo.InvariantCulture),
                        ["AmountFormatted"] = payout.Amount.ToString("N0", CultureInfo.CurrentCulture),
                        ["OperationId"] = payout.OperationId,
                        ["EventId"] = payout.EventId.ToString("N")
                    },
                    new CommandEventArgs
                    {
                        Command = DefaultCommandName,
                        Name = payout.UserName,
                        DisplayName = payout.DisplayName,
                        UserId = payout.UserId
                    });

                    if (IsTerminal(updatedSnapshot.Status))
                        await RecordExpeditionHistoryAsync(updatedSnapshot, cancellationToken);
                }
            }
        }
        finally
        {
            _payoutLock.Release();
        }
    }

    private static string BuildEventOpenedMessage(StarshipExpeditionSnapshot snapshot, StarshipExpeditionEventSnapshot currentEvent)
    {
        if (snapshot.Messages?.EventOpened == string.Empty)
        {
            return string.Empty;
        }

        if (currentEvent.EventType == "StationStop" &&
            StarshipShipEventDisclosure.From(snapshot, currentEvent, null) is { } stationDisclosure)
        {
            var stationMessage = $"Station stop at {currentEvent.Sector}. Hull {stationDisclosure.Hull}/{stationDisclosure.MaximumHull}, supplies {stationDisclosure.Supplies}/100. " +
                $"{StarshipExpeditionNarrative.FormatChoices(currentEvent)} Vote with !sv <number> within {snapshot.EventVoteDurationSeconds}s.";
            return stationMessage;
        }

        var choices = StarshipExpeditionNarrative.FormatChoices(currentEvent);
        return StarshipMessageSettings.Format(snapshot.Messages?.EventOpened, StarshipMessageSettings.DefaultEventOpened, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["title"] = currentEvent.Title,
            ["sector"] = currentEvent.Sector,
            ["description"] = currentEvent.Description ?? string.Empty,
            ["note"] = currentEvent.StepNote ?? string.Empty,
            ["rarity"] = string.IsNullOrEmpty(currentEvent.RevealedRarity) ? string.Empty : $" Known rarity: {currentEvent.RevealedRarity}.",
            ["choices"] = choices,
            ["duration"] = snapshot.EventVoteDurationSeconds.ToString(CultureInfo.InvariantCulture)
        });
    }

    private static string BuildEventStepMessage(StarshipExpeditionSnapshot snapshot, StarshipExpeditionEventSnapshot currentEvent)
    {
        var choices = StarshipExpeditionNarrative.FormatChoices(currentEvent);
        var rarity = string.IsNullOrEmpty(currentEvent.RevealedRarity) ? string.Empty : $" Known rarity: {currentEvent.RevealedRarity}.";
        return StarshipMessageSettings.Format(snapshot.Messages?.EventStepAdvanced, StarshipMessageSettings.DefaultEventStepAdvanced, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["title"] = currentEvent.Title,
            ["sector"] = currentEvent.Sector,
            ["narrative"] = currentEvent.StepNote ?? string.Empty,
            ["note"] = currentEvent.StepNote ?? string.Empty,
            ["rarity"] = rarity,
            ["choices"] = choices,
            ["duration"] = snapshot.EventVoteDurationSeconds.ToString(CultureInfo.InvariantCulture)
        });
    }

    private async Task AnnounceVoyageEndedAsync(StarshipExpeditionSnapshot snapshot)
    {
        if (snapshot.AnnounceSessionStatusInChat)
        {
            var duration = Math.Max(0, (long)(_timeProvider.GetUtcNow() - snapshot.StartedAtUtc).TotalSeconds);
            var result = snapshot.Status == StarshipExpeditionStatus.Returned ? "returned" : "was aborted";
            var message = snapshot.SessionEndChatMessageTemplate
                .Replace("{count}", snapshot.Crew.Count.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
                .Replace("{duration}", duration.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
                .Replace("{result}", result, StringComparison.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(message))
                message = $"Starship Expedition {result} with {snapshot.Crew.Count} crew after {duration}s.";
            await SendChatAnnouncementAsync(message);
        }

        await SendChatAnnouncementAsync(string.Join(" ", StarshipExpeditionNarrative.BuildVoyageLines(snapshot)));
    }

    private Task FireVoyageEndedTriggerAsync(StarshipExpeditionSnapshot snapshot, string? triggeredBy) =>
        FireTriggerAsync(DefaultCommandEventTypes.StarshipVoyageEnded, snapshot, new Dictionary<string, string>
        {
            ["Result"] = snapshot.Status.ToString(),
            ["VoyageOutcome"] = snapshot.VoyageOutcome,
            ["Duration"] = Math.Max(0, (long)(_timeProvider.GetUtcNow() - snapshot.StartedAtUtc).TotalSeconds).ToString(CultureInfo.InvariantCulture),
            ["TriggeredBy"] = triggeredBy ?? snapshot.StartedBy,
            ["Summary"] = string.Join(" ", StarshipExpeditionNarrative.BuildVoyageLines(snapshot)),
            ["ChatMessage"] = string.Join(" ", StarshipExpeditionNarrative.BuildVoyageLines(snapshot)),
            ["TtsMessage"] = StarshipExpeditionNarrative.BuildTtsVoyageMessage(snapshot),
            ["TtsCrewSignOff"] = StarshipExpeditionNarrative.BuildTtsCrewSignOff(snapshot),
            ["EventsSucceeded"] = snapshot.CompletedEvents.Count(item => StarshipExpeditionNarrative.IsPositiveOutcome(item.OutcomeResult)).ToString(CultureInfo.InvariantCulture),
            ["EventsFailed"] = snapshot.CompletedEvents.Count(item => StarshipExpeditionNarrative.IsNegativeOutcome(item.OutcomeResult)).ToString(CultureInfo.InvariantCulture),
            ["EventsCriticalSuccess"] = snapshot.CompletedEvents.Count(item => item.OutcomeResult == StarshipExpeditionNarrative.OutcomeCriticalSuccess).ToString(CultureInfo.InvariantCulture),
            ["EventsPartialSuccess"] = snapshot.CompletedEvents.Count(item => item.OutcomeResult == StarshipExpeditionNarrative.OutcomePartialSuccess).ToString(CultureInfo.InvariantCulture),
            ["EventsNeutral"] = snapshot.CompletedEvents.Count(item => item.OutcomeResult == StarshipExpeditionNarrative.OutcomeNeutral).ToString(CultureInfo.InvariantCulture),
            ["EventsCriticalFailure"] = snapshot.CompletedEvents.Count(item => item.OutcomeResult == StarshipExpeditionNarrative.OutcomeCriticalFailure).ToString(CultureInfo.InvariantCulture)
        });

    private async Task FireTriggerAsync(
        string eventType,
        StarshipExpeditionSnapshot snapshot,
        Dictionary<string, string> additionalVariables,
        CommandEventArgs? eventArgs = null)
    {
        if (defaultCommandTriggerService == null) return;
        var variables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Game"] = "Starship Expedition",
            ["ExpeditionId"] = snapshot.ExpeditionId.ToString(),
            ["Leg"] = Math.Min(snapshot.CurrentLeg + 1, snapshot.LegCount).ToString(CultureInfo.InvariantCulture),
            ["LegCount"] = snapshot.LegCount.ToString(CultureInfo.InvariantCulture),
            ["Sector"] = snapshot.CurrentSector,
            ["CrewCount"] = snapshot.Crew.Count.ToString(CultureInfo.InvariantCulture),
            ["StartedBy"] = snapshot.StartedBy
        };
        variables["ChatMessage"] = string.Empty;
        foreach (var (key, value) in StarshipEventVariables.ForShip(snapshot))
            variables[key] = value;
        foreach (var (key, value) in StarshipEventVariables.ForVoyage(snapshot))
            variables[key] = value;
        foreach (var (key, value) in additionalVariables)
            variables[key] = value;
        if (!variables.ContainsKey("TtsMessage"))
            variables["TtsMessage"] = eventType switch
            {
                DefaultCommandEventTypes.StarshipBoardingOpened => $"Crew boarding is open for {snapshot.BoardingDurationSeconds} seconds. Join the expedition.",
                DefaultCommandEventTypes.StarshipCrewJoined => $"{variables.GetValueOrDefault("User", "A viewer")} joined the expedition. {snapshot.Crew.Count} crew members are aboard.",
                DefaultCommandEventTypes.StarshipCrewRewardBanked => $"{variables.GetValueOrDefault("User", "A crew member")} banked {variables.GetValueOrDefault("Amount")} {variables.GetValueOrDefault("PointType")}.",
                DefaultCommandEventTypes.StarshipRiskSucceeded => $"{variables.GetValueOrDefault("User", "A crew member")}'s risky choice succeeded.",
                DefaultCommandEventTypes.StarshipRiskFailed => $"{variables.GetValueOrDefault("User", "A crew member")}'s risky choice failed.",
                _ => string.Empty
            };
        eventArgs ??= new CommandEventArgs
        {
            Command = DefaultCommandName,
            Name = snapshot.StartedBy,
            DisplayName = snapshot.StartedBy,
            UserId = snapshot.StartedByUserId
        };

        try
        {
            await defaultCommandTriggerService.TriggerDefaultCommandEventAsync(DefaultCommandName, eventType, eventArgs, variables);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed firing Starship Expedition trigger {EventType}", eventType);
        }
    }

    private async Task SendChatAnnouncementAsync(string message)
    {
        try
        {
            await ServiceBackbone.SendChatMessage(message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed sending Starship Expedition chat announcement");
        }
    }

    private static bool IsTerminal(StarshipExpeditionStatus status) =>
        status is StarshipExpeditionStatus.Returned or StarshipExpeditionStatus.Aborted;

    private static bool IsSameTransitionPoint(StarshipExpeditionSnapshot current, StarshipExpeditionSnapshot observed) =>
        current.ExpeditionId == observed.ExpeditionId &&
        current.Status == observed.Status &&
        current.CurrentLeg == observed.CurrentLeg &&
        current.NextEventSequence == observed.NextEventSequence &&
        current.NextEventAtUtc == observed.NextEventAtUtc &&
        current.CurrentEvent?.EventId == observed.CurrentEvent?.EventId &&
        current.CurrentEvent?.StepNumber == observed.CurrentEvent?.StepNumber;

    private async Task EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        if (_hasLoaded) return;
        await _stateLock.WaitAsync(cancellationToken);
        try
        {
            if (_hasLoaded) return;
            _snapshot = await stateStore.LoadAsync(cancellationToken);
            _hasLoaded = true;
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private async Task<List<StarshipRewardProfile>> SnapshotRewardProfilesAsync(
        IReadOnlyList<StarshipRewardProfile> rewardProfiles,
        CancellationToken cancellationToken)
    {
        var profiles = JsonSerializer.Deserialize<List<StarshipRewardProfile>>(
            JsonSerializer.Serialize(rewardProfiles, JsonOptions), JsonOptions) ?? [];
        foreach (var profile in profiles.Where(profile => profile.Enabled))
        {
            if (pointsSystem == null)
                throw new InvalidOperationException("Starship reward profiles require the points system.");
            var names = new Dictionary<Guid, string>();
            foreach (var pointTypeId in profile.GetPointTypeIds())
            {
                var pointType = await pointsSystem.GetPointTypeById(pointTypeId);
                if (pointType == null || pointType.Id == Guid.Empty)
                    throw new InvalidOperationException($"Point type {pointTypeId} for {profile.EventType} no longer exists.");
                names[pointTypeId] = pointType.Name;
            }

            foreach (var reward in profile.Tiers.SelectMany(tier => tier.Rewards).Where(reward => names.ContainsKey(reward.PointTypeId)))
                reward.PointTypeName = names[reward.PointTypeId];
            foreach (var rule in profile.LossRules.Where(rule => names.ContainsKey(rule.PointTypeId)))
                rule.PointTypeName = names[rule.PointTypeId];
            var primaryTypeId = profile.GetPrimaryPointTypeId();
            if (names.TryGetValue(primaryTypeId, out var primaryName))
                profile.PointTypeName = primaryName;
        }
        return profiles;
    }

    private async Task<string> ResolveRoleBonusPointTypeNameAsync(StarshipCrewRoleSettings settings)
    {
        if (!settings.Enabled || !settings.EndOfVoyageBonusEnabled || settings.EndOfVoyageBonusAmount <= 0)
            return string.Empty;
        if (pointsSystem == null)
            throw new InvalidOperationException("The crew role bonus requires the points system.");
        var pointType = await pointsSystem.GetPointTypeById(settings.EndOfVoyageBonusPointTypeId);
        if (pointType == null || pointType.Id == Guid.Empty)
            throw new InvalidOperationException("The point type for the crew role bonus no longer exists.");
        return pointType.Name;
    }

    private async Task RunSchedulerAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1), _timeProvider);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                try
                {
                    await ProcessDueTransitionAsync(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed processing due Starship Expedition event");
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Starship Expedition scheduler stopped unexpectedly");
        }
    }

    internal async Task ProcessDueTransitionAsync(CancellationToken cancellationToken = default)
    {
        var observedSnapshot = await GetSnapshotAsync(cancellationToken);
        if (observedSnapshot == null) return;
        if (IsTerminal(observedSnapshot.Status))
        {
            await ProcessPendingBankedPayoutsAsync(cancellationToken);
            return;
        }
        var now = _timeProvider.GetUtcNow();
        var boardingDue = observedSnapshot.Status == StarshipExpeditionStatus.Boarding && observedSnapshot.BoardingClosesAtUtc <= now;
        var eventDue = observedSnapshot.CurrentEvent is { } observedEvent && observedEvent.ClosesAtUtc <= now;
        var nextEventDue = observedSnapshot.Status == StarshipExpeditionStatus.Cruising && observedSnapshot.NextEventAtUtc <= now;
        if (!boardingDue && !eventDue && !nextEventDue)
        {
            await ProcessPendingBankedPayoutsAsync(cancellationToken);
            return;
        }

        var profile = eventDue && observedSnapshot.CurrentEvent != null
            ? GetRewardProfile(observedSnapshot, observedSnapshot.CurrentEvent.EventType)
            : null;
        var activeUserIds = profile == null && !(eventDue && observedSnapshot.CrewRoles != null)
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : await GetActiveCrewUserIdsAsync(observedSnapshot, cancellationToken);

        StarshipExpeditionSnapshot? previousSnapshot = null;
        StarshipExpeditionSnapshot? updatedSnapshot = null;
        await _stateLock.WaitAsync(cancellationToken);
        try
        {
            var snapshot = _snapshot;
            if (snapshot == null || !IsSameTransitionPoint(snapshot, observedSnapshot)) return;

            previousSnapshot = Clone(snapshot);
            if (boardingDue && snapshot.Status == StarshipExpeditionStatus.Boarding)
            {
                snapshot.BoardingClosesAtUtc = null;
                if (snapshot.Crew.Count == 0)
                {
                    snapshot.Status = StarshipExpeditionStatus.Aborted;
                    snapshot.VoyageOutcome = DetermineVoyageOutcome(snapshot);
                    snapshot.NextEventAtUtc = null;
                    AppendVoyageEndedActivity(snapshot, now);
                }
                else
                {
                    OpenNextEventLocked(snapshot, now);
                }
            }
            else if (eventDue && snapshot.CurrentEvent is { } currentEvent && currentEvent.EventId == observedSnapshot.CurrentEvent!.EventId)
            {
                ResolveCurrentEventAndRewardsLocked(snapshot, now, activeUserIds);
            }
            else if (nextEventDue && snapshot.Status == StarshipExpeditionStatus.Cruising)
            {
                OpenNextEventLocked(snapshot, now);
            }
            else
                return;

            await PersistMutationWithRollbackAsync(previousSnapshot, cancellationToken);
            updatedSnapshot = Clone(snapshot);
        }
        finally
        {
            _stateLock.Release();
        }

        if (previousSnapshot != null && updatedSnapshot != null)
            await NotifyTransitionAsync(previousSnapshot, updatedSnapshot);
        await ProcessPendingBankedPayoutsAsync(cancellationToken);
    }

    private void OpenNextEventLocked(StarshipExpeditionSnapshot snapshot, DateTimeOffset now)
    {
        snapshot.BoardingClosesAtUtc = null;
        if (snapshot.CurrentLeg >= snapshot.LegCount)
        {
            snapshot.Status = StarshipExpeditionStatus.Returned;
            snapshot.VoyageOutcome = DetermineVoyageOutcome(snapshot);
            snapshot.NextEventAtUtc = null;
            snapshot.CurrentEvent = null;
            AppendVoyageEndedActivity(snapshot, now);
            return;
        }

        var sequence = snapshot.NextEventSequence;
        var definition = GetEventDefinition(snapshot, sequence);
        var graphEvent = definition.Steps.Count > 0;
        var choicePool = definition.EventType == "RouteChoice"
            ? AddRouteHints(snapshot, BuildRouteChoicePool(snapshot, definition))
            : definition.Choices;
        var defaultChoiceId = choicePool.Any(choice => string.Equals(choice.ChoiceId, definition.DefaultChoiceId, StringComparison.OrdinalIgnoreCase))
            ? definition.DefaultChoiceId
            : choicePool.FirstOrDefault()?.ChoiceId ?? definition.DefaultChoiceId;
        snapshot.CurrentEvent = new StarshipExpeditionEventSnapshot
        {
            EventId = CreateDeterministicEventId(snapshot.ExpeditionId, sequence),
            Sequence = sequence,
            VoyageProgressPercent = snapshot.LegCount <= 2 ? 0 : Math.Clamp((snapshot.CurrentLeg - 1) * 100 / (snapshot.LegCount - 2), 0, 100),
            EventType = definition.EventType,
            Title = definition.Title,
            Description = definition.Description,
            EventDescription = definition.Description,
            StartStepId = definition.StartStepId,
            Subject = StarshipExpeditionStory.GenerateSubject(snapshot.Seed, sequence, definition),
            ObjectKind = definition.ObjectKind,
            ObjectImages = [.. definition.Images],
            LootByTier = new(definition.LootByTier, StringComparer.OrdinalIgnoreCase),
            ObjectVariant = StarshipExpeditionStory.StableIndex(snapshot.Seed, sequence, "object-variant", StarshipExpeditionStory.ObjectVariantCount),
            ObjectRoll = StarshipExpeditionStory.StableIndex(snapshot.Seed, sequence, "object-roll", int.MaxValue),
            SuccessStory = definition.SuccessStory,
            FailureStory = definition.FailureStory,
            CriticalSuccessStory = definition.CriticalSuccessStory,
            PartialSuccessStory = definition.PartialSuccessStory,
            NeutralStory = definition.NeutralStory,
            CriticalFailureStory = definition.CriticalFailureStory,
            CriticalSuccessSharePercent = definition.CriticalSuccessSharePercent,
            PartialSuccessBandPercent = definition.PartialSuccessBandPercent,
            CriticalFailureSharePercent = definition.CriticalFailureSharePercent,
            CriticalSuccessUpgrade = definition.CriticalSuccessUpgrade,
            Sector = snapshot.CurrentSector,
            OpenedAtUtc = now,
            ClosesAtUtc = now.AddSeconds(snapshot.EventVoteDurationSeconds),
            Choices = graphEvent ? [] : ShuffleChoices(FilterChoices(choicePool, []), snapshot.Seed, sequence, "event"),
            ChoicePool = graphEvent ? [] : [.. choicePool],
            StepDefinitions = graphEvent ? [.. definition.Steps] : [],
            DefaultStepSuppliesCost = definition.DefaultStepSuppliesCost,
            CurrentStepId = graphEvent ? definition.StartStepId : string.Empty,
            StepNumber = graphEvent ? 0 : 1,
            DefaultChoiceId = defaultChoiceId,
            Votes = []
        };
        if (snapshot.ShipSystems is { IntegrationEnabled: true } shipSystems)
        {
            if (snapshot.CurrentLeg > 0)
                StarshipShipSystems.ApplyTravel(shipSystems, $"ship-travel:{snapshot.CurrentEvent.EventId:N}", StarshipCrewRoles.ConsumeTravelDiscount(snapshot));
            StarshipShipSystems.BeginEvent(shipSystems, snapshot.CurrentEvent.EventId, definition.EventType == "StationStop");
            if (!graphEvent)
                snapshot.CurrentEvent.Choices = ShuffleChoices(FilterChoices(choicePool, [], shipSystems, definition.EventType), snapshot.Seed, sequence, "event");
            var configuredProfile = StarshipRewardProfile.FindForEvent(snapshot.RewardProfiles, snapshot.EventRewardProfileIds, definition.EventType, requireEnabled: false);
            snapshot.CurrentEvent.ShipContext = StarshipShipSystems.CreateEventContext(shipSystems, snapshot.CurrentEvent, definition, configuredProfile);
        }
        snapshot.NextEventSequence++;
        AppendActivityLocked(snapshot, StarshipActivityKinds.EventOpened,
            snapshot.CurrentEvent.Subject.Length == 0 ? snapshot.CurrentEvent.Title : $"{snapshot.CurrentEvent.Title}: {snapshot.CurrentEvent.Subject}",
            string.Empty, now);
        snapshot.Status = StarshipExpeditionStatus.EventOpen;
        snapshot.NextEventAtUtc = null;
        if (graphEvent)
        {
            if (!EnterGraphStepLocked(snapshot, snapshot.CurrentEvent, definition.StartStepId, now))
            {
                ResolveCurrentEventAndRewardsLocked(snapshot, now, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                return;
            }
        }
        else
            snapshot.CurrentEvent.Description = StarshipExpeditionStory.Render(
                definition.Description, snapshot.CurrentEvent, snapshot.Seed, [], null);
    }

    private bool EnterGraphStepLocked(StarshipExpeditionSnapshot snapshot,
        StarshipExpeditionEventSnapshot currentEvent, string stepId, DateTimeOffset now)
    {
        var steps = currentEvent.StepDefinitions.ToDictionary(step => step.StepId, StringComparer.Ordinal);
        var nextStepId = stepId;
        while (true)
        {
            var step = steps[nextStepId];
            currentEvent.CurrentStepId = step.StepId;
            currentEvent.StepNumber++;
            currentEvent.Description = StarshipExpeditionStory.Render(
                string.IsNullOrWhiteSpace(step.Prompt) ? currentEvent.EventDescription : step.Prompt,
                currentEvent, snapshot.Seed, [], currentEvent.RevealedRarity);
            currentEvent.OpenedAtUtc = now;

            var suppliesCost = step.SuppliesCostOverride ?? currentEvent.DefaultStepSuppliesCost;
            if (snapshot.ShipSystems is { IntegrationEnabled: true } ship && suppliesCost > 0)
            {
                var applied = StarshipShipSystems.ApplyEffect(ship,
                    $"ship-step-entry:{currentEvent.EventId:N}:{step.StepId}", new() { SuppliesCost = suppliesCost });
                if (applied == StarshipShipEffectResult.InsufficientSupplies)
                {
                    currentEvent.StepEntryFailed = true;
                    currentEvent.OutcomeResult = StarshipExpeditionNarrative.OutcomeFailure;
                    currentEvent.StepNote = $"The crew lacked {suppliesCost} supplies to enter this step.";
                    currentEvent.Path.Add(new StarshipEventPathStepSnapshot
                    {
                        StepNumber = currentEvent.StepNumber,
                        StepId = step.StepId,
                        StepType = step.Type.ToString(),
                        Label = step.StepId
                    });
                    currentEvent.Choices = [];
                    currentEvent.ChoicePool = [];
                    currentEvent.ClosesAtUtc = now;
                    UpdateShipEventResources(currentEvent, ship);
                    AppendActivityLocked(snapshot, StarshipActivityKinds.StepAdvanced, currentEvent.StepNote, string.Empty, now);
                    return false;
                }
                UpdateShipEventResources(currentEvent, ship);
                UpdateShipResourceSuccessModifier(currentEvent, ship);
            }

            switch (step.Type)
            {
                case StarshipEventStepType.Vote:
                    currentEvent.ChoicePool = [.. step.Choices];
                    currentEvent.Choices = ShuffleChoices(FilterChoices(step.Choices, currentEvent.Flags,
                        snapshot.ShipSystems is { IntegrationEnabled: true } shipSystems ? shipSystems : null, currentEvent.EventType),
                        snapshot.Seed, currentEvent.Sequence, step.StepId);
                    currentEvent.DefaultChoiceId = step.DefaultChoiceId;
                    currentEvent.Votes.Clear();
                    currentEvent.PendingRiskConfirmations.Clear();
                    currentEvent.ClosesAtUtc = now.AddSeconds(snapshot.EventVoteDurationSeconds);
                    return true;
                case StarshipEventStepType.Automatic:
                    currentEvent.StepNote = StarshipExpeditionStory.Render(step.Narrative ?? step.Prompt,
                        currentEvent, snapshot.Seed, [], currentEvent.RevealedRarity);
                    currentEvent.Path.Add(new StarshipEventPathStepSnapshot
                    {
                        StepNumber = currentEvent.StepNumber,
                        StepId = step.StepId,
                        StepType = step.Type.ToString(),
                        Label = string.IsNullOrWhiteSpace(step.Narrative) ? step.StepId : currentEvent.StepNote
                    });
                    AppendActivityLocked(snapshot, StarshipActivityKinds.StepAdvanced,
                        string.IsNullOrWhiteSpace(currentEvent.StepNote) ? currentEvent.Description : currentEvent.StepNote, string.Empty, now);
                    nextStepId = step.NextStepId!;
                    continue;
                case StarshipEventStepType.End:
                    currentEvent.StepNote = StarshipExpeditionStory.Render(step.Narrative ?? step.Prompt,
                        currentEvent, snapshot.Seed, [], currentEvent.RevealedRarity);
                    currentEvent.Path.Add(new StarshipEventPathStepSnapshot
                    {
                        StepNumber = currentEvent.StepNumber,
                        StepId = step.StepId,
                        StepType = step.Type.ToString(),
                        Label = string.IsNullOrWhiteSpace(step.Narrative) ? step.StepId : currentEvent.StepNote
                    });
                    if (!string.IsNullOrWhiteSpace(currentEvent.StepNote))
                        AppendActivityLocked(snapshot, StarshipActivityKinds.StepAdvanced, currentEvent.StepNote, string.Empty, now);
                    currentEvent.Choices = [];
                    currentEvent.ChoicePool = [];
                    currentEvent.ClosesAtUtc = now;
                    return false;
                default:
                    throw new InvalidOperationException($"Unsupported Starship step type {step.Type}.");
            }
        }
    }

    private static List<StarshipEventChoiceSnapshot> FilterChoices(
        IEnumerable<StarshipEventChoiceSnapshot> pool,
        ICollection<string> flags,
        StarshipShipSystemsSnapshot? shipSystems = null,
        string eventType = "") =>
        pool.Where(choice => string.IsNullOrEmpty(choice.GrantsFlag) ||
                             !flags.Contains(choice.GrantsFlag, StringComparer.OrdinalIgnoreCase))
            .Where(choice => shipSystems == null || CanAffordShipChoice(shipSystems, eventType, choice))
            .ToList();

    private static List<StarshipEventChoiceSnapshot> ShuffleChoices(
        List<StarshipEventChoiceSnapshot> choices,
        int seed,
        int sequence,
        string stepKey)
    {
        if (choices.Count <= 1) return choices;
        var list = new List<StarshipEventChoiceSnapshot>(choices);
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = StarshipExpeditionStory.StableIndex(seed, sequence, $"choice-shuffle:{stepKey}:{i}", i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }

    private static string ResolveChosenRoute(StarshipEventChoiceSnapshot? choice, string? resolvedChoiceId)
    {
        if (!string.IsNullOrWhiteSpace(choice?.TargetRoute))
        {
            var trimmed = choice.TargetRoute.Trim();
            return string.Equals(trimmed, StarshipEventCatalog.UnchartedRoute, StringComparison.OrdinalIgnoreCase)
                ? StarshipEventCatalog.UnchartedRoute
                : StarshipEventCatalog.CanonicalizeRoute(trimmed);
        }

        return resolvedChoiceId?.Trim().ToLowerInvariant() switch
        {
            "frontier" or "detour" or "survey route" => StarshipEventCatalog.FrontierRoute,
            "uncharted" => StarshipEventCatalog.UnchartedRoute,
            "core" or "direct" or "direct route" => StarshipEventCatalog.CoreRoute,
            _ => StarshipEventCatalog.CoreRoute
        };
    }

    private static List<StarshipEventChoiceSnapshot> BuildRouteChoicePool(
        StarshipExpeditionSnapshot snapshot,
        StarshipEventDefinition definition)
    {
        if (snapshot.RoutePool.Count == 0) return definition.Choices;
        var choices = definition.Choices
            .Where(choice => string.IsNullOrWhiteSpace(choice.TargetRoute) ||
                snapshot.RoutePool.Contains(choice.TargetRoute, StringComparer.OrdinalIgnoreCase) ||
                !StarshipExpeditionSettings.BuiltInRoutes.Contains(choice.TargetRoute, StringComparer.OrdinalIgnoreCase))
            .ToList();

        foreach (var customRoute in snapshot.RoutePool.Where(route =>
                     !StarshipExpeditionSettings.BuiltInRoutes.Contains(route, StringComparer.OrdinalIgnoreCase)))
        {
            if (choices.Count >= StarshipEventCatalog.MaximumChoices) break;
            if (choices.Any(choice => string.Equals(choice.TargetRoute, customRoute, StringComparison.OrdinalIgnoreCase)))
                continue;
            choices.Add(new StarshipEventChoiceSnapshot
            {
                ChoiceId = ToRouteChoiceId(customRoute, choices),
                Label = $"Take the {customRoute}",
                TargetRoute = customRoute
            });
        }

        if (choices.Count < 2)
        {
            foreach (var fallbackRoute in snapshot.RoutePool)
            {
                if (choices.Count >= StarshipEventCatalog.MaximumChoices) break;
                if (choices.Any(choice => string.Equals(choice.TargetRoute, fallbackRoute, StringComparison.OrdinalIgnoreCase)))
                    continue;
                choices.Add(new StarshipEventChoiceSnapshot
                {
                    ChoiceId = ToRouteChoiceId(fallbackRoute, choices),
                    Label = $"Take the {fallbackRoute}",
                    TargetRoute = fallbackRoute
                });
                if (choices.Count >= 2) break;
            }
        }

        return choices.Count > 0 ? choices : definition.Choices;
    }

    private static List<StarshipEventChoiceSnapshot> AddRouteHints(
        StarshipExpeditionSnapshot snapshot,
        List<StarshipEventChoiceSnapshot> choices)
    {
        var catalog = snapshot.EventCatalog ?? StarshipEventCatalog.CreateDefaults();
        IReadOnlyCollection<string> sectors = snapshot.SectorPool.Count > 0 ? snapshot.SectorPool : [snapshot.CurrentSector];
        var encounters = choices
            .Select(choice => StarshipEventCatalog.GetPossibleEvents(catalog, ResolveChosenRoute(choice, choice.ChoiceId), sectors))
            .ToList();
        var shared = encounters
            .SelectMany(events => events.Select(definition => definition.EventType))
            .CountBy(eventType => eventType)
            .Where(item => item.Value == choices.Count)
            .Select(item => item.Key)
            .ToHashSet(StringComparer.Ordinal);
        if (encounters.All(events => events.Count == shared.Count)) return choices;

        return [.. choices.Select((choice, index) =>
        {
            if (!string.IsNullOrWhiteSpace(choice.Hint) || encounters[index].Count == 0) return choice;
            var titles = encounters[index].OrderBy(definition => shared.Contains(definition.EventType))
                .ThenBy(definition => StarshipExpeditionStory.StableIndex(snapshot.Seed, snapshot.NextEventSequence,
                    $"route-hint:{choice.ChoiceId}:{definition.EventType}", int.MaxValue))
                .Take(2).Select(definition => definition.Title);
            return choice with { Hint = $"May encounter: {string.Join(", ", titles)}" };
        })];
    }

    private static string ToRouteChoiceId(string routeName, IReadOnlyCollection<StarshipEventChoiceSnapshot> existingChoices)
    {
        var chars = routeName.Trim().ToLowerInvariant()
            .Select(ch => char.IsAsciiLetterOrDigit(ch) ? ch : '-')
            .ToArray();
        var slug = string.Join("-", new string(chars).Split('-', StringSplitOptions.RemoveEmptyEntries));
        if (string.IsNullOrEmpty(slug) || !char.IsAsciiLetter(slug[0])) slug = "route-" + slug;
        if (slug.Length > 32) slug = slug[..32].TrimEnd('-');
        var candidate = slug;
        var suffix = 2;
        while (existingChoices.Any(choice => string.Equals(choice.ChoiceId, candidate, StringComparison.OrdinalIgnoreCase)))
            candidate = $"{slug}-{suffix++}";
        return candidate;
    }

    private static bool CanAffordShipChoice(StarshipShipSystemsSnapshot state, string eventType, StarshipEventChoiceSnapshot choice) =>
        StarshipShipSystems.CanAfford(state, eventType == "StationStop"
            ? StarshipShipSystems.GetStationEffect(state, choice.ChoiceId)
            : choice.ShipEffect ?? new());

    private bool AdvanceEventStepLocked(
        StarshipExpeditionSnapshot snapshot,
        StarshipExpeditionEventSnapshot currentEvent,
        StarshipEventChoiceSnapshot choice,
        int voteCount,
        IReadOnlyList<string> voterNames,
        DateTimeOffset now,
        bool allowGraphAdvance = true)
    {
        var graphEvent = currentEvent.StepDefinitions.Count > 0;
        currentEvent.Path.Add(new StarshipEventPathStepSnapshot
        {
            StepNumber = currentEvent.StepNumber,
            StepId = graphEvent ? currentEvent.CurrentStepId : string.Empty,
            StepType = graphEvent ? StarshipEventStepType.Vote.ToString() : string.Empty,
            ChoiceId = choice.ChoiceId,
            Label = choice.Label,
            VoteCount = voteCount
        });
        currentEvent.ResolvedChoiceId = choice.ChoiceId;
        if (graphEvent) currentEvent.ResolvedStepId = currentEvent.CurrentStepId;
        if (!string.IsNullOrEmpty(choice.GrantsFlag)) currentEvent.Flags.Add(choice.GrantsFlag);
        currentEvent.SuccessChanceModifierPercent += choice.SuccessChanceModifierPercent;
        currentEvent.RewardMultiplierPercent = StarshipRewardResolver.CombinePercent(currentEvent.RewardMultiplierPercent, choice.RewardMultiplierPercent);
        currentEvent.RiskMultiplierPercent = StarshipRewardResolver.CombinePercent(currentEvent.RiskMultiplierPercent, choice.RiskMultiplierPercent);

        var note = new List<string>();
        if (choice.RevealsRarity)
        {
            var profile = GetRewardProfile(snapshot, currentEvent.EventType);
            if (profile != null && StarshipRewardResolver.ChooseEventTier(snapshot, currentEvent, profile) is { } revealedTier)
            {
                currentEvent.RevealedRarity = revealedTier.Name;
                currentEvent.RevealedRarityColor = revealedTier.Color;
            }
        }

        var story = StarshipExpeditionStory.Render(choice.Story, currentEvent, snapshot.Seed, voterNames, currentEvent.RevealedRarity);
        note.Add(story.Length > 0 ? story : $"Crew chose: {choice.Label}.");
        if (choice.RevealsRarity)
        {
            note.Add(currentEvent.RevealedRarity == null
                ? "The scan finds nothing of value."
                : $"Scan complete: this is a {currentEvent.RevealedRarity} find.");
        }

        var effects = StarshipExpeditionNarrative.DescribeEffects(choice);
        if (!choice.RevealsRarity && effects.Length > 0) note.Add($"Effect: {effects}.");
        currentEvent.StepNote = string.Join(" ", note);
        AppendActivityLocked(snapshot, StarshipActivityKinds.StepAdvanced, currentEvent.StepNote, string.Join(", ", voterNames), now);
        if (choice.RevealsRarity && currentEvent.RevealedRarity != null)
            AppendActivityLocked(snapshot, StarshipActivityKinds.RarityRevealed, $"{currentEvent.RevealedRarity} find revealed", string.Empty, now);
        currentEvent.Votes.Clear();
        currentEvent.PendingRiskConfirmations.Clear();
        if (graphEvent)
        {
            if (allowGraphAdvance && !string.IsNullOrWhiteSpace(choice.NextStepId))
                return EnterGraphStepLocked(snapshot, currentEvent, choice.NextStepId, now);
            return false;
        }

        currentEvent.StepNumber++;
        currentEvent.Choices = ShuffleChoices(FilterChoices(currentEvent.ChoicePool, currentEvent.Flags,
            snapshot.ShipSystems is { IntegrationEnabled: true } state ? state : null, currentEvent.EventType),
            snapshot.Seed, currentEvent.Sequence, $"step:{currentEvent.StepNumber}");
        currentEvent.OpenedAtUtc = now;
        currentEvent.ClosesAtUtc = now.AddSeconds(snapshot.EventVoteDurationSeconds);
        return true;
    }

    /// <returns><c>true</c> when the event finished; <c>false</c> when it advanced to another step.</returns>
    private bool ResolveCurrentEventLocked(StarshipExpeditionSnapshot snapshot, DateTimeOffset now)
    {
        var currentEvent = snapshot.CurrentEvent ?? throw new InvalidOperationException("There is no open event to resolve.");
        var graphEvent = currentEvent.StepDefinitions.Count > 0;
        var currentStep = graphEvent
            ? currentEvent.StepDefinitions.FirstOrDefault(step => step.StepId == currentEvent.CurrentStepId)
                ?? throw new InvalidDataException($"Active Starship step '{currentEvent.CurrentStepId}' is missing.")
            : null;
        var resolveVote = !currentEvent.StepEntryFailed && (!graphEvent || currentStep!.Type == StarshipEventStepType.Vote);
        StarshipCrewRoles.RecordStepVoters(currentEvent);
        StarshipCrewRoles.ApplyStepModifiers(snapshot, currentEvent);
        var voteCounts = resolveVote
            ? currentEvent.Votes.GroupBy(vote => vote.ChoiceId, StringComparer.OrdinalIgnoreCase)
                .Select(group => new { ChoiceId = group.Key, Count = group.Count() }).ToList()
            : [];
        var maxVotes = voteCounts.Count == 0 ? 0 : voteCounts.Max(vote => vote.Count);
        var leaders = voteCounts.Where(vote => vote.Count == maxVotes).Select(vote => vote.ChoiceId).ToList();
        var winningId = resolveVote
            ? leaders.Count switch
            {
                0 => currentEvent.DefaultChoiceId,
                1 => leaders[0],
                _ => StarshipCrewRoles.ChooseCaptainTieBreak(snapshot, currentEvent, leaders) ??
                    leaders[GetDeterministicIndex(snapshot.Seed, currentEvent.Sequence, $"tie-break:{currentEvent.StepNumber}", leaders.Count)]
            }
            : currentEvent.ResolvedChoiceId ?? string.Empty;
        var winningChoice = resolveVote
            ? currentEvent.Choices.FirstOrDefault(choice =>
                string.Equals(choice.ChoiceId, winningId, StringComparison.OrdinalIgnoreCase))
            : null;
        if (snapshot.ShipSystems is { IntegrationEnabled: true } shipSystems)
        {
            if (winningChoice != null && !CanAffordShipChoice(shipSystems, currentEvent.EventType, winningChoice))
            {
                winningId = currentEvent.DefaultChoiceId;
                winningChoice = currentEvent.ChoicePool.Concat(currentEvent.Choices).First(choice => choice.ChoiceId == winningId);
                currentEvent.Choices = FilterChoices(currentEvent.ChoicePool.Count > 0 ? currentEvent.ChoicePool : currentEvent.Choices,
                    currentEvent.Flags, shipSystems, currentEvent.EventType);
            }
            if (winningChoice != null)
            {
                var operationId = $"ship-choice:{currentEvent.EventId:N}:{currentEvent.StepNumber}:{winningId}";
                var applied = currentEvent.EventType == "StationStop"
                    ? StarshipShipSystems.ApplyStationChoice(shipSystems, operationId, winningId)
                    : StarshipShipSystems.ApplyEffect(shipSystems, operationId, winningChoice.ShipEffect ?? new());
                if (applied == StarshipShipEffectResult.InsufficientSupplies)
                    throw new InvalidOperationException("The default ship choice must remain affordable.");
                UpdateShipEventResources(currentEvent, shipSystems);
                UpdateShipResourceSuccessModifier(currentEvent, shipSystems);
            }
        }
        var hullDepleted = snapshot.ShipSystems is { IntegrationEnabled: true } activeShip && StarshipShipSystems.RequiresEmergencyReturn(activeShip);
        if (graphEvent && currentStep?.Type == StarshipEventStepType.Vote && winningChoice != null)
        {
            if (AdvanceEventStepLocked(snapshot, currentEvent, winningChoice,
                voteCounts.FirstOrDefault(vote => string.Equals(vote.ChoiceId, winningId, StringComparison.OrdinalIgnoreCase))?.Count ?? 0,
            StarshipExpeditionStory.GetVoterNames(snapshot, currentEvent, winningId), now, allowGraphAdvance: !hullDepleted))
                return false;
        }
        else if (winningChoice is { ContinuesEvent: true } && !hullDepleted)
        {
            AdvanceEventStepLocked(snapshot, currentEvent, winningChoice,
                voteCounts.FirstOrDefault(vote => string.Equals(vote.ChoiceId, winningId, StringComparison.OrdinalIgnoreCase))?.Count ?? 0,
                StarshipExpeditionStory.GetVoterNames(snapshot, currentEvent, winningId), now);
            return false;
        }

        if (winningChoice != null)
        {
            if (graphEvent) currentEvent.ResolvedStepId = currentStep!.StepId;
            currentEvent.ResolvedChoiceId = winningId;
        }
        if (currentEvent.StepEntryFailed)
            currentEvent.OutcomeResult = StarshipExpeditionNarrative.OutcomeFailure;
        if (hullDepleted && winningChoice?.EndsWithoutReward != true)
            currentEvent.OutcomeResult = StarshipExpeditionNarrative.OutcomeFailure;
        currentEvent.ResolvedAtUtc = now;
        currentEvent.PendingRiskConfirmations.Clear();
        if (!graphEvent && winningChoice != null)
            currentEvent.Path.Add(new StarshipEventPathStepSnapshot
        {
            StepNumber = currentEvent.StepNumber,
            ChoiceId = winningId,
            Label = winningChoice?.Label ?? winningId,
            VoteCount = voteCounts.FirstOrDefault(vote => string.Equals(vote.ChoiceId, winningId, StringComparison.OrdinalIgnoreCase))?.Count ?? 0
        });
        snapshot.CompletedEvents.Add(Clone(currentEvent));

        if (currentEvent.EventType == "RouteChoice")
            snapshot.CurrentRoute = ResolveChosenRoute(winningChoice, currentEvent.ResolvedChoiceId);

        if (currentEvent.EventType != "StationStop")
            snapshot.CurrentSector = GetNextSector(snapshot, currentEvent.Sequence);

        snapshot.CurrentLeg++;
        snapshot.CurrentEvent = null;
        if (snapshot.CurrentLeg >= snapshot.LegCount)
        {
            snapshot.Status = StarshipExpeditionStatus.Returned;
            snapshot.NextEventAtUtc = null;
            return true;
        }

        snapshot.Status = StarshipExpeditionStatus.Cruising;
        var interval = GetDeterministicIntervalSeconds(snapshot);
        snapshot.NextEventAtUtc = now.AddSeconds(interval);
        return true;
    }

    private void ResolveCurrentEventAndRewardsLocked(
        StarshipExpeditionSnapshot snapshot,
        DateTimeOffset now,
        IReadOnlySet<string> activeUserIds)
    {
        var eventType = snapshot.CurrentEvent?.EventType;
        var profile = GetRewardProfile(snapshot, eventType ?? string.Empty);
        if (!ResolveCurrentEventLocked(snapshot, now)) return;
        var resolvedEvent = snapshot.CompletedEvents[^1];
        var eligibleUserIds = snapshot.Crew
            .Where(member => member.EffectiveFromSequence <= resolvedEvent.Sequence && activeUserIds.Contains(member.UserId))
            .Select(member => member.UserId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (profile != null)
            resolvedEvent.EligibleRewardUserIds.AddRange(eligibleUserIds.Order(StringComparer.OrdinalIgnoreCase));
        var endStep = StarshipRewardResolver.FindTerminalEndStep(resolvedEvent);
        var finalChoice = StarshipRewardResolver.FindResolvedChoice(resolvedEvent);

        if (string.IsNullOrEmpty(resolvedEvent.OutcomeResult) &&
            (!string.IsNullOrEmpty(endStep?.FixedOutcome) || profile != null ||
             resolvedEvent.ShipContext != null && !StarshipEventCatalog.IsStructural(resolvedEvent.EventType)))
            StarshipRewardResolver.ResolveOutcome(snapshot, resolvedEvent, profile);
        if (profile != null)
            StarshipRewardResolver.ApplyRewardProfile(snapshot, resolvedEvent, profile, eligibleUserIds);

        var grantedUpgrade = endStep?.GrantedUpgrade ?? finalChoice?.GrantedUpgrade ??
            (resolvedEvent.OutcomeResult == StarshipExpeditionNarrative.OutcomeCriticalSuccess ? resolvedEvent.CriticalSuccessUpgrade : null);
        if (grantedUpgrade != null)
        {
            resolvedEvent.GrantedUpgrade = grantedUpgrade;
            if (resolvedEvent.ShipContext != null)
                resolvedEvent.ShipContext.GrantedUpgrade = grantedUpgrade;
        }

        if (snapshot.ShipSystems is { IntegrationEnabled: true } shipSystems)
        {
            ApplyShipOutcome(resolvedEvent, shipSystems);
            if (grantedUpgrade != null)
                StarshipShipSystems.GrantUpgrade(shipSystems, $"ship-upgrade:{resolvedEvent.EventId:N}", grantedUpgrade);
            StarshipShipSystems.CompleteEvent(shipSystems, resolvedEvent.EventId);
            if (StarshipShipSystems.RequiresEmergencyReturn(shipSystems))
            {
                snapshot.Status = StarshipExpeditionStatus.Returned;
                snapshot.ReturnReason = "HullDepleted";
                if (!string.IsNullOrEmpty(resolvedEvent.Sector)) snapshot.CurrentSector = resolvedEvent.Sector;
                snapshot.NextEventAtUtc = null;
                snapshot.CurrentEvent = null;
            }
        }

        if (resolvedEvent.EventType != "RouteChoice")
        {
            var targetRoute = !string.IsNullOrWhiteSpace(endStep?.TargetRoute) ? endStep!.TargetRoute : finalChoice?.TargetRoute;
            if (!string.IsNullOrWhiteSpace(targetRoute))
            {
                var trimmedRoute = targetRoute.Trim();
                var resolvedRoute = string.Equals(trimmedRoute, StarshipEventCatalog.UnchartedRoute, StringComparison.OrdinalIgnoreCase)
                    ? StarshipEventCatalog.UnchartedRoute
                    : StarshipEventCatalog.CanonicalizeRoute(trimmedRoute);
                snapshot.CurrentRoute = resolvedRoute;
                resolvedEvent.TransitionedToRoute = resolvedRoute;
            }
        }

        if (endStep?.CompletesVoyageEarly == true && snapshot.Status != StarshipExpeditionStatus.Returned)
        {
            resolvedEvent.CompletedVoyageEarly = true;
            snapshot.Status = StarshipExpeditionStatus.Returned;
            snapshot.ReturnReason = "ShortcutHome";
            snapshot.NextEventAtUtc = null;
            snapshot.CurrentEvent = null;
        }

        StarshipCrewRoles.CompleteEvent(snapshot, resolvedEvent, activeUserIds);
        var roleBonusNames = snapshot.Status == StarshipExpeditionStatus.Returned
            ? StarshipCrewRoles.PayEndOfVoyageBonus(snapshot, resolvedEvent)
            : [];
        resolvedEvent.OutcomeStory = string.Join(" ", new[]
        {
            StarshipExpeditionStory.BuildOutcomeStory(snapshot, resolvedEvent),
            StarshipCrewRoles.DescribeEffects(resolvedEvent)
        }.Where(part => part.Length > 0));
        if (profile != null)
            EnqueueRewardActions(snapshot, resolvedEvent, profile);
        AppendActivityLocked(snapshot, StarshipActivityKinds.EventResolved, StarshipExpeditionNarrative.BuildEventMessage(resolvedEvent), string.Empty, now);
        foreach (var change in resolvedEvent.RoleChanges)
            AppendActivityLocked(snapshot, StarshipActivityKinds.RoleChanged, StarshipCrewRoles.DescribeChange(change), change.DisplayName, now);
        if (roleBonusNames.Count > 0)
            AppendActivityLocked(snapshot, StarshipActivityKinds.RoleChanged, $"Role bonus paid to {string.Join(", ", roleBonusNames)}", string.Empty, now);
        if (snapshot.Status == StarshipExpeditionStatus.Returned)
        {
            snapshot.VoyageOutcome = DetermineVoyageOutcome(snapshot);
            AppendVoyageEndedActivity(snapshot, now);
        }

        if (resolvedEvent.EventType == "StationStop" || snapshot.Status == StarshipExpeditionStatus.Returned)
            QueuePayouts(snapshot, resolvedEvent.EventId);
    }

    internal static string DetermineVoyageOutcome(StarshipExpeditionSnapshot snapshot)
    {
        if (snapshot.Status == StarshipExpeditionStatus.Aborted)
            return "Aborted";
        if (snapshot.ReturnReason == "HullDepleted")
            return "HullDepleted";
        if (snapshot.ReturnReason == "ShortcutHome")
            return "ShortcutHome";
        if (snapshot.ShipSystems is { IntegrationEnabled: true } ship)
        {
            if (ship.Hull <= Math.Max(1, ship.Rules.MaximumHull * 25 / 100))
                return "LimpingHome";
            if (ship.Hull >= ship.Rules.MaximumHull * 75 / 100 &&
                snapshot.CompletedEvents.Any(item => StarshipExpeditionNarrative.IsPositiveOutcome(item.OutcomeResult)) &&
                !snapshot.CompletedEvents.Any(item => item.OutcomeResult is StarshipExpeditionNarrative.OutcomeFailure or StarshipExpeditionNarrative.OutcomeCriticalFailure))
                return "Triumphant";
        }
        return "Completed";
    }

    private static void UpdateShipEventResources(StarshipExpeditionEventSnapshot expeditionEvent, StarshipShipSystemsSnapshot state)
    {
        if (expeditionEvent.ShipContext == null) return;
        expeditionEvent.ShipContext.HullAfter = state.Hull;
        expeditionEvent.ShipContext.SuppliesAfter = state.Supplies;
    }

    private static void UpdateShipResourceSuccessModifier(StarshipExpeditionEventSnapshot expeditionEvent, StarshipShipSystemsSnapshot state)
    {
        if (expeditionEvent.ShipContext is not { } context) return;
        var bonus = (state.ActiveBonusEventId == expeditionEvent.EventId ? state.ActiveSuccessBonusPercent : 0) +
            state.ActiveUpgrades.Sum(upgrade => upgrade.SuccessChanceBonusPercent);
        var shortagePenalty = state.Supplies == 0 ? state.Rules.EmptySuppliesSuccessPenaltyPercent : 0;
        context.ResourceSuccessModifierPercent = Math.Clamp(bonus - shortagePenalty, -100, 100);
    }

    private static void ApplyShipOutcome(StarshipExpeditionEventSnapshot resolvedEvent, StarshipShipSystemsSnapshot state)
    {
        var choice = StarshipRewardResolver.FindResolvedChoice(resolvedEvent);
        var endStep = StarshipRewardResolver.FindTerminalEndStep(resolvedEvent);
        var riskPercent = endStep?.RiskMultiplierOverridePercent ??
            StarshipRewardResolver.CombinePercent(resolvedEvent.RiskMultiplierPercent, choice?.RiskMultiplierPercent ?? 100);
        var scaled = StarshipShipSystems.ResolveOutcomeEffect(state, resolvedEvent, endStep, riskPercent);
        if (scaled != null)
            StarshipShipSystems.ApplyEffect(state, $"ship-outcome:{resolvedEvent.EventId:N}", scaled);
        UpdateShipEventResources(resolvedEvent, state);
    }

    private async Task<HashSet<string>> GetActiveCrewUserIdsAsync(
        StarshipExpeditionSnapshot snapshot,
        CancellationToken cancellationToken)
    {
        if (!snapshot.ActiveCrewRewardsOnly)
            return snapshot.Crew.Select(member => member.UserId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (viewerFeature == null)
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var eligibleNames = viewerFeature.GetActiveViewers().ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (PointsSystem.IncludeSubsInActive)
        {
            foreach (var viewerName in viewerFeature.GetCurrentViewers())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!eligibleNames.Contains(viewerName) && await viewerFeature.IsSubscriber(viewerName))
                    eligibleNames.Add(viewerName);
            }
        }

        return snapshot.Crew
            .Where(member => eligibleNames.Contains(member.UserName) || eligibleNames.Contains(member.DisplayName))
            .Select(member => member.UserId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static void EnqueueRewardActions(
        StarshipExpeditionSnapshot snapshot,
        StarshipExpeditionEventSnapshot resolvedEvent,
        StarshipRewardProfile profile)
    {
        List<StarshipRewardAction> actions;
        string source;
        if (StarshipExpeditionNarrative.IsPositiveOutcome(resolvedEvent.OutcomeResult))
        {
            var tier = profile.GetTiers().FirstOrDefault(item => string.Equals(item.Name, resolvedEvent.OutcomeRarity, StringComparison.Ordinal));
            actions = tier?.Actions ?? [];
            source = tier?.Id ?? "tier";
        }
        else if (StarshipExpeditionNarrative.IsNegativeOutcome(resolvedEvent.OutcomeResult))
        {
            actions = profile.FailureActions;
            source = "failure";
        }
        else
        {
            return;
        }

        var outcomes = resolvedEvent.RewardOutcomes;
        var variables = StarshipEventVariables.ForOutcome(resolvedEvent);
        foreach (var (key, value) in StarshipEventVariables.ForShip(snapshot))
            variables[key] = value;
        variables["Game"] = "Starship Expedition";
        variables["ExpeditionId"] = snapshot.ExpeditionId.ToString();
        variables["Sector"] = resolvedEvent.Sector;
        variables["Leg"] = resolvedEvent.Sequence.ToString(CultureInfo.InvariantCulture);
        variables["AffectedCount"] = outcomes.Where(outcome => outcome.EarnedAmount > 0 || outcome.LostAmount > 0)
            .Select(outcome => outcome.UserId).Distinct(StringComparer.OrdinalIgnoreCase).Count().ToString(CultureInfo.InvariantCulture);
        variables["CrewCount"] = snapshot.Crew.Count.ToString(CultureInfo.InvariantCulture);
        variables["StartedBy"] = snapshot.StartedBy;

        for (var index = 0; index < Math.Min(actions.Count, StarshipRewardProfile.MaximumActionsPerList); index++)
        {
            var action = actions[index];
            var operationId = $"starship-action:{snapshot.ExpeditionId:N}:{resolvedEvent.EventId:N}:{source}:{index}";
            if (snapshot.PendingActions.Any(item => item.OperationId == operationId)) continue;
            snapshot.PendingActions.Add(new StarshipPendingActionSnapshot
            {
                OperationId = operationId,
                ActionId = action.ActionId,
                ActionName = action.ActionName,
                Timing = action.Timing,
                EventId = resolvedEvent.EventId,
                Variables = new Dictionary<string, string>(variables, StringComparer.OrdinalIgnoreCase)
            });
        }
    }

    private static void QueuePayouts(StarshipExpeditionSnapshot snapshot, Guid payoutEventId)
    {
        foreach (var member in snapshot.Crew)
        {
            foreach (var balance in member.UnbankedBalances.Where(balance => balance.Amount > 0))
            {
                var operationId = $"starship:{snapshot.ExpeditionId:N}:{payoutEventId:N}:{member.UserId}:{balance.PointTypeId}";
                if (!snapshot.BankedPayouts.Any(payout => string.Equals(payout.OperationId, operationId, StringComparison.Ordinal)))
                {
                    snapshot.BankedPayouts.Add(new StarshipBankedPayoutSnapshot
                    {
                        OperationId = operationId,
                        EventId = payoutEventId,
                        UserId = member.UserId,
                        UserName = member.UserName,
                        DisplayName = member.DisplayName,
                        PointTypeId = balance.PointTypeId,
                        PointTypeName = balance.PointTypeName,
                        Amount = balance.Amount
                    });
                }
                balance.Amount = 0;
            }
        }

        var banked = snapshot.BankedPayouts.Where(payout => payout.EventId == payoutEventId).ToList();
        var voyageResult = snapshot.Status switch
        {
            StarshipExpeditionStatus.Returned => "Returned",
            StarshipExpeditionStatus.Aborted => "Aborted",
            _ => "InProgress"
        };
        var settlementActionIds = snapshot.PendingActions.Where(item => item.BankEventId == payoutEventId)
            .Select(item => item.ActionId).ToHashSet();
        foreach (var pending in snapshot.PendingActions.Where(item =>
                     !item.Executed && item.BankEventId == null && item.Timing == StarshipActionTimings.AfterBank))
        {
            pending.BankEventId = payoutEventId;
            if (!settlementActionIds.Add(pending.ActionId))
                pending.Executed = true;
            pending.Variables["VoyageResult"] = voyageResult;
            pending.Variables["BankedTotal"] = StarshipRewardResolver.SumSaturating(banked.Select(payout => payout.Amount)).ToString(CultureInfo.InvariantCulture);
            pending.Variables["BankedCrewCount"] = banked.Select(payout => payout.UserId).Distinct(StringComparer.OrdinalIgnoreCase).Count().ToString(CultureInfo.InvariantCulture);
        }
    }

    private async Task ProcessPendingActionsAsync(CancellationToken cancellationToken)
    {
        if (scopeFactory == null) return;
        await _actionLock.WaitAsync(cancellationToken);
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                (string OperationId, Guid ActionId, Dictionary<string, string> Variables)? next = null;
                await _stateLock.WaitAsync(cancellationToken);
                try
                {
                    var current = _snapshot;
                    var pending = current?.PendingActions.FirstOrDefault(item => !item.Executed && IsActionReady(current, item));
                    if (pending != null)
                    {
                        var previousSnapshot = Clone(current!);
                        pending.Executed = true;
                        pending.Attempts++;
                        pending.Variables["OperationId"] = pending.OperationId;
                        await PersistMutationWithRollbackAsync(previousSnapshot, cancellationToken);
                        next = (pending.OperationId, pending.ActionId, new Dictionary<string, string>(pending.Variables, StringComparer.OrdinalIgnoreCase));
                    }
                }
                finally
                {
                    _stateLock.Release();
                }

                if (next is not { } work) break;

                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var actions = scope.ServiceProvider.GetRequiredService<IActionManagementService>();
                    var action = await actions.GetActionByIdAsync(work.ActionId);
                    if (action == null)
                    {
                        logger.LogWarning("Starship reward action {ActionId} no longer exists; skipping {OperationId}", work.ActionId, work.OperationId);
                    }
                    else
                    {
                        var runner = scope.ServiceProvider.GetRequiredService<IAction>();
                        await runner.EnqueueAction(new ConcurrentDictionary<string, string>(work.Variables, StringComparer.OrdinalIgnoreCase), action);
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed queuing Starship reward action {OperationId}; skipping to prevent duplicate dispatch", work.OperationId);
                }
            }
        }
        finally
        {
            _actionLock.Release();
        }
    }

    private static bool IsActionReady(StarshipExpeditionSnapshot snapshot, StarshipPendingActionSnapshot pending) =>
        pending.Timing != StarshipActionTimings.AfterBank ||
        pending.BankEventId is { } bankEventId &&
        snapshot.BankedPayouts.Where(payout => payout.EventId == bankEventId).All(payout => payout.IsPaid);

    private async Task PersistAndBroadcastLockedAsync(CancellationToken cancellationToken)
    {
        if (_snapshot == null) return;
        _snapshot.UpdatedAtUtc = _timeProvider.GetUtcNow();
        await stateStore.SaveAsync(_snapshot, cancellationToken);
        await BroadcastLockedAsync(cancellationToken);
    }

    private async Task BroadcastLockedAsync(CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(new
        {
            type = "expedition_state",
            snapshot = _snapshot == null ? null : StarshipExpeditionOverlaySnapshot.From(_snapshot, _timeProvider.GetUtcNow(), GetMediaUploadService()),
            appearance = await ResolveAppearanceAsync(cancellationToken)
        }, JsonOptions);
        try
        {
            await webSocketMessenger.AddToQueue(WsTopics.Starship, payload);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed broadcasting Starship Expedition state {ExpeditionId}", _snapshot?.ExpeditionId);
        }
    }

    private async Task<StarshipAppearanceSettings> ResolveAppearanceAsync(CancellationToken cancellationToken)
    {
        if (_appearance != null) return _appearance;
        try
        {
            _appearance = (await settingsStore.LoadAsync(cancellationToken)).Appearance;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not load Starship overlay appearance; using defaults");
            return new StarshipAppearanceSettings();
        }

        return _appearance;
    }

    private MediaUploadService? GetMediaUploadService()
    {
        if (_mediaUploadService != null) return _mediaUploadService;
        try
        {
            using var scope = scopeFactory?.CreateScope();
            return scope?.ServiceProvider.GetService<MediaUploadService>();
        }
        catch
        {
            return null;
        }
    }

    public Task<StarshipAppearanceSettings> GetAppearanceAsync(CancellationToken cancellationToken = default) =>
        ResolveAppearanceAsync(cancellationToken);

    public async Task RefreshAppearanceAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);
        await _stateLock.WaitAsync(cancellationToken);
        try
        {
            _appearance = null;
            _messageSettings = null;
            if (_snapshot != null)
            {
                var settings = await settingsStore.LoadAsync(cancellationToken);
                _snapshot.Messages = StarshipMessageSettings.Normalize(settings.Messages);
            }
            await BroadcastLockedAsync(cancellationToken);
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private async Task PersistMutationWithRollbackAsync(StarshipExpeditionSnapshot? previousSnapshot, CancellationToken cancellationToken)
    {
        try
        {
            await PersistAndBroadcastLockedAsync(cancellationToken);
        }
        catch
        {
            _snapshot = previousSnapshot;
            throw;
        }
    }

    private StarshipExpeditionSnapshot GetActiveSnapshot()
    {
        if (_snapshot is not { Status: StarshipExpeditionStatus.Boarding or StarshipExpeditionStatus.Cruising or StarshipExpeditionStatus.EventOpen })
            throw new InvalidOperationException("There is no active Starship Expedition.");
        return _snapshot;
    }

    private static StarshipEventDefinition GetEventDefinition(StarshipExpeditionSnapshot snapshot, int sequence)
    {
        return StarshipEventCatalog.Select(snapshot.EventCatalog ?? StarshipEventCatalog.CreateDefaults(), snapshot, sequence);
    }

    private static StarshipRewardProfile? GetRewardProfile(StarshipExpeditionSnapshot snapshot, string eventType) =>
        StarshipRewardProfile.FindForEvent(snapshot.RewardProfiles, snapshot.EventRewardProfileIds, eventType);

    private static string GetNextSector(StarshipExpeditionSnapshot snapshot, int eventSequence)
    {
        var currentSectorIndex = Array.FindIndex(snapshot.SectorPool.ToArray(), sector =>
            string.Equals(sector, snapshot.CurrentSector, StringComparison.OrdinalIgnoreCase));
        if (currentSectorIndex < 0) currentSectorIndex = 0;
        var sectorCount = snapshot.SectorPool.Count;
        if (sectorCount < 2) throw new InvalidOperationException("The expedition sector pool requires at least two sectors.");
        var offset = 1 + GetDeterministicIndex(snapshot.Seed, eventSequence, $"sector:{snapshot.CurrentRoute}", sectorCount - 1);
        return snapshot.SectorPool[(currentSectorIndex + offset) % sectorCount];
    }

    private static int GetDeterministicIntervalSeconds(StarshipExpeditionSnapshot snapshot)
    {
        var intervalRange = snapshot.MaximumEventIntervalSeconds - snapshot.MinimumEventIntervalSeconds + 1;
        return snapshot.MinimumEventIntervalSeconds + GetDeterministicIndex(snapshot.Seed, snapshot.NextEventSequence, "event-interval", intervalRange);
    }

    private static int GetDeterministicIndex(int seed, int sequence, string purpose, int count) =>
        StarshipExpeditionStory.StableIndex(seed, sequence, purpose, count);

    private static Guid CreateDeterministicEventId(Guid expeditionId, int sequence)
    {
        var input = Encoding.UTF8.GetBytes($"starship:{expeditionId:N}:{sequence}");
        var hash = SHA256.HashData(input);
        return new Guid(hash.AsSpan(0, 16));
    }

    private static Guid CreateDeterministicPreviewId(int seed)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"starship-preview:{seed}"));
        return new Guid(hash.AsSpan(0, 16));
    }

    private bool AddCrewMember(
        StarshipExpeditionSnapshot snapshot,
        string userId,
        string? userName,
        string? displayName,
        StarshipCrewEnrollmentMethod enrollmentMethod,
        int effectiveFromSequence = 0)
    {
        if (snapshot.Crew.Any(member => string.Equals(member.UserId, userId, StringComparison.OrdinalIgnoreCase))) return false;
        var now = _timeProvider.GetUtcNow();
        snapshot.Crew.Add(new StarshipCrewMemberSnapshot
        {
            UserId = userId,
            UserName = string.IsNullOrWhiteSpace(userName) ? displayName ?? userId : userName,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? userName ?? userId : displayName,
            JoinedAtUtc = now,
            EnrollmentMethod = enrollmentMethod,
            EffectiveFromSequence = effectiveFromSequence
        });
        var joined = snapshot.Crew[^1];
        AppendActivityLocked(snapshot, StarshipActivityKinds.CrewJoined,
            $"{joined.DisplayName} joined the crew - {snapshot.Crew.Count} aboard", joined.DisplayName, now);
        return true;
    }

    private static void AppendActivityLocked(StarshipExpeditionSnapshot snapshot, string kind, string text, string actor, DateTimeOffset now)
    {
        snapshot.ActivityFeed.Add(new StarshipActivityItem
        {
            Id = snapshot.NextActivityId++,
            AtUtc = now,
            Kind = kind,
            Text = text,
            Actor = actor
        });
        var excess = snapshot.ActivityFeed.Count - StarshipExpeditionOverlaySnapshot.MaximumActivityItems;
        if (excess > 0) snapshot.ActivityFeed.RemoveRange(0, excess);
    }

    private static void AppendVoyageEndedActivity(StarshipExpeditionSnapshot snapshot, DateTimeOffset now) =>
        AppendActivityLocked(snapshot, StarshipActivityKinds.VoyageEnded, StarshipExpeditionNarrative.BuildVoyageLines(snapshot)[0], string.Empty, now);

    private static int GetEffectiveFromSequence(StarshipExpeditionSnapshot snapshot) =>
        snapshot.CurrentEvent == null ? 0 : snapshot.CurrentEvent.Sequence + 1;

    private static string DescribePendingShare(StarshipExpeditionSnapshot snapshot, string userId)
    {
        var member = snapshot.Crew.FirstOrDefault(item => string.Equals(item.UserId, userId, StringComparison.OrdinalIgnoreCase));
        return member != null && snapshot.CurrentEvent != null && member.EffectiveFromSequence > snapshot.CurrentEvent.Sequence
            ? " Your vote counts now; you share rewards and losses from the next event."
            : string.Empty;
    }

    private static string RequireUserId(CommandEventArgs eventArgs)
    {
        if (!string.IsNullOrWhiteSpace(eventArgs.UserId)) return eventArgs.UserId;
        throw new InvalidOperationException("Could not identify your Twitch account for the expedition.");
    }

    private static StarshipExpeditionSnapshot Clone(StarshipExpeditionSnapshot snapshot) =>
        JsonSerializer.Deserialize<StarshipExpeditionSnapshot>(JsonSerializer.Serialize(snapshot, JsonOptions), JsonOptions)
        ?? throw new InvalidOperationException("Could not clone Starship expedition state.");

    private static StarshipExpeditionEventSnapshot Clone(StarshipExpeditionEventSnapshot expeditionEvent) =>
        JsonSerializer.Deserialize<StarshipExpeditionEventSnapshot>(JsonSerializer.Serialize(expeditionEvent, JsonOptions), JsonOptions)
        ?? throw new InvalidOperationException("Could not clone Starship event state.");

    private static void ValidateStartOptions(int legCount, int minimumEventIntervalMinutes, int maximumEventIntervalMinutes)
    {
        if (legCount is < 1 or > 24) throw new ArgumentOutOfRangeException(nameof(legCount), "Leg count must be between 1 and 24.");
        if (minimumEventIntervalMinutes is < 1 or > 120)
            throw new ArgumentOutOfRangeException(nameof(minimumEventIntervalMinutes), "Minimum event interval must be between 1 and 120 minutes.");
        if (maximumEventIntervalMinutes < minimumEventIntervalMinutes || maximumEventIntervalMinutes > 120)
            throw new ArgumentOutOfRangeException(nameof(maximumEventIntervalMinutes), "Maximum event interval must be at least the minimum and no more than 120 minutes.");
    }

    private static int? ParseOptionalInteger(IReadOnlyList<string> args, int index) =>
        index < args.Count && int.TryParse(args[index], out var parsed) ? parsed : null;

    private static string FormatStatus(StarshipExpeditionSnapshot? snapshot)
    {
        if (snapshot == null) return "No Starship Expedition is active.";
        var message = $"Starship Expedition: {snapshot.Status}, leg {snapshot.CurrentLeg}/{snapshot.LegCount}, sector {snapshot.CurrentSector}.";
        if (snapshot.ShipSystems is { IntegrationEnabled: true } ship)
            message += $" Hull: {ship.Hull}/{ship.Rules.MaximumHull}, Supplies: {ship.Supplies}/{StarshipShipSystemsSettings.MaximumResource}.";
        return message;
    }

    public async Task<List<Database.Bot.Models.Games.StarshipExpeditionHistoryRow>> GetExpeditionHistoryAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        if (scopeFactory == null) return [];
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetService<ApplicationDbContext>();
        if (context != null)
        {
            return await context.StarshipExpeditionHistory
                .AsNoTracking()
                .OrderByDescending(x => x.StartedAtUtc)
                .Take(Math.Clamp(limit, 1, 200))
                .Select(x => new Database.Bot.Models.Games.StarshipExpeditionHistoryRow
                {
                    Id = x.Id,
                    ExpeditionId = x.ExpeditionId,
                    ShipName = x.ShipName,
                    Seed = x.Seed,
                    StartedBy = x.StartedBy,
                    StartedByUserId = x.StartedByUserId,
                    StartedAtUtc = x.StartedAtUtc,
                    EndedAtUtc = x.EndedAtUtc,
                    Status = x.Status,
                    ReturnReason = x.ReturnReason,
                    TotalLegs = x.TotalLegs,
                    CompletedLegs = x.CompletedLegs,
                    CrewCount = x.CrewCount,
                    EventsSucceeded = x.EventsSucceeded,
                    EventsFailed = x.EventsFailed,
                    TotalRewardsPaid = x.TotalRewardsPaid,
                    HullRemaining = x.HullRemaining,
                    HullMaximum = x.HullMaximum,
                    SuppliesRemaining = x.SuppliesRemaining
                })
                .ToListAsync(cancellationToken);
        }

        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var items = await unitOfWork.StarshipExpeditionHistory.GetAsync(
            filter: null,
            orderBy: q => q.OrderByDescending(x => x.StartedAtUtc),
            limit: Math.Clamp(limit, 1, 200));
        return items.Select(x => new Database.Bot.Models.Games.StarshipExpeditionHistoryRow
        {
            Id = x.Id,
            ExpeditionId = x.ExpeditionId,
            ShipName = x.ShipName,
            Seed = x.Seed,
            StartedBy = x.StartedBy,
            StartedByUserId = x.StartedByUserId,
            StartedAtUtc = x.StartedAtUtc,
            EndedAtUtc = x.EndedAtUtc,
            Status = x.Status,
            ReturnReason = x.ReturnReason,
            TotalLegs = x.TotalLegs,
            CompletedLegs = x.CompletedLegs,
            CrewCount = x.CrewCount,
            EventsSucceeded = x.EventsSucceeded,
            EventsFailed = x.EventsFailed,
            TotalRewardsPaid = x.TotalRewardsPaid,
            HullRemaining = x.HullRemaining,
            HullMaximum = x.HullMaximum,
            SuppliesRemaining = x.SuppliesRemaining
        }).ToList();
    }

    public async Task<StarshipExpeditionSnapshot?> GetExpeditionHistorySnapshotAsync(Guid expeditionId, CancellationToken cancellationToken = default)
    {
        if (scopeFactory == null || expeditionId == Guid.Empty) return null;
        await using var scope = scopeFactory.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var entry = (await unitOfWork.StarshipExpeditionHistory.GetAsync(x => x.ExpeditionId == expeditionId)).FirstOrDefault();
        if (entry == null || string.IsNullOrWhiteSpace(entry.SnapshotJson)) return null;
        try
        {
            return JsonSerializer.Deserialize<StarshipExpeditionSnapshot>(entry.SnapshotJson, JsonOptions);
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Failed to deserialize snapshot JSON for expedition history {ExpeditionId}", expeditionId);
            return null;
        }
    }

    private async Task RecordExpeditionHistoryAsync(StarshipExpeditionSnapshot snapshot, CancellationToken cancellationToken)
    {
        if (scopeFactory == null || snapshot.ExpeditionId == Guid.Empty) return;
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var existing = (await unitOfWork.StarshipExpeditionHistory.GetAsync(x => x.ExpeditionId == snapshot.ExpeditionId)).FirstOrDefault();

            var endedAtUtc = (snapshot.ActivityFeed.LastOrDefault(item => item.Kind == StarshipActivityKinds.VoyageEnded)?.AtUtc ?? snapshot.UpdatedAtUtc).UtcDateTime;
            var json = JsonSerializer.Serialize(snapshot, JsonOptions);
            var eventsSucceeded = snapshot.CompletedEvents.Count(e => StarshipExpeditionNarrative.IsPositiveOutcome(e.OutcomeResult));
            var eventsFailed = snapshot.CompletedEvents.Count(e => StarshipExpeditionNarrative.IsNegativeOutcome(e.OutcomeResult));
            var totalRewardsPaid = snapshot.BankedPayouts.Where(p => p.IsPaid).Sum(p => p.Amount);

            if (existing != null)
            {
                existing.EndedAtUtc = endedAtUtc;
                existing.Status = snapshot.Status.ToString();
                existing.ReturnReason = snapshot.ReturnReason;
                existing.CompletedLegs = snapshot.CurrentLeg;
                existing.CrewCount = snapshot.Crew.Count;
                existing.EventsSucceeded = eventsSucceeded;
                existing.EventsFailed = eventsFailed;
                existing.TotalRewardsPaid = totalRewardsPaid;
                existing.HullRemaining = snapshot.ShipSystems?.Hull;
                existing.SuppliesRemaining = snapshot.ShipSystems?.Supplies;
                existing.SnapshotJson = json;
                unitOfWork.StarshipExpeditionHistory.Update(existing);
            }
            else
            {
                var entry = new Database.Bot.Models.Games.StarshipExpeditionHistoryRow
                {
                    ExpeditionId = snapshot.ExpeditionId,
                    ShipName = snapshot.Ship?.Name ?? "Unknown Ship",
                    Seed = snapshot.Seed,
                    StartedBy = snapshot.StartedBy,
                    StartedByUserId = snapshot.StartedByUserId,
                    StartedAtUtc = snapshot.StartedAtUtc.UtcDateTime,
                    EndedAtUtc = endedAtUtc,
                    Status = snapshot.Status.ToString(),
                    ReturnReason = snapshot.ReturnReason,
                    TotalLegs = snapshot.LegCount,
                    CompletedLegs = snapshot.CurrentLeg,
                    CrewCount = snapshot.Crew.Count,
                    EventsSucceeded = eventsSucceeded,
                    EventsFailed = eventsFailed,
                    TotalRewardsPaid = totalRewardsPaid,
                    HullRemaining = snapshot.ShipSystems?.Hull,
                    HullMaximum = snapshot.ShipSystems?.Rules.MaximumHull,
                    SuppliesRemaining = snapshot.ShipSystems?.Supplies,
                    SnapshotJson = json
                };
                await unitOfWork.StarshipExpeditionHistory.AddAsync(entry);
            }
            await unitOfWork.SaveChangesAsync();

            var count = await unitOfWork.StarshipExpeditionHistory.CountAsync();
            if (count > 200)
            {
                var oldest = await unitOfWork.StarshipExpeditionHistory.GetAsync(
                    orderBy: q => q.OrderBy(x => x.StartedAtUtc),
                    limit: count - 200);
                unitOfWork.StarshipExpeditionHistory.RemoveRange(oldest);
                await unitOfWork.SaveChangesAsync();
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to record Starship expedition history for {ExpeditionId}", snapshot.ExpeditionId);
        }
    }
}