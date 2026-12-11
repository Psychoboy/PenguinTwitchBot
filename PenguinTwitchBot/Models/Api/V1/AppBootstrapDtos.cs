namespace PenguinTwitchBot.Models.Api.V1;

public sealed record BootstrapUserDto(
    bool IsAuthenticated,
    string? UserId,
    string? Username,
    string? AvatarUrl,
    IReadOnlyList<string> Roles);

public sealed record SupportLinksDto(
    string GitHubUrl,
    string StarCitizenReferralUrl);

public sealed record AppBootstrapDto(
    string ApplicationTitle,
    bool StreamOnline,
    string TwitchServiceStatus,
    bool SessionRevoked,
    string CurrentVersion,
    string FrontendBuildId,
    bool UpgradeAvailable,
    SupportLinksDto SupportLinks,
    BootstrapUserDto User,
    IReadOnlyDictionary<string, bool> Features,
    ThemePreferenceDto ThemePreference);
