using PenguinTwitchBot.TwitchApi.Models.Polls;

namespace PenguinTwitchBot.TwitchApi.Helix;

public interface IPollsTransport
{
    Task<Poll?> GetLatestPollAsync(string clientId, string? accessToken, string broadcasterId);
}
