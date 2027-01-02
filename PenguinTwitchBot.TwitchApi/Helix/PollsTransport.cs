using System.Net;
using System.Text.Json.Serialization;
using PenguinTwitchBot.TwitchApi.Models.Polls;

namespace PenguinTwitchBot.TwitchApi.Helix;

public sealed class PollsTransport(IHttpClientFactory httpClientFactory) : IPollsTransport
{
    public async Task<Poll?> GetLatestPollAsync(string clientId, string? accessToken, string broadcasterId)
    {
        using var http = HelixHttp.CreateClient(httpClientFactory, clientId, accessToken);
        var url = HelixQuery.Build("polls", new (string Key, string? Value)[]
        {
            ("broadcaster_id", broadcasterId),
            ("first", "1")
        });
        using var response = await http.GetAsync(url);
        if (response.StatusCode == HttpStatusCode.Forbidden) return null;
        response.EnsureSuccessStatusCode();

        var payload = await HelixJson.DeserializeAsync<HelixDataResponse<PollApiItem>>(response);
        return payload?.Data?.Select(MapToPoll).FirstOrDefault();
    }

    private static Poll MapToPoll(PollApiItem source) => new(
        source.Id,
        source.Title,
        source.Choices.Select(c => new PollChoice(c.Id, c.Title, c.Votes ?? 0)).ToList(),
        source.Status,
        source.Duration,
        source.StartedAt,
        source.EndedAt);

    private sealed record PollApiItem(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("choices")] IReadOnlyList<ChoiceApiItem> Choices,
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("duration")] int Duration,
        [property: JsonPropertyName("started_at")] DateTimeOffset StartedAt,
        [property: JsonPropertyName("ended_at")] DateTimeOffset? EndedAt);

    private sealed record ChoiceApiItem(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("votes")] long? Votes);
}
