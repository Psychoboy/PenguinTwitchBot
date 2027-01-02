using PenguinTwitchBot.TwitchApi.Models.Polls;

namespace PenguinTwitchBot.TwitchApi.Helix;

public interface IPollsClient
{
    /// <summary>The most recently started one, running or not. Null if the channel has none or can't use them.</summary>
    Task<Poll?> GetLatestPollAsync(string clientId, string? accessToken, string broadcasterId);
}
