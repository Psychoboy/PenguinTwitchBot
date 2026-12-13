using System.Collections.Concurrent;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Commands.Games.UfoClaw;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers;

public sealed class UfoClawControlHandler(IUfoClawService service) : SubActionHandlerBase<UfoClawControlType>
{
    public override SubActionTypes SupportedType => SubActionTypes.UfoClawControl;
    protected override async Task<SubActionResult> ExecuteTypedAsync(UfoClawControlType control, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
    {
        await service.ControlAsync(control.Operation, control.Mode, VariableReplacer.ReplaceVariables(control.PrizeSetId, variables), new CommandEventArgs
        {
            UserId = variables.GetValueOrDefault("UserId") ?? "",
            Name = NonEmpty(variables.GetValueOrDefault("Name")) ?? NonEmpty(variables.GetValueOrDefault("User")) ?? "system",
            DisplayName = variables.GetValueOrDefault("DisplayName") ?? "System"
        });
        context?.LogMessage(subActionIndex, $"UFO Claw: {control.Operation}");
        return SubActionResult.Completed();
    }

    private static string? NonEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}