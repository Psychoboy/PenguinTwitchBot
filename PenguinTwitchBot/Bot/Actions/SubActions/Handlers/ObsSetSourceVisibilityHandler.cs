using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.ObsConnector;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ObsSetSourceVisibilityHandler : ObsSubActionHandlerBase<ObsSetSourceVisibilityType>
    {
        private readonly ILogger<ObsSetSourceVisibilityHandler> _logger;

        public override SubActionTypes SupportedType => SubActionTypes.ObsSetSourceVisibility;
        protected override Guid? GetConnectionId(ObsSetSourceVisibilityType subAction) => subAction.OBSConnectionId;

        public ObsSetSourceVisibilityHandler(
            IOBSConnectionManager connectionManager,
            ILogger<ObsSetSourceVisibilityHandler> logger) : base(connectionManager)
        {
            _logger = logger;
        }

        protected override SubActionResult ExecuteWithConnection(ObsSetSourceVisibilityType visibilityAction, ManagedOBSConnection connection, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            if (string.IsNullOrWhiteSpace(visibilityAction.SceneName))
            {
                return SubActionResult.Failure(visibilityAction, "Scene Name is required for ObsSetSourceVisibility");
            }

            if (string.IsNullOrWhiteSpace(visibilityAction.SourceName))
            {
                return SubActionResult.Failure(visibilityAction, "Source Name is required for ObsSetSourceVisibility");
            }

            var sceneName = VariableReplacer.ReplaceVariables(visibilityAction.SceneName, variables);
            var sourceName = VariableReplacer.ReplaceVariables(visibilityAction.SourceName, variables);

            try
            {
                connection.Execute(obs =>
                {
                    var sceneItemId = obs.GetSceneItemId(sceneName, sourceName, 0);
                    obs.SetSceneItemEnabled(sceneName, sceneItemId, visibilityAction.Visible);
                });

                var state = visibilityAction.Visible ? "visible" : "hidden";
                _logger.LogInformation(
                    "Set source '{Source}' in scene '{Scene}' to {State} in OBS connection '{Connection}'",
                    sourceName,
                    sceneName,
                    state,
                    connection.Name);
            }
            catch (Exception ex)
            {
                return SubActionResult.Failure(visibilityAction, ex,
                    "Error setting visibility of source '{Source}' in scene '{Scene}' in OBS connection '{Connection}'",
                    sourceName,
                    sceneName,
                    connection.Name);
            }

            return SubActionResult.Completed();
        }
    }
}
