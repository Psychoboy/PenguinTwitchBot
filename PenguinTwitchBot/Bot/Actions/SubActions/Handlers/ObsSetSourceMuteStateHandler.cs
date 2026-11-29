using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.ObsConnector;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ObsSetSourceMuteStateHandler : ObsSubActionHandlerBase<ObsSetSourceMuteStateType>
    {
        private readonly ILogger<ObsSetSourceMuteStateHandler> _logger;

        public override SubActionTypes SupportedType => SubActionTypes.ObsSetSourceMuteState;
        protected override Guid? GetConnectionId(ObsSetSourceMuteStateType subAction) => subAction.OBSConnectionId;

        public ObsSetSourceMuteStateHandler(
            IOBSConnectionManager connectionManager,
            ILogger<ObsSetSourceMuteStateHandler> logger) : base(connectionManager)
        {
            _logger = logger;
        }

        protected override SubActionResult ExecuteWithConnection(ObsSetSourceMuteStateType muteAction, ManagedOBSConnection connection, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            if (string.IsNullOrWhiteSpace(muteAction.InputName))
            {
                return SubActionResult.Failure(muteAction, "Input Name is required for ObsSetSourceMuteState");
            }

            var inputName = VariableReplacer.ReplaceVariables(muteAction.InputName, variables);

            try
            {
                connection.Execute(obs =>
                {
                    obs.SetInputMute(inputName, muteAction.Muted);
                });

                var state = muteAction.Muted ? "muted" : "unmuted";
                _logger.LogInformation(
                    "Set input '{Input}' to {State} in OBS connection '{Connection}'",
                    inputName,
                    state,
                    connection.Name);
            }
            catch (Exception ex)
            {
                return SubActionResult.Failure(muteAction, ex,
                    "Error setting mute state of input '{Input}' in OBS connection '{Connection}'",
                    inputName,
                    connection.Name);
            }

            return SubActionResult.Completed();
        }
    }
}
