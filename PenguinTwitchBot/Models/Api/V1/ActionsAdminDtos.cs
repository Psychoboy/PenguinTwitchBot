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

public sealed record ActionRefOptionDto(Guid Id, string Name, string? CanonicalName = null);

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
    IReadOnlyList<string> CounterNames);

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

public sealed record ExportActionsRequest(List<Guid> ActionIds);

public sealed record ExportActionsResponse(string Json);

public sealed record ImportActionsRequest(string Json);

public sealed record ImportActionsResponse(int ImportedCount);

public sealed record SubActionSchemaRequest(
    string SubActionType,
    Dictionary<string, JsonElement>? Values = null);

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
    bool Required);

public sealed record ActionRecipeDto(
    string Id,
    string Title,
    string Category,
    string Description,
    bool RequiresCommand,
    bool SupportsVariables,
    string? RecommendedQueueName,
    string? SuggestedGroupName,
    IReadOnlyList<ActionRecipeParameterDto> Parameters);

public sealed record CreateFromRecipeRequest(
    string ActionName,
    string? GroupName,
    string? QueueName,
    string? CommandName,
    Dictionary<string, string>? Parameters);

public sealed record ActionExecutionSummaryDto(
    Guid Id,
    string QueueName,
    string State,
    string? ErrorMessage,
    DateTime EnqueuedAtUtc,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    double? TotalTimeMs = null);
