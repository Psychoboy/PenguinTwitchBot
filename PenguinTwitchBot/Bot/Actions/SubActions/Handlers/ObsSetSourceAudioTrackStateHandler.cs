using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.ObsConnector;
using PenguinTwitchBot.Bot.Queues;
using Newtonsoft.Json.Linq;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ObsSetSourceAudioTrackStateHandler : ObsSubActionHandlerBase<ObsSetSourceAudioTrackStateType>
    {
        private readonly ILogger<ObsSetSourceAudioTrackStateHandler> _logger;

        public override SubActionTypes SupportedType => SubActionTypes.ObsSetSourceAudioTrackState;
        protected override Guid? GetConnectionId(ObsSetSourceAudioTrackStateType subAction) => subAction.OBSConnectionId;

        public ObsSetSourceAudioTrackStateHandler(IOBSConnectionManager connectionManager, ILogger<ObsSetSourceAudioTrackStateHandler> logger) : base(connectionManager)
        {
            _logger = logger;
        }

        protected override SubActionResult ExecuteWithConnection(ObsSetSourceAudioTrackStateType trackAction, ManagedOBSConnection connection, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {
            if (string.IsNullOrWhiteSpace(trackAction.InputName))
                return SubActionResult.Failure(trackAction, "Input Name is required for ObsSetSourceAudioTrackState");

            if (trackAction.TrackNumber < 1 || trackAction.TrackNumber > 6)
                return SubActionResult.Failure(trackAction, "Track Number must be between 1 and 6 for ObsSetSourceAudioTrackState");

            var inputName = VariableReplacer.ReplaceVariables(trackAction.InputName, variables);

            try
            {
                connection.Execute(obs =>
                {
                    // Pass only the single track to modify; OBS applies as a patch
                    var tracks = new JObject { { trackAction.TrackNumber.ToString(), trackAction.TrackEnabled } };
                    obs.SetInputAudioTracks(inputName, tracks);
                });

                var state = trackAction.TrackEnabled ? "enabled" : "disabled";
                _logger.LogInformation("Set audio track {Track} on '{Input}' to {State} in OBS connection '{Connection}'",
                    trackAction.TrackNumber, inputName, state, connection.Name);
            }
            catch (Exception ex)
            {
                return SubActionResult.Failure(trackAction, ex,
                    "Error setting audio track {Track} on '{Input}' in OBS connection '{Connection}'",
                    trackAction.TrackNumber, inputName, connection.Name);
            }

            return SubActionResult.Completed();
        }
    }
}
