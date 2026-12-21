using System.Net;
using System.Text.Json.Serialization;
using PenguinTwitchBot.TwitchApi.Models.Bits;

namespace PenguinTwitchBot.TwitchApi.Helix;

public sealed class BitsTransport(IHttpClientFactory httpClientFactory) : IBitsTransport
{
    public async Task<IReadOnlyList<CustomPowerUpReward>> GetCustomPowerUpsAsync(string clientId, string? accessToken, string broadcasterId)
    {
        using var http = HelixHttp.CreateClient(httpClientFactory, clientId, accessToken);
        var url = HelixQuery.Build("bits/custom_power_ups", [("broadcaster_id", broadcasterId)]);
        using var response = await http.GetAsync(url);

        // Twitch answers 403 when the channel doesn't have custom Power-ups
        if (response.StatusCode == HttpStatusCode.Forbidden)
            return [];

        response.EnsureSuccessStatusCode();
        var payload = await HelixJson.DeserializeAsync<GetCustomPowerUpsApiResponse>(response);
        return payload?.Data.Select(p => new CustomPowerUpReward(p.Id, p.Title, p.Bits)).ToList() ?? [];
    }

    private sealed record GetCustomPowerUpsApiResponse(
        [property: JsonPropertyName("data")] IReadOnlyList<CustomPowerUpApiItem> Data);

    private sealed record CustomPowerUpApiItem(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("bits")] int Bits);
}
