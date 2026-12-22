namespace PenguinTwitchBot.TwitchApi.Models.Channels;

public sealed record GetChannelVipsResponse(
    IReadOnlyList<ChannelVip> Data,
    string? Cursor);
