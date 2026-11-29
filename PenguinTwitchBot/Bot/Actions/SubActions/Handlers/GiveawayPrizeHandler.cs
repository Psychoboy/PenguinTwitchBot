using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Commands.Features;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class GiveawayPrizeHandler(IGiveawayFeature giveawayFeature) : SubActionHandlerBase<GiveawayPrizeType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.GiveawayPrize;

        protected override async Task<SubActionResult> ExecuteTypedAsync(GiveawayPrizeType subAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var prize = await giveawayFeature.GetPrize();
            variables["Prize"] = prize ?? string.Empty;
            return SubActionResult.Completed();
        }
    }
}
