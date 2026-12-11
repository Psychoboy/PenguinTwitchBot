using PenguinTwitchBot.Database.Bot.Models.Credits;

namespace PenguinTwitchBot.Models.Api.V1;

public sealed record CreditProfileDto(
    Guid Id,
    string Name,
    Guid? ThemeId,
    bool IsDefault,
    CreditsProfileConfig Config);

public sealed record CreditThemeDto(
    Guid Id,
    string Name,
    string? Description,
    bool IsBuiltIn,
    CreditsThemeConfig Config);

public sealed record CreditSessionDto(
    Guid Id,
    DateTime StartedAtUtc,
    DateTime? EndedAtUtc,
    string? Label);

public sealed record CreditEventDto(
    Guid Id,
    string EventType,
    string Username,
    string? DisplayName,
    decimal Amount,
    string? Detail,
    bool IsHidden,
    DateTime OccurredAtUtc);

public sealed record CreditsAdminStateDto(
    string OverlayKey,
    int RetentionDays,
    IReadOnlyList<CreditProfileDto> Profiles,
    IReadOnlyList<CreditThemeDto> Themes,
    IReadOnlyList<CreditSessionDto> Sessions);

public sealed record SaveCreditProfileRequest(
    string Name,
    Guid? ThemeId,
    bool IsDefault,
    CreditsProfileConfig Config);

public sealed record CloneCreditItemRequest(string NewName);

public sealed record ImportCreditJsonRequest(string Json);

public sealed record SaveCreditThemeRequest(
    string Name,
    string? Description,
    CreditsThemeConfig Config);

public sealed record AddManualCreditEventRequest(
    string Username,
    string? DisplayName,
    decimal Amount,
    string? Detail,
    string? EventType);

public sealed record CreditsControlRequest(
    string? ProfileName = null,
    string? SampleMode = null,
    string? WindowOverrideMode = null,
    int? LookbackMinutes = null,
    double? SpeedMultiplier = null);

public sealed record CreditsCheckpointRequest(string? Label = null, string? ProfileName = null);

public sealed record CreditsRetentionRequest(int RetentionDays);
