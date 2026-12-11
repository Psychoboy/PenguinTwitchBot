using System.Text.Json;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Bot.Analytics;

public sealed record UsageAnalyticsSettings(
    bool Commands = true,
    bool Emotes = true,
    bool Games = true,
    bool Actions = true,
    bool Fishing = true,
    bool PageViews = true,
    int RetentionDays = UsageAnalyticsSettings.DefaultRetentionDays)
{
    public const int DefaultRetentionDays = 365;
    public const int MaxRetentionDays = 3650;

    public bool IsEnabled(UsageArea area) => area switch
    {
        UsageArea.Commands => Commands,
        UsageArea.Emotes => Emotes,
        UsageArea.Games => Games,
        UsageArea.Actions => Actions,
        UsageArea.Fishing => Fishing,
        UsageArea.PageViews => PageViews,
        _ => false,
    };
}

public interface IUsageAnalyticsSettingsService
{
    UsageAnalyticsSettings Current { get; }
    Task<UsageAnalyticsSettings> LoadAsync();
    Task<UsageAnalyticsSettings> SaveAsync(UsageAnalyticsSettings settings);
}

public sealed class UsageAnalyticsSettingsService(IServiceScopeFactory scopeFactory, ILogger<UsageAnalyticsSettingsService> logger) : IUsageAnalyticsSettingsService
{
    private const string SettingName = "UsageAnalyticsSettings";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private volatile UsageAnalyticsSettings _current = new();

    public UsageAnalyticsSettings Current => _current;

    public async Task<UsageAnalyticsSettings> LoadAsync()
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await db.Settings.GetAsync(x => x.Name == SettingName)).FirstOrDefault();
        _current = Parse(setting?.StringSetting);
        return _current;
    }

    public async Task<UsageAnalyticsSettings> SaveAsync(UsageAnalyticsSettings settings)
    {
        var normalized = settings with { RetentionDays = Math.Clamp(settings.RetentionDays, 1, UsageAnalyticsSettings.MaxRetentionDays) };
        await _writeLock.WaitAsync();
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var setting = (await db.Settings.GetAsync(x => x.Name == SettingName)).FirstOrDefault();
            var json = JsonSerializer.Serialize(normalized, JsonOptions);
            if (setting == null)
            {
                await db.Settings.AddAsync(new Setting { Name = SettingName, DataType = Setting.DataTypeEnum.String, StringSetting = json });
            }
            else
            {
                setting.DataType = Setting.DataTypeEnum.String;
                setting.StringSetting = json;
                db.Settings.Update(setting);
            }
            await db.SaveChangesAsync();
            _current = normalized;
            return normalized;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private UsageAnalyticsSettings Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new UsageAnalyticsSettings();
        try
        {
            return JsonSerializer.Deserialize<UsageAnalyticsSettings>(json, JsonOptions) ?? new UsageAnalyticsSettings();
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Usage analytics settings were unreadable; using defaults");
            return new UsageAnalyticsSettings();
        }
    }
}
