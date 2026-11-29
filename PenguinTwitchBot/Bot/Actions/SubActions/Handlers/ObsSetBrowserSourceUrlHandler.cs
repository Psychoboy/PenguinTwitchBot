using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.ObsConnector;
using PenguinTwitchBot.Bot.Queues;
using Newtonsoft.Json.Linq;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ObsSetBrowserSourceUrlHandler : ObsSubActionHandlerBase<ObsSetBrowserSourceUrlType>
    {
        private readonly ILogger<ObsSetBrowserSourceUrlHandler> _logger;

        public override SubActionTypes SupportedType => SubActionTypes.ObsSetBrowserSourceUrl;
        protected override Guid? GetConnectionId(ObsSetBrowserSourceUrlType subAction) => subAction.OBSConnectionId;

        public ObsSetBrowserSourceUrlHandler(IOBSConnectionManager connectionManager, ILogger<ObsSetBrowserSourceUrlHandler> logger) : base(connectionManager)
        {
            _logger = logger;
        }

        protected override SubActionResult ExecuteWithConnection(ObsSetBrowserSourceUrlType urlAction, ManagedOBSConnection connection, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {
            if (string.IsNullOrWhiteSpace(urlAction.InputName))
                return SubActionResult.Failure(urlAction, "Input Name is required for ObsSetBrowserSourceUrl");

            if (string.IsNullOrWhiteSpace(urlAction.Url))
                return SubActionResult.Failure(urlAction, "URL is required for ObsSetBrowserSourceUrl");

            var inputName = VariableReplacer.ReplaceVariables(urlAction.InputName, variables);
            var url = VariableReplacer.ReplaceVariables(urlAction.Url, variables).Trim();

            if (url.Any(c => c <= 0x1F || c == 0x7F))
            {
                return SubActionResult.Failure(urlAction, "URL contains invalid control characters for ObsSetBrowserSourceUrl: {0}", url);
            }

            if (!Uri.TryCreate(url, UriKind.Absolute, out var parsedUri) ||
                (parsedUri.Scheme != Uri.UriSchemeHttp && parsedUri.Scheme != Uri.UriSchemeHttps))
            {
                return SubActionResult.Failure(urlAction, "Invalid or unsafe URL scheme for ObsSetBrowserSourceUrl: {0}", url);
            }

            try
            {
                connection.Execute(obs =>
                {
                    var existingSettings = obs.GetInputSettings(inputName);
                    var settings = existingSettings?.Settings?.DeepClone() as JObject ?? new JObject();

                    settings["url"] = url;
                    obs.SetInputSettings(inputName, settings, overlay: false);
                });

                _logger.LogInformation("Set browser source '{Input}' URL to '{Url}' in OBS connection '{Connection}'",
                    inputName, url, connection.Name);
            }
            catch (Exception ex)
            {
                return SubActionResult.Failure(urlAction, ex,
                    "Error setting URL of browser source '{Input}' in OBS connection '{Connection}'",
                    inputName, connection.Name);
            }

            return SubActionResult.Completed();
        }
    }
}
