using PenguinTwitchBot.Bot.Commands.Shoutout;

namespace PenguinTwitchBot.Models.Api.V1;

public sealed record AutoShoutoutDto(
    Guid Id,
    string Name,
    string? CustomMessage,
    bool AutoPlayClip,
    bool UseAi,
    string AdditionalPrompt,
    DateTime? LastShoutoutUtc);

public sealed record SaveAutoShoutoutRequest(
    string Name,
    string? CustomMessage,
    bool AutoPlayClip,
    bool UseAi,
    string? AdditionalPrompt);

public sealed record StreamTeamMemberDto(
    string UserId,
    string Login,
    string DisplayName,
    IReadOnlyList<string> TeamNames,
    bool IsConfigured);

public sealed record BulkAddAutoShoutoutsRequest(IReadOnlyList<string>? Names, bool AutoPlayClip, bool UseAi);

public sealed record BulkAddAutoShoutoutsResponse(IReadOnlyList<string> Added, IReadOnlyList<string> Skipped);

public sealed record ShoutoutSettingsStateDto(ShoutoutSettings Settings, IReadOnlyList<ClipTheme> BuiltInThemes);
