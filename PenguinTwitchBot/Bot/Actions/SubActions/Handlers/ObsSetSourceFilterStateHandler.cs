using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.ObsConnector;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ObsSetSourceFilterStateHandler : ObsSubActionHandlerBase<ObsSetSourceFilterStateType>
    {
        private readonly ILogger<ObsSetSourceFilterStateHandler> _logger;

        public override SubActionTypes SupportedType => SubActionTypes.ObsSetSourceFilterState;
        protected override Guid? GetConnectionId(ObsSetSourceFilterStateType subAction) => subAction.OBSConnectionId;

        public ObsSetSourceFilterStateHandler(IOBSConnectionManager connectionManager, ILogger<ObsSetSourceFilterStateHandler> logger) : base(connectionManager)
        {
            _logger = logger;
        }

        protected override SubActionResult ExecuteWithConnection(ObsSetSourceFilterStateType filterAction, ManagedOBSConnection connection, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {
            if (string.IsNullOrWhiteSpace(filterAction.SourceName))
                return SubActionResult.Failure(filterAction, "Source Name is required for ObsSetSourceFilterState");

            if (string.IsNullOrWhiteSpace(filterAction.FilterName))
                return SubActionResult.Failure(filterAction, "Filter Name is required for ObsSetSourceFilterState");

            var sourceName = VariableReplacer.ReplaceVariables(filterAction.SourceName, variables);
            var filterName = VariableReplacer.ReplaceVariables(filterAction.FilterName, variables);

            try
            {
                connection.Execute(obs =>
                {
                    obs.SetSourceFilterEnabled(sourceName, filterName, filterAction.FilterEnabled);
                });

                var state = filterAction.FilterEnabled ? "enabled" : "disabled";
                _logger.LogInformation("Set filter '{Filter}' on source '{Source}' to {State} in OBS connection '{Connection}'",
                    filterName, sourceName, state, connection.Name);
            }
            catch (Exception ex)
            {
                return SubActionResult.Failure(filterAction, ex,
                    "Error setting filter '{Filter}' state on source '{Source}' in OBS connection '{Connection}'",
                    filterName, sourceName, connection.Name);
            }

            return SubActionResult.Completed();
        }
    }
}
