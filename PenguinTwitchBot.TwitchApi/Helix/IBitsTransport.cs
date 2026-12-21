using PenguinTwitchBot.TwitchApi.Models.Bits;

namespace PenguinTwitchBot.TwitchApi.Helix;

public interface IBitsTransport
{
    Task<IReadOnlyList<CustomPowerUpReward>> GetCustomPowerUpsAsync(string clientId, string? accessToken, string broadcasterId);
}
