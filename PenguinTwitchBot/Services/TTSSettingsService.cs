using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Services;

public class TTSSettingsService(IServiceScopeFactory scopeFactory) : ITTSSettingsService
{
    private const string KokoroThreadsSettingName = "KokoroThreads";
    private const string PronunciationsSettingName = "TtsPronunciations";

    private volatile IReadOnlyList<TtsPronunciation>? _pronunciations;

    public async Task<int> GetKokoroThreadsAsync(int defaultValue = 2)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await db.Settings.GetAsync(x => x.Name == KokoroThreadsSettingName)).FirstOrDefault();
        if (setting == null)
        {
            return defaultValue;
        }

        return setting.IntSetting > 0 ? setting.IntSetting : defaultValue;
    }

    public async Task SetKokoroThreadsAsync(int value)
    {
        var clamped = Math.Clamp(value, 1, Environment.ProcessorCount);
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await db.Settings.GetAsync(x => x.Name == KokoroThreadsSettingName)).FirstOrDefault();
        if (setting == null)
        {
            var newSetting = new Setting
            {
                Name = KokoroThreadsSettingName,
                DataType = Setting.DataTypeEnum.Int,
                IntSetting = clamped
            };
            await db.Settings.AddAsync(newSetting);
        }
        else
        {
            setting.IntSetting = clamped;
            db.Settings.Update(setting);
        }

        await db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<TtsPronunciation>> GetPronunciationsAsync()
    {
        if (_pronunciations is { } cached)
        {
            return cached;
        }

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await db.Settings.GetAsync(x => x.Name == PronunciationsSettingName)).FirstOrDefault();
        var loaded = Deserialize(setting?.StringSetting);
        _pronunciations = loaded;
        return loaded;
    }

    public async Task SetPronunciationsAsync(IReadOnlyList<TtsPronunciation> pronunciations)
    {
        var json = JsonSerializer.Serialize(pronunciations);
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await db.Settings.GetAsync(x => x.Name == PronunciationsSettingName)).FirstOrDefault();
        if (setting == null)
        {
            await db.Settings.AddAsync(new Setting
            {
                Name = PronunciationsSettingName,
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
        _pronunciations = pronunciations.ToList();
    }

    private static List<TtsPronunciation> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<TtsPronunciation>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
