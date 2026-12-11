namespace PenguinTwitchBot.Models.Api.V1;

public sealed record PointTypeCommandsDto(string Add, string Remove, string Get, string Set, string AddActive);

public sealed record PassivePointsDto(
    bool Enabled,
    int IntervalMinutes,
    long AllViewers,
    long ActiveViewers,
    long Subscribers);

public sealed record PointTypeAdminDto(
    Guid Id,
    string Name,
    string Description,
    PointTypeCommandsDto Commands,
    PassivePointsDto Passive);

public sealed record SavePointTypeRequest(string? Name, string? Description, PointTypeCommandsDto? Commands);

public sealed record MiscPointAssignmentDto(string GameName, Guid PointTypeId, string PointTypeName);

public sealed record PointTypeSelectionRequest(Guid? PointTypeId);

public sealed record MaxBetEntryDto(Guid PointTypeId, string PointTypeName, long MaxBet);

public sealed record MaxBetsDto(long MaximumAllowed, IReadOnlyList<MaxBetEntryDto> Entries);

public sealed record SaveMaxBetRequest(long? MaxBet);

public sealed record TaxPolicyDto(
    Guid PointTypeId,
    string PointTypeName,
    bool Enabled,
    int InactiveDays,
    long MinimumBalance,
    decimal Percentage,
    long MaximumDeduction);

public sealed record SaveTaxPolicyRequest(
    bool Enabled,
    int InactiveDays,
    long MinimumBalance,
    decimal Percentage,
    long MaximumDeduction);

public sealed record TopPointTypeDto(Guid PointTypeId);
