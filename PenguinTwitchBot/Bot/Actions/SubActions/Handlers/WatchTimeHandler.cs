using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Commands.Features;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class WatchTimeHandler(ILoyaltyFeature loyaltyFeature) : SubActionHandlerBase<WatchTimeType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.WatchTime;

        protected override async Task<SubActionResult> ExecuteTypedAsync(WatchTimeType watchTimeType, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            watchTimeType.Text = VariableReplacer.ReplaceVariables(watchTimeType.Text, variables);
            variables["watch_time"] = await loyaltyFeature.GetViewerWatchTime(watchTimeType.Text);
            return SubActionResult.Completed();
        }
    }
}

