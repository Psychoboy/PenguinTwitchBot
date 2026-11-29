using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.ObsConnector;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ObsSetSceneFilterStateHandler : ObsSubActionHandlerBase<ObsSetSceneFilterStateType>
    {
        private readonly ILogger<ObsSetSceneFilterStateHandler> _logger;

        public override SubActionTypes SupportedType => SubActionTypes.ObsSetSceneFilterState;
        protected override Guid? GetConnectionId(ObsSetSceneFilterStateType subAction) => subAction.OBSConnectionId;

        public ObsSetSceneFilterStateHandler(
            IOBSConnectionManager connectionManager,
            ILogger<ObsSetSceneFilterStateHandler> logger) : base(connectionManager)
        {
            _logger = logger;
        }

        protected override SubActionResult ExecuteWithConnection(ObsSetSceneFilterStateType filterAction, ManagedOBSConnection connection, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            if (string.IsNullOrWhiteSpace(filterAction.SceneName))
            {
                return SubActionResult.Failure(filterAction, "Scene Name is required for ObsSetSceneFilterState");
            }

            if (string.IsNullOrWhiteSpace(filterAction.FilterName))
            {
                return SubActionResult.Failure(filterAction, "Filter Name is required for ObsSetSceneFilterState");
            }

            // Replace variables in scene and filter names
            var sceneName = VariableReplacer.ReplaceVariables(filterAction.SceneName, variables);
            var filterName = VariableReplacer.ReplaceVariables(filterAction.FilterName, variables);

            try
            {
                connection.Execute(obs =>
                {
                    obs.SetSourceFilterEnabled(sceneName, filterName, filterAction.FilterEnabled);
                });

                var state = filterAction.FilterEnabled ? "enabled" : "disabled";
                _logger.LogInformation(
                    "Set filter '{Filter}' on scene '{Scene}' to {State} in OBS connection '{Connection}'",
                    filterName,
                    sceneName,
                    state,
                    connection.Name);
            }
            catch (Exception ex)
            {
                return SubActionResult.Failure(filterAction, ex, 
                    "Error setting filter '{Filter}' state on scene '{Scene}' in OBS connection '{Connection}'",
                    filterName,
                    sceneName,
                    connection.Name);
            }

            return SubActionResult.Completed();
        }
    }
}
