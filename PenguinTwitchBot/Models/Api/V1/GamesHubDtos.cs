using System.Text.Json;

namespace PenguinTwitchBot.Models.Api.V1;

public sealed record GamePacingDto(
    string PacingMode,
    int GlobalMinigameGapSeconds,
    bool SuppressCooldownChatMessages,
    bool SuppressAutomatedPointAddChatMessages,
    int RemainingGapSeconds);

public sealed record UpdateGamePacingRequest(
    string PacingMode,
    int GlobalMinigameGapSeconds,
    bool SuppressCooldownChatMessages,
    bool SuppressAutomatedPointAddChatMessages);

public sealed record GameHubItemDto(
    string Id,
    string Title,
    string Kind,
    string Route,
    string DefaultCommandName,
    string CommandLabel,
    string FeatureKey,
    bool Enabled,
    bool HasFeature,
    string Description,
    string? HelpTopic,
    bool HasOutcomeAutomations);

public sealed record GamesHubResponseDto(
    GamePacingDto Pacing,
    bool DropGamesEnabled,
    IReadOnlyList<GameHubItemDto> Games);

public sealed record SetGameFeatureRequest(bool Enabled);

public sealed record RaffleDefaultItemDto(
    IReadOnlyList<string> RaffleNames,
    string PointGameName,
    bool HasExplicitPointTypeOverride,
    bool IsDynamic,
    bool IsOwnedByOtherSettingsSurface,
    Guid? PointTypeId);

public sealed record RafflePointTypeOptionDto(Guid Id, string Name);

public sealed record RaffleDefaultsResponseDto(
    IReadOnlyList<RafflePointTypeOptionDto> PointTypes,
    IReadOnlyList<RaffleDefaultItemDto> Entries);

public sealed record SaveRaffleDefaultRequest(Guid PointTypeId);

public sealed record ChatGameCommandDto(
    Guid Id,
    string CommandName,
    string CustomCommandName,
    string Cooldowns,
    bool Disabled,
    bool DisabledByFeature);

public sealed record ChatGameSettingFieldDto(
    string Key,
    string Label,
    string FieldType,
    string? HelperText,
    double? Min,
    double? Max,
    bool Required);

public sealed record ChatGameSettingSectionDto(
    string Title,
    string? Description,
    int Columns,
    IReadOnlyList<ChatGameSettingFieldDto> Fields);

public sealed record ChatGameExtraActionDto(
    int Index,
    string Label,
    string Color);

public sealed record ChatGameSettingsResponseDto(
    string Id,
    string Title,
    string Description,
    string DefaultCommandName,
    string FeatureKey,
    bool Enabled,
    bool HasFeature,
    string? HelpTopic,
    bool HasOutcomeAutomations,
    IReadOnlyList<ChatGameCommandDto> Commands,
    string? PointsGameName,
    IReadOnlyList<RafflePointTypeOptionDto> PointTypes,
    Guid? SelectedPointTypeId,
    IReadOnlyList<ChatGameSettingSectionDto> Sections,
    Dictionary<string, object?> Values,
    IReadOnlyList<ChatGameExtraActionDto> ExtraActions);

public sealed record SaveChatGameSettingsRequest(
    Dictionary<string, JsonElement> Values,
    Guid? PointTypeId);
