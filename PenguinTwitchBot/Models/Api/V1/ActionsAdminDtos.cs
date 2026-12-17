using System.Text.Json;

namespace PenguinTwitchBot.Models.Api.V1;

public sealed record ActionTriggerDto(
    Guid Id,
    string Name,
    string Type,
    string Configuration,
    bool Enabled,
    Guid? TimerGroupId,
    Guid? CommandId,
    Guid? DefaultCommandId,
    Guid? KeywordId);

public sealed record ActionSubActionDto(
    Guid Id,
    int Index,
    string SubActionType,
    string Text,
    bool Enabled,
    Dictionary<string, object?>? Properties = null,
    IReadOnlyList<ActionSubActionDto>? TrueSubActions = null,
    IReadOnlyList<ActionSubActionDto>? FalseSubActions = null);

public sealed record ActionDetailDto(
    Guid Id,
    string Name,
    string Group,
    bool Enabled,
    bool RandomAction,
    bool ConcurrentAction,
    bool OnlineOnly,
    string QueueName,
    IReadOnlyList<ActionTriggerDto> Triggers,
    IReadOnlyList<ActionSubActionDto> SubActions,
    IReadOnlyList<ActionSubActionDto> CatchSubActions);

public sealed record ActionRefOptionDto(Guid Id, string Name, string? CanonicalName = null, bool FeatureDisabled = false);

public sealed record ActionsWorkspaceBootstrapDto(
    IReadOnlyList<ActionDetailDto> Actions,
    IReadOnlyList<string> QueueNames,
    IReadOnlyList<string> TriggerTypes,
    IReadOnlyList<string> SubActionTypes,
    IReadOnlyList<ActionRefOptionDto> ActionCommands,
    IReadOnlyList<ActionRefOptionDto> DefaultCommands,
    IReadOnlyList<ActionRefOptionDto> Keywords,
    IReadOnlyList<ActionRefOptionDto> TimerGroups,
    IReadOnlyList<ActionRefOptionDto> PointTypes,
    IReadOnlyList<string> AudioFiles,
    IReadOnlyList<string> CounterNames,
    IReadOnlyList<string> FeatureDisabledTriggerTypes);

public sealed record SaveSubActionRequest(
    Guid? Id,
    int Index,
    string SubActionType,
    string Text,
    bool Enabled,
    Dictionary<string, JsonElement>? Properties = null,
    List<SaveSubActionRequest>? TrueSubActions = null,
    List<SaveSubActionRequest>? FalseSubActions = null);

public sealed record SaveActionRequest(
    string Name,
    string Group,
    bool Enabled,
    bool RandomAction,
    bool ConcurrentAction,
    bool OnlineOnly,
    string QueueName,
    List<SaveSubActionRequest>? SubActions = null,
    List<SaveSubActionRequest>? CatchSubActions = null,
    List<SaveTriggerRequest>? Triggers = null);

public sealed record SaveTriggerRequest(
    string Name,
    string Type,
    string Configuration,
    bool Enabled,
    Guid? TimerGroupId = null,
    Guid? CommandId = null,
    Guid? DefaultCommandId = null,
    Guid? KeywordId = null);

public sealed record SubActionSchemaRequest(
    string SubActionType,
    Dictionary<string, JsonElement>? Values = null);

public sealed record SubActionConditionPreviewRequest(string Left, string Operator, string Right);

public sealed record SubActionPreviewRequest(
    Dictionary<string, string>? Values,
    Dictionary<string, string>? Variables,
    SubActionConditionPreviewRequest? Condition = null);

public sealed record SubActionConditionPreviewDto(string Left, string Right, bool Result);

public sealed record SubActionPreviewResponse(
    Dictionary<string, string> Values,
    SubActionConditionPreviewDto? Condition);

public sealed record SubActionSelectOptionDto(string Name, string Value);

public sealed record SubActionUIFieldDto(
    string PropertyName,
    string Label,
    string? HelperText,
    string FieldType,
    bool Required,
    object? DefaultValue,
    int? Lines,
    object? Min,
    object? Max,
    object? Step,
    bool Clearable,
    string[]? Options,
    IReadOnlyList<SubActionSelectOptionDto>? SelectOptions,
    bool AllowCustomValue,
    string? Severity,
    string[]? DependsOn);

