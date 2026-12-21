namespace PenguinTwitchBot.TwitchApi.Models.Bits;

/// <summary>
/// A custom Power-up the broadcaster created.
/// </summary>
public sealed record CustomPowerUpReward(string Id, string Title, int Bits);
