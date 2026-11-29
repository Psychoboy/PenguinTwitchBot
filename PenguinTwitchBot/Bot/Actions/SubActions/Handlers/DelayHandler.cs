using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{

    public class DelayHandler(ILogger<DelayHandler> logger) : SubActionHandlerBase<DelayType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.Delay;

        protected override async Task<SubActionResult> ExecuteTypedAsync(DelayType delaySubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var durationStr = VariableReplacer.ReplaceVariables(delaySubAction.Duration, variables);

            if (int.TryParse(durationStr, out var duration))
            {
                context?.LogMessage(subActionIndex, $"Delaying for {duration}ms");
                if (duration > 0)
                {
                    context?.BeginIntentionalDelay(TimeSpan.FromMilliseconds(duration));
                    try
                    {
                        await Task.Delay(duration);
                        context?.AddCompletedIntentionalDelay(TimeSpan.FromMilliseconds(duration));
                    }
                    finally
                    {
                        context?.EndIntentionalDelay();
                    }
                }
            }
            else
            {
                context?.LogMessage(subActionIndex, $"Invalid duration value: {durationStr}");
                logger.LogWarning("Invalid duration value for Delay sub-action: {DurationStr}", durationStr);
            }
            return SubActionResult.Completed();
        }
    }
}

