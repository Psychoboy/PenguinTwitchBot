using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Core.Points;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class CheckPointsHandler(
        ILogger<CheckPointsHandler> logger,
        IPointsSystem pointsSystem,
        IViewerFeature viewerFeature) : SubActionHandlerBase<CheckPointsType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.CheckPoints;

        protected override async Task<SubActionResult> ExecuteTypedAsync(CheckPointsType checkPointsType, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var pointType = await pointsSystem.GetPointTypeByName(checkPointsType.PointTypeName);
            if (pointType == null || pointType.Id == Guid.Empty)
            {
                logger.LogError("Point type not found for CheckPointsHandler");
                //Throw so the action logger finds it and it can be fixed in the UI before it causes any issues
                return SubActionResult.Failure(checkPointsType, $"Invalid point type: {checkPointsType.PointTypeName}");
            }

            var targetUser = VariableReplacer.ReplaceVariables(checkPointsType.TargetUser, variables);
            if (string.IsNullOrWhiteSpace(targetUser))
            {
                logger.LogError("Target user is empty after variable replacement in CheckPointsHandler");
                return SubActionResult.UserFacingFailure(checkPointsType, "Target user cannot be empty");
            }

            var targetViewer = await viewerFeature.GetViewerByUserName(targetUser);
            if (targetViewer == null)
            {
                logger.LogError("Target viewer not found for CheckPointsHandler");
                return SubActionResult.UserFacingFailure(checkPointsType, $"Viewer not found: {targetUser}");
            }

            var points = await pointsSystem.GetUserPointsByUserId(targetViewer.UserId, pointType.Id);
            variables["TargetPoints"] = points.Points.ToString();
            variables["TargetPointsFormatted"] = $"{points.Points:N0}";
            return SubActionResult.Completed();
        }
    }
}

