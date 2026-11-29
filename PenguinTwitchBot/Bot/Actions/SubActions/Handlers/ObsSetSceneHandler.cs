using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.ObsConnector;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ObsSetSceneHandler : ObsSubActionHandlerBase<ObsSetSceneType>
    {
        private readonly ILogger<ObsSetSceneHandler> _logger;

        public override SubActionTypes SupportedType => SubActionTypes.ObsSetScene;
        protected override Guid? GetConnectionId(ObsSetSceneType subAction) => subAction.OBSConnectionId;

        public ObsSetSceneHandler(
            IOBSConnectionManager connectionManager,
            ILogger<ObsSetSceneHandler> logger) : base(connectionManager)
        {
            _logger = logger;
        }

        protected override SubActionResult ExecuteWithConnection(ObsSetSceneType setSceneType, ManagedOBSConnection connection, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {
            // Replace variables in scene name
            var sceneName = VariableReplacer.ReplaceVariables(setSceneType.SceneName, variables);

            connection.Execute(obs => obs.SetCurrentProgramScene(sceneName));
            _logger.LogInformation("Set OBS scene to '{Scene}' on connection '{Connection}'", 
                sceneName, connection.Name);

            return SubActionResult.Completed();
        }
    }
}
