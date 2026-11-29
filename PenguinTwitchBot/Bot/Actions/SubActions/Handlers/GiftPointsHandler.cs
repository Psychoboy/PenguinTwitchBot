using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Commands.Features;
using System.Collections.Concurrent;
using PenguinTwitchBot.Bot.Core.Points;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class GiftPointsHandler(ILogger<GiftPointsHandler> logger, IPointsSystem pointsSystem, IViewerFeature viewerFeature) : SubActionHandlerBase<GiftPointsType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.GiftPoints;

        protected override async Task<SubActionResult> ExecuteTypedAsync(GiftPointsType giftPoints, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var pointTypeName = VariableReplacer.ReplaceVariables(giftPoints.Text, variables);
            var pointType = await pointsSystem.GetPointTypeByName(pointTypeName);
            if (pointType == null)
            {
                return SubActionResult.Failure(giftPoints, "Invalid point type: {0}", pointTypeName);
            }
            var amountString = VariableReplacer.ReplaceVariables(giftPoints.Amount, variables);
            if(string.IsNullOrEmpty(amountString) || !int.TryParse(amountString, out var amount))
            {
                return SubActionResult.UserFacingFailure(giftPoints,  "Invalid amount: {0}", amountString);
            }
            
            var fromName = VariableReplacer.ReplaceVariables(giftPoints.FromUsername, variables);
            if(string.IsNullOrWhiteSpace(fromName))
            {
                return SubActionResult.UserFacingFailure(giftPoints, "From Username is required.");
            }
            
            var targetName = VariableReplacer.ReplaceVariables(giftPoints.TargetName, variables);
            if(string.IsNullOrWhiteSpace(targetName))
            {
                return SubActionResult.UserFacingFailure(giftPoints, "Target Username is required.");
            }

            if(fromName.Equals(targetName, StringComparison.OrdinalIgnoreCase))
            {
                return SubActionResult.UserFacingFailure(giftPoints, "Cannot gift points to self.");
            }

            if(amount <= 0)
            {
                return SubActionResult.UserFacingFailure(giftPoints, "Amount must be greater than zero.");
            }

            var target = await viewerFeature.GetViewerByUserName(targetName);
            if (target == null)
            {
                return SubActionResult.UserFacingFailure(giftPoints, "Target user not found: {0}", targetName);
            }
            var from = await viewerFeature.GetViewerByUserName(fromName);
            if (from == null)
            {
                return SubActionResult.UserFacingFailure(giftPoints, "From user not found: {0}", fromName);
            }
            if(pointType.Id == Guid.Empty)
            {
                return SubActionResult.UserFacingFailure(giftPoints, "Point type ID is null for point type: {0}", pointType.Name);
            }
            if (await pointsSystem.RemovePointsFromUserByUserId(from.UserId, pointType.Id, amount))
            {
                await pointsSystem.AddPointsByUserId(target.UserId, pointType.Id, amount);
                logger.LogInformation("Gifted {Amount} {PointType} from {From} to {Target}", amount, pointType.Name, from.Username, target.Username);
            }
            else
            {
                return SubActionResult.UserFacingFailure(giftPoints, "Not enough points for user: {0}", from.Username);
            }
            return SubActionResult.Completed();
        }
    }
}

