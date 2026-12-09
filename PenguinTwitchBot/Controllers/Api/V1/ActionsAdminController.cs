using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.Recipes;
using PenguinTwitchBot.Bot.Actions.SubActions;
using PenguinTwitchBot.Bot.Ai;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Services;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.UI;
using PenguinTwitchBot.Database.Bot.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record ActionTriggerDto(
    Guid Id,
    string Name,
    string Type,
    string Configuration,
    bool Enabled,
    Guid? TimerGroupId,
    Guid? CommandId,
    Guid? DefaultCommandId,
    Guid? KeywordId);

public sealed record ActionSubActionDto(
    Guid Id,
    int Index,
    string SubActionType,
    string Text,
    bool Enabled,
    Dictionary<string, object?>? Properties = null,
    IReadOnlyList<ActionSubActionDto>? TrueSubActions = null,
    IReadOnlyList<ActionSubActionDto>? FalseSubActions = null);

public sealed record ActionDetailDto(
    Guid Id,
    string Name,
    string Group,
    bool Enabled,
    bool RandomAction,
    bool ConcurrentAction,
    bool OnlineOnly,
    string QueueName,
    IReadOnlyList<ActionTriggerDto> Triggers,
    IReadOnlyList<ActionSubActionDto> SubActions,
    IReadOnlyList<ActionSubActionDto> CatchSubActions);

public sealed record ActionRefOptionDto(Guid Id, string Name, string? CanonicalName = null);

public sealed record ActionsWorkspaceBootstrapDto(
    IReadOnlyList<ActionDetailDto> Actions,
    IReadOnlyList<string> QueueNames,
    IReadOnlyList<string> TriggerTypes,
    IReadOnlyList<string> SubActionTypes,
    IReadOnlyList<ActionRefOptionDto> ActionCommands,
    IReadOnlyList<ActionRefOptionDto> DefaultCommands,
    IReadOnlyList<ActionRefOptionDto> Keywords,
    IReadOnlyList<ActionRefOptionDto> TimerGroups,
    IReadOnlyList<ActionRefOptionDto> PointTypes,
    IReadOnlyList<string> AudioFiles,
    IReadOnlyList<string> CounterNames);

public sealed record SaveSubActionRequest(
    Guid? Id,
    int Index,
    string SubActionType,
    string Text,
    bool Enabled,
    Dictionary<string, JsonElement>? Properties = null,
    List<SaveSubActionRequest>? TrueSubActions = null,
    List<SaveSubActionRequest>? FalseSubActions = null);

public sealed record SaveActionRequest(
    string Name,
    string Group,
    bool Enabled,
    bool RandomAction,
    bool ConcurrentAction,
    bool OnlineOnly,
    string QueueName,
    List<SaveSubActionRequest>? SubActions = null,
    List<SaveSubActionRequest>? CatchSubActions = null,
    List<SaveTriggerRequest>? Triggers = null);

public sealed record SaveTriggerRequest(
    string Name,
    string Type,
    string Configuration,
    bool Enabled,
    Guid? TimerGroupId = null,
    Guid? CommandId = null,
    Guid? DefaultCommandId = null,
    Guid? KeywordId = null);

public sealed record ExportActionsRequest(List<Guid> ActionIds);
public sealed record ExportActionsResponse(string Json);
public sealed record ImportActionsRequest(string Json);
public sealed record ImportActionsResponse(int ImportedCount);

public sealed record SubActionSchemaRequest(
    string SubActionType,
    Dictionary<string, JsonElement>? Values = null);

public sealed record SubActionSelectOptionDto(string Name, string Value);

public sealed record SubActionUIFieldDto(
    string PropertyName,
    string Label,
    string? HelperText,
    string FieldType,
    bool Required,
    object? DefaultValue,
    int? Lines,
    object? Min,
    object? Max,
    object? Step,
    bool Clearable,
    string[]? Options,
    IReadOnlyList<SubActionSelectOptionDto>? SelectOptions,
    bool AllowCustomValue,
    string? Severity,
    string[]? DependsOn);

public sealed record SubActionSchemaResponse(
    string SubActionType,
    IReadOnlyList<SubActionUIFieldDto> Fields,
    Dictionary<string, object?> Values,
    string? ValidationError = null,
    string? DisplayName = null,
    string? Description = null);

public sealed record ActionMediaAssetsResponse(
    IReadOnlyList<string> AudioFiles,
    Dictionary<string, string> AudioFilePreviewUrls,
    IReadOnlyList<string> AlertMediaFiles,
    Dictionary<string, string> CompanionAudioMap,
    Dictionary<string, string> CompanionAudioPreviewUrls);

public sealed record UploadedMediaFileResponse(
    string FileName,
    string? PreviewUrl = null);

public sealed record ActionRecipeParameterDto(
    string Key,
    string Label,
    string HelperText,
    string Type,
    string DefaultValue,
    bool Required);

public sealed record ActionRecipeDto(
    string Id,
    string Title,
    string Category,
    string Description,
    bool RequiresCommand,
    bool SupportsVariables,
    string? RecommendedQueueName,
    string? SuggestedGroupName,
    IReadOnlyList<ActionRecipeParameterDto> Parameters);

public sealed record CreateFromRecipeRequest(
    string ActionName,
    string? GroupName,
    string? QueueName,
    string? CommandName,
    Dictionary<string, string>? Parameters);

