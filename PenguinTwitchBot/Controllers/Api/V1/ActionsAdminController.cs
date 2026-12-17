using PenguinTwitchBot.Models.Api.V1;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Actions.Triggers;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Services;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.UI;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using static PenguinTwitchBot.Controllers.Api.V1.ActionsAdminHelpers;

namespace PenguinTwitchBot.Controllers.Api.V1;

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
    MediaUploadService mediaUploadService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator) : ControllerBase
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
        var disabledModules = featureRuntimeCoordinator.GetFeatures()
            .Where(f => !f.IsEnabled)
            .Select(f => f.ModuleName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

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
            defaultCmds.OrderBy(c => c.CustomCommandName).Select(c => new ActionRefOptionDto(c.Id, $"!{c.CustomCommandName}", c.CommandName, disabledModules.Contains(c.ModuleName ?? ""))).ToList(),
            keywords.OrderBy(k => k.CommandName).Select(k => new ActionRefOptionDto(k.Id, k.CommandName)).ToList(),
            timers.OrderBy(t => t.Name).Select(t => new ActionRefOptionDto(t.Id, t.Name)).ToList(),
            pointTypes.OrderBy(p => p.Name).Select(p => new ActionRefOptionDto(p.Id, p.Name)).ToList(),
            audioFiles,
            counters.Select(c => c.CounterName).OrderBy(n => n).ToList(),
            Enum.GetValues<TriggerTypes>()
                .Where(t => !TriggerFeatureGate.IsAvailable(t, featureRuntimeCoordinator))
                .Select(t => t.ToString())
                .ToList()));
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
}
