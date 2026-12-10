using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands.Games.Starship;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Database.Bot.Models.Games;
using PenguinTwitchBot.Pages.Games;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record StarshipOptionDto(string Id, string Name);

public sealed record StarshipMetadataDto(
    IReadOnlyList<string> BuiltInRoutes,
    IReadOnlyList<string> BuiltInSectors,
    IReadOnlyList<string> RewardEventTypes,
    IReadOnlyList<string> SubjectStyles,
    IReadOnlyList<string> ObjectKinds,
    IReadOnlyList<string> FontFamilies,
    IReadOnlyDictionary<string, string> OverlayDisplayModes,
    IReadOnlyList<string> BuiltInEventTypes,
    IReadOnlyList<string> StructuralEventTypes,
    IReadOnlyList<string> AllOutcomes,
    IReadOnlyDictionary<string, StarshipShipEffect?> DefaultShipFailureEffects,
    int MaximumLegCount,
    int MaximumEventIntervalLimitMinutes,
    int MaximumCustomRoutes,
    int MaximumCustomSectors,
    int MaximumChoices,
    int MaximumTotalSteps,
    int MaximumPathSteps);

public sealed record StarshipAdminStateDto(
    bool DropGamesEnabled,
    string OverlayKey,
    StarshipExpeditionSettings Settings,
    StarshipMessageSettings DefaultMessages,
    StarshipExpeditionSnapshot? LiveSnapshot,
    IReadOnlyList<StarshipOptionDto> PointTypes,
    IReadOnlyList<StarshipOptionDto> Actions,
    StarshipMetadataDto Metadata,
    string? Warning = null);

public sealed record StarshipSaveEventRequest(
    StarshipEventDefinition Draft,
    string? OriginalId = null,
    StarshipRewardProfile? OwnedProfile = null);

public sealed record StarshipEventPreviewRequest(
    StarshipEventDefinition Draft,
    string? OriginalId = null,
    StarshipRewardProfile? OwnedProfile = null,
    int SampleSeed = 12345);

public sealed record StarshipEventPreviewResponse(
    bool Valid,
    string? ValidationError,
    string? RenderedTitle,
    string? RenderedDescription,
    string? SampleSuccessStory,
    string? SampleFailureStory,
    IReadOnlyList<string> ReachablePaths,
    string? ShipSummary,
    IReadOnlyList<StarshipEventPreviewChoiceDto> Choices);

public sealed record StarshipEventPreviewChoiceDto(
    string StepId,
    string StepType,
    string Label,
    string Effect,
    string Story,
    string NextStepId,
    bool IsDefault);

public sealed record StarshipImportEventsRequest(string Json);

public sealed record StarshipImportEventsResponse(
    int ImportedCount,
    IReadOnlyList<string> ImportedEventTypes,
    StarshipAdminStateDto State);

public sealed record StarshipRoutePreviewRequest(
    StarshipExpeditionSettings Settings,
    int Seed = 12345,
    StarshipPreviewVoterPolicy VoterPolicy = StarshipPreviewVoterPolicy.Default);

public sealed record StarshipBalanceTestRequest(
    StarshipExpeditionSettings Settings,
    int RunCount = 500,
    int FirstSeed = 0,
    StarshipPreviewVoterPolicy VoterPolicy = StarshipPreviewVoterPolicy.Default);

public sealed record StarshipBalanceTestSummaryDto(
    int Runs,
    int StationVisits,
    int RepairWindows,
    int Failures,
    int RandomEvents,
    int EarlyReturns,
    double FailureRatePercent,
    double AverageHullLost,
    double AverageEndingHull,
    double AverageEndingSupplies);

public sealed record StarshipHistoryRowDto(
    Guid ExpeditionId,
    string ShipName,
    int Seed,
    string Status,
    string? ReturnReason,
    string StartedBy,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? EndedAtUtc,
    int CompletedLegs,
    int TotalLegs,
    int CrewCount,
    int EventsSucceeded,
    int EventsFailed,
    int? HullRemaining,
    int? HullMaximum,
    int? SuppliesRemaining,
    long TotalRewardsPaid);

public sealed record StarshipHistoryDetailDto(
    StarshipHistoryRowDto Row,
    StarshipExpeditionSnapshot Snapshot);

