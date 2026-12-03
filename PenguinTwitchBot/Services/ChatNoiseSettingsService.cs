using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Services;

public enum StreamChatPacingMode
{
    Quiet = 0,
    Normal = 1,
    Blitz = 2
}

public sealed record ChatNoiseSettingsSnapshot(
    bool SuppressCooldownChatMessages,
    bool SuppressAutomatedPointAddChatMessages,
    StreamChatPacingMode PacingMode,
    int GlobalMinigameGapSeconds,
    bool QuietModeBlocksAutoGames);

public interface IChatNoiseSettingsService
{
    event Action? SettingsChanged;

    Task<ChatNoiseSettingsSnapshot> GetSnapshotAsync();
    ChatNoiseSettingsSnapshot GetCachedSnapshot();

    Task<bool> GetSuppressCooldownChatMessagesAsync();
    Task SetSuppressCooldownChatMessagesAsync(bool value);

    Task<bool> GetSuppressAutomatedPointAddChatMessagesAsync();
    Task SetSuppressAutomatedPointAddChatMessagesAsync(bool value);

    Task<StreamChatPacingMode> GetPacingModeAsync();
    Task SetPacingModeAsync(StreamChatPacingMode mode);

    Task<int> GetGlobalMinigameGapSecondsAsync();
    Task SetGlobalMinigameGapSecondsAsync(int seconds);

    Task<bool> GetQuietModeBlocksAutoGamesAsync();
    Task SetQuietModeBlocksAutoGamesAsync(bool value);

    Task<string> GetFishingChatCommandNameAsync() => Task.FromResult("fish");
    Task SetFishingChatCommandNameAsync(string commandName) => Task.CompletedTask;
}

public class ChatNoiseSettingsService(IServiceScopeFactory scopeFactory) : IChatNoiseSettingsService
{
    private const string KeySuppressCooldown = "ChatNoise.SuppressCooldownChatMessages";
    private const string KeySuppressAutoPointAdd = "ChatNoise.SuppressAutomatedPointAddChatMessages";
    private const string KeyPacingMode = "ChatNoise.GamePacingMode";
    private const string KeyGlobalMinigameGapSeconds = "ChatNoise.GlobalMinigameGapSeconds";
    private const string KeyQuietBlocksAutoGames = "ChatNoise.QuietModeBlocksAutoGames";
    private const string KeyFishingChatCommandName = "ChatNoise.FishingChatCommandName";

    private const int DefaultGlobalGapSeconds = 480;
    private const int MaxSaveRetries = 5;

    private readonly SemaphoreSlim _loadLock = new(1, 1);
    private volatile ChatNoiseSettingsSnapshot? _cached;
    private volatile string? _cachedFishingCommandName;

    public event Action? SettingsChanged;

    public ChatNoiseSettingsSnapshot GetCachedSnapshot() =>
        _cached ?? new ChatNoiseSettingsSnapshot(
            SuppressCooldownChatMessages: false,
            SuppressAutomatedPointAddChatMessages: false,
            PacingMode: StreamChatPacingMode.Normal,
            GlobalMinigameGapSeconds: DefaultGlobalGapSeconds,
            QuietModeBlocksAutoGames: true);

