using PenguinTwitchBot.TwitchApi.Models.Predictions;

namespace PenguinTwitchBot.TwitchApi.Helix;

public interface IPredictionsTransport
{
    Task<Prediction?> GetLatestPredictionAsync(string clientId, string? accessToken, string broadcasterId);
}
