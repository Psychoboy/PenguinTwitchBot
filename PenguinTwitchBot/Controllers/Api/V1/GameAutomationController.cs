using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.SubActions;
using PenguinTwitchBot.Bot.Actions.Triggers;
using PenguinTwitchBot.Bot.Actions.Variables;
using PenguinTwitchBot.Bot.Actions.Variables.Triggers;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Games.UfoClaw;
using PenguinTwitchBot.Bot.Commands.WheelSpin;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Pages.Games;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record LinkedAutomationActionDto(
    Guid Id,
    string Name,
    bool Enabled,
    bool TriggerEnabled);

public sealed record OutcomeVariableDto(
    string Name,
    string Description,
    string ExampleValue);

public sealed record GameOutcomeItemDto(
    string EventType,
    string DisplayName,
    string SuggestedMessage,
    bool DefaultAddPoints,
    bool DefaultAddMessage,
    string DefaultAmountExpression,
    bool SupportsPrizeFilter,
    IReadOnlyList<OutcomeVariableDto> Variables,
    IReadOnlyList<LinkedAutomationActionDto> LinkedActions);

public sealed record AutomationActionOptionDto(Guid Id, string Name, bool Enabled);

public sealed record GameAutomationsResponseDto(
    string DefaultCommandName,
    bool HasWinAndBullseyeWarning,
    IReadOnlyList<GameOutcomeItemDto> Outcomes,
    IReadOnlyList<AutomationActionOptionDto> AllActions,
    IReadOnlyList<string> PointTypes,
    IReadOnlyList<string> Operations,
    IReadOnlyList<string> PrizeLabels);

public sealed record PreviewAutomationAmountRequest(
    string DefaultCommandName,
    string EventType,
    string Operation,
    string PointTypeName,
    string AmountExpression);

public sealed record PreviewAutomationAmountResponse(
    bool Valid,
    string Message);

public sealed record CreateGameAutomationRequest(
    string DefaultCommandName,
    string GameTitle,
    string EventType,
    string? PrizeLabel,
    bool CreateNewAction,
    string? NewActionName,
    bool AddPointsSubAction,
    string? PointTypeName,
    string? Operation,
    string? TargetUser,
    string? AmountExpression,
    bool AddMessageSubAction,
    string? MessageTemplate,
    Guid? ExistingActionId);

public sealed record CreateGameAutomationResponse(
    Guid ActionId,
    string ActionName);

