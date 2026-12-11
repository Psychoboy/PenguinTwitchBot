namespace PenguinTwitchBot.Models.Api.V1;

public sealed record YoutubeIntegrationDto(
    bool HasApiKey,
    string SongLookupUrl,
    string SongLookupJsonPath,
    bool SongLookupApiFallback,
    string DefaultSongLookupUrl);

public sealed record DiscordIntegrationDto(
    bool HasToken,
    string ServerId,
    string BroadcastChannelId,
    string PingRoleId,
    string MemberRoleId,
    bool Connected);

public sealed record WeatherIntegrationDto(bool HasApiKey, string DefaultLocation);

public sealed record OpenAiIntegrationDto(bool HasApiKey);

public sealed record IntegrationSettingsDto(
    YoutubeIntegrationDto Youtube,
    DiscordIntegrationDto Discord,
    WeatherIntegrationDto Weather,
    OpenAiIntegrationDto OpenAi);

/// <summary>For every secret, null keeps the stored value and an empty string clears it.</summary>
public sealed record SaveYoutubeIntegrationRequest(string? ApiKey, string? SongLookupUrl, string? SongLookupJsonPath, bool? SongLookupApiFallback);

public sealed record SaveDiscordIntegrationRequest(
    string? Token,
    string? ServerId,
    string? BroadcastChannelId,
    string? PingRoleId,
    string? MemberRoleId,
    bool RestartService);

public sealed record SaveWeatherIntegrationRequest(string? ApiKey, string? DefaultLocation);

public sealed record SaveOpenAiIntegrationRequest(string? ApiKey);

public sealed record SaveDiscordIntegrationResultDto(bool Restarted, IntegrationSettingsDto Settings);

/// <summary>A null key tests the stored value.</summary>
public sealed record IntegrationTestRequest(string? ApiKey, string? Location);

public sealed record IntegrationTestResultDto(bool Success, int StatusCode, string Summary, string? Details, string? ErrorMessage, long LatencyMs);

/// <summary>A null token uses the stored token, and the connected bot's cache when it is running.</summary>
public sealed record DiscordLookupRequest(string? Token, string? ServerId);

public sealed record DiscordOptionDto(string Id, string Name);

public sealed record DiscordLookupDto(
    IReadOnlyList<DiscordOptionDto> Guilds,
    IReadOnlyList<DiscordOptionDto> Channels,
    IReadOnlyList<DiscordOptionDto> Roles);
