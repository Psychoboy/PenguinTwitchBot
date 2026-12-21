using PenguinTwitchBot.TwitchApi.Models.Bits;

namespace PenguinTwitchBot.TwitchApi.Helix;

public sealed class BitsClient(ILogger<BitsClient> logger, IBitsTransport transport) : TwitchClientRetryBase(logger), IBitsClient
{
    public Task<IReadOnlyList<CustomPowerUpReward>> GetCustomPowerUpsAsync(string clientId, string? accessToken, string broadcasterId)
    {
        return ExecuteWithRetryAsync(() => transport.GetCustomPowerUpsAsync(clientId, accessToken, broadcasterId), "fetch custom Power-ups");
    }
}
