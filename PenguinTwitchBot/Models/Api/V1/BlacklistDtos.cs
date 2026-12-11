namespace PenguinTwitchBot.Models.Api.V1;

public sealed record WordFilterDto(
    Guid Id,
    string Phrase,
    bool IsRegex,
    bool PermaBan,
    int TimeOutLength,
    string BanReason,
    bool IsSilent,
    string Message,
    bool ExcludeRegulars,
    bool ExcludeSubscribers,
    bool ExcludeVips);

public sealed record SaveWordFilterRequest(
    string Phrase,
    bool IsRegex,
    bool PermaBan,
    int TimeOutLength,
    string BanReason,
    bool IsSilent,
    string? Message,
    bool ExcludeRegulars,
    bool ExcludeSubscribers,
    bool ExcludeVips);

public sealed record WordFilterTestPattern(string Phrase, bool IsRegex);

public sealed record TestWordFilterRequest(string Message, WordFilterTestPattern? Pattern);

public sealed record TestWordFilterResponse(bool Matched, IReadOnlyList<WordFilterDto> Matches, string? Error);
