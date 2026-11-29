using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.ObsConnector;
using PenguinTwitchBot.Bot.Queues;
using Newtonsoft.Json.Linq;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ObsSetTextHandler : ObsSubActionHandlerBase<ObsSetTextType>
    {
        private readonly ILogger<ObsSetTextHandler> _logger;

        public override SubActionTypes SupportedType => SubActionTypes.ObsSetText;
        protected override Guid? GetConnectionId(ObsSetTextType subAction) => subAction.OBSConnectionId;

        public ObsSetTextHandler(
            IOBSConnectionManager connectionManager,
            ILogger<ObsSetTextHandler> logger) : base(connectionManager)
        {
            _logger = logger;
        }

        protected override SubActionResult ExecuteWithConnection(ObsSetTextType textAction, ManagedOBSConnection connection, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            if (string.IsNullOrWhiteSpace(textAction.InputName))
            {
                return SubActionResult.Failure(textAction, "Input Name is required for ObsSetText");
            }

            var inputName = VariableReplacer.ReplaceVariables(textAction.InputName, variables);
            var textContent = VariableReplacer.ReplaceVariables(textAction.TextContent, variables);

            try
            {
                connection.Execute(obs =>
                {
                    var existingSettings = obs.GetInputSettings(inputName);
                    var settings = existingSettings?.Settings?.DeepClone() as JObject ?? new JObject();

                    settings["text"] = textContent;
                    obs.SetInputSettings(inputName, settings, overlay: false);
                });

                _logger.LogInformation(
                    "Set text source '{Input}' to '{Text}' in OBS connection '{Connection}'",
                    inputName,
                    textContent,
                    connection.Name);
            }
            catch (Exception ex)
            {
                return SubActionResult.Failure(textAction, ex,
                    "Error setting text of input '{Input}' in OBS connection '{Connection}'",
                    inputName,
                    connection.Name);
            }

            return SubActionResult.Completed();
        }
    }
}
