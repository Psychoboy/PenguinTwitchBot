using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public partial class ExternalApiHandler(
        IHttpClientFactory httpClientFactory,
        ILogger<ExternalApiHandler> logger) : SubActionHandlerBase<ExternalApiType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.ExternalApi;

        protected override async Task<SubActionResult> ExecuteTypedAsync(ExternalApiType externalApiType, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var url = ResolveUrl(externalApiType.Text, variables);
            var sanitizedUrl = Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : "invalid-or-relative-url";

            try
            {
                using var httpClient = httpClientFactory.CreateClient();
                using var httpRequest = new HttpRequestMessage()
                {
                    RequestUri = new Uri(url),
                    Method = new HttpMethod(externalApiType.HttpMethod)
                };

                context?.LogMessage(subActionIndex, $"Sending {externalApiType.HttpMethod} request to {sanitizedUrl}");

                if (!string.IsNullOrEmpty(externalApiType.Headers))
                {
                    var headers = externalApiType.Headers.Split('\n');
                    foreach (var header in headers)
                    {
                        var headerParts = VariableReplacer.ReplaceVariables(header, variables).Split(':', 2);
                        if (headerParts.Length == 2)
                        {
                            httpRequest.Headers.Add(headerParts[0].Trim(), headerParts[1].Trim());
                        }
                    }
                }

                using var result = await httpClient.SendAsync(httpRequest);
                var responseContent = await result.Content.ReadAsStringAsync();

                context?.LogMessage(subActionIndex, $"Received response with status {(int)result.StatusCode}");

                variables["ExternalApiResponse"] = responseContent;

            } catch (Exception ex)
            {
                context?.LogMessage(subActionIndex, $"Request failed: {ex.Message}");
                logger.LogError(ex, "Error executing ExternalApiHandler for URL: {Url}", sanitizedUrl);
                return SubActionResult.Failure(externalApiType, ex, "Error executing ExternalApiHandler for URL: {Url}", sanitizedUrl);
            }
            return SubActionResult.Completed();
        }

        // Values are escaped so viewer input can't change the rest of the address, except a leading variable, which is the address itself.
        private static string ResolveUrl(string template, ConcurrentDictionary<string, string> variables)
        {
            var address = LeadingVariableRegex().Match(template).Value;
            var escaped = new ConcurrentDictionary<string, string>(
                variables.Select(x => KeyValuePair.Create(x.Key, Uri.EscapeDataString(x.Value ?? string.Empty))),
                StringComparer.OrdinalIgnoreCase);
            return VariableReplacer.ReplaceVariables(address, variables) + VariableReplacer.ReplaceVariables(template[address.Length..], escaped);
        }

        [GeneratedRegex(@"^\s*%[^%\s]+%")]
        private static partial Regex LeadingVariableRegex();
    }
}

