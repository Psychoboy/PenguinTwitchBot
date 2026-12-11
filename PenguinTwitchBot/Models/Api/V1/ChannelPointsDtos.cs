namespace PenguinTwitchBot.Models.Api.V1;

public sealed record ChannelPointRewardDto(
    string Id,
    string Title,
    int Cost,
    string? Prompt,
    bool IsEnabled,
    bool IsPaused,
    bool IsUserInputRequired,
    string? BackgroundColor,
    bool ShouldRedemptionsSkipQueue,
    bool IsMaxPerStreamEnabled,
    int? MaxPerStream,
    bool IsMaxPerUserPerStreamEnabled,
    int? MaxPerUserPerStream,
    bool IsGlobalCooldownEnabled,
    int? GlobalCooldownSeconds,
    bool IsOwned);

public sealed record SaveChannelPointRewardRequest(
    string Title,
    int Cost,
    string? Prompt,
    bool IsEnabled,
    bool IsPaused,
    bool IsUserInputRequired,
    bool ShouldRedemptionsSkipQueue,
    bool IsMaxPerStreamEnabled,
    int? MaxPerStream,
    bool IsMaxPerUserPerStreamEnabled,
    int? MaxPerUserPerStream,
    bool IsGlobalCooldownEnabled,
    int? GlobalCooldownSeconds,
    string? BackgroundColor);
