using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class TimerGroupSetEnabledStateHandler(
        IAutoTimers timerService) : SubActionHandlerBase<TimerGroupSetEnabledStateType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.TimerGroupSetEnabledState;

        protected override async Task<SubActionResult> ExecuteTypedAsync(TimerGroupSetEnabledStateType timerGroupSetEnabled, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            if (!timerGroupSetEnabled.TimerGroupId.HasValue)
            {
                return SubActionResult.Failure(timerGroupSetEnabled, "No timer group id provided for TimerGroupSetEnabledStateHandler");
            }

            var timerGroup = await timerService.GetTimerGroupAsync(timerGroupSetEnabled.TimerGroupId.Value);
            if (timerGroup == null)
            {
                return SubActionResult.Failure(timerGroupSetEnabled, "No timer group found with id {TimerGroupId} for TimerGroupSetEnabledStateHandler", timerGroupSetEnabled.TimerGroupId.Value);
            }
            if (timerGroupSetEnabled.IsEnabled)
            {
                timerGroup = await timerService.UpdateNextRun(timerGroup);
            }
            timerGroup.Active = timerGroupSetEnabled.IsEnabled;
            await timerService.UpdateTimerGroup(timerGroup);
            var state = timerGroupSetEnabled.IsEnabled ? "enabled" : "disabled";
            context?.LogMessage(subActionIndex, $"Timer group {timerGroup.Name} (ID: {timerGroup.Id}) set to {state}");
            return SubActionResult.Completed();
        }
    }
}