[ApiController]
[Route("api/v1/admin/games/automations")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class GameAutomationController(
    IActionManagementService actionService,
    ICommandHandler commandHandler,
    IPointsSystem pointsSystem,
    IEnumerable<ITriggerVariableResolver> triggerVariableResolvers,
    IServiceProvider serviceProvider) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(GameAutomationsResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GameAutomationsResponseDto>> GetAutomations([FromQuery] string defaultCommandName, [FromQuery] string? gameTitle = null)
    {
        if (string.IsNullOrWhiteSpace(defaultCommandName))
        {
            return Problem(title: "Missing command", detail: "defaultCommandName is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var game = GameDescriptorRegistry.FindByCommandName(defaultCommandName);
        var resolvedTitle = string.IsNullOrWhiteSpace(gameTitle) ? (game?.Title ?? defaultCommandName) : gameTitle;
        var eventTypes = game?.GetOutcomeEvents(defaultCommandName);

        var outcomeTriggers = TriggerCatalog.AllTriggers
            .Where(item =>
                item.Type == TriggerTypes.DefaultCommand &&
                string.Equals(item.DefaultCommandName, defaultCommandName, StringComparison.OrdinalIgnoreCase) &&
                (eventTypes == null || eventTypes.Contains(item.DefaultCommandEventType ?? string.Empty, StringComparer.OrdinalIgnoreCase)))
            .ToList();

        var actions = await actionService.GetAllActionsAsync();
        var pointTypes = (await pointsSystem.GetPointTypes())
            .OrderBy(pt => pt.Name)
            .Select(pt => pt.Name)
            .ToList();

        var hasWinAndBullseyeWarning =
            outcomeTriggers.Any(item => item.DefaultCommandEventType?.EndsWith(".Win", StringComparison.OrdinalIgnoreCase) == true) &&
            outcomeTriggers.Any(item => item.DefaultCommandEventType?.EndsWith(".Bullseye", StringComparison.OrdinalIgnoreCase) == true);

        var outcomes = outcomeTriggers.Select(outcome =>
        {
            var eventType = outcome.DefaultCommandEventType ?? string.Empty;
            var linked = actions
                .Where(a => a.Id != Guid.Empty && a.Triggers.Any(t => IsMatchingTrigger(t, outcome)))
                .OrderBy(a => a.Name)
                .Select(a => new LinkedAutomationActionDto(
                    a.Id,
                    a.Name,
                    a.Enabled,
                    a.Triggers.Any(t => t.Enabled && IsMatchingTrigger(t, outcome))))
                .ToList();

            var variables = ResolveOutcomeVariables(defaultCommandName, resolvedTitle, eventType);
            var (addPoints, addMessage, amountExpr) = ComputeOutcomeDefaults(defaultCommandName, eventType);
            var suggested = GetSuggestedMessage(eventType, outcome.DisplayName, resolvedTitle);
            var supportsPrizeFilter = eventType is DefaultCommandEventTypes.WheelSpinResult or DefaultCommandEventTypes.UfoClawResult;

            return new GameOutcomeItemDto(
                eventType,
                outcome.DisplayName,
                suggested,
                addPoints,
                addMessage,
                amountExpr,
                supportsPrizeFilter,
                variables,
                linked);
        }).ToList();

        var allActionOptions = actions
            .Where(a => a.Id != Guid.Empty)
            .OrderBy(a => a.Name)
            .Select(a => new AutomationActionOptionDto(a.Id, a.Name, a.Enabled))
            .ToList();

        var prizeLabels = await LoadPrizeLabelsAsync(outcomeTriggers);

        return Ok(new GameAutomationsResponseDto(
            defaultCommandName,
            hasWinAndBullseyeWarning,
            outcomes,
            allActionOptions,
            pointTypes,
            Enum.GetNames<ManagePointsOperation>(),
            prizeLabels));
    }

    [HttpPost("preview-amount")]
    [ProducesResponseType(typeof(PreviewAutomationAmountResponse), StatusCodes.Status200OK)]
    public ActionResult<PreviewAutomationAmountResponse> PreviewAmount([FromBody] PreviewAutomationAmountRequest request)
    {
        if (!Enum.TryParse<ManagePointsOperation>(request.Operation, true, out var operation))
        {
            return Ok(new PreviewAutomationAmountResponse(false, "Invalid points operation."));
        }

        var expr = request.AmountExpression ?? string.Empty;
        var variables = ResolveOutcomeVariables(request.DefaultCommandName, request.DefaultCommandName, request.EventType);
        if (expr.Contains("%PointsAwarded%", StringComparison.OrdinalIgnoreCase) &&
            !variables.Any(v => string.Equals(v.Name, "PointsAwarded", StringComparison.OrdinalIgnoreCase)))
        {
            return Ok(new PreviewAutomationAmountResponse(false, "%PointsAwarded% is not supported for this outcome."));
        }

        if (!TryEvaluateAmount(expr, operation, out var amount))
        {
            return Ok(new PreviewAutomationAmountResponse(false, "Enter a valid whole-number formula; amount must be positive except Set may be zero."));
        }

        var tokenLabel = expr.Contains("%PointsAwarded%", StringComparison.OrdinalIgnoreCase) ? "PointsAwarded = 50" : "Score = 100";
        var ptLabel = string.IsNullOrWhiteSpace(request.PointTypeName) ? "points" : request.PointTypeName;
        return Ok(new PreviewAutomationAmountResponse(true, $"Preview at {tokenLabel}: {operation} {amount:N0} {ptLabel}."));
    }

    [HttpPost]
    [ProducesResponseType(typeof(CreateGameAutomationResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<CreateGameAutomationResponse>> CreateAutomation([FromBody] CreateGameAutomationRequest request)
    {
        var selectedOutcome = TriggerCatalog.AllTriggers.FirstOrDefault(item =>
            item.Type == TriggerTypes.DefaultCommand &&
            string.Equals(item.DefaultCommandName, request.DefaultCommandName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(item.DefaultCommandEventType, request.EventType, StringComparison.OrdinalIgnoreCase));

        if (selectedOutcome?.DefaultCommandEventType is not string eventType || selectedOutcome.DefaultCommandName is not string defaultCommandName)
        {
            return Problem(title: "Invalid outcome", detail: "Select a valid game outcome.", statusCode: StatusCodes.Status400BadRequest);
        }

        var defaultCommand = await commandHandler.GetDefaultCommandByDefaultCommandName(defaultCommandName);
        if (defaultCommand == null || defaultCommand.Id == Guid.Empty)
        {
            return Problem(title: "Command unavailable", detail: $"The {defaultCommandName} default command is not available.", statusCode: StatusCodes.Status400BadRequest);
        }

        var prizeFilter = eventType is DefaultCommandEventTypes.WheelSpinResult or DefaultCommandEventTypes.UfoClawResult &&
                          !string.IsNullOrWhiteSpace(request.PrizeLabel)
            ? request.PrizeLabel.Trim()
            : null;

        var actions = await actionService.GetAllActionsAsync();

        if (request.CreateNewAction)
        {
            var actionName = (request.NewActionName ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(actionName))
            {
                return Problem(title: "Missing name", detail: "New action name is required.", statusCode: StatusCodes.Status400BadRequest);
            }

            if (actions.Any(a => a.Name.Equals(actionName, StringComparison.OrdinalIgnoreCase)))
            {
                return Problem(title: "Duplicate name", detail: "An action with that name already exists. Choose another name or link the existing action.", statusCode: StatusCodes.Status409Conflict);
            }

            var action = new ActionType
            {
                Name = actionName,
                Group = "Minigames",
                Enabled = true,
                QueueName = "Default",
                SubActions = [],
                CatchSubActions = [],
                Triggers = [BuildTrigger(selectedOutcome, defaultCommand.Id, prizeFilter)]
            };

            if (request.AddPointsSubAction)
            {
                if (!Enum.TryParse<ManagePointsOperation>(request.Operation, true, out var operation))
                {
                    return Problem(title: "Invalid operation", detail: "Select a valid points operation.", statusCode: StatusCodes.Status400BadRequest);
                }

                var amountExpr = (request.AmountExpression ?? string.Empty).Trim();
                var variables = ResolveOutcomeVariables(defaultCommandName, request.GameTitle, eventType);
                if (amountExpr.Contains("%PointsAwarded%", StringComparison.OrdinalIgnoreCase) &&
                    !variables.Any(v => string.Equals(v.Name, "PointsAwarded", StringComparison.OrdinalIgnoreCase)))
                {
                    return Problem(title: "Unsupported variable", detail: "%PointsAwarded% is not supported for this outcome.", statusCode: StatusCodes.Status400BadRequest);
                }

                if (!TryEvaluateAmount(amountExpr, operation, out _))
                {
                    return Problem(title: "Invalid amount", detail: "Enter a valid whole-number formula; amount must be positive except Set may be zero.", statusCode: StatusCodes.Status400BadRequest);
                }

                var pointsSubAction = new ManagePointsType
                {
                    Index = action.SubActions.Count,
                    PointTypeName = request.PointTypeName ?? string.Empty,
                    Operation = operation.ToString(),
                    TargetUser = string.IsNullOrWhiteSpace(request.TargetUser) ? "%UserId%" : request.TargetUser,
                    Amount = amountExpr,
                    Text = $"{operation} {request.PointTypeName} points"
                };
                var validation = pointsSubAction.Validate(pointsSubAction.GetValues());
                if (validation != null)
                {
                    return Problem(title: "Invalid points sub-action", detail: validation, statusCode: StatusCodes.Status400BadRequest);
                }
                action.SubActions.Add(pointsSubAction);
            }

            if (request.AddMessageSubAction)
            {
                var message = (request.MessageTemplate ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(message))
                {
                    return Problem(title: "Missing message", detail: "Outcome message template is required.", statusCode: StatusCodes.Status400BadRequest);
                }
                action.SubActions.Add(new SendMessageType
                {
                    Index = action.SubActions.Count,
                    Text = message,
                    StreamOnly = false,
                    Enabled = true
                });
            }

            var created = await actionService.CreateActionAsync(action);
            return Ok(new CreateGameAutomationResponse(created.Id, created.Name));
        }

        var existingAction = actions.FirstOrDefault(a => a.Id == request.ExistingActionId);
        if (existingAction == null || existingAction.Id == Guid.Empty)
        {
            return Problem(title: "Action not found", detail: "Select an existing action.", statusCode: StatusCodes.Status400BadRequest);
        }

        var actionTriggers = await actionService.GetTriggersForActionAsync(existingAction.Id);
        var matchingTriggers = actionTriggers
            .Where(t => IsSameOutcome(t, defaultCommandName, eventType, prizeFilter))
            .ToList();

        if (matchingTriggers.Count > 1)
        {
            return Problem(title: "Multiple matching triggers", detail: "This action already has multiple matching triggers. Review them in Manage Actions before adding another.", statusCode: StatusCodes.Status409Conflict);
        }

        if (matchingTriggers.Count == 1)
        {
            var existingTrigger = matchingTriggers[0];
            if (existingTrigger.Enabled)
            {
                return Problem(title: "Already linked", detail: "That action is already linked to this outcome.", statusCode: StatusCodes.Status409Conflict);
            }

            existingTrigger.Enabled = true;
            await actionService.UpdateTriggerAsync(existingTrigger);
            return Ok(new CreateGameAutomationResponse(existingAction.Id, existingAction.Name));
        }

        var trigger = BuildTrigger(selectedOutcome, defaultCommand.Id, prizeFilter);
        trigger.ActionId = existingAction.Id;
        await actionService.CreateTriggerAsync(trigger);
        return Ok(new CreateGameAutomationResponse(existingAction.Id, existingAction.Name));
    }

    private List<OutcomeVariableDto> ResolveOutcomeVariables(string defaultCommandName, string gameTitle, string eventType)
    {
        if (string.IsNullOrWhiteSpace(eventType)) return [];
        var trigger = new TriggerType
        {
            Name = $"{gameTitle} {eventType}",
            Type = TriggerTypes.DefaultCommand,
            Configuration = JsonSerializer.Serialize(new DefaultCommandTriggerConfiguration
            {
                DefaultCommandName = defaultCommandName,
                EventType = eventType
            })
        };

        var variables = new Dictionary<string, ActionVariableInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var resolver in triggerVariableResolvers.Where(r => r.CanHandle(trigger.Type)))
        {
            resolver.ResolveVariables(trigger, variables);
        }

        return variables.Values
            .Where(v => v.Category == "Triggers")
            .OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
            .Select(v => new OutcomeVariableDto(v.Name, v.Description ?? string.Empty, v.ExampleValue ?? v.Name))
            .ToList();
    }

    private async Task<List<string>> LoadPrizeLabelsAsync(List<TriggerItemInfo> outcomes)
    {
        var labels = new List<string>();
        try
        {
            if (outcomes.Any(o => o.DefaultCommandEventType == DefaultCommandEventTypes.WheelSpinResult) &&
                serviceProvider.GetService(typeof(IWheelService)) is IWheelService wheels)
            {
                labels.AddRange((await wheels.GetWheels()).SelectMany(w => w.Properties.Select(p => p.Label)));
            }
            if (outcomes.Any(o => o.DefaultCommandEventType == DefaultCommandEventTypes.UfoClawResult) &&
                serviceProvider.GetService(typeof(IUfoClawService)) is IUfoClawService claw)
            {
                labels.AddRange((await claw.GetAsync()).Settings.PrizeSets.SelectMany(s => s.Entries.Select(e => e.Label)));
            }
        }
        catch
        {
            // Optional suggestions
        }

        return labels
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => l.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(l => l, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static TriggerType BuildTrigger(TriggerItemInfo outcome, Guid defaultCommandId, string? prizeFilter)
    {
        var baseName = TriggerCatalog.GetDefaultCommandTriggerName(outcome.DefaultCommandName!, outcome.DefaultCommandEventType!);
        return new TriggerType
        {
            Name = prizeFilter != null ? $"{baseName} - {prizeFilter}" : baseName,
            Type = TriggerTypes.DefaultCommand,
            Configuration = JsonSerializer.Serialize(new DefaultCommandTriggerConfiguration
            {
                DefaultCommandName = outcome.DefaultCommandName!,
                EventType = outcome.DefaultCommandEventType!,
                PrizeLabel = prizeFilter
            }),
            DefaultCommandId = defaultCommandId,
            Enabled = true
        };
    }

    private static bool IsMatchingTrigger(TriggerType trigger, TriggerItemInfo outcome)
    {
        if (trigger.Type != TriggerTypes.DefaultCommand) return false;
        try
        {
            var config = JsonSerializer.Deserialize<DefaultCommandTriggerConfiguration>(trigger.Configuration);
            return config != null &&
                   string.Equals(config.DefaultCommandName, outcome.DefaultCommandName, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(config.EventType, outcome.DefaultCommandEventType, StringComparison.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool IsSameOutcome(TriggerType trigger, string commandName, string eventType, string? prizeLabel)
    {
        if (trigger.Type != TriggerTypes.DefaultCommand) return false;
        try
        {
            var config = JsonSerializer.Deserialize<DefaultCommandTriggerConfiguration>(trigger.Configuration);
            return config != null &&
                   string.Equals(config.DefaultCommandName, commandName, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(config.EventType, eventType, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(config.PrizeLabel?.Trim() ?? string.Empty, prizeLabel ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryEvaluateAmount(string expression, ManagePointsOperation operation, out long amount)
    {
        amount = 0;
        var sampleVariables = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Score"] = "100",
            ["PointsAwarded"] = "50",
            ["User"] = "PreviewViewer",
            ["UserId"] = "preview-user"
        };
        var evaluated = VariableReplacer.ReplaceVariables(expression, sampleVariables);
        if (!decimal.TryParse(evaluated, NumberStyles.Number, CultureInfo.InvariantCulture, out var numeric) ||
            numeric != decimal.Truncate(numeric) ||
            numeric < long.MinValue || numeric > long.MaxValue)
        {
            return false;
        }

        amount = (long)numeric;
        return operation == ManagePointsOperation.Set ? amount >= 0 : amount > 0;
    }

    private static (bool AddPoints, bool AddMessage, string AmountExpr) ComputeOutcomeDefaults(string defaultCommandName, string eventType)
    {
        var isRacing = string.Equals(defaultCommandName, "race", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(defaultCommandName, "timetrial", StringComparison.OrdinalIgnoreCase) ||
                       eventType.StartsWith("Racing.", StringComparison.OrdinalIgnoreCase);
        var isTimeTrial = string.Equals(defaultCommandName, "timetrial", StringComparison.OrdinalIgnoreCase) ||
                          eventType == DefaultCommandEventTypes.RacingTimeTrialComplete;
        var isScoreOutcome = eventType.EndsWith(".Win", StringComparison.OrdinalIgnoreCase) ||
                             eventType.EndsWith(".Bullseye", StringComparison.OrdinalIgnoreCase) ||
                             eventType == DefaultCommandEventTypes.RacingPodium ||
                             eventType == DefaultCommandEventTypes.RacingDerbyKnockout ||
                             eventType == DefaultCommandEventTypes.RacingEnd;

        var addPoints = isScoreOutcome;
        var addMessage = isScoreOutcome || eventType is DefaultCommandEventTypes.UfoClawResult or DefaultCommandEventTypes.WheelSpinResult || isRacing;
        var amountExpr = eventType == DefaultCommandEventTypes.PlinkoWin
            ? "1"
            : (isRacing && !isTimeTrial) ? "%PointsAwarded%" : isScoreOutcome ? "%Score%" : "1";

        return (addPoints, addMessage, amountExpr);
    }

    private static string GetSuggestedMessage(string eventType, string outcomeName, string gameTitle) =>
        eventType switch
        {
            DefaultCommandEventTypes.UfoClawResult => "The claw chose %WinningLabel% from %PrizeSetName%!",
            DefaultCommandEventTypes.WheelSpinResult => "The wheel landed on %WinningLabel%!",
            DefaultCommandEventTypes.ParachuteBullseye => "%User% landed on the target with %Score% pts! BULLSEYE! (%DistanceFromCenter% from center, %DropletHits% droplet hits)",
            DefaultCommandEventTypes.ParachuteWin => "%User% landed on the target with %Score% pts! (%DistanceFromCenter% from center, %DropletHits% droplet hits)",
            DefaultCommandEventTypes.ParachuteLose => "%User% missed the target (%DistanceFromCenter% from center, %DropletHits% droplet hits)",
            DefaultCommandEventTypes.ParachuteStart => "%TriggeredBy% started Parachute Drop for %Duration%s (%Theme%).",
            DefaultCommandEventTypes.ParachuteEnd => "Parachute Drop round ended: %TotalDrops% drops in %Duration%s (%Theme%).",
            DefaultCommandEventTypes.ParachuteRocketKill => "%Attacker%'s rocket took down %Victim%'s parachute (score %Score%).",
            DefaultCommandEventTypes.PlinkoWin => "%User%'s Plinko token landed in [%BucketLabel%]!",
            DefaultCommandEventTypes.PlinkoLose => "%User%'s Plinko token landed in [%BucketLabel%] (%Score% pts)",
            DefaultCommandEventTypes.PlinkoStart => "%TriggeredBy% started Plinko Bounce for %Duration%s (%Theme%).",
            DefaultCommandEventTypes.PlinkoEnd => "Plinko Bounce round ended: %TotalTokens% tokens in %Duration%s (%Theme%).",
            DefaultCommandEventTypes.BalloonBullseye => "%User% reached the cloud platform with %Score% pts! BULLSEYE! (%DistanceFromCenter% from center)",
            DefaultCommandEventTypes.BalloonWin => "%User% reached the cloud platform with %Score% pts! (%DistanceFromCenter% from center)",
            DefaultCommandEventTypes.BalloonLose => "%User% missed the cloud platform with %Score% pts (%DistanceFromCenter% from center)",
            DefaultCommandEventTypes.BalloonPopped => "%User%'s balloon popped (%DistanceFromCenter% from center, %Score% pts)",
            DefaultCommandEventTypes.BalloonStart => "%TriggeredBy% started Balloon Ascent for %Duration%s (%Theme%).",
            DefaultCommandEventTypes.BalloonEnd => "Balloon Ascent round ended: %TotalDrops% launches in %Duration%s (%Theme%).",
            DefaultCommandEventTypes.CurlingBullseye => "%User% landed on the button with %Score% pts! (bullseye on %IceCondition%, target %TargetDistance%%)",
            DefaultCommandEventTypes.CurlingWin => "%User% landed on the button with %Score% pts! on %IceCondition% (target %TargetDistance%%)",
            DefaultCommandEventTypes.CurlingLose => "%User% missed the button with %Score% pts on %IceCondition% (target %TargetDistance%%)",
            DefaultCommandEventTypes.CurlingStart => "%TriggeredBy% started Curling on %Condition% (target %TargetDistance%%) for %Duration%s.",
            DefaultCommandEventTypes.CurlingEnd => "Curling round ended: %TotalDrops% stones in %Duration%s.",
            DefaultCommandEventTypes.GolfBullseye => "%User% finished on the green with %Score% pts (%StrokeNumber% stroke(s))! (bullseye on %GreenCondition%, pin %PinDistance%%)",
            DefaultCommandEventTypes.GolfWin => "%User% finished on the green with %Score% pts (%StrokeNumber% stroke(s))! (%GreenCondition%, pin %PinDistance%%)",
            DefaultCommandEventTypes.GolfLose => "%User% missed the green with %Score% pts (%StrokeNumber% stroke(s), %GreenCondition%, pin %PinDistance%%)",
            DefaultCommandEventTypes.GolfStart => "%TriggeredBy% started Golf on %Condition% (pin %TargetDistance%%) for %Duration%s.",
            DefaultCommandEventTypes.GolfEnd => "Golf round ended: %TotalDrops% shots in %Duration%s.",
            DefaultCommandEventTypes.RacingComplete => "The %GameMode% race has concluded! Winner: %Winner% (%WinnerLapTime%s)! Results: %ResultsSummary%",
            DefaultCommandEventTypes.RacingWin => "%User% took 1ST PLACE in the %RacingMode% race with a time of %LapTime%s! (+%PointsAwarded% pts)",
            DefaultCommandEventTypes.RacingPodium => "%User% took %Placement% place on the podium in %LapTime%s!",
            DefaultCommandEventTypes.RacingEnd => "%User% finished the race in %Placement% place (%LapTime%s)!",
            DefaultCommandEventTypes.RacingDerbyKnockout => "%Attacker% totaled %Victim%'s kart in the Demolition Derby! (+%PointsAwarded% pts)",
            DefaultCommandEventTypes.RacingWreck => "%User% suffered a crash during the race (%WreckCount% wrecks)!",
            DefaultCommandEventTypes.RacingStart => "The green flag has dropped! %RacerCount% drivers are racing on %TrackType% (%Theme%)!",
            DefaultCommandEventTypes.RacingLobbyOpened => "A new %GameMode% race lobby is open! Type !race to join (%Duration%s)! (%Theme%)",
            DefaultCommandEventTypes.RacingTimeTrialComplete => "%User% completed the time trial in %LapTime%s (%WreckCount% wrecks)!",
            DefaultCommandEventTypes.StarshipBoardingOpened or DefaultCommandEventTypes.StarshipEventOpened or
                DefaultCommandEventTypes.StarshipEventStepAdvanced or DefaultCommandEventTypes.StarshipEventResolved or
                DefaultCommandEventTypes.StarshipEventSucceeded or DefaultCommandEventTypes.StarshipEventFailed or
                DefaultCommandEventTypes.StarshipVoyageEnded => "%ChatMessage%",
            DefaultCommandEventTypes.StarshipCrewRewardBanked => "%User% banked %AmountFormatted% %PointType%.",
            _ => $"{(string.IsNullOrWhiteSpace(outcomeName) ? gameTitle : outcomeName)}."
        };
}
