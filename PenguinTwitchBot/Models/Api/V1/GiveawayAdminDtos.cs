namespace PenguinTwitchBot.Models.Api.V1;

public sealed record GiveawayWinnerAdminDto(
    Guid Id,
    string Username,
    DateTime WinningDateUtc,
    string Prize,
    string PrizeTier,
    bool IsFollowing,
    string Email,
    string ClaimedBy,
    bool IsMatched);

public sealed record GiveawayDrawStateDto(
    string Prize,
    string? ImageUrl,
    string? PointTypeName,
    int PointsPerEntry,
    int EntrantsCount,
    int EntriesCount,
    IReadOnlyList<GiveawayWinnerAdminDto> PastWinners);

public sealed record GiveawayRefundDto(
    int RefundedViewers,
    long RefundedPoints,
    IReadOnlyList<string> FailedUsernames);

public sealed record GiveawayPointTypeOptionDto(Guid Id, string Name);

public sealed record GiveawayFairnessRowDto(
    string Username,
    long Tickets,
    decimal ExpectedPercent,
    decimal ObservedPercent,
    decimal AbsoluteDeltaPercent,
    string? DisplayName = null);

public sealed record GiveawayFairnessReportDto(
    DateTime GeneratedAtUtc,
    int Iterations,
    long TotalTickets,
    decimal MaxAbsoluteDeltaPercent,
    IReadOnlyList<GiveawayFairnessRowDto> Results);

public sealed record GiveawaySettingsAdminDto(
    string Prize,
    string? ImageUrl,
    string? PrizeTier,
    string? PrizeAdditionalDetails,
    string Rules,
    string Cooldowns,
    string Terms,
    string PassiveEarnings,
    bool MonteCarloEnabled,
    int PointsPerEntry,
    Guid? SelectedPointTypeId,
    IReadOnlyList<GiveawayPointTypeOptionDto> AvailablePointTypes,
    IReadOnlyList<GiveawayFairnessReportDto> MonteCarloReports);

public sealed record SaveGiveawayPrizeRequest(
    string Prize,
    string? ImageUrl,
    string? PrizeTier,
    string? PrizeAdditionalDetails);

public sealed record SaveGiveawayEntrySettingsRequest(
    int PointsPerEntry,
    Guid? PointTypeId);

public sealed record SaveGiveawayMarkdownSectionRequest(string Content);

public sealed record SaveGiveawayMonteCarloRequest(bool Enabled);

public sealed record RunGiveawayMonteCarloRequest(int Iterations = 100000);

public sealed record UpdateGiveawayWinnerRequest(
    string Prize,
    string PrizeTier,
    string Email,
    string ClaimedBy);

public sealed record GiveawayExclusionDto(
    Guid Id,
    string Username,
    DateTime? ExpireDateTimeUtc,
    string? Reason,
    bool IsMatched);

public sealed record CreateGiveawayExclusionRequest(
    string Username,
    DateTime? ExpireDateTimeUtc,
    string? Reason);