    public async Task<ChatNoiseSettingsSnapshot> GetSnapshotAsync()
    {
        var cached = _cached;
        if (cached != null)
        {
            return cached;
        }

        await _loadLock.WaitAsync();
        try
        {
            if (_cached != null)
            {
                return _cached;
            }

            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var names = new[]
            {
                KeySuppressCooldown,
                KeySuppressAutoPointAdd,
                KeyPacingMode,
                KeyGlobalMinigameGapSeconds,
                KeyQuietBlocksAutoGames
            };

            var rows = (await db.Settings.GetAsync(x => names.Contains(x.Name)))
                .ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);

            var suppressCooldown = rows.TryGetValue(KeySuppressCooldown, out var sc) && sc.IntSetting != 0;
            var suppressAutoPointAdd = rows.TryGetValue(KeySuppressAutoPointAdd, out var sp) && sp.IntSetting != 0;
            var pacingMode = StreamChatPacingMode.Normal;
            if (rows.TryGetValue(KeyPacingMode, out var pm) &&
                !string.IsNullOrWhiteSpace(pm.StringSetting) &&
                Enum.TryParse<StreamChatPacingMode>(pm.StringSetting, ignoreCase: true, out var parsedMode))
            {
                pacingMode = parsedMode;
            }

            var gapSeconds = rows.TryGetValue(KeyGlobalMinigameGapSeconds, out var gap)
                ? Math.Clamp(gap.IntSetting, 0, 7200)
                : DefaultGlobalGapSeconds;

            var quietBlocks = !rows.TryGetValue(KeyQuietBlocksAutoGames, out var qb) || qb.IntSetting != 0;

            _cached = new ChatNoiseSettingsSnapshot(
                suppressCooldown,
                suppressAutoPointAdd,
                pacingMode,
                gapSeconds,
                quietBlocks);

            return _cached;
        }
        finally
        {
            _loadLock.Release();
        }
    }

    public async Task<bool> GetSuppressCooldownChatMessagesAsync() =>
        (await GetSnapshotAsync()).SuppressCooldownChatMessages;

    public async Task SetSuppressCooldownChatMessagesAsync(bool value)
    {
        await GetSnapshotAsync();
        await SetIntSettingAsync(KeySuppressCooldown, value ? 1 : 0);
        await UpdateCacheAsync(s => s with { SuppressCooldownChatMessages = value });
    }

    public async Task<bool> GetSuppressAutomatedPointAddChatMessagesAsync() =>
        (await GetSnapshotAsync()).SuppressAutomatedPointAddChatMessages;

    public async Task SetSuppressAutomatedPointAddChatMessagesAsync(bool value)
    {
        await GetSnapshotAsync();
        await SetIntSettingAsync(KeySuppressAutoPointAdd, value ? 1 : 0);
        await UpdateCacheAsync(s => s with { SuppressAutomatedPointAddChatMessages = value });
    }

    public async Task<StreamChatPacingMode> GetPacingModeAsync() =>
        (await GetSnapshotAsync()).PacingMode;

    public async Task SetPacingModeAsync(StreamChatPacingMode mode)
    {
        await GetSnapshotAsync();
        await SetStringSettingAsync(KeyPacingMode, mode.ToString());
        await UpdateCacheAsync(s => s with { PacingMode = mode });
    }

    public async Task<int> GetGlobalMinigameGapSecondsAsync() =>
        (await GetSnapshotAsync()).GlobalMinigameGapSeconds;

    public async Task SetGlobalMinigameGapSecondsAsync(int seconds)
    {
        var clamped = Math.Clamp(seconds, 0, 7200);
        await GetSnapshotAsync();
        await SetIntSettingAsync(KeyGlobalMinigameGapSeconds, clamped);
        await UpdateCacheAsync(s => s with { GlobalMinigameGapSeconds = clamped });
    }

    public async Task<bool> GetQuietModeBlocksAutoGamesAsync() =>
        (await GetSnapshotAsync()).QuietModeBlocksAutoGames;

    public async Task SetQuietModeBlocksAutoGamesAsync(bool value)
    {
        await GetSnapshotAsync();
        await SetIntSettingAsync(KeyQuietBlocksAutoGames, value ? 1 : 0);
        await UpdateCacheAsync(s => s with { QuietModeBlocksAutoGames = value });
    }

    public async Task<string> GetFishingChatCommandNameAsync()
    {
        var cached = _cachedFishingCommandName;
        if (!string.IsNullOrWhiteSpace(cached))
        {
            return cached;
        }

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await db.Settings.GetAsync(x => x.Name == KeyFishingChatCommandName)).FirstOrDefault();
        var normalized = NormalizeCommandName(setting?.StringSetting);
        _cachedFishingCommandName = normalized;
        return normalized;
    }

    public async Task SetFishingChatCommandNameAsync(string commandName)
    {
        var normalized = NormalizeCommandName(commandName);
        await SetStringSettingAsync(KeyFishingChatCommandName, normalized);
        _cachedFishingCommandName = normalized;
        SettingsChanged?.Invoke();
    }

    private static string NormalizeCommandName(string? raw)
    {
        var cleaned = (raw ?? string.Empty).Trim().TrimStart('!');
        return string.IsNullOrWhiteSpace(cleaned) ? "fish" : cleaned;
    }

    private async Task UpdateCacheAsync(Func<ChatNoiseSettingsSnapshot, ChatNoiseSettingsSnapshot> updater)
    {
        await _loadLock.WaitAsync();
        try
        {
            var current = _cached ?? GetCachedSnapshot();
            _cached = updater(current);
        }
        finally
        {
            _loadLock.Release();
        }

        SettingsChanged?.Invoke();
    }

    private async Task SetStringSettingAsync(string name, string value)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await db.Settings.GetAsync(x => x.Name == name)).FirstOrDefault();
        if (setting == null)
        {
            setting = new Setting
            {
                Name = name,
                DataType = Setting.DataTypeEnum.String,
                StringSetting = value
            };
            await db.Settings.AddAsync(setting);
        }
        else
        {
            setting.DataType = Setting.DataTypeEnum.String;
            setting.StringSetting = value;
            db.Settings.Update(setting);
        }

        await SaveChangesWithRetryAsync(db);
    }

    private async Task SetIntSettingAsync(string name, int value)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await db.Settings.GetAsync(x => x.Name == name)).FirstOrDefault();
        if (setting == null)
        {
            setting = new Setting
            {
                Name = name,
                DataType = Setting.DataTypeEnum.Int,
                IntSetting = value
            };
            await db.Settings.AddAsync(setting);
        }
        else
        {
            setting.DataType = Setting.DataTypeEnum.Int;
            setting.IntSetting = value;
            db.Settings.Update(setting);
        }

        await SaveChangesWithRetryAsync(db);
    }

    private static async Task SaveChangesWithRetryAsync(IUnitOfWork db)
    {
        for (var attempt = 1; attempt <= MaxSaveRetries; attempt++)
        {
            try
            {
                await db.SaveChangesAsync();
                return;
            }
            catch (Exception ex) when (attempt < MaxSaveRetries && IsTransientSqliteLock(ex))
            {
                await Task.Delay(attempt * 50);
            }
        }

        await db.SaveChangesAsync();
    }

    private static bool IsTransientSqliteLock(Exception ex)
    {
        for (var current = ex; current != null; current = current.InnerException)
        {
            if (current is SqliteException sqliteEx && (sqliteEx.SqliteErrorCode == 5 || sqliteEx.SqliteErrorCode == 6))
            {
                return true;
            }
        }

        return false;
    }
}