public sealed record ActionExecutionSummaryDto(
    Guid Id,
    string QueueName,
    string State,
    string? ErrorMessage,
    DateTime EnqueuedAtUtc,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    double? TotalTimeMs = null);

[ApiController]
[Route("api/v1/admin/actions")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class ActionsAdminController(
    IActionManagementService actionService,
    IAction actionExecutor,
    IQueueManager queueManager,
    IActionCommandService actionCommandService,
    ICommandHandler commandHandler,
    IActionKeywordService keywordService,
    IAutoTimers autoTimers,
    IPointsSystem pointsSystem,
    ICounterService counterService,
    MediaUploadService mediaUploadService) : ControllerBase
{
    [HttpGet("bootstrap")]
    [ProducesResponseType(typeof(ActionsWorkspaceBootstrapDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ActionsWorkspaceBootstrapDto>> GetBootstrap()
    {
        var actions = await actionService.GetAllActionsAsync();
        var queues = await queueManager.GetAllQueuesAsync();
        var actionCmds = await actionCommandService.GetAllAsync();
        var defaultCmds = await commandHandler.GetDefaultCommandsFromDb();
        var keywords = await keywordService.GetAllAsync();
        var timers = await autoTimers.GetTimerGroupsAsync();
        var pointTypes = await pointsSystem.GetPointTypes();
        var counters = await counterService.GetAllCountersAsync();
        var audioFiles = mediaUploadService.GetAudioFiles();

        var queueNameSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "default" };
        foreach (var q in queues)
        {
            if (!string.IsNullOrWhiteSpace(q.Name)) queueNameSet.Add(q.Name.Trim());
        }
        foreach (var a in actions)
        {
            if (!string.IsNullOrWhiteSpace(a.QueueName)) queueNameSet.Add(a.QueueName.Trim());
        }

        return Ok(new ActionsWorkspaceBootstrapDto(
            actions.OrderBy(a => a.Group, StringComparer.OrdinalIgnoreCase)
                .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
                .Select(MapAction)
                .ToList(),
            queueNameSet.OrderBy(n => n.Equals("default", StringComparison.OrdinalIgnoreCase) ? "" : n, StringComparer.OrdinalIgnoreCase).ToList(),
            Enum.GetNames<TriggerTypes>(),
            Enum.GetNames<SubActionTypes>().Where(n => n != nameof(SubActionTypes.None)).ToList(),
            actionCmds.OrderBy(c => c.CommandName).Select(c => new ActionRefOptionDto(c.Id, $"!{c.CommandName}")).ToList(),
            defaultCmds.OrderBy(c => c.CustomCommandName).Select(c => new ActionRefOptionDto(c.Id, $"!{c.CustomCommandName}", c.CommandName)).ToList(),
            keywords.OrderBy(k => k.CommandName).Select(k => new ActionRefOptionDto(k.Id, k.CommandName)).ToList(),
            timers.OrderBy(t => t.Name).Select(t => new ActionRefOptionDto(t.Id, t.Name)).ToList(),
            pointTypes.OrderBy(p => p.Name).Select(p => new ActionRefOptionDto(p.Id, p.Name)).ToList(),
            audioFiles,
            counters.Select(c => c.CounterName).OrderBy(n => n).ToList()));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ActionDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ActionDetailDto>> GetAction(Guid id)
    {
        var action = await actionService.GetActionByIdAsync(id);
        if (action == null) return NotFound();
        return Ok(MapAction(action));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ActionDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ActionDetailDto>> CreateAction([FromBody] SaveActionRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Problem(title: "Name required", detail: "Action name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var triggerList = new List<TriggerType>();
        var incomingTriggers = request.Triggers ?? [];
        for (var i = 0; i < incomingTriggers.Count; i++)
        {
            var t = incomingTriggers[i];
            if (!Enum.TryParse<TriggerTypes>(t.Type, true, out var triggerType))
            {
                return Problem(
                    title: "Invalid trigger type",
                    detail: $"Trigger #{i + 1} ('{t.Name}') has unknown trigger type '{t.Type}'.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            triggerList.Add(new TriggerType
            {
                Id = Guid.Empty,
                Name = string.IsNullOrWhiteSpace(t.Name) ? triggerType.ToString() : t.Name.Trim(),
                Type = triggerType,
                Configuration = t.Configuration ?? string.Empty,
                Enabled = t.Enabled,
                TimerGroupId = t.TimerGroupId,
                CommandId = t.CommandId,
                DefaultCommandId = t.DefaultCommandId,
                KeywordId = t.KeywordId,
            });
        }

        var action = new ActionType
        {
            Name = request.Name.Trim(),
            Group = request.Group?.Trim() ?? string.Empty,
            Enabled = request.Enabled,
            RandomAction = request.RandomAction,
            ConcurrentAction = request.ConcurrentAction,
            OnlineOnly = request.OnlineOnly,
            QueueName = string.IsNullOrWhiteSpace(request.QueueName) ? "default" : request.QueueName.Trim(),
            SubActions = MapIncomingSubActions(request.SubActions),
            CatchSubActions = MapIncomingSubActions(request.CatchSubActions),
            Triggers = triggerList,
        };

        var created = await actionService.CreateActionAsync(action);
        return StatusCode(StatusCodes.Status201Created, MapAction(created));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(ActionDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ActionDetailDto>> UpdateAction(Guid id, [FromBody] SaveActionRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Problem(title: "Name required", detail: "Action name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var existing = await actionService.GetActionByIdAsync(id);
        if (existing == null) return NotFound();

        existing.Name = request.Name.Trim();
        existing.Group = request.Group?.Trim() ?? string.Empty;
        existing.Enabled = request.Enabled;
        existing.RandomAction = request.RandomAction;
        existing.ConcurrentAction = request.ConcurrentAction;
        existing.OnlineOnly = request.OnlineOnly;
        existing.QueueName = string.IsNullOrWhiteSpace(request.QueueName) ? "default" : request.QueueName.Trim();

        if (request.SubActions != null)
        {
            existing.SubActions = MapIncomingSubActions(request.SubActions, existing.SubActions);
        }

        if (request.CatchSubActions != null)
        {
            existing.CatchSubActions = MapIncomingSubActions(request.CatchSubActions, existing.CatchSubActions);
        }

        var updated = await actionService.UpdateActionAsync(existing);
        return Ok(MapAction(updated));
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteAction(Guid id)
    {
        await actionService.DeleteActionAsync(id);
        return NoContent();
    }

    [HttpPost("{id:guid}/run")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RunAction(Guid id)
    {
        var action = await actionService.GetActionByIdAsync(id);
        if (action == null) return NotFound();

        var vars = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["user"] = User.Identity?.Name ?? "Streamer",
            ["userName"] = User.Identity?.Name ?? "Streamer",
            ["rawInput"] = string.Empty,
        };
        await actionExecutor.EnqueueAction(vars, action);
        return NoContent();
    }

    [HttpPost("{id:guid}/duplicate")]
    [ProducesResponseType(typeof(ActionDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ActionDetailDto>> DuplicateAction(Guid id)
    {
        var source = await actionService.GetActionByIdAsync(id);
        if (source == null) return NotFound();

        var copy = new ActionType
        {
            Name = $"{source.Name} (Copy)",
            Group = source.Group,
            Enabled = source.Enabled,
            RandomAction = source.RandomAction,
            ConcurrentAction = source.ConcurrentAction,
            OnlineOnly = source.OnlineOnly,
            QueueName = source.QueueName,
            Triggers = (source.Triggers ?? []).Select(t => new TriggerType
            {
                Id = Guid.Empty,
                Name = t.Name,
                Type = t.Type,
                Configuration = t.Configuration,
                Enabled = t.Enabled,
                TimerGroupId = t.TimerGroupId,
                CommandId = t.CommandId,
                DefaultCommandId = t.DefaultCommandId,
                KeywordId = t.KeywordId,
            }).ToList(),
            SubActions = (source.SubActions ?? []).OrderBy(s => s.Index)
                .Select((s, idx) => CloneConcreteSubAction(s, idx))
                .ToList(),
            CatchSubActions = (source.CatchSubActions ?? []).OrderBy(s => s.Index)
                .Select((s, idx) => CloneConcreteSubAction(s, idx))
                .ToList(),
        };

        var created = await actionService.CreateActionAsync(copy);
        return StatusCode(StatusCodes.Status201Created, MapAction(created));
    }

    // --- Triggers ---
    [HttpPost("{actionId:guid}/triggers")]
    [ProducesResponseType(typeof(ActionTriggerDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ActionTriggerDto>> CreateTrigger(Guid actionId, [FromBody] SaveTriggerRequest request)
    {
        if (!Enum.TryParse<TriggerTypes>(request.Type, true, out var triggerType))
        {
            return Problem(title: "Invalid trigger type", detail: $"Unknown trigger type '{request.Type}'.", statusCode: StatusCodes.Status400BadRequest);
        }

        var created = await actionService.CreateTriggerAsync(new TriggerType
        {
            ActionId = actionId,
            Name = string.IsNullOrWhiteSpace(request.Name) ? triggerType.ToString() : request.Name.Trim(),
            Type = triggerType,
            Configuration = request.Configuration ?? string.Empty,
            Enabled = request.Enabled,
            TimerGroupId = request.TimerGroupId,
            CommandId = request.CommandId,
            DefaultCommandId = request.DefaultCommandId,
            KeywordId = request.KeywordId,
        });

        return StatusCode(StatusCodes.Status201Created, MapTrigger(created));
    }

    [HttpPut("triggers/{triggerId:guid}")]
    [ProducesResponseType(typeof(ActionTriggerDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ActionTriggerDto>> UpdateTrigger(Guid triggerId, [FromBody] SaveTriggerRequest request)
    {
        var existing = await actionService.GetTriggerByIdAsync(triggerId);
        if (existing == null) return NotFound();

        if (Enum.TryParse<TriggerTypes>(request.Type, true, out var triggerType))
        {
            existing.Type = triggerType;
        }
        existing.Name = string.IsNullOrWhiteSpace(request.Name) ? existing.Type.ToString() : request.Name.Trim();
        existing.Configuration = request.Configuration ?? string.Empty;
        existing.Enabled = request.Enabled;
        existing.TimerGroupId = request.TimerGroupId;
        existing.CommandId = request.CommandId;
        existing.DefaultCommandId = request.DefaultCommandId;
        existing.KeywordId = request.KeywordId;

        var updated = await actionService.UpdateTriggerAsync(existing);
        return Ok(MapTrigger(updated));
    }

    [HttpDelete("triggers/{triggerId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteTrigger(Guid triggerId)
    {
        await actionService.DeleteTriggerAsync(triggerId);
        return NoContent();
    }

    [HttpGet("{id:guid}/executions")]
    [ProducesResponseType(typeof(IReadOnlyList<ActionExecutionSummaryDto>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<ActionExecutionSummaryDto>> GetActionExecutions(Guid id, [FromQuery] int take = 20)
    {
        var count = Math.Clamp(take, 1, 100);
        var logs = queueManager.ExecutionLogger
            .GetRecentLogs(2000)
            .Where(l => l.ActionId == id)
            .Take(count)
            .Select(l => new ActionExecutionSummaryDto(
                l.Id,
                l.QueueName,
                l.State.ToString(),
                l.ErrorMessage,
                DateTime.SpecifyKind(l.EnqueuedAt, DateTimeKind.Utc),
                l.StartedAt.HasValue ? DateTime.SpecifyKind(l.StartedAt.Value, DateTimeKind.Utc) : null,
                l.CompletedAt.HasValue ? DateTime.SpecifyKind(l.CompletedAt.Value, DateTimeKind.Utc) : null,
                l.TotalTime?.TotalMilliseconds))
            .ToList();
        return Ok(logs);
    }

    [HttpPost("subaction-schema")]
    [ProducesResponseType(typeof(SubActionSchemaResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<SubActionSchemaResponse>> GetSubActionSchema([FromBody] SubActionSchemaRequest request)
    {
        if (!Enum.TryParse<SubActionTypes>(request.SubActionType, true, out var subType) || subType == SubActionTypes.None)
        {
            return Problem(title: "Invalid sub-action type", detail: $"Unknown sub-action type '{request.SubActionType}'.", statusCode: StatusCodes.Status400BadRequest);
        }

        var instance = CreateConcreteSubAction(
            subType,
            0,
            string.Empty,
            true,
            properties: ConvertJsonElementDictionary(request.Values),
            overrideEnabledFromOuter: false);
        instance = MinigameSubActionMigrationHelper.UpgradeLegacySubAction(instance);
        var effectiveType = instance.SubActionTypes;

        if (instance is OpenAiType)
        {
            var openAiModelService = HttpContext?.RequestServices.GetService<IOpenAiModelService>();
            if (openAiModelService != null && (openAiModelService.CachedModels == null || openAiModelService.CachedModels.Count == 0))
            {
                try
                {
                    await openAiModelService.GetAvailableTextModelsAsync();
                }
                catch
                {
                    // Fall back to default model options when OpenAI model lookup fails
                }
            }
        }

        var fields = await SubActionUIFieldEnhancer.GetEnhancedFieldsAsync(instance, HttpContext?.RequestServices);
        var values = instance is ISubActionUIProvider provider ? provider.GetValues() : new Dictionary<string, object?>();
        var validationError = instance is ISubActionUIProvider validator ? validator.Validate(values) : null;
        var metadata = SubActionRegistry.GetMetadata(effectiveType);

        var fieldDtos = fields.Select(f => new SubActionUIFieldDto(
            f.PropertyName,
            f.Label,
            f.HelperText,
            f.FieldType.ToString(),
            f.Required,
            f.DefaultValue,
            f.Lines,
            f.Min,
            f.Max,
            f.Step,
            f.Clearable,
            f.Options,
            f.SelectOptions?.Select(o => new SubActionSelectOptionDto(
                o.Name,
                !string.IsNullOrEmpty(o.Value) ? o.Value : o.Id.ToString())).ToList(),
            f.AllowCustomValue,
            f.Severity,
            f.DependsOn)).ToList();

        return Ok(new SubActionSchemaResponse(
            effectiveType.ToString(),
            fieldDtos,
            values,
            string.IsNullOrWhiteSpace(validationError) ? null : validationError,
            metadata?.DisplayName ?? effectiveType.ToString(),
            metadata?.Description));
    }

    [HttpGet("media-assets")]
    [ProducesResponseType(typeof(ActionMediaAssetsResponse), StatusCodes.Status200OK)]
    public ActionResult<ActionMediaAssetsResponse> GetMediaAssets()
    {
        var audioFiles = mediaUploadService.GetAudioFiles();
        var audioPreviewUrls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in audioFiles)
        {
            var url = mediaUploadService.ResolveAudioUrl(file);
            if (!string.IsNullOrEmpty(url))
            {
                audioPreviewUrls[file] = url;
            }
        }

        var alertMediaFiles = mediaUploadService.GetAlertMediaFiles();
        var companionAudioMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var companionAudioPreviewUrls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var media in alertMediaFiles)
        {
            var companion = mediaUploadService.GetCompanionAudioFileName(media);
            if (!string.IsNullOrEmpty(companion))
            {
                companionAudioMap[media] = companion;
                var url = mediaUploadService.ResolveAlertSoundUrl(companion);
                if (!string.IsNullOrEmpty(url))
                {
                    companionAudioPreviewUrls[companion] = url;
                }
            }
        }

        return Ok(new ActionMediaAssetsResponse(
            audioFiles,
            audioPreviewUrls,
            alertMediaFiles,
            companionAudioMap,
            companionAudioPreviewUrls));
    }

    [HttpPost("alert-media/upload")]
    [RequestSizeLimit(55 * 1024 * 1024)]
    [ProducesResponseType(typeof(UploadedMediaFileResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<UploadedMediaFileResponse>> UploadAlertMedia(IFormFile? file)
    {
        if (file == null || file.Length == 0)
        {
            return Problem(title: "No file uploaded", detail: "Please choose an image or video file to upload.", statusCode: StatusCodes.Status400BadRequest);
        }

        await using var stream = file.OpenReadStream();
        var result = await mediaUploadService.UploadAlertMediaAsync(stream, file.FileName);
        if (!result.Success || string.IsNullOrWhiteSpace(result.FileName))
        {
            return Problem(title: "Upload failed", detail: result.ErrorMessage ?? "Failed to upload media file.", statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(new UploadedMediaFileResponse(result.FileName));
    }

    [HttpPost("alert-media/upload-companion")]
    [RequestSizeLimit(30 * 1024 * 1024)]
    [ProducesResponseType(typeof(UploadedMediaFileResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<UploadedMediaFileResponse>> UploadAlertCompanionAudio([FromForm] string? mediaFileName, IFormFile? file)
    {
        if (string.IsNullOrWhiteSpace(mediaFileName))
        {
            return Problem(title: "Media file required", detail: "Select or upload an image/video file first.", statusCode: StatusCodes.Status400BadRequest);
        }
        if (file == null || file.Length == 0)
        {
            return Problem(title: "No file uploaded", detail: "Please choose an audio file to upload.", statusCode: StatusCodes.Status400BadRequest);
        }

        await using var stream = file.OpenReadStream();
        var result = await mediaUploadService.UploadAlertCompanionAudioAsync(stream, mediaFileName, file.FileName);
        if (!result.Success || string.IsNullOrWhiteSpace(result.FileName))
        {
            return Problem(title: "Upload failed", detail: result.ErrorMessage ?? "Failed to upload companion audio.", statusCode: StatusCodes.Status400BadRequest);
        }

        var previewUrl = mediaUploadService.ResolveAlertSoundUrl(result.FileName);
        return Ok(new UploadedMediaFileResponse(result.FileName, previewUrl));
    }

    [HttpGet("recipes")]
    [ProducesResponseType(typeof(IReadOnlyList<ActionRecipeDto>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<ActionRecipeDto>> GetRecipes()
    {
        var registry = HttpContext?.RequestServices.GetService<IActionRecipeRegistry>();
        if (registry == null) return Ok(Array.Empty<ActionRecipeDto>());

        var list = registry.GetAll().Select(r => new ActionRecipeDto(
            r.Id,
            r.Title,
            r.Category,
            r.Description,
            r.RequiresCommand,
            r.SupportsVariables,
            r.RecommendedQueueName,
            r.SuggestedGroupName,
            r.Parameters.Select(p => new ActionRecipeParameterDto(
                p.Key,
                p.Label,
                p.HelperText,
                p.Type.ToString(),
                p.DefaultValue,
                p.Required)).ToList())).ToList();

        return Ok(list);
    }

    [HttpPost("recipes/{recipeId}/create")]
    [ProducesResponseType(typeof(ActionDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ActionDetailDto>> CreateFromRecipe(string recipeId, [FromBody] CreateFromRecipeRequest request)
    {
        var registry = HttpContext?.RequestServices.GetService<IActionRecipeRegistry>();
        if (registry == null)
        {
            return Problem(title: "Recipes unavailable", detail: "Action recipe registry is not available.", statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        IActionRecipe recipe;
        try
        {
            recipe = registry.GetById(recipeId);
        }
        catch (KeyNotFoundException)
        {
            return Problem(title: "Recipe not found", detail: $"Unknown recipe '{recipeId}'.", statusCode: StatusCodes.Status404NotFound);
        }

        var actionName = string.IsNullOrWhiteSpace(request.ActionName) ? recipe.Title : request.ActionName.Trim();
        var queueName = string.IsNullOrWhiteSpace(request.QueueName)
            ? (recipe.RecommendedQueueName ?? "default")
            : request.QueueName.Trim();
        var groupName = string.IsNullOrWhiteSpace(request.GroupName)
            ? (recipe.SuggestedGroupName ?? string.Empty)
            : request.GroupName.Trim();
        var parameters = request.Parameters ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (recipe is ITimerGroupActionRecipe timerRecipe)
        {
            var timerGroup = timerRecipe.BuildTimerGroup(parameters);
            await autoTimers.AddTimerGroup(timerGroup);
            var ctx = new ActionRecipeContext(actionName, queueName, string.Empty, Guid.Empty);
            var builtActions = timerRecipe.BuildTimerActions(ctx, timerGroup, parameters);
            ActionType? firstCreated = null;
            foreach (var act in builtActions)
            {
                if (!string.IsNullOrWhiteSpace(groupName)) act.Group = groupName;
                var created = await actionService.CreateActionAsync(act);
                firstCreated ??= created;
                await autoTimers.AddActionToTimerGroup(timerGroup.Id, created.Id);
            }
            if (firstCreated == null)
            {
                return Problem(title: "Recipe produced no actions", detail: "The timer recipe did not generate any actions.", statusCode: StatusCodes.Status400BadRequest);
            }
            return StatusCode(StatusCodes.Status201Created, MapAction(firstCreated));
        }

        if (recipe is IRaffleSetupActionRecipe raffleRecipe)
        {
            var raffleSetupService = HttpContext?.RequestServices.GetService<IRaffleSetupService>();
            if (raffleSetupService == null)
            {
                return Problem(title: "Raffle service unavailable", detail: "Raffle setup service is not available.", statusCode: StatusCodes.Status503ServiceUnavailable);
            }
            var raffleRequest = raffleRecipe.BuildRequest(groupName, queueName, parameters);
            var result = await raffleSetupService.CreateAsync(raffleRequest);
            if (!result.Success)
            {
                return Problem(
                    title: "Raffle setup failed",
                    detail: result.Errors.Count > 0 ? string.Join("; ", result.Errors) : "No raffle actions were created.",
                    statusCode: StatusCodes.Status400BadRequest);
            }
            var firstId = result.StartActionId ?? result.JoinActionId ?? result.EndActionId;
            var first = firstId.HasValue ? await actionService.GetActionByIdAsync(firstId.Value) : null;
            if (first == null)
            {
                return Problem(title: "Raffle setup failed", detail: "Created raffle action could not be loaded.", statusCode: StatusCodes.Status400BadRequest);
            }
            return StatusCode(StatusCodes.Status201Created, MapAction(first));
        }

        Guid commandId = Guid.Empty;
        var cleanCommandName = (request.CommandName ?? string.Empty).Trim().TrimStart('!');
        if (recipe.RequiresCommand)
        {
            if (string.IsNullOrWhiteSpace(cleanCommandName))
            {
                return Problem(title: "Command name required", detail: "This recipe requires a chat command trigger name.", statusCode: StatusCodes.Status400BadRequest);
            }
            var existingCmds = await actionCommandService.GetAllAsync();
            var match = existingCmds.FirstOrDefault(c => c.CommandName.Equals(cleanCommandName, StringComparison.OrdinalIgnoreCase));
            if (match != null)
            {
                commandId = match.Id;
            }
            else
            {
                var createdCmd = await actionCommandService.AddAsync(new PenguinTwitchBot.Database.Bot.Models.Commands.ActionCommand
                {
                    CommandName = cleanCommandName,
                    Category = groupName,
                    Description = recipe.Description
                });
                commandId = createdCmd.Id;
            }
        }

        var recipeCtx = new ActionRecipeContext(actionName, queueName, cleanCommandName, commandId);
        var built = recipe.Build(recipeCtx, parameters);
        if (!string.IsNullOrWhiteSpace(groupName))
        {
            built.Group = groupName;
        }
        var saved = await actionService.CreateActionAsync(built);
        if (recipe.RequiresCommand && commandId != Guid.Empty && (saved.Triggers == null || saved.Triggers.Count == 0))
        {
            await actionService.CreateTriggerAsync(new TriggerType
            {
                ActionId = saved.Id,
                Name = $"!{cleanCommandName}",
                Type = TriggerTypes.Command,
                CommandId = commandId,
                Enabled = true
            });
            saved = await actionService.GetActionByIdAsync(saved.Id) ?? saved;
        }
        return StatusCode(StatusCodes.Status201Created, MapAction(saved));
    }

    // --- Export / Import ---
    [HttpPost("export")]
    [ProducesResponseType(typeof(ExportActionsResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<ExportActionsResponse>> ExportActions([FromBody] ExportActionsRequest request)
    {
        var all = await actionService.GetAllActionsAsync();
        var idSet = (request.ActionIds ?? []).ToHashSet();
        var selected = idSet.Count > 0 ? all.Where(a => idSet.Contains(a.Id)).ToList() : all;
        var payload = selected.Select(MapAction).ToList();
        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
        return Ok(new ExportActionsResponse(json));
    }

    [HttpPost("import")]
    [ProducesResponseType(typeof(ImportActionsResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<ImportActionsResponse>> ImportActions([FromBody] ImportActionsRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Json))
        {
            return Problem(title: "JSON required", detail: "Paste exported actions JSON.", statusCode: StatusCodes.Status400BadRequest);
        }

        List<ActionDetailDto>? imported;
        try
        {
            imported = JsonSerializer.Deserialize<List<ActionDetailDto>>(
                request.Json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException ex)
        {
            return Problem(title: "Invalid JSON", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }

        if (imported == null || imported.Count == 0)
        {
            return Problem(title: "No actions found", detail: "JSON did not contain any actions.", statusCode: StatusCodes.Status400BadRequest);
        }

        var count = 0;
        foreach (var dto in imported)
        {
            var created = await actionService.CreateActionAsync(new ActionType
            {
                Name = string.IsNullOrWhiteSpace(dto.Name) ? $"Imported Action {count + 1}" : dto.Name.Trim(),
                Group = dto.Group?.Trim() ?? string.Empty,
                Enabled = dto.Enabled,
                RandomAction = dto.RandomAction,
                ConcurrentAction = dto.ConcurrentAction,
                OnlineOnly = dto.OnlineOnly,
                QueueName = string.IsNullOrWhiteSpace(dto.QueueName) ? "default" : dto.QueueName.Trim(),
                SubActions = MapImportedSubActionDtos(dto.SubActions),
                CatchSubActions = MapImportedSubActionDtos(dto.CatchSubActions),
            });

            foreach (var tr in dto.Triggers ?? [])
            {
                if (!Enum.TryParse<TriggerTypes>(tr.Type, true, out var tt)) continue;
                await actionService.CreateTriggerAsync(new TriggerType
                {
                    ActionId = created.Id,
                    Name = tr.Name ?? tt.ToString(),
                    Type = tt,
                    Configuration = tr.Configuration ?? string.Empty,
                    Enabled = tr.Enabled,
                    TimerGroupId = tr.TimerGroupId,
                    CommandId = tr.CommandId,
                    DefaultCommandId = tr.DefaultCommandId,
                    KeywordId = tr.KeywordId,
                });
            }
            count += 1;
        }

        return Ok(new ImportActionsResponse(count));
    }

    internal static List<SubActionType> MapIncomingSubActions(
        List<SaveSubActionRequest>? incoming,
        List<SubActionType>? existingList = null)
    {
        var existingById = (existingList ?? [])
            .Where(s => s.Id != Guid.Empty)
            .ToDictionary(s => s.Id);

        return (incoming ?? []).Select((s, idx) =>
        {
            var targetType = Enum.TryParse<SubActionTypes>(s.SubActionType, true, out var st) ? st : SubActionTypes.SendMessage;
            SubActionType? existing = null;
            if (s.Id.HasValue && s.Id.Value != Guid.Empty)
            {
                existingById.TryGetValue(s.Id.Value, out existing);
            }

            Dictionary<string, object?>? baseValues = null;
            if (existing != null && existing.SubActionTypes == targetType && existing is ISubActionUIProvider existingProvider)
            {
                baseValues = existingProvider.GetValues();
            }

            var incomingProps = ConvertJsonElementDictionary(s.Properties);
            if (incomingProps != null)
            {
                baseValues ??= new Dictionary<string, object?>();
                foreach (var kvp in incomingProps)
                {
                    baseValues[kvp.Key] = kvp.Value;
                }
            }

            var instance = CreateConcreteSubAction(targetType, idx, s.Text ?? string.Empty, s.Enabled, s.Id, baseValues);
            if (instance is LogicIfElseType ifElse)
            {
                var existingIfElse = existing as LogicIfElseType;
                if (s.TrueSubActions != null)
                {
                    ifElse.TrueSubActions = MapIncomingSubActions(s.TrueSubActions, existingIfElse?.TrueSubActions);
                }
                else if (existingIfElse != null)
                {
                    ifElse.TrueSubActions = existingIfElse.TrueSubActions.Select((child, ci) => CloneConcreteSubAction(child, ci)).ToList();
                }

                if (s.FalseSubActions != null)
                {
                    ifElse.FalseSubActions = MapIncomingSubActions(s.FalseSubActions, existingIfElse?.FalseSubActions);
                }
                else if (existingIfElse != null)
                {
                    ifElse.FalseSubActions = existingIfElse.FalseSubActions.Select((child, ci) => CloneConcreteSubAction(child, ci)).ToList();
                }
            }
            return instance;
        }).ToList();
    }

    private static SubActionType CloneConcreteSubAction(SubActionType source, int index)
    {
        var values = source is ISubActionUIProvider provider ? provider.GetValues() : null;
        var clone = CreateConcreteSubAction(source.SubActionTypes, index, source.Text, source.Enabled, id: null, properties: values);
        if (source is LogicIfElseType srcIfElse && clone is LogicIfElseType cloneIfElse)
        {
            cloneIfElse.TrueSubActions = (srcIfElse.TrueSubActions ?? []).Select((c, ci) => CloneConcreteSubAction(c, ci)).ToList();
            cloneIfElse.FalseSubActions = (srcIfElse.FalseSubActions ?? []).Select((c, ci) => CloneConcreteSubAction(c, ci)).ToList();
        }
        return clone;
    }

    private static List<SubActionType> MapImportedSubActionDtos(IReadOnlyList<ActionSubActionDto>? dtos) =>
        (dtos ?? [])
            .OrderBy(s => s.Index)
            .Select((s, idx) =>
            {
                var st = Enum.TryParse<SubActionTypes>(s.SubActionType, true, out var parsed) ? parsed : SubActionTypes.SendMessage;
                var instance = CreateConcreteSubAction(
                    st,
                    idx,
                    s.Text ?? string.Empty,
                    s.Enabled,
                    properties: ConvertObjectDictionary(s.Properties));
                if (instance is LogicIfElseType ifElse)
                {
                    ifElse.TrueSubActions = MapImportedSubActionDtos(s.TrueSubActions);
                    ifElse.FalseSubActions = MapImportedSubActionDtos(s.FalseSubActions);
                }
                return instance;
            })
            .ToList();

    private static SubActionType CreateConcreteSubAction(
        SubActionTypes type,
        int index,
        string text,
        bool enabled,
        Guid? id = null,
        Dictionary<string, object?>? properties = null,
        bool overrideEnabledFromOuter = true)
    {
        var clrType = SubActionRegistry.GetSubActionType(type) ?? typeof(SendMessageType);
        var instance = (SubActionType)Activator.CreateInstance(clrType)!;
        if (id.HasValue && id.Value != Guid.Empty)
        {
            instance.Id = id.Value;
        }

        instance.Index = index;
        instance.SubActionTypes = type;
        instance.Text = text;
        instance.Enabled = enabled;

        if (properties != null && instance is ISubActionUIProvider uiProvider)
        {
            var coerced = CoercePropertiesForInstance(instance, properties);
            uiProvider.SetValues(coerced);
        }

        instance.Index = index;
        instance.SubActionTypes = type;
        if (overrideEnabledFromOuter)
        {
            instance.Enabled = enabled;
        }

        if (instance is PlaySoundType playSound && string.IsNullOrWhiteSpace(playSound.File) && !string.IsNullOrWhiteSpace(text))
        {
            playSound.File = text.Trim();
        }

        return instance;
    }

    private static Dictionary<string, object?> CoercePropertiesForInstance(
        SubActionType instance,
        Dictionary<string, object?> properties)
    {
        var clrType = instance.GetType();
        var result = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, rawVal) in properties)
        {
            var prop = clrType.GetProperty(key, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.IgnoreCase);
            var targetKey = prop?.Name ?? key;
            if (rawVal == null || prop == null)
            {
                result[targetKey] = rawVal;
                continue;
            }

            var targetType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;
            result[targetKey] = CoerceValueToType(rawVal, targetType);
        }

        return result;
    }

    private static object? CoerceValueToType(object rawVal, Type targetType)
    {
        if (targetType.IsInstanceOfType(rawVal))
            return rawVal;

        try
        {
            if (targetType == typeof(float))
            {
                if (rawVal is int or long or double or decimal)
                    return Convert.ToSingle(rawVal);
                if (rawVal is string s && float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f))
                    return f;
            }
            else if (targetType == typeof(double))
            {
                if (rawVal is int or long or float or decimal)
                    return Convert.ToDouble(rawVal);
                if (rawVal is string s && double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d))
                    return d;
            }
            else if (targetType == typeof(int))
            {
                if (rawVal is long or float or double or decimal)
                    return Convert.ToInt32(rawVal);
                if (rawVal is string s && int.TryParse(s, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var i))
                    return i;
            }
            else if (targetType == typeof(bool))
            {
                if (rawVal is string s && bool.TryParse(s, out var b))
                    return b;
            }
            else if (targetType == typeof(Guid))
            {
                if (rawVal is string s && Guid.TryParse(s, out var g))
                    return g;
            }
        }
        catch
        {
            // Leave raw value for provider's own SetValues / Validate to handle
        }

        return rawVal;
    }

    private static Dictionary<string, object?>? ConvertJsonElementDictionary(Dictionary<string, JsonElement>? raw)
    {
        if (raw == null || raw.Count == 0) return null;
        var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, el) in raw)
        {
            dict[key] = ConvertJsonElement(el);
        }
        return dict;
    }

    private static Dictionary<string, object?>? ConvertObjectDictionary(Dictionary<string, object?>? raw)
    {
        if (raw == null || raw.Count == 0) return null;
        var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, val) in raw)
        {
            dict[key] = val is JsonElement el ? ConvertJsonElement(el) : val;
        }
        return dict;
    }

    private static object? ConvertJsonElement(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.String => el.GetString(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Number => el.TryGetInt32(out var i) ? i : el.TryGetInt64(out var l) ? l : el.GetDouble(),
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        _ => el.GetRawText(),
    };

    private static ActionSubActionDto MapSubAction(SubActionType s)
    {
        var props = s is ISubActionUIProvider uiProvider ? uiProvider.GetValues() : null;
        var displayText = string.IsNullOrEmpty(s.Text) && s is PlaySoundType ps ? ps.File : s.Text;
        IReadOnlyList<ActionSubActionDto>? trueSubs = null;
        IReadOnlyList<ActionSubActionDto>? falseSubs = null;
        if (s is LogicIfElseType ifElse)
        {
            trueSubs = (ifElse.TrueSubActions ?? []).OrderBy(c => c.Index).Select(MapSubAction).ToList();
            falseSubs = (ifElse.FalseSubActions ?? []).OrderBy(c => c.Index).Select(MapSubAction).ToList();
        }
        return new ActionSubActionDto(s.Id, s.Index, s.SubActionTypes.ToString(), displayText, s.Enabled, props, trueSubs, falseSubs);
    }

    private static ActionTriggerDto MapTrigger(TriggerType t) =>
        new(t.Id, t.Name, t.Type.ToString(), t.Configuration, t.Enabled, t.TimerGroupId, t.CommandId, t.DefaultCommandId, t.KeywordId);

    private static ActionDetailDto MapAction(ActionType a) =>
        new(
            a.Id,
            a.Name,
            a.Group,
            a.Enabled,
            a.RandomAction,
            a.ConcurrentAction,
            a.OnlineOnly,
            a.QueueName,
            (a.Triggers ?? []).Select(MapTrigger).ToList(),
            (a.SubActions ?? []).OrderBy(s => s.Index).Select(MapSubAction).ToList(),
            (a.CatchSubActions ?? []).OrderBy(s => s.Index).Select(MapSubAction).ToList());
}
