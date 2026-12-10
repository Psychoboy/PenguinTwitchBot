using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Music;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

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

[ApiController]
[Route("api/v1/admin/integrations")]
[Produces("application/json")]
[Authorize(Roles = "Streamer")]
public sealed class IntegrationsController(
    IConfiguration configuration,
    ISettingsFileManager settingsFileManager,
    IDiscordService discordService,
    IDiscordLookupService discordLookup,
    IIntegrationTestService integrationTester,
    IFeatureRuntimeCoordinator featureRuntime,
    ILogger<IntegrationsController> logger) : ControllerBase
{
    public const int MaxSecretLength = 500;
    public const int MaxUrlLength = 1000;
    public const int MaxJsonPathLength = 200;
    public const int MaxLocationLength = 100;

    private const string YoutubeKeySetting = "youtubeApi";
    private const string DiscordTokenSetting = "Discord:discordToken";
    private const string DiscordServerSetting = "Discord:DiscordServerId";
    private const string DiscordBroadcastSetting = "Discord:BroadcastChannel";
    private const string DiscordPingRoleSetting = "Discord:PingRoleWhenLive";
    private const string DiscordMemberRoleSetting = "Discord:RoleIdToAssignMemberWhenLive";
    private const string WeatherKeySetting = "Weather:ApiKey";
    private const string WeatherLocationSetting = "Weather:DefaultLocation";
    private const string OpenAiKeySetting = "OpenAI:ApiKey";

    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    [HttpGet]
    [ProducesResponseType(typeof(IntegrationSettingsDto), StatusCodes.Status200OK)]
    public ActionResult<IntegrationSettingsDto> Get() => Ok(BuildSettings());

    [HttpPut("youtube")]
    [ProducesResponseType(typeof(IntegrationSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IntegrationSettingsDto>> SaveYoutube([FromBody] SaveYoutubeIntegrationRequest? request)
    {
        if (request?.SongLookupApiFallback is not { } fallback) return BadRequestProblem("songLookupApiFallback is required.");
        if (SecretError(request.ApiKey, "YouTube API key") is { } keyError) return BadRequestProblem(keyError);

        var lookupUrl = request.SongLookupUrl?.Trim() ?? string.Empty;
        if (lookupUrl.Length > MaxUrlLength || (lookupUrl.Length > 0 && !IsValidLookupUrl(lookupUrl)))
        {
            return BadRequestProblem("Lookup URL must be an http(s) URL containing {0}.");
        }
        var jsonPath = request.SongLookupJsonPath?.Trim() ?? string.Empty;
        if (jsonPath.Length > MaxJsonPathLength)
        {
            return BadRequestProblem($"Response JSON path must be at most {MaxJsonPathLength} characters.");
        }

        var settings = new List<KeyValuePair<string, object?>>
        {
            new(YtPlayer.SongLookupUrlSetting, lookupUrl),
            new(YtPlayer.SongLookupJsonPathSetting, jsonPath),
            new(YtPlayer.SongLookupApiFallbackSetting, fallback),
        };
        AddSecret(settings, YoutubeKeySetting, request.ApiKey);
        await SaveAsync(settings);
        return Ok(BuildSettings());
    }

    [HttpPut("discord")]
    [ProducesResponseType(typeof(SaveDiscordIntegrationResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SaveDiscordIntegrationResultDto>> SaveDiscord([FromBody] SaveDiscordIntegrationRequest? request)
    {
        if (request is null) return BadRequestProblem("A request body is required.");
        if (SecretError(request.Token, "Discord bot token") is { } tokenError) return BadRequestProblem(tokenError);

        var ids = new (string Label, string? Value)[]
        {
            ("Server", request.ServerId),
            ("Broadcast channel", request.BroadcastChannelId),
            ("Live ping role", request.PingRoleId),
            ("Live member role", request.MemberRoleId),
        };
        var parsed = new ulong[ids.Length];
        for (var i = 0; i < ids.Length; i++)
        {
            if (!TryParseDiscordId(ids[i].Value, out parsed[i]))
            {
                return BadRequestProblem($"{ids[i].Label} ID must be a Discord ID (digits only), or 0 for none.");
            }
        }

        var restarted = false;
        await WriteLock.WaitAsync();
        try
        {
            var newToken = request.Token?.Trim();
            var tokenChanged = newToken is not null && newToken != (configuration[DiscordTokenSetting] ?? string.Empty);

            var settings = new List<KeyValuePair<string, object?>>
            {
                new(DiscordServerSetting, parsed[0]),
                new(DiscordBroadcastSetting, parsed[1]),
                new(DiscordPingRoleSetting, parsed[2]),
                new(DiscordMemberRoleSetting, parsed[3]),
            };
            AddSecret(settings, DiscordTokenSetting, request.Token);
            await settingsFileManager.AddOrUpdateAppSettings(settings);

            if ((request.RestartService || tokenChanged) && featureRuntime.IsEnabled(FeatureKeys.DiscordService))
            {
                await discordService.RestartAsync(CancellationToken.None);
                restarted = true;
            }
        }
        finally
        {
            WriteLock.Release();
        }
        return Ok(new SaveDiscordIntegrationResultDto(restarted, BuildSettings()));
    }

    [HttpPost("discord/restart")]
    [ProducesResponseType(typeof(IntegrationSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IntegrationSettingsDto>> RestartDiscord()
    {
        if (!featureRuntime.IsEnabled(FeatureKeys.DiscordService))
        {
            return Problem(title: "Discord disabled", detail: "The Discord feature is turned off.", statusCode: StatusCodes.Status409Conflict);
        }
        await discordService.RestartAsync(CancellationToken.None);
        return Ok(BuildSettings());
    }

    [HttpPost("discord/lookup")]
    [ProducesResponseType(typeof(DiscordLookupDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<DiscordLookupDto>> LookupDiscord([FromBody] DiscordLookupRequest? request)
    {
        var candidate = request?.Token?.Trim();
        var token = string.IsNullOrEmpty(candidate) ? configuration[DiscordTokenSetting]?.Trim() : candidate;
        if (string.IsNullOrEmpty(token)) return BadRequestProblem("A Discord bot token is required.");
        if (token.Length > MaxSecretLength) return BadRequestProblem($"Discord bot token must be at most {MaxSecretLength} characters.");

        var serverId = request?.ServerId?.Trim();
        if (!TryParseDiscordId(serverId, out var guildId)) return BadRequestProblem("Server ID must be a Discord ID (digits only).");

        var useCache = string.IsNullOrEmpty(candidate) && IsDiscordConnected();
        try
        {
            if (useCache)
            {
                var guilds = discordService.GetCachedGuilds().Select(g => new DiscordOptionDto(g.Id.ToString(), g.Name)).ToList();
                if (guildId == 0) return Ok(new DiscordLookupDto(guilds, [], []));
                return Ok(new DiscordLookupDto(
                    guilds,
                    discordService.GetCachedTextChannels(guildId).Select(c => new DiscordOptionDto(c.Id.ToString(), c.Name)).ToList(),
                    discordService.GetCachedRoles(guildId).Select(r => new DiscordOptionDto(r.Id.ToString(), r.Name)).ToList()));
            }

            var apiGuilds = (await discordLookup.GetGuildsAsync(token)).Select(g => new DiscordOptionDto(g.Id, g.Name)).ToList();
            var normalizedServerId = guildId.ToString();
            if (guildId == 0 || apiGuilds.All(g => g.Id != normalizedServerId)) return Ok(new DiscordLookupDto(apiGuilds, [], []));

            var channelsTask = discordLookup.GetTextChannelsAsync(token, normalizedServerId);
            var rolesTask = discordLookup.GetRolesAsync(token, normalizedServerId);
            await Task.WhenAll(channelsTask, rolesTask);
            return Ok(new DiscordLookupDto(
                apiGuilds,
                channelsTask.Result.Select(c => new DiscordOptionDto(c.Id, c.Name)).ToList(),
                rolesTask.Result.Select(r => new DiscordOptionDto(r.Id, r.Name)).ToList()));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            logger.LogWarning(ex, "Discord lookup failed");
            return Problem(title: "Discord lookup failed", detail: $"Failed to fetch Discord data: {ex.Message}", statusCode: StatusCodes.Status502BadGateway);
        }
    }

    [HttpPut("weather")]
    [ProducesResponseType(typeof(IntegrationSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IntegrationSettingsDto>> SaveWeather([FromBody] SaveWeatherIntegrationRequest? request)
    {
        if (request is null) return BadRequestProblem("A request body is required.");
        if (SecretError(request.ApiKey, "WeatherAPI key") is { } keyError) return BadRequestProblem(keyError);
        var location = request.DefaultLocation?.Trim() ?? string.Empty;
        if (location.Length > MaxLocationLength) return BadRequestProblem($"Default location must be at most {MaxLocationLength} characters.");

        var settings = new List<KeyValuePair<string, object?>> { new(WeatherLocationSetting, location) };
        AddSecret(settings, WeatherKeySetting, request.ApiKey);
        await SaveAsync(settings);
        return Ok(BuildSettings());
    }

    [HttpPut("openai")]
    [ProducesResponseType(typeof(IntegrationSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IntegrationSettingsDto>> SaveOpenAi([FromBody] SaveOpenAiIntegrationRequest? request)
    {
        if (request is null) return BadRequestProblem("A request body is required.");
        if (SecretError(request.ApiKey, "OpenAI API key") is { } keyError) return BadRequestProblem(keyError);

        var settings = new List<KeyValuePair<string, object?>>();
        AddSecret(settings, OpenAiKeySetting, request.ApiKey);
        if (settings.Count > 0) await SaveAsync(settings);
        return Ok(BuildSettings());
    }

    [HttpPost("test/{provider}")]
    [ProducesResponseType(typeof(IntegrationTestResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IntegrationTestResultDto>> Test(string provider, [FromBody] IntegrationTestRequest? request)
    {
        var storedKeySetting = provider switch
        {
            "youtube" => YoutubeKeySetting,
            "discord" => DiscordTokenSetting,
            "weather" => WeatherKeySetting,
            "openai" => OpenAiKeySetting,
            _ => null,
        };
        if (storedKeySetting is null)
        {
            return Problem(title: "Unknown integration", detail: $"There is no '{provider}' integration.", statusCode: StatusCodes.Status404NotFound);
        }

        var candidate = request?.ApiKey?.Trim();
        var key = string.IsNullOrEmpty(candidate) ? configuration[storedKeySetting]?.Trim() : candidate;
        if (string.IsNullOrEmpty(key)) return BadRequestProblem("Enter a key or token to test.");
        if (key.Length > MaxSecretLength) return BadRequestProblem($"Keys must be at most {MaxSecretLength} characters.");

        var result = provider switch
        {
            "youtube" => await integrationTester.TestYoutubeAsync(key),
            "discord" => await integrationTester.TestDiscordAsync(key),
            "weather" => await integrationTester.TestWeatherAsync(key, LimitLocation(request?.Location) ?? configuration[WeatherLocationSetting]),
            _ => await integrationTester.TestOpenAiAsync(key),
        };
        return Ok(new IntegrationTestResultDto(result.Success, result.StatusCode, result.Summary, result.Details, result.ErrorMessage, result.LatencyMs));
    }

    internal static bool IsValidLookupUrl(string url) =>
        url.Contains("{0}", StringComparison.Ordinal)
        && Uri.TryCreate(url.Replace("{0}", "test"), UriKind.Absolute, out var parsed)
        && (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps);

    internal static bool TryParseDiscordId(string? value, out ulong id)
    {
        id = 0;
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) || (trimmed.All(char.IsAsciiDigit) && ulong.TryParse(trimmed, out id));
    }

    private IntegrationSettingsDto BuildSettings() => new(
        new YoutubeIntegrationDto(
            HasValue(YoutubeKeySetting),
            configuration[YtPlayer.SongLookupUrlSetting] ?? string.Empty,
            configuration[YtPlayer.SongLookupJsonPathSetting] ?? string.Empty,
            configuration.GetValue(YtPlayer.SongLookupApiFallbackSetting, false),
            YtPlayer.DefaultSongLookupUrl),
        new DiscordIntegrationDto(
            HasValue(DiscordTokenSetting),
            IdOrZero(DiscordServerSetting),
            IdOrZero(DiscordBroadcastSetting),
            IdOrZero(DiscordPingRoleSetting),
            IdOrZero(DiscordMemberRoleSetting),
            HasValue(DiscordTokenSetting) && IsDiscordConnected()),
        new WeatherIntegrationDto(HasValue(WeatherKeySetting), configuration[WeatherLocationSetting] ?? string.Empty),
        new OpenAiIntegrationDto(HasValue(OpenAiKeySetting)));

    private bool IsDiscordConnected()
    {
        try
        {
            return discordService.ServiceStatus() == Discord.ConnectionState.Connected;
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Failed to read Discord status");
            return false;
        }
    }

    private bool HasValue(string key) => !string.IsNullOrWhiteSpace(configuration[key]);

    private string IdOrZero(string key) => TryParseDiscordId(configuration[key], out var id) ? id.ToString() : "0";

    private static string? LimitLocation(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        return trimmed.Length > MaxLocationLength ? trimmed[..MaxLocationLength] : trimmed;
    }

    private static string? SecretError(string? value, string label) =>
        value is not null && value.Trim().Length > MaxSecretLength ? $"{label} must be at most {MaxSecretLength} characters." : null;

    private static void AddSecret(List<KeyValuePair<string, object?>> settings, string key, string? value)
    {
        if (value is not null) settings.Add(new(key, value.Trim()));
    }

    private async Task SaveAsync(IEnumerable<KeyValuePair<string, object?>> settings)
    {
        await WriteLock.WaitAsync();
        try
        {
            await settingsFileManager.AddOrUpdateAppSettings(settings);
        }
        finally
        {
            WriteLock.Release();
        }
    }

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);
}
