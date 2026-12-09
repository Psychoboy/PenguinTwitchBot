namespace PenguinTwitchBot.Models.Api.V1;

public sealed record BootstrapUserDto(
    bool IsAuthenticated,
    string? UserId,
    string? Username,
    IReadOnlyList<string> Roles);

public sealed record AppBootstrapDto(
    string ApplicationTitle,
    bool StreamOnline,
    string TwitchServiceStatus,
    BootstrapUserDto User,
    IReadOnlyDictionary<string, bool> Features,
    ThemePreferenceDto ThemePreference);
