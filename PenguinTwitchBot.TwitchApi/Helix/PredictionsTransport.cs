using System.Net;
using System.Text.Json.Serialization;
using PenguinTwitchBot.TwitchApi.Models.Predictions;

namespace PenguinTwitchBot.TwitchApi.Helix;

public sealed class PredictionsTransport(IHttpClientFactory httpClientFactory) : IPredictionsTransport
{
    public async Task<Prediction?> GetLatestPredictionAsync(string clientId, string? accessToken, string broadcasterId)
    {
        using var http = HelixHttp.CreateClient(httpClientFactory, clientId, accessToken);
        var url = HelixQuery.Build("predictions", new (string Key, string? Value)[]
        {
            ("broadcaster_id", broadcasterId),
            ("first", "1")
        });
        using var response = await http.GetAsync(url);
        if (response.StatusCode == HttpStatusCode.Forbidden) return null;
        response.EnsureSuccessStatusCode();

        var payload = await HelixJson.DeserializeAsync<HelixDataResponse<PredictionApiItem>>(response);
        return payload?.Data?.Select(MapToPrediction).FirstOrDefault();
    }

    private static Prediction MapToPrediction(PredictionApiItem source) => new(
        source.Id,
        source.Title,
        source.Outcomes.Select(o => new PredictionOutcome(o.Id, o.Title, o.Color ?? "", o.Users ?? 0, o.ChannelPoints ?? 0)).ToList(),
        source.Status,
        source.WinningOutcomeId,
        source.PredictionWindow,
        source.CreatedAt,
        source.LockedAt,
        source.EndedAt);

    private sealed record PredictionApiItem(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("outcomes")] IReadOnlyList<OutcomeApiItem> Outcomes,
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("winning_outcome_id")] string? WinningOutcomeId,
        [property: JsonPropertyName("prediction_window")] int PredictionWindow,
        [property: JsonPropertyName("created_at")] DateTimeOffset CreatedAt,
        [property: JsonPropertyName("locked_at")] DateTimeOffset? LockedAt,
        [property: JsonPropertyName("ended_at")] DateTimeOffset? EndedAt);

    private sealed record OutcomeApiItem(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("color")] string? Color,
        [property: JsonPropertyName("users")] long? Users,
        [property: JsonPropertyName("channel_points")] long? ChannelPoints);
}
