using PenguinTwitchBot.Models.Api.V1;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Games.Starship;
using PenguinTwitchBot.Services.Games;
using static PenguinTwitchBot.Controllers.Api.V1.StarshipAdminHelpers;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/games/starship")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class StarshipAdminController(
    IStarshipExpeditionSettingsStore settingsStore,
    IStarshipExpeditionService expeditionService,
    StarshipAdminStateBuilder stateBuilder) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(StarshipAdminStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StarshipAdminStateDto>> GetState(CancellationToken cancellationToken)
    {
        var settings = StarshipExpeditionSettings.NormalizeAndValidate(await settingsStore.LoadAsync(cancellationToken));
        return Ok(await stateBuilder.BuildStateAsync(settings, null, cancellationToken));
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

                case "crew-roles":
                    candidate.CrewRoles = StarshipEventEditing.Copy(incoming.CrewRoles ?? new());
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

        var warning = await stateBuilder.RefreshAppearanceSafeAsync(cancellationToken);
        return Ok(await stateBuilder.BuildStateAfterCommitAsync(candidate, warning, cancellationToken));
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

        var warning = await stateBuilder.RefreshAppearanceSafeAsync(cancellationToken);
        return Ok(await stateBuilder.BuildStateAfterCommitAsync(reset, warning, cancellationToken));
    }

    [HttpPost("live/{command}")]
    [ProducesResponseType(typeof(StarshipExpeditionSnapshot), StatusCodes.Status200OK)]
    public async Task<ActionResult<StarshipExpeditionSnapshot?>> LiveControl(string command, CancellationToken cancellationToken)
    {
        try
        {
            var actor = User?.FindFirst("DisplayName")?.Value ?? User?.Identity?.Name;
            var actorName = string.IsNullOrWhiteSpace(actor) ? "Streamer" : actor;
            var actorUserId = User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            switch (command.Trim().ToLowerInvariant())
            {
                case "start":
                    return Ok(await expeditionService.StartExpeditionAsync(actorName, cancellationToken: cancellationToken, startedByUserId: actorUserId));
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
                    return Problem(title: "Unknown live action", detail: $"Unknown live action '{command}'.", statusCode: StatusCodes.Status400BadRequest);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Problem(title: "Expedition action failed", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("live/roles/{roleId}/assign")]
    [ProducesResponseType(typeof(StarshipExpeditionSnapshot), StatusCodes.Status200OK)]
    public Task<ActionResult<StarshipExpeditionSnapshot>> AssignCrewRole(
        string roleId,
        [FromBody] StarshipCrewRoleAssignRequest request,
        CancellationToken cancellationToken) =>
        RunCrewRoleChangeAsync(() => expeditionService.AssignCrewRoleAsync(roleId, request?.UserId ?? string.Empty, cancellationToken));

    [HttpPost("live/roles/{roleId}/clear")]
    [ProducesResponseType(typeof(StarshipExpeditionSnapshot), StatusCodes.Status200OK)]
    public Task<ActionResult<StarshipExpeditionSnapshot>> ClearCrewRole(
        string roleId,
        [FromBody] StarshipCrewRoleClearRequest? request,
        CancellationToken cancellationToken) =>
        RunCrewRoleChangeAsync(() => expeditionService.ClearCrewRoleAsync(roleId, request?.KeepVacant ?? false, cancellationToken));

    private async Task<ActionResult<StarshipExpeditionSnapshot>> RunCrewRoleChangeAsync(Func<Task<StarshipExpeditionSnapshot>> change)
    {
        try
        {
            return Ok(await change());
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Problem(title: "Crew role change failed", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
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
}
