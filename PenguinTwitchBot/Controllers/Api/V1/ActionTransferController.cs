using PenguinTwitchBot.Models.Api.V1;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using static PenguinTwitchBot.Controllers.Api.V1.ActionsAdminHelpers;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/actions")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class ActionTransferController(
    IActionManagementService actionService) : ControllerBase
{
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
}
