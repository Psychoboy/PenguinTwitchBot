namespace PenguinTwitchBot.Models.Api.V1;

public sealed record ViewerCommandDto(
    string Command,
    string Category,
    string Description,
    string Rank,
    int Cost,
    int UserCooldown,
    int GlobalCooldown,
    bool IsAlias);

public sealed record ViewerCommandsResponseDto(
    IReadOnlyList<ViewerCommandDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    IReadOnlyList<string> Categories,
    bool AliasesEnabled);
