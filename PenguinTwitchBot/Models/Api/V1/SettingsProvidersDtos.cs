using System.Text.Json;

namespace PenguinTwitchBot.Models.Api.V1;

public sealed record SettingsProviderSummaryDto(
    string Id,
    string Group,
    string Title,
    string? Description,
    string FeatureKey,
    bool FeatureEnabled);

public sealed record SettingsProviderDto(
    string Id,
    string Group,
    string Title,
    string? Description,
    string FeatureKey,
    bool FeatureEnabled,
    string? PointsGameName,
    IReadOnlyList<RafflePointTypeOptionDto> PointTypes,
    Guid? SelectedPointTypeId,
    IReadOnlyList<ChatGameSettingSectionDto> Sections,
    Dictionary<string, object?> Values);

public sealed record SaveSettingsProviderRequest(
    Dictionary<string, JsonElement>? Values,
    Guid? PointTypeId);