[ApiController]
[Route("api/v1/admin/games/starship")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class StarshipAdminController(
    IStarshipExpeditionSettingsStore settingsStore,
    IStarshipExpeditionService expeditionService,
    IActionManagementService actionManagement,
    IPointsSystem pointsSystem,
    IOverlaySecurityService overlaySecurityService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    ILogger<StarshipAdminController> logger) : ControllerBase
{
    private static readonly SemaphoreSlim SettingsWriteLock = new(1, 1);

    [HttpGet]
    [ProducesResponseType(typeof(StarshipAdminStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StarshipAdminStateDto>> GetState(CancellationToken cancellationToken)
    {
        var settings = StarshipExpeditionSettings.NormalizeAndValidate(await settingsStore.LoadAsync(cancellationToken));
        return Ok(await BuildStateAsync(settings, null, cancellationToken));
    }

    [HttpPut("sections/{section}")]
    [ProducesResponseType(typeof(StarshipAdminStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StarshipAdminStateDto>> SaveSection(
        string section,
        [FromBody] StarshipExpeditionSettings incoming,
        CancellationToken cancellationToken)
    {
        if (incoming == null)
        {
            return Problem(title: "Invalid settings", detail: "Starship settings payload is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        StarshipExpeditionSettings candidate;
        await SettingsWriteLock.WaitAsync(cancellationToken);
        try
        {
            var persisted = StarshipExpeditionSettings.NormalizeAndValidate(await settingsStore.LoadAsync(cancellationToken));
            candidate = StarshipEventEditing.Copy(persisted);

            switch (section.Trim().ToLowerInvariant())
            {
                case "expedition":
                    candidate.LegCount = incoming.LegCount;
                    candidate.MinimumEventIntervalMinutes = incoming.MinimumEventIntervalMinutes;
                    candidate.MaximumEventIntervalMinutes = incoming.MaximumEventIntervalMinutes;
                    candidate.StationIntervalLegs = incoming.StationIntervalLegs;
                    candidate.EventVoteDurationSeconds = incoming.EventVoteDurationSeconds;
                    candidate.BoardingDurationSeconds = incoming.BoardingDurationSeconds;
                    candidate.GameEnabled = incoming.GameEnabled;
                    candidate.ActiveCrewRewardsOnly = incoming.ActiveCrewRewardsOnly;
                    candidate.ControlCommandMinimumRank = incoming.ControlCommandMinimumRank;
                    break;

                case "ship-systems":
                    candidate.ShipSystems = StarshipEventEditing.Copy(incoming.ShipSystems);
                    break;

                case "routes":
                    ValidateStringList(incoming.CustomRoutes, "CustomRoutes");
                    ValidateStringList(incoming.DisabledBuiltInRoutes, "DisabledBuiltInRoutes");
                    ValidateStringList(incoming.EventOnlyRoutes, "EventOnlyRoutes");
                    candidate.CustomRoutes = [.. (incoming.CustomRoutes ?? [])];
                    candidate.DisabledBuiltInRoutes = [.. (incoming.DisabledBuiltInRoutes ?? [])];
                    candidate.EventOnlyRoutes = [.. (incoming.EventOnlyRoutes ?? [])];
                    break;

                case "sectors":
                    ValidateStringList(incoming.CustomSectors, "CustomSectors");
                    ValidateStringList(incoming.DisabledBuiltInSectors, "DisabledBuiltInSectors");
                    candidate.CustomSectors = [.. (incoming.CustomSectors ?? [])];
                    candidate.DisabledBuiltInSectors = [.. (incoming.DisabledBuiltInSectors ?? [])];
                    break;

                case "reward-profiles":
                    ValidateRewardProfilesAndBindings(incoming);
                    candidate.RewardProfiles = StarshipEventEditing.Copy(incoming.RewardProfiles ?? []);
                    candidate.EventRewardProfileIds = new(incoming.EventRewardProfileIds ?? [], StringComparer.OrdinalIgnoreCase);
                    SyncEventCatalogProfileIds(candidate, incoming);
                    break;

                case "appearance":
                    candidate.Appearance = StarshipEventEditing.Copy(incoming.Appearance);
                    break;

                case "messages":
                    candidate.AnnounceSessionStatusInChat = incoming.AnnounceSessionStatusInChat;
                    candidate.SessionStartChatMessageTemplate = incoming.SessionStartChatMessageTemplate;
                    candidate.SessionEndChatMessageTemplate = incoming.SessionEndChatMessageTemplate;
                    candidate.Messages = StarshipEventEditing.Copy(incoming.Messages);
                    break;

                case "audio":
                    candidate.BoardingOpenSound = StarshipEventEditing.Copy(incoming.BoardingOpenSound);
                    candidate.EmergencyReturnSound = StarshipEventEditing.Copy(incoming.EmergencyReturnSound);
                    candidate.EventTypeOpenSounds = StarshipEventEditing.Copy(incoming.EventTypeOpenSounds ?? []);
                    break;

                default:
                    return Problem(title: "Unknown section", detail: $"Unknown Starship settings section '{section}'.", statusCode: StatusCodes.Status400BadRequest);
            }

            candidate = StarshipExpeditionSettings.NormalizeAndValidate(candidate);
            await settingsStore.SaveAsync(candidate, cancellationToken);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Problem(title: "Invalid Starship settings", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        finally
        {
            SettingsWriteLock.Release();
        }

        var warning = await RefreshAppearanceSafeAsync(cancellationToken);
        return Ok(await BuildStateAfterCommitAsync(candidate, warning, cancellationToken));
    }

    [HttpPost("reset")]
    [ProducesResponseType(typeof(StarshipAdminStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StarshipAdminStateDto>> ResetAll(CancellationToken cancellationToken)
    {
        StarshipExpeditionSettings reset;
        await SettingsWriteLock.WaitAsync(cancellationToken);
        try
        {
            reset = await settingsStore.ResetToDefaultsAsync(cancellationToken);
        }
        finally
        {
            SettingsWriteLock.Release();
        }

        var warning = await RefreshAppearanceSafeAsync(cancellationToken);
        return Ok(await BuildStateAfterCommitAsync(reset, warning, cancellationToken));
    }

    [HttpPost("events")]
    [ProducesResponseType(typeof(StarshipAdminStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StarshipAdminStateDto>> SaveEvent(
        [FromBody] StarshipSaveEventRequest request,
        CancellationToken cancellationToken)
    {
        if (request?.Draft == null)
        {
            return Problem(title: "Invalid event", detail: "Event definition is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        StarshipExpeditionSettings candidate;
        await SettingsWriteLock.WaitAsync(cancellationToken);
        try
        {
            ValidateDraftCollections(request.Draft);
            if (request.OwnedProfile != null)
            {
                ValidateRewardProfile(request.OwnedProfile, "OwnedProfile");
            }

            var persisted = StarshipExpeditionSettings.NormalizeAndValidate(await settingsStore.LoadAsync(cancellationToken));
            StarshipEventEditing.ValidateDraft(persisted, request.Draft, request.OriginalId, request.OwnedProfile);

            candidate = StarshipEventEditing.Copy(persisted);
            if (request.OwnedProfile != null &&
                candidate.RewardProfiles.All(p => !string.Equals(p.Id, request.OwnedProfile.Id, StringComparison.OrdinalIgnoreCase)))
            {
                candidate.RewardProfiles.Add(StarshipEventEditing.Copy(request.OwnedProfile));
            }

            var index = request.OriginalId == null
                ? -1
                : candidate.EventCatalog.FindIndex(item => item.EventType == request.OriginalId);
            if (index < 0)
            {
                candidate.EventCatalog.Add(StarshipEventEditing.Copy(request.Draft));
            }
            else
            {
                candidate.EventCatalog[index] = StarshipEventEditing.Copy(request.Draft);
            }

            candidate = StarshipExpeditionSettings.NormalizeAndValidate(candidate);
            await settingsStore.SaveAsync(candidate, cancellationToken);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Problem(title: "Invalid Starship event", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        finally
        {
            SettingsWriteLock.Release();
        }

        var warning = await RefreshAppearanceSafeAsync(cancellationToken);
        return Ok(await BuildStateAfterCommitAsync(candidate, warning, cancellationToken));
    }

    [HttpDelete("events/{eventType}")]
    [ProducesResponseType(typeof(StarshipAdminStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StarshipAdminStateDto>> DeleteEvent(string eventType, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(eventType))
        {
            return Problem(title: "Invalid event ID", detail: "Event type is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (StarshipEventCatalog.IsBuiltIn(eventType))
        {
            return Problem(title: "Cannot delete built-in event", detail: $"Built-in event '{eventType}' cannot be deleted. Disable it instead.", statusCode: StatusCodes.Status400BadRequest);
        }

        StarshipExpeditionSettings candidate;
        await SettingsWriteLock.WaitAsync(cancellationToken);
        try
        {
            var persisted = StarshipExpeditionSettings.NormalizeAndValidate(await settingsStore.LoadAsync(cancellationToken));
            candidate = StarshipEventEditing.Copy(persisted);
            var removed = candidate.EventCatalog.RemoveAll(item => string.Equals(item.EventType, eventType, StringComparison.OrdinalIgnoreCase));
            if (removed == 0)
            {
                return Problem(title: "Not found", detail: $"Event '{eventType}' was not found.", statusCode: StatusCodes.Status404NotFound);
            }

            candidate = StarshipExpeditionSettings.NormalizeAndValidate(candidate);
            await settingsStore.SaveAsync(candidate, cancellationToken);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Problem(title: "Could not delete event", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        finally
        {
            SettingsWriteLock.Release();
        }

        var warning = await RefreshAppearanceSafeAsync(cancellationToken);
        return Ok(await BuildStateAfterCommitAsync(candidate, warning, cancellationToken));
    }

    [HttpPost("events/validate-preview")]
    [ProducesResponseType(typeof(StarshipEventPreviewResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<StarshipEventPreviewResponse>> ValidateAndPreviewEvent(
        [FromBody] StarshipEventPreviewRequest request,
        CancellationToken cancellationToken)
    {
        if (request?.Draft == null)
        {
            return Ok(new StarshipEventPreviewResponse(false, "Event draft is required.", null, null, null, null, [], null, []));
        }

        var settings = StarshipExpeditionSettings.NormalizeAndValidate(await settingsStore.LoadAsync(cancellationToken));
        try
        {
            ValidateDraftCollections(request.Draft);
            if (request.OwnedProfile != null)
            {
                ValidateRewardProfile(request.OwnedProfile, "OwnedProfile");
            }
            StarshipEventEditing.ValidateDraft(settings, request.Draft, request.OriginalId, request.OwnedProfile);

            var candidate = StarshipEventEditing.Copy(settings);
            if (request.OwnedProfile != null &&
                candidate.RewardProfiles.All(p => !string.Equals(p.Id, request.OwnedProfile.Id, StringComparison.OrdinalIgnoreCase)))
            {
                candidate.RewardProfiles.Add(StarshipEventEditing.Copy(request.OwnedProfile));
            }

            var draft = StarshipEventEditing.Copy(request.Draft);
            var sampleSector = (draft.AllowedSectors ?? []).FirstOrDefault() ?? candidate.GetEffectiveSectors().FirstOrDefault() ?? "Outer Rim";
            var sampleSubject = (draft.SubjectNames ?? []).FirstOrDefault() ?? "Unknown Signal";
            var previewSnapshot = new StarshipExpeditionEventSnapshot
            {
                Sequence = 1,
                EventType = draft.EventType,
                Title = draft.Title,
                Description = draft.Description,
                Sector = sampleSector,
                Subject = sampleSubject,
                SuccessStory = draft.SuccessStory,
                FailureStory = draft.FailureStory,
                DefaultChoiceId = draft.DefaultChoiceId,
                Choices = (draft.Choices ?? []).Select(c => new StarshipEventChoiceSnapshot
                {
                    ChoiceId = c.ChoiceId,
                    Label = c.Label,
                    Story = c.Story,
                    Hint = c.Hint,
                    SuccessChanceModifierPercent = c.SuccessChanceModifierPercent,
                    RewardMultiplierPercent = c.RewardMultiplierPercent,
                    RiskMultiplierPercent = c.RiskMultiplierPercent,
                    RevealsRarity = c.RevealsRarity,
                    EndsWithoutReward = c.EndsWithoutReward,
                    ContinuesEvent = c.ContinuesEvent,
                    NextStepId = c.NextStepId,
                    ShipEffect = c.ShipEffect,
                    GrantedUpgrade = c.GrantedUpgrade
                }).ToList()
            };

            var renderedTitle = StarshipExpeditionStory.Render(draft.Title, previewSnapshot, request.SampleSeed, ["Viewer"], "Rare");
            var renderedDesc = StarshipExpeditionStory.Render(draft.Description, previewSnapshot, request.SampleSeed, ["Viewer"], "Rare");
            var successStory = string.IsNullOrWhiteSpace(draft.SuccessStory)
                ? null
                : StarshipExpeditionStory.Render(draft.SuccessStory, previewSnapshot, request.SampleSeed, ["Viewer"], "Rare");
            var failureStory = string.IsNullOrWhiteSpace(draft.FailureStory)
                ? null
                : StarshipExpeditionStory.Render(draft.FailureStory, previewSnapshot, request.SampleSeed, ["Viewer"], "Rare");

            var paths = BuildReachablePaths(draft);
            var choices = new List<StarshipEventPreviewChoiceDto>();
            if (draft.Steps is { Count: > 0 })
            {
                foreach (var step in draft.Steps)
                {
                    if (step.Type == StarshipEventStepType.Vote)
                    {
                        foreach (var c in step.Choices ?? [])
                        {
                            var snapChoice = new StarshipEventChoiceSnapshot
                            {
                                ChoiceId = c.ChoiceId,
                                Label = c.Label,
                                Story = c.Story,
                                SuccessChanceModifierPercent = c.SuccessChanceModifierPercent,
                                RewardMultiplierPercent = c.RewardMultiplierPercent,
                                RiskMultiplierPercent = c.RiskMultiplierPercent,
                                RevealsRarity = c.RevealsRarity,
                                EndsWithoutReward = c.EndsWithoutReward,
                                ContinuesEvent = c.ContinuesEvent,
                                ShipEffect = c.ShipEffect,
                                GrantedUpgrade = c.GrantedUpgrade
                            };
                            choices.Add(new StarshipEventPreviewChoiceDto(
                                step.StepId,
                                step.Type.ToString(),
                                c.Label,
                                StarshipExpeditionNarrative.DescribeEffects(snapChoice),
                                StarshipExpeditionStory.Render(c.Story, previewSnapshot, request.SampleSeed, ["Viewer"], "Rare"),
                                c.NextStepId ?? string.Empty,
                                step.DefaultChoiceId == c.ChoiceId));
                        }
                    }
                    else
                    {
                        choices.Add(new StarshipEventPreviewChoiceDto(
                            step.StepId,
                            step.Type.ToString(),
                            step.Type == StarshipEventStepType.End ? "Terminal outcome" : "Automatic step",
                            step.Type == StarshipEventStepType.Automatic ? $"Continues to {step.NextStepId}" : (step.FixedOutcome ?? "Rolls normally"),
                            StarshipExpeditionStory.Render(step.Narrative ?? step.Prompt ?? string.Empty, previewSnapshot, request.SampleSeed, ["Viewer"], "Rare"),
                            step.NextStepId ?? string.Empty,
                            false));
                    }
                }
            }
            else
            {
                foreach (var c in previewSnapshot.Choices)
                {
                    choices.Add(new StarshipEventPreviewChoiceDto(
                        "main",
                        "Vote",
                        c.Label,
                        StarshipExpeditionNarrative.DescribeEffects(c),
                        StarshipExpeditionStory.Render(c.Story, previewSnapshot, request.SampleSeed, ["Viewer"], "Rare"),
                        string.Empty,
                        draft.DefaultChoiceId == c.ChoiceId));
                }
            }

            string? shipSummary = null;
            var ship = StarshipShipSystems.Create(candidate.ShipSystems);
            if (ship != null)
            {
                var effectiveRewardProfile = candidate.GetRewardProfile(draft.EventType);
                previewSnapshot.ShipContext = StarshipShipSystems.CreateEventContext(ship, previewSnapshot, draft, effectiveRewardProfile);
                var disclosure = StarshipShipEventDisclosure.From(
                    new StarshipExpeditionSnapshot { ShipSystems = ship },
                    previewSnapshot,
                    effectiveRewardProfile);
                if (disclosure != null)
                {
                    shipSummary = $"Hull {disclosure.Hull}/{disclosure.MaximumHull}; Supplies {disclosure.Supplies}/100; resource success modifier {disclosure.ResourceSuccessModifierPercent} pp";
                }
            }

            return Ok(new StarshipEventPreviewResponse(
                true,
                null,
                renderedTitle,
                renderedDesc,
                successStory,
                failureStory,
                paths,
                shipSummary,
                choices));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Ok(new StarshipEventPreviewResponse(false, ex.Message, null, null, null, null, [], null, []));
        }
    }

    [HttpGet("events/export")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> ExportCatalog(CancellationToken cancellationToken)
    {
        var settings = StarshipExpeditionSettings.NormalizeAndValidate(await settingsStore.LoadAsync(cancellationToken));
        return Ok(new { json = StarshipEventEditing.ExportCatalog(settings) });
    }

    [HttpGet("events/{eventType}/export")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> ExportEvent(string eventType, CancellationToken cancellationToken)
    {
        var settings = StarshipExpeditionSettings.NormalizeAndValidate(await settingsStore.LoadAsync(cancellationToken));
        var definition = settings.EventCatalog.FirstOrDefault(e => string.Equals(e.EventType, eventType, StringComparison.OrdinalIgnoreCase));
        if (definition == null)
        {
            return Problem(title: "Not found", detail: $"Event '{eventType}' was not found.", statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(new { json = StarshipEventEditing.Export(definition) });
    }

    [HttpPost("events/import")]
    [ProducesResponseType(typeof(StarshipImportEventsResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<StarshipImportEventsResponse>> ImportEvents(
        [FromBody] StarshipImportEventsRequest request,
        CancellationToken cancellationToken)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Json))
        {
            return Problem(title: "Invalid import", detail: "JSON content is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        StarshipExpeditionSettings candidate;
        IReadOnlyList<StarshipEventDefinition> imported;
        await SettingsWriteLock.WaitAsync(cancellationToken);
        try
        {
            var persisted = StarshipExpeditionSettings.NormalizeAndValidate(await settingsStore.LoadAsync(cancellationToken));
            imported = StarshipEventEditing.ImportMany(request.Json, persisted);
            candidate = StarshipEventEditing.Copy(persisted);
            foreach (var ev in imported)
            {
                candidate.EventCatalog.Add(ev);
            }

            candidate = StarshipExpeditionSettings.NormalizeAndValidate(candidate);
            await settingsStore.SaveAsync(candidate, cancellationToken);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Problem(title: "Import failed", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        finally
        {
            SettingsWriteLock.Release();
        }

        var warning = await RefreshAppearanceSafeAsync(cancellationToken);
        var state = await BuildStateAfterCommitAsync(candidate, warning, cancellationToken);
        return Ok(new StarshipImportEventsResponse(imported.Count, imported.Select(e => e.EventType).ToList(), state));
    }

    [HttpPost("live/{action}")]
    [ProducesResponseType(typeof(StarshipExpeditionSnapshot), StatusCodes.Status200OK)]
    public async Task<ActionResult<StarshipExpeditionSnapshot?>> LiveControl(string action, CancellationToken cancellationToken)
    {
        try
        {
            var actor = User?.Identity?.Name;
            var actorName = string.IsNullOrWhiteSpace(actor) ? "Streamer" : actor;
            switch (action.Trim().ToLowerInvariant())
            {
                case "start":
                    return Ok(await expeditionService.StartExpeditionAsync(actorName, cancellationToken: cancellationToken));
                case "advance":
                    return Ok(await expeditionService.AdvanceEventAsync(cancellationToken));
                case "stop":
                    var stopped = await expeditionService.StopExpeditionAsync(actorName, cancellationToken);
                    if (stopped == null)
                    {
                        return Problem(title: "No active voyage", detail: "No active expedition to stop.", statusCode: StatusCodes.Status409Conflict);
                    }
                    return Ok(stopped);
                default:
                    return Problem(title: "Unknown live action", detail: $"Unknown live action '{action}'.", statusCode: StatusCodes.Status400BadRequest);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Problem(title: "Expedition action failed", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("preview")]
    [ProducesResponseType(typeof(IReadOnlyList<StarshipExpeditionEventSnapshot>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<StarshipExpeditionEventSnapshot>> BuildRoutePreview([FromBody] StarshipRoutePreviewRequest request)
    {
        if (request?.Settings == null)
        {
            return Problem(title: "Invalid preview request", detail: "Settings are required.", statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            ValidateFullSettingsCollections(request.Settings);
            var normalized = StarshipExpeditionSettings.NormalizeAndValidate(StarshipEventEditing.Copy(request.Settings));
            var events = expeditionService.BuildPreview(normalized, request.Seed, request.VoterPolicy);
            return Ok(events);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Problem(title: "Preview failed", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("balance-test")]
    [ProducesResponseType(typeof(StarshipBalanceTestSummaryDto), StatusCodes.Status200OK)]
    public ActionResult<StarshipBalanceTestSummaryDto> RunBalanceTest(
        [FromBody] StarshipBalanceTestRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request?.Settings == null)
        {
            return Problem(title: "Invalid balance test request", detail: "Settings are required.", statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            ValidateFullSettingsCollections(request.Settings);
            var normalized = StarshipExpeditionSettings.NormalizeAndValidate(StarshipEventEditing.Copy(request.Settings));
            var runCount = Math.Clamp(request.RunCount, 20, 2000);
            int stationVisits = 0, repairWindows = 0, failures = 0, randomEvents = 0, earlyReturns = 0;
            long hullLost = 0, endingHull = 0, endingSupplies = 0;

            for (var i = 0; i < runCount; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var seed = unchecked(request.FirstSeed + i);
                var preview = expeditionService.BuildPreview(normalized, seed, request.VoterPolicy);
                foreach (var item in preview)
                {
                    if (item.EventType == "StationStop" && item.ShipContext is { } station)
                    {
                        stationVisits++;
                        if (station.HullBefore < normalized.ShipSystems.MaximumHull &&
                            station.SuppliesBefore >= normalized.ShipSystems.StationRepairSuppliesCost)
                        {
                            repairWindows++;
                        }
                    }
                    else if (!StarshipEventCatalog.IsStructural(item.EventType))
                    {
                        randomEvents++;
                        if (StarshipExpeditionNarrative.IsNegativeOutcome(item.OutcomeResult))
                        {
                            failures++;
                        }
                    }

                    if (item.ShipContext is { } context)
                    {
                        hullLost += Math.Max(0, context.HullBefore - context.HullAfter);
                    }
                }

                if (preview.Count < normalized.LegCount) earlyReturns++;
                endingHull += preview.LastOrDefault()?.ShipContext?.HullAfter ?? normalized.ShipSystems.StartingHull;
                endingSupplies += preview.LastOrDefault()?.ShipContext?.SuppliesAfter ?? normalized.ShipSystems.StartingSupplies;
            }

            var failureRate = randomEvents == 0 ? 0 : failures * 100d / randomEvents;
            return Ok(new StarshipBalanceTestSummaryDto(
                runCount,
                stationVisits,
                repairWindows,
                failures,
                randomEvents,
                earlyReturns,
                failureRate,
                hullLost / (double)runCount,
                endingHull / (double)runCount,
                endingSupplies / (double)runCount));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Problem(title: "Balance test failed", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpGet("history")]
    [ProducesResponseType(typeof(List<StarshipHistoryRowDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<StarshipHistoryRowDto>>> GetHistory(
        [FromQuery] int limit = 200,
        CancellationToken cancellationToken = default)
    {
        var clamped = Math.Clamp(limit, 1, 200);
        var rows = await expeditionService.GetExpeditionHistoryAsync(clamped, cancellationToken);
        return Ok(rows.Select(ToHistoryRowDto).ToList());
    }

    [HttpGet("history/{expeditionId:guid}")]
    [ProducesResponseType(typeof(StarshipHistoryDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StarshipHistoryDetailDto>> GetHistoryDetail(Guid expeditionId, CancellationToken cancellationToken)
    {
        var snapshot = await expeditionService.GetExpeditionHistorySnapshotAsync(expeditionId, cancellationToken);
        if (snapshot == null)
        {
            return Problem(title: "Not found", detail: "Expedition history details were not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var rows = await expeditionService.GetExpeditionHistoryAsync(200, cancellationToken);
        var row = rows.FirstOrDefault(r => r.ExpeditionId == expeditionId);
        var rowDto = row != null ? ToHistoryRowDto(row) : ToHistoryRowDtoFromSnapshot(snapshot);
        return Ok(new StarshipHistoryDetailDto(rowDto, snapshot));
    }

    private async Task<StarshipAdminStateDto> BuildStateAfterCommitAsync(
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

    private StarshipAdminStateDto BuildFallbackState(StarshipExpeditionSettings settings, string? warning)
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

    private async Task<StarshipAdminStateDto> BuildStateAsync(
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
            warning);
    }

    private async Task<string?> RefreshAppearanceSafeAsync(CancellationToken cancellationToken)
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

    private static StarshipHistoryRowDto ToHistoryRowDto(StarshipExpeditionHistoryRow row) => new(
        row.ExpeditionId,
        row.ShipName,
        row.Seed,
        row.Status,
        row.ReturnReason,
        row.StartedBy,
        row.StartedAtUtc,
        row.EndedAtUtc,
        row.CompletedLegs,
        row.TotalLegs,
        row.CrewCount,
        row.EventsSucceeded,
        row.EventsFailed,
        row.HullRemaining,
        row.HullMaximum,
        row.SuppliesRemaining,
        row.TotalRewardsPaid);

    private static void ValidateStringList(IReadOnlyList<string>? values, string fieldName)
    {
        if (values == null) return;
        for (var i = 0; i < values.Count; i++)
        {
            if (values[i] == null)
            {
                throw new ArgumentException($"{fieldName} contains a null entry at index {i}.");
            }
        }
    }

    private static StarshipHistoryRowDto ToHistoryRowDtoFromSnapshot(StarshipExpeditionSnapshot snapshot)
    {
        var events = snapshot.CompletedEvents ?? [];
        var succeeded = events.Count(e => StarshipExpeditionNarrative.IsPositiveOutcome(e.OutcomeResult));
        var failed = events.Count(e => StarshipExpeditionNarrative.IsNegativeOutcome(e.OutcomeResult));
        var paid = (snapshot.BankedPayouts ?? []).Where(p => p.IsPaid).Sum(p => p.Amount);
        return new StarshipHistoryRowDto(
            snapshot.ExpeditionId,
            snapshot.Ship?.Name ?? "Starship",
            snapshot.Seed,
            snapshot.Status.ToString(),
            snapshot.ReturnReason,
            snapshot.StartedBy,
            snapshot.StartedAtUtc,
            snapshot.UpdatedAtUtc,
            snapshot.CurrentLeg,
            snapshot.LegCount,
            snapshot.Crew?.Count ?? 0,
            succeeded,
            failed,
            snapshot.ShipSystems?.Hull,
            snapshot.ShipSystems?.Rules.MaximumHull,
            snapshot.ShipSystems?.Supplies,
            paid);
    }

    private static void ValidateRewardProfile(StarshipRewardProfile profile, string label)
    {
        if (profile.Tiers == null) throw new ArgumentException($"{label}.Tiers cannot be null.");
        if (profile.FailureActions == null) throw new ArgumentException($"{label}.FailureActions cannot be null.");
        if (profile.Caps == null) throw new ArgumentException($"{label}.Caps cannot be null.");
        if (profile.LossRules == null) throw new ArgumentException($"{label}.LossRules cannot be null.");

        for (var i = 0; i < profile.Tiers.Count; i++)
        {
            var tier = profile.Tiers[i] ?? throw new ArgumentException($"{label}.Tiers[{i}] cannot be null.");
            if (tier.Rewards == null) throw new ArgumentException($"{label}.Tiers[{i}].Rewards cannot be null.");
            if (tier.Actions == null) throw new ArgumentException($"{label}.Tiers[{i}].Actions cannot be null.");
            if (tier.Rewards.Any(r => r == null)) throw new ArgumentException($"{label}.Tiers[{i}].Rewards cannot contain null entries.");
            if (tier.Actions.Any(a => a == null)) throw new ArgumentException($"{label}.Tiers[{i}].Actions cannot contain null entries.");
        }

        if (profile.FailureActions.Any(a => a == null)) throw new ArgumentException($"{label}.FailureActions cannot contain null entries.");
        if (profile.Caps.Any(c => c == null)) throw new ArgumentException($"{label}.Caps cannot contain null entries.");
        if (profile.LossRules.Any(r => r == null)) throw new ArgumentException($"{label}.LossRules cannot contain null entries.");
    }

    private static void ValidateRewardProfilesAndBindings(StarshipExpeditionSettings incoming)
    {
        if (incoming.RewardProfiles != null)
        {
            for (var i = 0; i < incoming.RewardProfiles.Count; i++)
            {
                var profile = incoming.RewardProfiles[i]
                    ?? throw new ArgumentException($"RewardProfiles contains a null entry at index {i}.");
                ValidateRewardProfile(profile, $"RewardProfiles[{i}]");
            }
        }

        if (incoming.EventRewardProfileIds != null)
        {
            foreach (var kv in incoming.EventRewardProfileIds)
            {
                if (kv.Key == null || kv.Value == null)
                {
                    throw new ArgumentException("EventRewardProfileIds cannot contain null keys or values.");
                }
            }
        }
    }

    private static void SyncEventCatalogProfileIds(StarshipExpeditionSettings candidate, StarshipExpeditionSettings incoming)
    {
        var validIds = new HashSet<string>(
            candidate.RewardProfiles.Select(p => p.Id).Where(id => !string.IsNullOrWhiteSpace(id)),
            StringComparer.OrdinalIgnoreCase);

        var incomingByType = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (incoming.EventCatalog != null)
        {
            foreach (var ev in incoming.EventCatalog)
            {
                if (ev != null && !string.IsNullOrWhiteSpace(ev.EventType))
                {
                    incomingByType[ev.EventType] = ev.RewardProfileId;
                }
            }
        }

        for (var i = 0; i < candidate.EventCatalog.Count; i++)
        {
            var existing = candidate.EventCatalog[i];
            var nextProfileId = existing.RewardProfileId;
            if (incomingByType.TryGetValue(existing.EventType, out var updatedProfileId))
            {
                nextProfileId = updatedProfileId;
            }

            if (!string.IsNullOrWhiteSpace(nextProfileId) && !validIds.Contains(nextProfileId))
            {
                nextProfileId = null;
            }

            if (!string.Equals(nextProfileId, existing.RewardProfileId, StringComparison.Ordinal))
            {
                candidate.EventCatalog[i] = existing with { RewardProfileId = nextProfileId };
            }
        }
    }

    private static void ValidateDraftCollections(StarshipEventDefinition draft)
    {
        if (draft.AllowedRoutes == null) throw new ArgumentException("AllowedRoutes cannot be null.");
        if (draft.AllowedSectors == null) throw new ArgumentException("AllowedSectors cannot be null.");
        if (draft.SubjectNames == null) throw new ArgumentException("SubjectNames cannot be null.");
        if (draft.Images == null) throw new ArgumentException("Images cannot be null.");
        if (draft.Choices == null) throw new ArgumentException("Choices cannot be null.");
        if (draft.Steps == null) throw new ArgumentException("Steps cannot be null.");

        ValidateStringList(draft.AllowedRoutes, "AllowedRoutes");
        ValidateStringList(draft.AllowedSectors, "AllowedSectors");
        ValidateStringList(draft.SubjectNames, "SubjectNames");
        ValidateStringList(draft.Images, "Images");
        if (draft.Choices.Any(c => c == null))
        {
            throw new ArgumentException("Choices cannot contain null entries.");
        }
        foreach (var step in draft.Steps)
        {
            if (step == null)
            {
                throw new ArgumentException("Steps cannot contain null entries.");
            }
            if (step.Choices == null)
            {
                throw new ArgumentException($"Step '{step.StepId}' choices cannot be null.");
            }
            if (step.Choices.Any(c => c == null))
            {
                throw new ArgumentException($"Step '{step.StepId}' choices cannot contain null entries.");
            }
        }
    }

    private static void ValidateFullSettingsCollections(StarshipExpeditionSettings incoming)
    {
        ValidateStringList(incoming.CustomRoutes, "CustomRoutes");
        ValidateStringList(incoming.DisabledBuiltInRoutes, "DisabledBuiltInRoutes");
        ValidateStringList(incoming.EventOnlyRoutes, "EventOnlyRoutes");
        ValidateStringList(incoming.CustomSectors, "CustomSectors");
        ValidateStringList(incoming.DisabledBuiltInSectors, "DisabledBuiltInSectors");
        ValidateRewardProfilesAndBindings(incoming);
        if (incoming.EventCatalog != null)
        {
            foreach (var ev in incoming.EventCatalog)
            {
                if (ev == null)
                {
                    throw new ArgumentException("EventCatalog cannot contain null entries.");
                }
                ValidateDraftCollections(ev);
            }
        }
    }

    private async Task<string> GetOverlayKeySafeAsync()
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

    private static List<string> BuildReachablePaths(StarshipEventDefinition draft)
    {
        var results = new List<string>();
        if (draft.Steps.Count == 0 || string.IsNullOrWhiteSpace(draft.StartStepId))
        {
            return results;
        }

        var stepMap = draft.Steps.ToDictionary(s => s.StepId, StringComparer.OrdinalIgnoreCase);
        void Walk(string stepId, List<string> trail, HashSet<string> visited)
        {
            if (results.Count >= 24 || !stepMap.TryGetValue(stepId, out var step)) return;
            if (!visited.Add(stepId)) return;

            if (step.Type == StarshipEventStepType.End)
            {
                results.Add(string.Join(" -> ", [.. trail, $"{step.StepId} (End)"]));
            }
            else if (step.Type == StarshipEventStepType.Automatic && !string.IsNullOrWhiteSpace(step.NextStepId))
            {
                Walk(step.NextStepId, [.. trail, $"{step.StepId} (Auto)"], visited);
            }
            else if (step.Type == StarshipEventStepType.Vote)
            {
                foreach (var choice in step.Choices)
                {
                    if (!string.IsNullOrWhiteSpace(choice.NextStepId))
                    {
                        Walk(choice.NextStepId, [.. trail, $"{step.StepId}: {choice.Label}"], visited);
                    }
                }
            }

            visited.Remove(stepId);
        }

        Walk(draft.StartStepId, [], new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        return results;
    }
}
