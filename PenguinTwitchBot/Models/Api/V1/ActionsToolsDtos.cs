namespace PenguinTwitchBot.Models.Api.V1;

public sealed record TriggerCategoryDto(
    string Id,
    string Name,
    string Description,
    int Order);

public sealed record TriggerCatalogItemDto(
    string Id,
    string Type,
    string CategoryId,
    string CategoryName,
    string DisplayName,
    string Description,
    string? DefaultCommandName,
    string? DefaultCommandEventType,
    string? TwitchEventName,
    string? MinigameGroupId);

public sealed record MinigameTriggerGroupDto(
    string Id,
    string Title,
    string Description);

public sealed record TwitchEventMetaDto(
    string Name,
    string DisplayName,
    string Description,
    bool SupportsFiltering,
    IReadOnlyList<string> FilterOptions,
    IReadOnlyList<string> AvailableVariables);

public sealed record FishTypeTriggerOptionDto(
    Guid Id,
    string Name,
    string Rarity,
    IReadOnlyList<string> Categories);

public sealed record CustomPowerUpOptionDto(
    string Id,
    string Title,
    int Bits);

public sealed record TriggerMetadataResponse(
    IReadOnlyList<TriggerCategoryDto> Categories,
    IReadOnlyList<TriggerCatalogItemDto> Items,
    IReadOnlyList<TwitchEventMetaDto> TwitchEvents,
    IReadOnlyList<string> ChannelPointRewards,
    IReadOnlyList<CustomPowerUpOptionDto> CustomPowerUps,
    IReadOnlyList<string> StreamTimerNames,
    string StreamTimerZeroPrefix,
    IReadOnlyList<string> CreditProfileNames,
    string CreditsCompletedPrefix,
    IReadOnlyList<FishTypeTriggerOptionDto> FishTypes,
    IReadOnlyList<string> FishRarities,
    IReadOnlyList<string> EquipmentSlots,
    IReadOnlyList<string> AccidentTypes,
    IReadOnlyList<MinigameTriggerGroupDto> MinigameTriggerGroups,
    IReadOnlyDictionary<string, IReadOnlyList<string>> PrizeLabels);

public sealed record AvailableVariablesRequest(
    Guid? ActionId,
    bool IsCatchSubAction = false,
    List<SaveTriggerRequest>? Triggers = null,
    List<SaveSubActionRequest>? PreviousSubActions = null);

public sealed record SubActionCategoryDto(
    string Id,
    string Name,
    string Description,
    int Order);

public sealed record SubActionCatalogItemDto(
    string Type,
    string DisplayName,
    string Description,
    string Category,
    string? MinigameGroup,
    string Icon,
    bool IsHiddenFromPicker,
    bool IsAvailable);

public sealed record MinigameGroupDto(
    string GroupKey,
    string Title,
    string Description);

public sealed record UfoClawPresetDto(
    string Operation,
    string Title,
    string Description);

public sealed record SubActionCatalogResponse(
    IReadOnlyList<SubActionCategoryDto> Categories,
    IReadOnlyList<SubActionCatalogItemDto> Items,
    IReadOnlyList<MinigameGroupDto> MinigameGroups,
    IReadOnlyList<UfoClawPresetDto> UfoClawPresets);

public sealed record AvailableVariableDto(
    string Name,
    string Category,
    string Description,
    string Source,
    string? ExampleValue);

public sealed record ValidationIssueDto(
    string Severity,
    string EntityName,
    string Message,
    string? RelatedActionName);

public sealed record ValidationSummaryResponse(
    bool HasIssues,
    int ErrorCount,
    int WarningCount,
    DateTime ValidationDateUtc,
    IReadOnlyList<ValidationIssueDto> Issues);

public sealed record ActionApiInfoResponse(
    Guid ActionId,
    string ActionName,
    bool IsStreamer,
    bool HasWebAuth,
    string? WebAuth);

public sealed record ExportPackageRequest(
    string Scope,
    Guid? SelectedActionId = null,
    string? SelectedGroup = null,
    bool IncludeTriggers = true,
    bool IncludeQueueName = true,
    bool IncludeGroup = true);

public sealed record ExportPackageResponse(
    string FileName,
    string Json,
    int ActionCount);

public sealed record ImportResourcePlanDto(
    string Key,
    string ResourceType,
    string SourceName,
    string DisplayTypeLabel,
    int UsageCount,
    bool HasExisting,
    bool CanCreate,
    string DefaultResolution,
    string SuggestedTargetName,
    string MissingMessage);

public sealed record ImportPreviewRequest(string Json);

public sealed record ImportPreviewResponse(
    int ActionCount,
    DateTime ExportedAtUtc,
    bool FileHasTriggers,
    bool FileHasQueueNames,
    bool FileHasGroups,
    IReadOnlyList<ImportResourcePlanDto> ResourcePlans);

public sealed record ImportResourceDecisionDto(
    string ResourceType,
    string SourceName,
    string Resolution,
    string? TargetName);

public sealed record ImportExecuteRequest(
    string Json,
    bool ImportTriggers,
    bool UseFileQueueName,
    string OverrideQueueName,
    bool UseFileGroup,
    string OverrideGroup,
    List<ImportResourceDecisionDto>? Decisions = null);

public sealed record ImportExecuteResponse(
    int ImportedCount,
    int RelinkCount,
    IReadOnlyList<string> Errors);
