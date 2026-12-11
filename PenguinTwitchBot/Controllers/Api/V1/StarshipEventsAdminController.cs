using PenguinTwitchBot.Models.Api.V1;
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
public sealed class StarshipEventsAdminController(
    IStarshipExpeditionSettingsStore settingsStore,
    StarshipAdminStateBuilder stateBuilder) : ControllerBase
{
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

        var warning = await stateBuilder.RefreshAppearanceSafeAsync(cancellationToken);
        return Ok(await stateBuilder.BuildStateAfterCommitAsync(candidate, warning, cancellationToken));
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

        var warning = await stateBuilder.RefreshAppearanceSafeAsync(cancellationToken);
        return Ok(await stateBuilder.BuildStateAfterCommitAsync(candidate, warning, cancellationToken));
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

        var warning = await stateBuilder.RefreshAppearanceSafeAsync(cancellationToken);
        var state = await stateBuilder.BuildStateAfterCommitAsync(candidate, warning, cancellationToken);
        return Ok(new StarshipImportEventsResponse(imported.Count, imported.Select(e => e.EventType).ToList(), state));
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
