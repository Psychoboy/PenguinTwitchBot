using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class OverlayTimerStartHandler(IStreamTimerService timerService) : SubActionHandlerBase<OverlayTimerStartType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.OverlayTimerStart;

        protected override async Task<SubActionResult> ExecuteTypedAsync(OverlayTimerStartType start, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var timerName = VariableReplacer.ReplaceVariables(start.TimerName, variables);
            if (string.IsNullOrWhiteSpace(timerName)) timerName = "Default";

            double? startSeconds = null;
            var rawStartTime = VariableReplacer.ReplaceVariables(start.StartTime, variables);
            if (!string.IsNullOrWhiteSpace(rawStartTime))
            {
                if (TimerDuration.TryParse(rawStartTime, out var parsed))
                {
                    startSeconds = parsed;
                }
                else
                {
                    context?.LogMessage(subActionIndex, $"Invalid start time value: {rawStartTime}");
                }
            }

            await timerService.StartTimerAsync(timerName, start.Direction, startSeconds, start.ResetOnStart);
            context?.LogMessage(subActionIndex, $"Started overlay timer '{timerName}' counting {start.Direction}");
            return SubActionResult.Completed();
        }
    }

    public class OverlayTimerStopHandler(IStreamTimerService timerService) : SubActionHandlerBase<OverlayTimerStopType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.OverlayTimerStop;

        protected override async Task<SubActionResult> ExecuteTypedAsync(OverlayTimerStopType stop, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var timerName = VariableReplacer.ReplaceVariables(stop.TimerName, variables);
            if (string.IsNullOrWhiteSpace(timerName)) timerName = "Default";

            await timerService.StopTimerAsync(timerName, stop.ResetOnStop);
            context?.LogMessage(subActionIndex, stop.ResetOnStop ? $"Stopped and reset overlay timer '{timerName}'" : $"Stopped overlay timer '{timerName}'");
            return SubActionResult.Completed();
        }
    }

    public class OverlayTimerVisibilityHandler(IStreamTimerService timerService) : SubActionHandlerBase<OverlayTimerVisibilityType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.OverlayTimerVisibility;

        protected override async Task<SubActionResult> ExecuteTypedAsync(OverlayTimerVisibilityType visibility, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var timerName = VariableReplacer.ReplaceVariables(visibility.TimerName, variables);
            if (string.IsNullOrWhiteSpace(timerName)) timerName = "Default";

            var hidden = visibility.Visibility switch
            {
                OverlayTimerVisibilityType.Show => false,
                OverlayTimerVisibilityType.Toggle => !timerService.GetState(timerName).IsHidden,
                _ => true
            };

            await timerService.SetHiddenAsync(timerName, hidden);
            context?.LogMessage(subActionIndex, $"{(hidden ? "Hid" : "Showed")} overlay timer '{timerName}'");
            return SubActionResult.Completed();
        }
    }

    public class OverlayTimerAddTimeHandler(IStreamTimerService timerService) : SubActionHandlerBase<OverlayTimerAddTimeType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.OverlayTimerAddTime;

        protected override async Task<SubActionResult> ExecuteTypedAsync(OverlayTimerAddTimeType addTime, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var timerName = VariableReplacer.ReplaceVariables(addTime.TimerName, variables);
            if (string.IsNullOrWhiteSpace(timerName)) timerName = "Default";

            var raw = VariableReplacer.ReplaceVariables(addTime.Amount, variables);
            if (!TimerDuration.TryParse(raw, out var seconds))
            {
                context?.LogMessage(subActionIndex, $"Invalid time value: {raw}");
                return SubActionResult.Completed();
            }

            await timerService.AddTimeAsync(timerName, seconds);
            context?.LogMessage(subActionIndex, $"Added {seconds} seconds to overlay timer '{timerName}'");
            return SubActionResult.Completed();
        }
    }

    public class OverlayTimerRemoveTimeHandler(IStreamTimerService timerService) : SubActionHandlerBase<OverlayTimerRemoveTimeType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.OverlayTimerRemoveTime;

        protected override async Task<SubActionResult> ExecuteTypedAsync(OverlayTimerRemoveTimeType removeTime, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var timerName = VariableReplacer.ReplaceVariables(removeTime.TimerName, variables);
            if (string.IsNullOrWhiteSpace(timerName)) timerName = "Default";

            var raw = VariableReplacer.ReplaceVariables(removeTime.Amount, variables);
            if (!TimerDuration.TryParse(raw, out var seconds))
            {
                context?.LogMessage(subActionIndex, $"Invalid time value: {raw}");
                return SubActionResult.Completed();
            }

            await timerService.RemoveTimeAsync(timerName, seconds);
            context?.LogMessage(subActionIndex, $"Removed {seconds} seconds from overlay timer '{timerName}'");
            return SubActionResult.Completed();
        }
    }
}
