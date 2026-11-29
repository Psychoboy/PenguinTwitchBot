using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Commands.Features;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class FollowAgeHandler(IViewerFeature viewerFeature) : SubActionHandlerBase<FollowAgeType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.Followage;

        protected override async Task<SubActionResult> ExecuteTypedAsync(FollowAgeType followAgeType, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            followAgeType.Text = VariableReplacer.ReplaceVariables(followAgeType.Text, variables); //TODO: Make sure to populate args with target user or self if no args
            var follower = await viewerFeature.GetFollowerAsync(followAgeType.Text);
            if(follower == null)
            {
                variables["followage"] = $"{followAgeType.Text} is not a follower";
                variables["followage_date"] = "N/A";
            } else
            {
                variables["followage"] = string.Format("{0} has been following since {1} ({2} days ago).",
                    follower.DisplayName,
                    follower.FollowDate.ToLongDateString(),
                    Convert.ToInt32((DateTime.UtcNow - follower.FollowDate).TotalDays));
                variables["followage_date"] = follower.FollowDate.ToLongDateString();
            }
            return SubActionResult.Completed();
        }
    }
}

