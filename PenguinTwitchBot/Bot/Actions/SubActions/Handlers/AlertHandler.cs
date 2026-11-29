using PenguinTwitchBot.Application.Alert.Notification;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class AlertHandler(Application.Notifications.IPenguinDispatcher dispatcher) : SubActionHandlerBase<AlertType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.Alert;

        protected override async Task<SubActionResult> ExecuteTypedAsync(AlertType alertType, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            try
            {
                alertType.Text = VariableReplacer.ReplaceVariables(alertType.Text, variables);
                alertType.Duration = int.Parse(VariableReplacer.ReplaceVariables(alertType.Duration.ToString(), variables));
                alertType.Volume = float.Parse(VariableReplacer.ReplaceVariables(alertType.Volume.ToString(), variables));
                alertType.CSS = VariableReplacer.ReplaceVariables(alertType.CSS, variables);
                alertType.File = VariableReplacer.ReplaceVariables(alertType.File, variables);
                await dispatcher.Publish(new QueueAlert(alertType.Generate()));
            }
            catch (Exception ex)
            {
                return SubActionResult.Failure(alertType, "Error while replacing variables in Alert sub action", ex);
            }
            return SubActionResult.Completed();
        }
    }
}

