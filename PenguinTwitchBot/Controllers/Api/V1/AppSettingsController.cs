using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Services;
using Quartz;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record AppGeneralSettingsDto(
    string ApplicationTitle,
    string DefaultApplicationTitle,
    string WeatherDefaultLocation,
    string StarCitizenReferralUrl,
    string DefaultStarCitizenReferralUrl);

public sealed record SaveApplicationTitleRequest(string? ApplicationTitle);

public sealed record SaveWeatherLocationRequest(string? Location);

public sealed record SaveSupportLinksRequest(string? StarCitizenReferralUrl);

public sealed record AppRetentionDto(int ChatHistoryMonths, int IpLogMonths, int TtsMaxAgeHours, int ClipsMaxAgeDays);

public sealed record SaveAppRetentionRequest(int? ChatHistoryMonths, int? IpLogMonths, int? TtsMaxAgeHours, int? ClipsMaxAgeDays);

public sealed record FeatureServiceDto(
    string Key,
    string DisplayName,
    string? Description,
    bool IsCore,
    bool IsEnabled,
    bool IsRunning);

public sealed record SetFeatureEnabledRequest(bool? Enabled);

public sealed record ScheduledJobDto(
    string Name,
    string Label,
    string? Note,
    bool Enabled,
    string Cron,
    string DefaultCron,
    bool SupportsRunOnStartup,
    bool RunOnStartup);

public sealed record SaveScheduledJobRequest(string? Name, bool Enabled, string? Cron, bool RunOnStartup);

public sealed record SaveScheduledJobsRequest(IReadOnlyList<SaveScheduledJobRequest>? Jobs);

public sealed record EmoteRefreshResultDto(int Count);

