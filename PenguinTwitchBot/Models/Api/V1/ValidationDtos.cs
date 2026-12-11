namespace PenguinTwitchBot.Models.Api.V1;

public sealed record ValidationStatusIssueDto(
    string Key,
    string Severity,
    string EntityType,
    string EntityName,
    string Message,
    string? Suggestion,
    string? Link,
    string? RelatedActionName,
    bool Ignored);

public sealed record ValidationStatusResultDto(
    DateTime ValidationDateUtc,
    int ErrorCount,
    int WarningCount,
    int InfoCount,
    int IgnoredCount,
    IReadOnlyDictionary<string, int> Stats,
    IReadOnlyList<ValidationStatusIssueDto> Issues);

public sealed record ValidationStatusStateDto(bool IsRunning, ValidationStatusResultDto? Result);

public sealed record SetValidationIssueIgnoredRequest(string? Key, bool Ignored);
