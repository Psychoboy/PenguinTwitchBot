using PenguinTwitchBot.TwitchApi.Models.Channels;

namespace PenguinTwitchBot.TwitchApi.Helix;

public interface IChannelsTransport
{
    Task<GetChannelInformationResponse> GetChannelInformationAsync(string clientId, string? accessToken, string broadcasterId);
    Task<GetChannelFollowersResponse> GetChannelFollowersAsync(string clientId, string? accessToken, string broadcasterId, string? userId, int first, string? after);
    Task<GetChannelEditorsResponse> GetChannelEditorsAsync(string clientId, string? accessToken, string broadcasterId);
    Task<GetChannelVipsResponse> GetChannelVipsAsync(string clientId, string? accessToken, string broadcasterId, string? after);
    Task RemoveChannelVipAsync(string clientId, string? accessToken, string broadcasterId, string userId);
}
