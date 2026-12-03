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
}

public class ChatNoiseSettingsService(IServiceScopeFactory scopeFactory) : IChatNoiseSettingsService
{
    private const string KeySuppressCooldown = "ChatNoise.SuppressCooldownChatMessages";
    private const string KeySuppressAutoPointAdd = "ChatNoise.SuppressAutomatedPointAddChatMessages";
    private const string KeyPacingMode = "ChatNoise.GamePacingMode";
    private const string KeyGlobalMinigameGapSeconds = "ChatNoise.GlobalMinigameGapSeconds";
    private const string KeyQuietBlocksAutoGames = "ChatNoise.QuietModeBlocksAutoGames";

    private const int DefaultGlobalGapSeconds = 480;
    private const int MaxSaveRetries = 5;

    private readonly SemaphoreSlim _loadLock = new(1, 1);
    private volatile ChatNoiseSettingsSnapshot? _cached;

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

    public Task SetSuppressCooldownChatMessagesAsync(bool value) =>
        PersistAndUpdateSnapshotAsync(
            KeySuppressCooldown,
            Setting.DataTypeEnum.Int,
            intValue: value ? 1 : 0,
            stringValue: null,
            s => s with { SuppressCooldownChatMessages = value });

    public async Task<bool> GetSuppressAutomatedPointAddChatMessagesAsync() =>
        (await GetSnapshotAsync()).SuppressAutomatedPointAddChatMessages;

    public Task SetSuppressAutomatedPointAddChatMessagesAsync(bool value) =>
        PersistAndUpdateSnapshotAsync(
            KeySuppressAutoPointAdd,
            Setting.DataTypeEnum.Int,
            intValue: value ? 1 : 0,
            stringValue: null,
            s => s with { SuppressAutomatedPointAddChatMessages = value });

    public async Task<StreamChatPacingMode> GetPacingModeAsync() =>
        (await GetSnapshotAsync()).PacingMode;

    public Task SetPacingModeAsync(StreamChatPacingMode mode) =>
        PersistAndUpdateSnapshotAsync(
            KeyPacingMode,
            Setting.DataTypeEnum.String,
            intValue: 0,
            stringValue: mode.ToString(),
            s => s with { PacingMode = mode });

    public async Task<int> GetGlobalMinigameGapSecondsAsync() =>
        (await GetSnapshotAsync()).GlobalMinigameGapSeconds;

    public Task SetGlobalMinigameGapSecondsAsync(int seconds)
    {
        var clamped = Math.Clamp(seconds, 0, 7200);
        return PersistAndUpdateSnapshotAsync(
            KeyGlobalMinigameGapSeconds,
            Setting.DataTypeEnum.Int,
            intValue: clamped,
            stringValue: null,
            s => s with { GlobalMinigameGapSeconds = clamped });
    }

    public async Task<bool> GetQuietModeBlocksAutoGamesAsync() =>
        (await GetSnapshotAsync()).QuietModeBlocksAutoGames;

    public Task SetQuietModeBlocksAutoGamesAsync(bool value) =>
        PersistAndUpdateSnapshotAsync(
            KeyQuietBlocksAutoGames,
            Setting.DataTypeEnum.Int,
            intValue: value ? 1 : 0,
            stringValue: null,
            s => s with { QuietModeBlocksAutoGames = value });

    private async Task PersistAndUpdateSnapshotAsync(
        string name,
        Setting.DataTypeEnum dataType,
        int intValue,
        string? stringValue,
        Func<ChatNoiseSettingsSnapshot, ChatNoiseSettingsSnapshot> updater)
    {
        await GetSnapshotAsync();
        await _loadLock.WaitAsync();
        try
        {
            await SetSettingAsync(name, dataType, intValue, stringValue);
            var current = _cached ?? GetCachedSnapshot();
            _cached = updater(current);
        }
        finally
        {
            _loadLock.Release();
        }

        SettingsChanged?.Invoke();
    }

    private async Task SetSettingAsync(string name, Setting.DataTypeEnum dataType, int intValue, string? stringValue)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await db.Settings.GetAsync(x => x.Name == name)).FirstOrDefault();
        if (setting == null)
        {
            setting = new Setting
            {
                Name = name,
                DataType = dataType,
                IntSetting = intValue,
                StringSetting = stringValue ?? string.Empty
            };
            await db.Settings.AddAsync(setting);
        }
        else
        {
            setting.DataType = dataType;
            if (dataType == Setting.DataTypeEnum.Int)
            {
                setting.IntSetting = intValue;
            }
            else
            {
                setting.StringSetting = stringValue ?? string.Empty;
            }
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
