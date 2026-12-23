using PenguinTwitchBot.Bot.Overlay.EmoteEffects;

namespace PenguinTwitchBot.Models.Api.V1;

public sealed record EmoteEffectInfoDto(string Kind, string DisplayName, string CommandName, bool SplosionChoice);

public sealed record EmoteEffectsStateDto(
    bool FeatureEnabled,
    bool HasWidget,
    string OverlayKey,
    string CurrentSeason,
    EmoteEffectsSettings Settings,
    IReadOnlyList<EmoteEffectInfoDto> Effects);

public sealed record EmoteEffectsTestRequest(string Effect, string? Emotes, string? Text);
