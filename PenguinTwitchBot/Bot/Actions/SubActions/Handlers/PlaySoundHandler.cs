using PenguinTwitchBot.Application.Alert.Notification;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Alerts;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class PlaySoundHandler(Application.Notifications.IPenguinDispatcher dispatcher) : SubActionHandlerBase<PlaySoundType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.PlaySound;

        protected override async Task<SubActionResult> ExecuteTypedAsync(PlaySoundType playSoundType, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            playSoundType.File = VariableReplacer.ReplaceVariables(playSoundType.File, variables);
            var alertSound = new AlertSound { AudioHook = playSoundType.File };
            await dispatcher.Publish(new QueueAlert(alertSound.Generate()));
            return SubActionResult.Completed();
        }
    }
}

