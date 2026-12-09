using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Actions;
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
    Dictionary<string, object?>? Properties = null);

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

public sealed record ActionRefOptionDto(Guid Id, string Name);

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
    Dictionary<string, JsonElement>? Properties = null);

public sealed record SaveActionRequest(
    string Name,
    string Group,
    bool Enabled,
    bool RandomAction,
    bool ConcurrentAction,
    bool OnlineOnly,
    string QueueName,
    List<SaveSubActionRequest>? SubActions = null,
    List<SaveSubActionRequest>? CatchSubActions = null);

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

        return Ok(new ActionsWorkspaceBootstrapDto(
            actions.OrderBy(a => a.Group, StringComparer.OrdinalIgnoreCase)
                .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
                .Select(MapAction)
                .ToList(),
            queues.Select(q => q.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(),
            Enum.GetNames<TriggerTypes>(),
            Enum.GetNames<SubActionTypes>().Where(n => n != nameof(SubActionTypes.None)).ToList(),
            actionCmds.OrderBy(c => c.CommandName).Select(c => new ActionRefOptionDto(c.Id, $"!{c.CommandName}")).ToList(),
            defaultCmds.OrderBy(c => c.CustomCommandName).Select(c => new ActionRefOptionDto(c.Id, $"!{c.CustomCommandName}")).ToList(),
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
                SubActions = (dto.SubActions ?? []).OrderBy(s => s.Index)
                    .Select((s, idx) => CreateConcreteSubAction(
                        Enum.TryParse<SubActionTypes>(s.SubActionType, true, out var st) ? st : SubActionTypes.SendMessage,
                        idx,
                        s.Text ?? string.Empty,
                        s.Enabled,
                        properties: ConvertObjectDictionary(s.Properties)))
                    .ToList(),
                CatchSubActions = (dto.CatchSubActions ?? []).OrderBy(s => s.Index)
                    .Select((s, idx) => CreateConcreteSubAction(
                        Enum.TryParse<SubActionTypes>(s.SubActionType, true, out var st) ? st : SubActionTypes.SendMessage,
                        idx,
                        s.Text ?? string.Empty,
                        s.Enabled,
                        properties: ConvertObjectDictionary(s.Properties)))
                    .ToList(),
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

    private static List<SubActionType> MapIncomingSubActions(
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

            return CreateConcreteSubAction(targetType, idx, s.Text ?? string.Empty, s.Enabled, s.Id, baseValues);
        }).ToList();
    }

    private static SubActionType CloneConcreteSubAction(SubActionType source, int index)
    {
        var values = source is ISubActionUIProvider provider ? provider.GetValues() : null;
        return CreateConcreteSubAction(source.SubActionTypes, index, source.Text, source.Enabled, id: null, properties: values);
    }

    private static SubActionType CreateConcreteSubAction(
        SubActionTypes type,
        int index,
        string text,
        bool enabled,
        Guid? id = null,
        Dictionary<string, object?>? properties = null)
    {
        var clrType = SubActionRegistry.GetSubActionType(type) ?? typeof(SendMessageType);
        var instance = (SubActionType)Activator.CreateInstance(clrType)!;
        if (id.HasValue && id.Value != Guid.Empty)
        {
            instance.Id = id.Value;
        }

        if (properties != null && instance is ISubActionUIProvider uiProvider)
        {
            uiProvider.SetValues(properties);
        }

        instance.Index = index;
        instance.SubActionTypes = type;
        instance.Text = text;
        instance.Enabled = enabled;

        if (instance is PlaySoundType playSound && string.IsNullOrWhiteSpace(playSound.File) && !string.IsNullOrWhiteSpace(text))
        {
            playSound.File = text.Trim();
        }

        return instance;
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
        return new ActionSubActionDto(s.Id, s.Index, s.SubActionTypes.ToString(), displayText, s.Enabled, props);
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
