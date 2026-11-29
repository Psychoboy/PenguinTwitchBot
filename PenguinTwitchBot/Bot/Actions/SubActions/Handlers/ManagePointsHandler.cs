using System.Collections.Concurrent;
using System.Globalization;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public sealed class ManagePointsHandler(IPointsSystem pointsSystem, IViewerFeature viewerFeature) : SubActionHandlerBase<ManagePointsType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.ManagePoints;

        protected override async Task<SubActionResult> ExecuteTypedAsync(ManagePointsType managePoints, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var pointTypeName = VariableReplacer.ReplaceVariables(managePoints.PointTypeName, variables).Trim();
            var pointType = await pointsSystem.GetPointTypeByName(pointTypeName);
            if (pointType == null || pointType.Id == Guid.Empty)
                return SubActionResult.UserFacingFailure(managePoints, "Point type not found: {0}", pointTypeName);
            var pointTypeId = pointType.Id;

            if (!Enum.TryParse<ManagePointsOperation>(managePoints.Operation, true, out var operation))
                return SubActionResult.UserFacingFailure(managePoints, "Unknown points operation: {0}", managePoints.Operation);

            var amountText = VariableReplacer.ReplaceVariables(managePoints.Amount, variables).Trim();
            if (!decimal.TryParse(amountText, NumberStyles.Number, CultureInfo.InvariantCulture, out var amountValue))
                return SubActionResult.UserFacingFailure(managePoints, "Amount must evaluate to a number: {0}", amountText);

            var roundedAmount = decimal.Round(amountValue, MidpointRounding.AwayFromZero);
            if (roundedAmount > long.MaxValue || roundedAmount < long.MinValue)
                return SubActionResult.UserFacingFailure(managePoints, "Amount is outside the supported range: {0}", amountText);

            var amount = (long)roundedAmount;
            if (operation == ManagePointsOperation.Set ? amount < 0 : amount <= 0)
                return SubActionResult.UserFacingFailure(
                    managePoints,
                    "Amount must be {0} for {1} (got {2}, evaluated from '{3}', template '{4}').",
                    operation == ManagePointsOperation.Set ? "zero or greater" : "greater than zero",
                    operation,
                    amount,
                    amountText,
                    managePoints.Amount);

            if (operation == ManagePointsOperation.AddActive)
            {
                await pointsSystem.AddPointsToActiveUsers(pointTypeId, amount);
                variables["ManagePointsAmount"] = amount.ToString(CultureInfo.InvariantCulture);
                return SubActionResult.Completed();
            }

            var targetText = VariableReplacer.ReplaceVariables(managePoints.TargetUser, variables).Trim();
            if (string.IsNullOrWhiteSpace(targetText) || targetText.StartsWith('%') && targetText.EndsWith('%'))
                return SubActionResult.UserFacingFailure(managePoints, "Target user could not be resolved from the action variables.");

            var targetViewer = await viewerFeature.GetViewerByUserId(targetText)
                ?? await viewerFeature.GetViewerByUserName(targetText);
            if (targetViewer == null)
                return SubActionResult.UserFacingFailure(managePoints, "Target viewer not found: {0}", targetText);

            switch (operation)
            {
                case ManagePointsOperation.Add:
                    if (await pointsSystem.AddPointsByUserId(targetViewer.UserId, pointTypeId, amount) <= 0)
                        return SubActionResult.UserFacingFailure(managePoints, "Could not add {1} points to {0}.", targetViewer.Username, amount);
                    break;
                case ManagePointsOperation.Remove:
                    if (!await pointsSystem.RemovePointsFromUserByUserId(targetViewer.UserId, pointTypeId, amount))
                        return SubActionResult.UserFacingFailure(managePoints, "{0} does not have enough points to remove {1}.", targetViewer.Username, amount);
                    break;
                case ManagePointsOperation.Set:
                    await pointsSystem.SetPointsByUserId(targetViewer.UserId, pointTypeId, amount);
                    break;
                default:
                    return SubActionResult.UserFacingFailure(managePoints, "Unsupported points operation: {0}", operation);
            }

            variables["ManagePointsAmount"] = amount.ToString(CultureInfo.InvariantCulture);
            return SubActionResult.Completed();
        }
    }
}