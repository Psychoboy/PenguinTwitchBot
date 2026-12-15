using System.Text.Json;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Bot.Commands.Shoutout;

public sealed class ShoutoutSettingsService(
    IServiceScopeFactory scopeFactory,
    ILogger<ShoutoutSettingsService> logger) : IShoutoutSettingsService
{
    private const string SettingName = "ShoutoutSettings";

    private volatile ShoutoutSettings? _cached;

    public async Task<ShoutoutSettings> GetAsync()
    {
        if (_cached is { } cached) return cached;

        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await db.Settings.GetAsync(x => x.Name == SettingName)).FirstOrDefault();
        var loaded = Deserialize(setting?.StringSetting);
        _cached = loaded;
        return loaded;
    }

    public async Task SaveAsync(ShoutoutSettings settings)
    {
        var json = JsonSerializer.Serialize(settings);
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await db.Settings.GetAsync(x => x.Name == SettingName)).FirstOrDefault();
        if (setting == null)
        {
            await db.Settings.AddAsync(new Setting
            {
                Name = SettingName,
                DataType = Setting.DataTypeEnum.String,
                StringSetting = json
            });
        }
        else
        {
            setting.StringSetting = json;
            db.Settings.Update(setting);
        }

        await db.SaveChangesAsync();
        _cached = settings;
    }

    private ShoutoutSettings Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new ShoutoutSettings();

        try
        {
            var settings = JsonSerializer.Deserialize<ShoutoutSettings>(json);
            if (settings != null && settings.Validate() == null) return settings;
            logger.LogWarning("Stored shoutout settings are invalid, using defaults.");
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Stored shoutout settings could not be read, using defaults.");
        }

        return new ShoutoutSettings();
    }
}
