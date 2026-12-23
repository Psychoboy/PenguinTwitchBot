using PenguinTwitchBot.Bot.Commands.Games.Starship;

namespace PenguinTwitchBot.Models.Api.V1;

public sealed record StarshipOptionDto(string Id, string Name);

public sealed record StarshipMetadataDto(
    IReadOnlyList<string> BuiltInRoutes,
    IReadOnlyList<string> BuiltInSectors,
    IReadOnlyList<string> RewardEventTypes,
    IReadOnlyList<string> SubjectStyles,
    IReadOnlyList<string> ObjectKinds,
    IReadOnlyList<string> FontFamilies,
    IReadOnlyDictionary<string, string> OverlayDisplayModes,
    IReadOnlyList<string> BuiltInEventTypes,
    IReadOnlyList<string> StructuralEventTypes,
    IReadOnlyList<string> AllOutcomes,
    IReadOnlyDictionary<string, StarshipShipEffect?> DefaultShipFailureEffects,
    int MaximumLegCount,
    int MaximumEventIntervalLimitMinutes,
    int MaximumCustomRoutes,
    int MaximumCustomSectors,
    int MaximumChoices,
    int MaximumTotalSteps,
    int MaximumPathSteps);

public sealed record StarshipAdminStateDto(
    bool DropGamesEnabled,
    string OverlayKey,
    StarshipExpeditionSettings Settings,
    StarshipMessageSettings DefaultMessages,
    StarshipExpeditionSnapshot? LiveSnapshot,
    IReadOnlyList<StarshipOptionDto> PointTypes,
    IReadOnlyList<StarshipOptionDto> Actions,
    StarshipMetadataDto Metadata,
    string? Warning = null,
    string? LiveEventRewardPreview = null);

public sealed record StarshipSaveEventRequest(
    StarshipEventDefinition Draft,
    string? OriginalId = null,
    StarshipRewardProfile? OwnedProfile = null);

public sealed record StarshipEventPreviewRequest(
    StarshipEventDefinition Draft,
    string? OriginalId = null,
    StarshipRewardProfile? OwnedProfile = null,
    int SampleSeed = 12345);

public sealed record StarshipEventPreviewResponse(
    bool Valid,
    string? ValidationError,
    string? RenderedTitle,
    string? RenderedDescription,
    string? SampleSuccessStory,
    string? SampleFailureStory,
    IReadOnlyList<string> ReachablePaths,
    string? ShipSummary,
    IReadOnlyList<StarshipEventPreviewChoiceDto> Choices);

public sealed record StarshipEventPreviewChoiceDto(
    string StepId,
    string StepType,
    string Label,
    string Effect,
    string Story,
    string NextStepId,
    bool IsDefault);

public sealed record StarshipImportEventsRequest(string Json, bool ReplaceAll = false);

public sealed record StarshipImportEventsResponse(
    int ImportedCount,
    IReadOnlyList<string> ImportedEventTypes,
    StarshipAdminStateDto State);

public sealed record StarshipRoutePreviewRequest(
    StarshipExpeditionSettings Settings,
    int Seed = 12345,
    StarshipPreviewVoterPolicy VoterPolicy = StarshipPreviewVoterPolicy.Default);

public sealed record StarshipBalanceTestRequest(
    StarshipExpeditionSettings Settings,
    int RunCount = 500,
    int FirstSeed = 0,
    StarshipPreviewVoterPolicy VoterPolicy = StarshipPreviewVoterPolicy.Default);

public sealed record StarshipBalanceTestSummaryDto(
    int Runs,
    int StationVisits,
    int RepairWindows,
    int Failures,
    int RandomEvents,
    int EarlyReturns,
    double FailureRatePercent,
    double AverageHullLost,
    double AverageEndingHull,
    double AverageEndingSupplies);

public sealed record StarshipHistoryRowDto(
    Guid ExpeditionId,
    string ShipName,
    int Seed,
    string Status,
    string? ReturnReason,
    string StartedBy,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? EndedAtUtc,
    int CompletedLegs,
    int TotalLegs,
    int CrewCount,
    int EventsSucceeded,
    int EventsFailed,
    int? HullRemaining,
    int? HullMaximum,
    int? SuppliesRemaining,
    long TotalRewardsPaid);

public sealed record StarshipHistoryDetailDto(
    StarshipHistoryRowDto Row,
    StarshipExpeditionSnapshot Snapshot);

public sealed class StarshipCrewRoleAssignRequest
{
    public string UserId { get; set; } = string.Empty;
}

public sealed class StarshipCrewRoleClearRequest
{
    public bool KeepVacant { get; set; }
}