[ApiController]
[Route("api/v1/admin/app-settings")]
[Produces("application/json")]
[Authorize(Roles = "Streamer")]
public sealed class AppSettingsController(
    IConfiguration configuration,
    ISettingsFileManager settingsFileManager,
    IChatHistoryRetentionSettingsService chatHistoryRetentionSettings,
    IIpLogRetentionSettingsService ipLogRetentionSettings,
    IScheduledJobSettingsService scheduledJobSettings,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    IEmoteService emoteService,
    ILogger<AppSettingsController> logger) : ControllerBase
{
    public const int MaxTitleLength = 100;
    public const int MaxLocationLength = IntegrationsController.MaxLocationLength;
    public const int MaxUrlLength = 2048;
    public const int DefaultChatHistoryMonths = 12;
    public const int DefaultIpLogMonths = 6;
    public const int DefaultTtsMaxAgeHours = 1;
    public const int DefaultClipsMaxAgeDays = 30;
    public const int MaxMonths = 120;
    public const int MaxTtsHours = 720;
    public const int MaxClipsDays = 3650;

    private const string TitleSetting = "ApplicationTitle";
    private const string WeatherLocationSetting = "Weather:DefaultLocation";
    private const string StarCitizenReferralSetting = "SupportLinks:StarCitizenReferral";

    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    [HttpGet("general")]
    [ProducesResponseType(typeof(AppGeneralSettingsDto), StatusCodes.Status200OK)]
    public ActionResult<AppGeneralSettingsDto> GetGeneral() => Ok(BuildGeneral());

    [HttpPut("general/title")]
    [ProducesResponseType(typeof(AppGeneralSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AppGeneralSettingsDto>> SaveTitle([FromBody] SaveApplicationTitleRequest? request)
    {
        if (request is null) return BadRequestProblem("A request body is required.");
        var title = request.ApplicationTitle?.Trim();
        if (string.IsNullOrEmpty(title)) title = AppBootstrapController.DefaultApplicationTitle;
        if (title.Length > MaxTitleLength) return BadRequestProblem($"Application title must be at most {MaxTitleLength} characters.");

        await WithWriteLock(() => settingsFileManager.AddOrUpdateMainAppSetting(TitleSetting, title));
        return Ok(BuildGeneral() with { ApplicationTitle = title });
    }

    [HttpPut("general/weather-location")]
    [ProducesResponseType(typeof(AppGeneralSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AppGeneralSettingsDto>> SaveWeatherLocation([FromBody] SaveWeatherLocationRequest? request)
    {
        if (request is null) return BadRequestProblem("A request body is required.");
        var location = request.Location?.Trim() ?? string.Empty;
        if (location.Length > MaxLocationLength) return BadRequestProblem($"Default location must be at most {MaxLocationLength} characters.");

        await WithWriteLock(async () =>
        {
            await settingsFileManager.AddOrUpdateAppSetting(WeatherLocationSetting, location);
            await settingsFileManager.AddOrUpdateMainAppSetting(WeatherLocationSetting, location);
        });
        return Ok(BuildGeneral() with { WeatherDefaultLocation = location });
    }

    [HttpPut("general/support-links")]
    [ProducesResponseType(typeof(AppGeneralSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AppGeneralSettingsDto>> SaveSupportLinks([FromBody] SaveSupportLinksRequest? request)
    {
        if (request is null) return BadRequestProblem("A request body is required.");
        var url = request.StarCitizenReferralUrl?.Trim();
        if (string.IsNullOrEmpty(url)) url = AppBootstrapController.DefaultStarCitizenReferralUrl;
        if (url.Length > MaxUrlLength || !IsHttpUrl(url)) return BadRequestProblem("Star Citizen referral URL must be a full http or https URL.");

        await WithWriteLock(() => settingsFileManager.AddOrUpdateMainAppSetting(StarCitizenReferralSetting, url));
        return Ok(BuildGeneral() with { StarCitizenReferralUrl = url });
    }

    [HttpGet("retention")]
    [ProducesResponseType(typeof(AppRetentionDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AppRetentionDto>> GetRetention() => Ok(await LoadRetentionAsync());

    [HttpPut("retention")]
    [ProducesResponseType(typeof(AppRetentionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AppRetentionDto>> SaveRetention([FromBody] SaveAppRetentionRequest? request)
    {
        if (request is null) return BadRequestProblem("A request body is required.");
        if (RangeError(request.ChatHistoryMonths, "Chat history months", MaxMonths) is { } e1) return BadRequestProblem(e1);
        if (RangeError(request.IpLogMonths, "IP log months", MaxMonths) is { } e2) return BadRequestProblem(e2);
        if (RangeError(request.TtsMaxAgeHours, "TTS max age hours", MaxTtsHours) is { } e3) return BadRequestProblem(e3);
        if (RangeError(request.ClipsMaxAgeDays, "Clips max age days", MaxClipsDays) is { } e4) return BadRequestProblem(e4);

        await WithWriteLock(async () =>
        {
            await chatHistoryRetentionSettings.SetChatHistoryMonthsToKeepAsync(request.ChatHistoryMonths!.Value);
            await ipLogRetentionSettings.SetIpLogMonthsToKeepAsync(request.IpLogMonths!.Value);
            await scheduledJobSettings.SetTtsCleanupMaxAgeHoursAsync(request.TtsMaxAgeHours!.Value);
            await scheduledJobSettings.SetClipsCleanupMaxAgeDaysAsync(request.ClipsMaxAgeDays!.Value);
        });
        return Ok(await LoadRetentionAsync());
    }

    [HttpGet("features")]
    [ProducesResponseType(typeof(IReadOnlyList<FeatureServiceDto>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<FeatureServiceDto>> GetFeatures() => Ok(MapFeatures());

    [HttpPut("features/{key}/enabled")]
    [ProducesResponseType(typeof(IReadOnlyList<FeatureServiceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IReadOnlyList<FeatureServiceDto>>> SetFeatureEnabled(string key, [FromBody] SetFeatureEnabledRequest? request, CancellationToken cancellationToken)
    {
        if (request?.Enabled is not { } enabled) return BadRequestProblem("enabled is required.");
        var feature = FindFeature(key);
        if (feature is null) return FeatureNotFound();
        if (feature.IsCore) return ConflictProblem($"{feature.DisplayName} is a core service and is always enabled.");
        if (feature.IsEnabled == enabled) return ConflictProblem($"{feature.DisplayName} is already {(enabled ? "enabled" : "disabled")}.");

        try
        {
            await featureRuntimeCoordinator.SetEnabledAsync(feature.Key, enabled, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return ConflictProblem(ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to update feature {FeatureKey}", feature.Key);
            return Problem(title: "Feature update failed", detail: $"Failed to update {feature.DisplayName}: {ex.Message}", statusCode: StatusCodes.Status500InternalServerError);
        }
        return Ok(MapFeatures());
    }

    [HttpPost("features/{key}/restart")]
    [ProducesResponseType(typeof(IReadOnlyList<FeatureServiceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IReadOnlyList<FeatureServiceDto>>> RestartFeature(string key, CancellationToken cancellationToken)
    {
        var feature = FindFeature(key);
        if (feature is null) return FeatureNotFound();
        if (!feature.IsEnabled) return ConflictProblem($"{feature.DisplayName} is disabled and cannot be restarted.");

        try
        {
            await featureRuntimeCoordinator.RestartAsync(feature.Key, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return ConflictProblem(ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to restart feature {FeatureKey}", feature.Key);
            return Problem(title: "Feature restart failed", detail: $"Failed to restart {feature.DisplayName}: {ex.Message}", statusCode: StatusCodes.Status500InternalServerError);
        }
        return Ok(MapFeatures());
    }

    [HttpGet("jobs")]
    [ProducesResponseType(typeof(IReadOnlyList<ScheduledJobDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ScheduledJobDto>>> GetJobs() => Ok(await LoadJobsAsync());

    [HttpPut("jobs")]
    [ProducesResponseType(typeof(IReadOnlyList<ScheduledJobDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<ScheduledJobDto>>> SaveJobs([FromBody] SaveScheduledJobsRequest? request)
    {
        if (request?.Jobs is not { } jobs) return BadRequestProblem("jobs is required.");

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var updates = new List<(ScheduledJobDefinition Definition, SaveScheduledJobRequest Request, string Cron)>();
        foreach (var job in jobs)
        {
            if (job is null) return BadRequestProblem("Job entries cannot be null.");
            var definition = ScheduledJobCatalog.Find(job.Name);
            if (definition is null) return BadRequestProblem($"Unknown scheduled job: {job.Name}");
            if (!seen.Add(definition.Name)) return BadRequestProblem($"Duplicate scheduled job: {definition.Label}");
            var cron = job.Cron?.Trim() ?? string.Empty;
            if (!IsValidCron(cron)) return BadRequestProblem($"Invalid cron for {definition.Label}: {cron}");
            updates.Add((definition, job, cron));
        }

        await WithWriteLock(async () =>
        {
            foreach (var (definition, job, cron) in updates)
            {
                await scheduledJobSettings.SetJobEnabledAsync(definition.Name, job.Enabled);
                await scheduledJobSettings.SetJobCronAsync(definition.Name, cron);
                if (definition.SupportsRunOnStartup)
                {
                    await scheduledJobSettings.SetRunOnStartupAsync(definition.Name, job.RunOnStartup);
                }
            }
        });
        return Ok(await LoadJobsAsync());
    }

    [HttpPost("emotes/refresh")]
    [ProducesResponseType(typeof(EmoteRefreshResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<EmoteRefreshResultDto>> RefreshEmotes()
    {
        try
        {
            var emotes = await emoteService.RefreshEmotesAsync();
            return Ok(new EmoteRefreshResultDto(emotes.Count));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Emote cache refresh failed");
            return Problem(title: "Emote refresh failed", detail: $"Emote cache refresh failed: {ex.Message}", statusCode: StatusCodes.Status502BadGateway);
        }
    }

    internal static bool IsValidCron(string? cron) =>
        !string.IsNullOrWhiteSpace(cron) && CronExpression.TryParse(cron, out _);

    private AppGeneralSettingsDto BuildGeneral()
    {
        var title = configuration[TitleSetting];
        var referral = configuration[StarCitizenReferralSetting];
        return new AppGeneralSettingsDto(
            string.IsNullOrWhiteSpace(title) ? AppBootstrapController.DefaultApplicationTitle : title,
            AppBootstrapController.DefaultApplicationTitle,
            configuration[WeatherLocationSetting] ?? string.Empty,
            string.IsNullOrWhiteSpace(referral) ? AppBootstrapController.DefaultStarCitizenReferralUrl : referral,
            AppBootstrapController.DefaultStarCitizenReferralUrl);
    }

    private async Task<AppRetentionDto> LoadRetentionAsync() => new(
        await chatHistoryRetentionSettings.GetChatHistoryMonthsToKeepAsync(DefaultChatHistoryMonths),
        await ipLogRetentionSettings.GetIpLogMonthsToKeepAsync(DefaultIpLogMonths),
        await scheduledJobSettings.GetTtsCleanupMaxAgeHoursAsync(DefaultTtsMaxAgeHours),
        await scheduledJobSettings.GetClipsCleanupMaxAgeDaysAsync(DefaultClipsMaxAgeDays));

    private async Task<IReadOnlyList<ScheduledJobDto>> LoadJobsAsync()
    {
        var result = new List<ScheduledJobDto>(ScheduledJobCatalog.Jobs.Count);
        foreach (var job in ScheduledJobCatalog.Jobs)
        {
            result.Add(new ScheduledJobDto(
                job.Name,
                job.Label,
                job.Note,
                await scheduledJobSettings.GetJobEnabledAsync(job.Name, true),
                await scheduledJobSettings.GetJobCronAsync(job.Name, job.DefaultCron),
                job.DefaultCron,
                job.SupportsRunOnStartup,
                job.SupportsRunOnStartup && await scheduledJobSettings.GetRunOnStartupAsync(job.Name, true)));
        }
        return result;
    }

    private RuntimeFeatureState? FindFeature(string key) =>
        featureRuntimeCoordinator.GetFeatures().FirstOrDefault(f => string.Equals(f.Key, key, StringComparison.OrdinalIgnoreCase));

    private List<FeatureServiceDto> MapFeatures() => featureRuntimeCoordinator.GetFeatures()
        .Select(f => new FeatureServiceDto(f.Key, f.DisplayName, f.Description, f.IsCore, f.IsEnabled, f.IsRunning))
        .ToList();

    private static string? RangeError(int? value, string label, int max) =>
        value is null ? $"{label} is required."
        : value < 0 || value > max ? $"{label} must be between 0 and {max}."
        : null;

    private static bool IsHttpUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static async Task WithWriteLock(Func<Task> action)
    {
        await WriteLock.WaitAsync();
        try
        {
            await action();
        }
        finally
        {
            WriteLock.Release();
        }
    }

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);

    private ObjectResult ConflictProblem(string detail) =>
        Problem(title: "Conflict", detail: detail, statusCode: StatusCodes.Status409Conflict);

    private ObjectResult FeatureNotFound() =>
        Problem(title: "Feature not found", detail: "That feature service does not exist.", statusCode: StatusCodes.Status404NotFound);
}
