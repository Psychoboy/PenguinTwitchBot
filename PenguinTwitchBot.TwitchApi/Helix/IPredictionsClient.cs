using PenguinTwitchBot.TwitchApi.Models.Predictions;

namespace PenguinTwitchBot.TwitchApi.Helix;

public interface IPredictionsClient
{
    /// <summary>The most recently started one, running or not. Null if the channel has none or can't use them.</summary>
    Task<Prediction?> GetLatestPredictionAsync(string clientId, string? accessToken, string broadcasterId);
}
