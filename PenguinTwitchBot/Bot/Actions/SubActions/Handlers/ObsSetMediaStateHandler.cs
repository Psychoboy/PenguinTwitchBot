using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.ObsConnector;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ObsSetMediaStateHandler : ObsSubActionHandlerBase<ObsSetMediaStateType>
    {
        private readonly ILogger<ObsSetMediaStateHandler> _logger;

        public override SubActionTypes SupportedType => SubActionTypes.ObsSetMediaState;
        protected override Guid? GetConnectionId(ObsSetMediaStateType subAction) => subAction.OBSConnectionId;

        public ObsSetMediaStateHandler(IOBSConnectionManager connectionManager, ILogger<ObsSetMediaStateHandler> logger) : base(connectionManager)
        {
            _logger = logger;
        }

        protected override SubActionResult ExecuteWithConnection(ObsSetMediaStateType mediaStateAction, ManagedOBSConnection connection, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {
            if (string.IsNullOrWhiteSpace(mediaStateAction.InputName))
                return SubActionResult.Failure(mediaStateAction, "Input Name is required for ObsSetMediaState");

            if (string.IsNullOrWhiteSpace(mediaStateAction.MediaAction))
                return SubActionResult.Failure(mediaStateAction, "Media Action is required for ObsSetMediaState");

            var inputName = VariableReplacer.ReplaceVariables(mediaStateAction.InputName, variables);
            var mediaAction = mediaStateAction.MediaAction;

            try
            {
                connection.Execute(obs =>
                {
                    obs.TriggerMediaInputAction(inputName, mediaAction);
                });

                _logger.LogInformation("Triggered media action '{Action}' on '{Input}' in OBS connection '{Connection}'",
                    mediaAction, inputName, connection.Name);
            }
            catch (Exception ex)
            {
                return SubActionResult.Failure(mediaStateAction, ex,
                    "Error triggering media action '{Action}' on '{Input}' in OBS connection '{Connection}'",
                    mediaAction, inputName, connection.Name);
            }

            return SubActionResult.Completed();
        }
    }
}
