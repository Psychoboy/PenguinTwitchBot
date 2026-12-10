using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.TwitchServices;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record BotAuthStatusDto(
    string? BroadcasterName,
    string? BroadcasterUserId,
    bool StreamerConnected,
    string StreamerStatus,
    string? BotUsername,
    bool BotTokenValid,
    string? ClientId,
    bool HasClientSecret,
    bool HasExtensionSecret);

/// <summary>A null secret keeps the stored value; an empty extension secret clears it.</summary>
public sealed record SaveTwitchAppConfigRequest(
    string? BroadcasterName,
    string? BotUsername,
    string? ClientId,
    string? ClientSecret,
    string? ExtensionSecret);

public sealed record BotAuthActionResultDto(bool Success, string Message, BotAuthStatusDto Status);

[ApiController]
[Route("api/v1/admin/bot-auth")]
[Produces("application/json")]
[Authorize(Roles = "Streamer")]
public sealed partial class BotAuthController(
    IConfiguration configuration,
    ISettingsFileManager settingsFileManager,
    ITwitchService twitchService,
    ITwitchChatBot twitchChatBot,
    ILogger<BotAuthController> logger) : ControllerBase
{
    public const int MaxSecretLength = 500;
    public const int MaxClientIdLength = 100;
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    [GeneratedRegex("^[A-Za-z0-9_]{1,25}$")]
    private static partial Regex TwitchLoginRegex();

    [HttpGet]
    [ProducesResponseType(typeof(BotAuthStatusDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BotAuthStatusDto>> GetStatus() => Ok(await BuildStatus());

    [HttpPut("app-config")]
    [ProducesResponseType(typeof(BotAuthStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BotAuthStatusDto>> SaveAppConfig([FromBody] SaveTwitchAppConfigRequest? request)
    {
        if (request is null) return BadRequestProblem("A request body is required.");

        var broadcaster = request.BroadcasterName?.Trim() ?? string.Empty;
        var botName = request.BotUsername?.Trim() ?? string.Empty;
        var clientId = request.ClientId?.Trim() ?? string.Empty;
        var clientSecret = request.ClientSecret?.Trim();
        var extensionSecret = request.ExtensionSecret?.Trim();

        if (!TwitchLoginRegex().IsMatch(broadcaster))
        {
            return BadRequestProblem("Broadcaster channel name must be a Twitch username (letters, numbers, and underscores, up to 25 characters).");
        }
        if (!TwitchLoginRegex().IsMatch(botName))
        {
            return BadRequestProblem("Bot account username must be a Twitch username (letters, numbers, and underscores, up to 25 characters).");
        }
        if (clientId.Length == 0 || clientId.Length > MaxClientIdLength || clientId.Any(char.IsWhiteSpace))
        {
            return BadRequestProblem($"Client ID is required, cannot contain spaces, and must be at most {MaxClientIdLength} characters.");
        }
        if (clientSecret is not null && (clientSecret.Length == 0 || clientSecret.Length > MaxSecretLength))
        {
            return BadRequestProblem($"Client secret cannot be blank and must be at most {MaxSecretLength} characters.");
        }
        if (extensionSecret is { Length: > 0 } && ValidateExtensionSecret(extensionSecret) is { } extensionError)
        {
            return BadRequestProblem(extensionError);
        }

        var settings = new List<KeyValuePair<string, object?>>
        {
            new("broadcaster", broadcaster),
            new("botName", botName),
            new("twitchClientId", clientId),
        };
        if (clientSecret is not null) settings.Add(new("twitchClientSecret", clientSecret));
        if (extensionSecret is not null) settings.Add(new("TwitchExtension:Secret", extensionSecret));

        await WriteLock.WaitAsync();
        try
        {
            await settingsFileManager.AddOrUpdateAppSettings(settings);
        }
        finally
        {
            WriteLock.Release();
        }
        return Ok(await BuildStatus());
    }

    [HttpPost("streamer/validate")]
    [ProducesResponseType(typeof(BotAuthActionResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BotAuthActionResultDto>> ValidateStreamerToken()
    {
        bool valid;
        try
        {
            valid = await twitchService.ValidateAndRefreshToken();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Streamer token validation failed");
            valid = false;
        }
        var message = valid
            ? "Streamer token validated and active."
            : "Streamer token validation failed. Please sign in again.";
        return Ok(new BotAuthActionResultDto(valid, message, await BuildStatus()));
    }

    [HttpPost("bot/refresh")]
    [ProducesResponseType(typeof(BotAuthActionResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BotAuthActionResultDto>> RefreshBotToken()
    {
        bool refreshed;
        try
        {
            refreshed = await twitchChatBot.RefreshAccessToken();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Bot token refresh failed");
            refreshed = false;
        }
        var message = refreshed
            ? "Bot access token refreshed successfully."
            : "Failed to refresh the bot access token. Please sign in with your bot account.";
        return Ok(new BotAuthActionResultDto(refreshed, message, await BuildStatus()));
    }

    [HttpPost("bot/ping")]
    [ProducesResponseType(typeof(BotAuthActionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BotAuthActionResultDto>> SendTestPing()
    {
        if (!await IsBotConnected())
        {
            return Problem(title: "Bot not connected", detail: "The bot token is not active. Refresh it or sign in with the bot account first.", statusCode: StatusCodes.Status409Conflict);
        }

        var appTitle = configuration["ApplicationTitle"] ?? "Penguin Twitch Bot";
        var message = $"[Bot Test] {appTitle} is connected and active! Timestamp: {DateTime.UtcNow:HH:mm:ss} UTC";
        bool sent;
        string detail;
        try
        {
            var result = await twitchChatBot.SendMessage(message);
            sent = result?.IsSent == true;
            detail = sent
                ? "Test message sent to Twitch chat."
                : $"Test message was not sent: {result?.DropReason?.Message ?? "delivery was not confirmed by Twitch."}";
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Bot test ping failed");
            sent = false;
            detail = $"Error sending test message: {ex.Message}";
        }
        return Ok(new BotAuthActionResultDto(sent, detail, await BuildStatus()));
    }

    internal static string? ValidateExtensionSecret(string value)
    {
        if (value.Length > MaxSecretLength) return $"Extension secret must be at most {MaxSecretLength} characters.";
        try
        {
            return Convert.FromBase64String(value).Length < 16
                ? "Extension secret must decode to at least 16 bytes (128 bits)."
                : null;
        }
        catch (FormatException)
        {
            return "Extension secret must be a valid Base64 string.";
        }
    }

    private async Task<BotAuthStatusDto> BuildStatus()
    {
        var extensionSecret = configuration["TwitchExtension:Secret"]
            ?? configuration["Twitch:Extension:Secret"]
            ?? configuration["Twitch:ExtensionSecret"]
            ?? configuration["twitchExtensionSecret"];

        bool streamerUp;
        TwitchServiceStatus streamerStatus;
        string? broadcasterUserId = null;
        try
        {
            broadcasterUserId = await twitchService.GetBroadcasterUserId();
            streamerUp = twitchService.IsServiceUp();
            streamerStatus = twitchService.GetStatus();
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Failed to read streamer auth status");
            streamerUp = false;
            streamerStatus = TwitchServiceStatus.Unavailable;
        }

        return new BotAuthStatusDto(
            NullIfBlank(configuration["broadcaster"]),
            NullIfBlank(broadcasterUserId),
            streamerUp,
            streamerStatus.ToString(),
            NullIfBlank(configuration["botName"]),
            await IsBotConnected(),
            NullIfBlank(configuration["twitchClientId"]),
            !string.IsNullOrWhiteSpace(configuration["twitchClientSecret"]),
            !string.IsNullOrWhiteSpace(extensionSecret));
    }

    private async Task<bool> IsBotConnected()
    {
        try
        {
            return await twitchChatBot.IsConnected();
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Failed to read bot connection status");
            return false;
        }
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);
}
