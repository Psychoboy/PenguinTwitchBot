using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.TwitchApi.Models.ChannelPoints;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ChannelPointSetEnabledStateHandler(
        ILogger<ChannelPointSetEnabledStateHandler> logger,
        ITwitchService twitchService) : SubActionHandlerBase<ChannelPointSetEnabledStateType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.ChannelPointSetEnabledState;

        protected override async Task<SubActionResult> ExecuteTypedAsync(ChannelPointSetEnabledStateType channelPointSetEnabled, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            logger.LogInformation("Trying to {state} {title} channel point reward.",
                channelPointSetEnabled.EnablePoint ? "Enabled" : "Disable",
                channelPointSetEnabled.Text);

            var channelPoints = await twitchService.GetChannelPointRewards(true);
            foreach (var channelPoint in channelPoints)
            {
                if (channelPoint.Title.Equals(channelPointSetEnabled.Text, StringComparison.OrdinalIgnoreCase))
                {
                    if (channelPoint.IsEnabled != channelPointSetEnabled.EnablePoint)
                    {
                        UpdateCustomRewardRequest updateRequest = new()
                        {
                            IsEnabled = channelPointSetEnabled.EnablePoint
                        };
                        await twitchService.UpdateChannelPointReward(channelPoint.Id, updateRequest);
                        logger.LogInformation("{state} {title} channel point reward.",
                            channelPointSetEnabled.EnablePoint ? "Enabled" : "Disable",
                            channelPointSetEnabled.Text);
                    }
                    else
                    {
                        logger.LogInformation("{title} channel point reward is already in the desired state.",
                            channelPointSetEnabled.Text);
                    }
                    break;
                }
            }
            return SubActionResult.Completed();
        }
    }
}