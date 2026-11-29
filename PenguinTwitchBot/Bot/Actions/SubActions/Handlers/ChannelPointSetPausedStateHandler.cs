using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.TwitchApi.Models.ChannelPoints;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ChannelPointSetPausedStateHandler(
        ILogger<ChannelPointSetPausedStateHandler> logger,
        ITwitchService twitchService) : SubActionHandlerBase<ChannelPointSetPausedStateType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.ChannelPointSetPausedState;

        protected override async Task<SubActionResult> ExecuteTypedAsync(ChannelPointSetPausedStateType setPausedStateType, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            logger.LogInformation("Setting channel points paused state to {IsPaused}", setPausedStateType.IsPaused);

            var channelPoints = await twitchService.GetChannelPointRewards(true);
            foreach (var channelPoint in channelPoints)
            {
                if(channelPoint.Title.Equals(setPausedStateType.Text, StringComparison.OrdinalIgnoreCase))
                {
                    if(channelPoint.IsPaused != setPausedStateType.IsPaused)
                    {
                        UpdateCustomRewardRequest updateRequest = new UpdateCustomRewardRequest
                        {
                            IsPaused = setPausedStateType.IsPaused
                        };
                        await twitchService.UpdateChannelPointReward(channelPoint.Id, updateRequest);
                        logger.LogInformation("Channel points '{Title}' paused state set to {IsPaused}", channelPoint.Title, setPausedStateType.IsPaused);
                    }
                    else
                    {
                        logger.LogInformation("Channel points '{Title}' already has paused state {IsPaused}", channelPoint.Title, setPausedStateType.IsPaused);
                    }
                    break;
                }
            }
            return SubActionResult.Completed();
        }
    }
}

