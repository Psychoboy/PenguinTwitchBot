using PenguinTwitchBot.TwitchApi.Models.Polls;

namespace PenguinTwitchBot.TwitchApi.Helix;

public sealed class PollsClient(ILogger<PollsClient> logger, IPollsTransport transport) : TwitchClientRetryBase(logger), IPollsClient
{
    public Task<Poll?> GetLatestPollAsync(string clientId, string? accessToken, string broadcasterId)
    {
        return ExecuteWithRetryAsync(() => transport.GetLatestPollAsync(clientId, accessToken, broadcasterId), "get latest poll");
    }
}
