using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Bot.TwitchServices.TwitchModels;
using PenguinTwitchBot.TwitchApi.Auth;
using PenguinTwitchBot.TwitchApi.Helix;
using PenguinTwitchBot.TwitchApi.Models.Chat;
using PenguinTwitchBot.Extensions;
using Timer = System.Timers.Timer;

namespace PenguinTwitchBot.Bot.TwitchServices
{
    /// <summary>
    /// Everything here is executed as the Twitch Bot configured.
    /// </summary>
    /// <param name="logger"></param>
    /// <param name="configuration"></param>
    /// <param name="twitchService"></param>
    /// <param name="messageIdTracker"></param>
    /// <param name="settingsFileManager"></param>
    public class TwitchChatBot(
        ILogger<TwitchChatBot> logger,
         IConfiguration configuration,
         ITwitchService twitchService,
         IAuthClient authClient,
         IChatClient chatClient,
         IChatMessageIdTracker messageIdTracker,
         SettingsFileManager settingsFileManager,
         IHttpClientFactory? httpClientFactory = null) : ITwitchChatBot
    {
        private readonly Timer HealthStatusTimer = new();
        static readonly SemaphoreSlim semaphoreSlim = new(1, 1);
        private volatile string _accessToken = configuration["twitchBotAccessToken"] ?? string.Empty;

        public void SetAccessToken(string accessToken)
        {
            _accessToken = accessToken;
            configuration["twitchBotAccessToken"] = accessToken;
        }

        public Task<bool> IsConnected()
        {
            return ValidateAndRefreshToken();
        }

        private async void HealthStatusTimer_Elapsed(object? sender, System.Timers.ElapsedEventArgs e)
        {
            try
            {
                await ValidateAndRefreshToken();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error during TwitchChatBot health status timer");
            }
        }

        public async Task<SendChatMessageResult?> SendMessage(string message, bool sourceOnly = true)
        {
            if (message.Length == 0)
            {
                logger.LogWarning("Message is empty, not sending");
                return null;
            }
            
            try
            {
                var chunks = message.SplitInParts(450);
                SendChatMessageResult? lastResult = null;
                foreach (var chunk in chunks)
                {
                    var broadcasterId = await twitchService.GetBroadcasterUserId() ?? throw new InvalidOperationException("Broadcaster ID is unavailable.");
                    var senderId = await twitchService.GetBotUserId() ?? throw new InvalidOperationException("Bot user ID is unavailable.");
                    var request = new SendChatMessageRequest
                    {
                        BroadcasterId = broadcasterId,
                        SenderId = senderId,
                        Message = chunk,
                        ForSourceOnly = sourceOnly,
                    };

                    var result = await chatClient.SendChatMessageAsync(
                        configuration["twitchClientId"]!,
                        _accessToken,
                        request);

                    var first = result.Data.FirstOrDefault();
                    if (first == null)
                    {
                        logger.LogWarning("Message failed to send: no response payload");
                        return null;
                    }

                    messageIdTracker.AddMessageId(first.MessageId);
                    if (first.IsSent == false)
                    {
                        logger.LogWarning("Message failed to send: {reason}", first.DropReason?.Message);
                        return first;
                    }
                    else
                    {
                        logger.LogInformation("BOTCHATMSG: {message}", chunk.Replace(Environment.NewLine, ""));
                    }
                    lastResult = first;
                }
                return lastResult;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to send message. {message}", LogSanitizer.Clean(message));
                return null;
            }
        }

        public async Task<bool> ReplyToMessage(string name, string messageId, string message, bool sourceOnly = true)
        {
            if (message.Length == 0)
            {
                logger.LogWarning("Message is empty, not sending");
                return false;
            }
            
            try
            {
                var chunks = message.SplitInParts(450);
                foreach (var chunk in chunks)
                {
                    var broadcasterId = await twitchService.GetBroadcasterUserId() ?? throw new InvalidOperationException("Broadcaster ID is unavailable.");
                    var senderId = await twitchService.GetBotUserId() ?? throw new InvalidOperationException("Bot user ID is unavailable.");
                    var request = new SendChatMessageRequest
                    {
                        BroadcasterId = broadcasterId,
                        SenderId = senderId,
                        Message = chunk,
                        ReplyParentMessageId = messageId,
                        ForSourceOnly = sourceOnly,
                    };

                    var result = await chatClient.SendChatMessageAsync(
                        configuration["twitchClientId"]!,
                        _accessToken,
                        request);

                    var first = result.Data.FirstOrDefault();
                    if (first == null)
                    {
                        logger.LogWarning("Reply failed to send: no response payload");
                        return false;
                    }

                    messageIdTracker.AddMessageId(first.MessageId);
                    if (first.IsSent == false)
                    {
                        logger.LogWarning("Message failed to send: {reason}", first.DropReason?.Message);
                        return false;
                    }
                    else
                    {
                        logger.LogInformation("BOTREPLYCHATMSG: {name} - {message}", name, chunk.Replace(Environment.NewLine, ""));
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to send message. {message}", message);
                return false;
            }
        }

        private async Task<bool> ValidateAndRefreshToken()
        {
            await semaphoreSlim.WaitAsync();
            try
            {
                var validToken = await authClient.ValidateAccessTokenAsync(_accessToken);
                if (validToken != null && validToken.ExpiresIn > 1200)
                {
                    return true;
                }
                else
                {
                    try
                    {
                        logger.LogInformation("Refreshing Bot Token");
                        return await RefreshAccessToken();
                    }
                    catch (Exception e)
                    {
                        logger.LogError("Error refreshing bot token: {error}", e.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error when validing/refreshing token");
            }
            finally
            {
                semaphoreSlim.Release();
            }
            return false;
        }

        public async Task<bool> RefreshAccessToken()
        {
            var url = "https://id.twitch.tv/oauth2/token";
            var clientId = configuration["twitchClientId"] ?? throw new InvalidOperationException("Missing configuration value: twitchClientId");
            var clientSecret = configuration["twitchClientSecret"] ?? throw new InvalidOperationException("Missing configuration value: twitchClientSecret");
            var formData = new List<KeyValuePair<string, string>>
            {
                new("client_id", clientId),
                new("client_secret", clientSecret),
                new("grant_type", "client_credentials"),
            };
            using var encodedContent = new FormUrlEncodedContent(formData);
            var client = httpClientFactory?.CreateClient();
            using var fallbackClient = client == null ? new HttpClient() : null;
            var activeClient = client ?? fallbackClient!;
            try
            {
                using var response = await activeClient.PostAsync(url, encodedContent);
                if (response.IsSuccessStatusCode)
                {
                    logger.LogInformation("Successfully requested bot access token");
                    var content = await response.Content.ReadAsStringAsync();
                    var tokenResponse = System.Text.Json.JsonSerializer.Deserialize<TwitchTokenResponse>(content);
                    if (string.IsNullOrWhiteSpace(tokenResponse?.AccessToken))
                    {
                        logger.LogError("Twitch returned no bot access token");
                        return false;
                    }
                    configuration["twitchBotAccessToken"] = tokenResponse.AccessToken;
                    _accessToken = tokenResponse.AccessToken;
                    await settingsFileManager.AddOrUpdateAppSetting("twitchBotAccessToken", tokenResponse.AccessToken);
                    return true;
                }
                logger.LogError("Failed to request bot access token: HTTP {StatusCode}", response.StatusCode);
                return false;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error requesting bot access token");
            }
            return false;
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Starting Twitch Chat Bot");
            HealthStatusTimer.Interval = 30000;
            HealthStatusTimer.Elapsed += HealthStatusTimer_Elapsed;

            _accessToken = configuration["twitchBotAccessToken"] ?? string.Empty;

            await ValidateAndRefreshToken();
            HealthStatusTimer.Start();
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Stopping Twitch Chat Bot");
            HealthStatusTimer.Stop();
            HealthStatusTimer.Elapsed -= HealthStatusTimer_Elapsed;
            return Task.CompletedTask;
        }
    }
}