public sealed record SubActionSchemaResponse(
    string SubActionType,
    IReadOnlyList<SubActionUIFieldDto> Fields,
    Dictionary<string, object?> Values,
    string? ValidationError = null,
    string? DisplayName = null,
    string? Description = null);

public sealed record ActionMediaAssetsResponse(
    IReadOnlyList<string> AudioFiles,
    Dictionary<string, string> AudioFilePreviewUrls,
    IReadOnlyList<string> AlertMediaFiles,
    Dictionary<string, string> CompanionAudioMap,
    Dictionary<string, string> CompanionAudioPreviewUrls);

public sealed record UploadedMediaFileResponse(
    string FileName,
    string? PreviewUrl = null);

public sealed record ActionRecipeParameterDto(
    string Key,
    string Label,
    string HelperText,
    string Type,
    string DefaultValue,
    bool Required,
    bool ReplaceDefaultWhenInsertingVariable = false);

public sealed record ActionRecipeDto(
    string Id,
    string Title,
    string Category,
    string Description,
    bool RequiresCommand,
    bool SupportsVariables,
    string? RecommendedQueueName,
    string? SuggestedGroupName,
    IReadOnlyList<ActionRecipeParameterDto> Parameters,
    string Kind = "Standard",
    bool SupportsCommandSettings = false,
    bool AllowsAdditionalTriggers = false,
    bool RequiresTrigger = false,
    string TriggerRequirementDescription = "",
    string TriggerButtonLabel = "Add trigger",
    IReadOnlyList<string>? AllowedTriggerTypes = null,
    IReadOnlyList<string>? AllowedTwitchEventNames = null,
    IReadOnlyList<string>? VariableParameterKeys = null);

public sealed record RecipeNewQueueRequest(string Name, bool IsBlocking = true, bool Enabled = true, int MaxConcurrentActions = 1);

public sealed record CreateFromRecipeRequest(
    string ActionName,
    string? GroupName,
    string? QueueName,
    string? CommandName,
    Dictionary<string, string>? Parameters,
    string? CommandMinimumRank = null,
    int CommandUserCooldown = 0,
    int CommandGlobalCooldown = 0,
    List<SaveTriggerRequest>? Triggers = null,
    RecipeNewQueueRequest? NewQueue = null);

public sealed record CreateFromRecipeResponse(ActionDetailDto Action, string Message, IReadOnlyList<string> Warnings);

public sealed record StarterPackFieldDto(
    string Key,
    string Label,
    string Type,
    string Value,
    string Placeholder,
    string HelperText,
    IReadOnlyList<string> Options);

public sealed record StarterPackItemDto(
    string Id,
    string Title,
    string Description,
    string ActionName,
    bool AlreadyAdded,
    IReadOnlyList<StarterPackFieldDto> Fields);

public sealed record StarterPackDto(string Id, string Title, string Description, IReadOnlyList<StarterPackItemDto> Items);

public sealed record CreateStarterPackItemRequest(string? ItemId, Dictionary<string, string>? Values);

public sealed record CreateStarterPackRequest(List<CreateStarterPackItemRequest>? Items);

/// <summary>Status is Created, NeedsChanges, NotCreated or Failed.</summary>
public sealed record StarterPackItemResultDto(string ItemId, string Status, string Message, IReadOnlyList<string> Warnings);

public sealed record CreateStarterPackResponse(IReadOnlyList<StarterPackItemResultDto> Items);

public sealed record RecipeQueueOptionDto(string Name, bool Enabled);

public sealed record RecipeCommandOptionDto(string Name, bool Enabled);

public sealed record RecipeWizardContextDto(
    IReadOnlyList<RecipeQueueOptionDto> Queues,
    IReadOnlyList<string> Groups,
    IReadOnlyList<RecipeCommandOptionDto> Commands,
    IReadOnlyList<string> CounterNames,
    IReadOnlyList<ActionRefOptionDto> PointTypes,
    IReadOnlyList<string> FishingCategories,
    bool FireworksWidgetPresent);

public sealed record RecipeChannelPointRewardDto(string Title, int Cost);

public sealed record RecipeFireworksTestRequest(int BurstCount = 1, int DelayMilliseconds = 100, string? Shell = null, string? Size = null);

public sealed record ActionExecutionSummaryDto(
    Guid Id,
    string QueueName,
    string State,
    string? ErrorMessage,
    DateTime EnqueuedAtUtc,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    double? TotalTimeMs = null);
