using System.Text.Json;
using PenguinTwitchBot.Bot.Commands.TTS;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Extensions;

namespace PenguinTwitchBot.Services;

public sealed record GoogleVoiceCatalog(DateTime? RefreshedUtc, IReadOnlyList<RegisteredVoice> Voices);

public interface IGoogleVoiceCatalogService
{
    bool IsConfigured { get; }
    Task<GoogleVoiceCatalog> GetAsync();
    Task<GoogleVoiceCatalog> RefreshAsync();
}

public sealed class GoogleVoiceCatalogService(
    IWebHostEnvironment environment,
    IServiceScopeFactory scopeFactory,
    ITTSService ttsService,
    ILogger<GoogleVoiceCatalogService> logger) : IGoogleVoiceCatalogService
{
    private const string SettingName = "GoogleTtsVoiceCatalog";
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private GoogleVoiceCatalog? _cached;

    private sealed record StoredVoice(string Name, string? LanguageCode, BaseVoice.SexType Sex);
    private sealed record StoredCatalog(DateTime RefreshedUtc, List<StoredVoice> Voices);

    public bool IsConfigured => environment.HasGoogleCredentials();

    public async Task<GoogleVoiceCatalog> GetAsync()
    {
        if (_cached is not null) return _cached;

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await db.Settings.GetAsync(x => x.Name == SettingName)).FirstOrDefault();
        if (setting is null || string.IsNullOrWhiteSpace(setting.StringSetting))
        {
            return new GoogleVoiceCatalog(null, []);
        }

        StoredCatalog? stored;
        try
        {
            stored = JsonSerializer.Deserialize<StoredCatalog>(setting.StringSetting);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "The cached Google voice list could not be read; refresh it to rebuild the cache.");
            return new GoogleVoiceCatalog(null, []);
        }

        _cached = stored is null
            ? new GoogleVoiceCatalog(null, [])
            : new GoogleVoiceCatalog(
                DateTime.SpecifyKind(stored.RefreshedUtc, DateTimeKind.Utc),
                stored.Voices.Select(v => new RegisteredVoice
                {
                    Type = BaseVoice.VoiceType.Google,
                    Name = v.Name,
                    LanguageCode = v.LanguageCode,
                    Sex = v.Sex,
                }).ToList());
        return _cached;
    }

    public async Task<GoogleVoiceCatalog> RefreshAsync()
    {
        await _refreshLock.WaitAsync();
        try
        {
            var voices = (await ttsService.FetchGoogleVoicesAsync())
                .OrderBy(v => v.LanguageCode, StringComparer.OrdinalIgnoreCase)
                .ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var refreshedUtc = DateTime.UtcNow;
            var json = JsonSerializer.Serialize(new StoredCatalog(
                refreshedUtc,
                voices.Select(v => new StoredVoice(v.Name, v.LanguageCode, v.Sex)).ToList()));

            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var setting = (await db.Settings.GetAsync(x => x.Name == SettingName)).FirstOrDefault();
            if (setting is null)
            {
                await db.Settings.AddAsync(new Setting
                {
                    Name = SettingName,
                    DataType = Setting.DataTypeEnum.String,
                    StringSetting = json,
                });
            }
            else
            {
                setting.StringSetting = json;
                db.Settings.Update(setting);
            }

            await db.SaveChangesAsync();
            _cached = new GoogleVoiceCatalog(refreshedUtc, voices);
            return _cached;
        }
        finally
        {
            _refreshLock.Release();
        }
    }
}
