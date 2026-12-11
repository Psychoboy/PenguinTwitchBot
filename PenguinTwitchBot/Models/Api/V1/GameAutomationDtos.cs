namespace PenguinTwitchBot.Models.Api.V1;

public sealed record LinkedAutomationActionDto(
    Guid Id,
    string Name,
    bool Enabled,
    bool TriggerEnabled);

public sealed record OutcomeVariableDto(
    string Name,
    string Description,
    string ExampleValue);

public sealed record GameOutcomeItemDto(
    string EventType,
    string DisplayName,
    string SuggestedMessage,
    bool DefaultAddPoints,
    bool DefaultAddMessage,
    string DefaultAmountExpression,
    bool SupportsPrizeFilter,
    IReadOnlyList<OutcomeVariableDto> Variables,
    IReadOnlyList<LinkedAutomationActionDto> LinkedActions);

public sealed record AutomationActionOptionDto(Guid Id, string Name, bool Enabled);

public sealed record GameAutomationsResponseDto(
    string DefaultCommandName,
    bool HasWinAndBullseyeWarning,
    IReadOnlyList<GameOutcomeItemDto> Outcomes,
    IReadOnlyList<AutomationActionOptionDto> AllActions,
    IReadOnlyList<string> PointTypes,
    IReadOnlyList<string> Operations,
    IReadOnlyList<string> PrizeLabels);

public sealed record PreviewAutomationAmountRequest(
    string DefaultCommandName,
    string EventType,
    string Operation,
    string PointTypeName,
    string AmountExpression);

public sealed record PreviewAutomationAmountResponse(
    bool Valid,
    string Message);

public sealed record CreateGameAutomationRequest(
    string DefaultCommandName,
    string GameTitle,
    string EventType,
    string? PrizeLabel,
    bool CreateNewAction,
    string? NewActionName,
    bool AddPointsSubAction,
    string? PointTypeName,
    string? Operation,
    string? TargetUser,
    string? AmountExpression,
    bool AddMessageSubAction,
    string? MessageTemplate,
    Guid? ExistingActionId);

public sealed record CreateGameAutomationResponse(
    Guid ActionId,
    string ActionName);
