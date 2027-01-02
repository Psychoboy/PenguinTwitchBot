using PenguinTwitchBot.TwitchApi.Models.Predictions;

namespace PenguinTwitchBot.TwitchApi.Helix;

public sealed class PredictionsClient(ILogger<PredictionsClient> logger, IPredictionsTransport transport) : TwitchClientRetryBase(logger), IPredictionsClient
{
    public Task<Prediction?> GetLatestPredictionAsync(string clientId, string? accessToken, string broadcasterId)
    {
        return ExecuteWithRetryAsync(() => transport.GetLatestPredictionAsync(clientId, accessToken, broadcasterId), "get latest prediction");
    }
}
