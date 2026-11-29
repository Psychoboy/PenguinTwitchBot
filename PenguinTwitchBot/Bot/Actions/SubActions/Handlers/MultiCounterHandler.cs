using System.Collections.Concurrent;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Services;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers;

public class MultiCounterHandler(ICounterService counterService) : SubActionHandlerBase<MultiCounterType>
{
    public override SubActionTypes SupportedType => SubActionTypes.MultiCounter;

    protected override async Task<SubActionResult> ExecuteTypedAsync(MultiCounterType multiCounterSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
    {

        var counterName = multiCounterSubAction.Name;
        if (string.IsNullOrWhiteSpace(counterName))
        {
            return SubActionResult.Completed();
        }

        var eventArgs = variables.ContainsKey("OriginalEventArgs") ? CommandEventArgsConverter.FromDictionary(variables) : null;
        CounterResult result;

        if (multiCounterSubAction.Operation == CounterOperation.CommandArgs)
        {
            result = await counterService.EvaluateCommandArgsAsync(
                counterName,
                eventArgs,
                multiCounterSubAction.Min,
                multiCounterSubAction.Max);
        }
        else
        {
            result = await counterService.AdjustCounterAsync(
                counterName,
                multiCounterSubAction.Operation,
                multiCounterSubAction.Value,
                multiCounterSubAction.Min,
                multiCounterSubAction.Max,
                eventArgs);
        }

        counterService.PopulateVariables(variables, result, multiCounterSubAction.DestinationVariable);
        return SubActionResult.Completed();
    }
}
