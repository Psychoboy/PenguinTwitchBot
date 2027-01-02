using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using System.Text.Json;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public sealed class FishingOverlayDisplaySettings
    {
        public const string ModeAuto = "Auto";
        public const string ModeAlways = "Always";
        public const string ModeOnCast = "OnCast";
        public const string ModePeriodic = "Periodic";
        public const string ModeHidden = "Hidden";

        /// <summary>
        /// Controls when the Frenzy banner on /fishing.html is displayed:
        /// Auto (Always for short events &lt;= threshold, OnCast + Periodic for longer),
        /// OnCast (only while casting + start + final 2m),
        /// Periodic (pops in every N minutes + start + final 2m),
        /// Always, or Hidden (catch cards show a FRENZY badge whenever the banner is not visible).
        /// </summary>
        public string FrenzyBannerMode { get; set; } = ModeAuto;
        public int FrenzyReminderIntervalMinutes { get; set; } = 5;
        public int FrenzyReminderDurationSeconds { get; set; } = 12;

        /// <summary>
        /// Controls when /fishing-tournaments.html is visible during active tournaments:
        /// Always, Auto (Always for short events &lt;= threshold, OnCast + Periodic for longer),
        /// OnCast (pops in on catches/lead changes + final 2m + podium), or
        /// Periodic (pops in every N minutes + lead changes + final 2m + podium).
        /// </summary>
        public string TournamentOverlayMode { get; set; } = ModeAuto;
        public int TournamentReminderIntervalMinutes { get; set; } = 5;
        public int TournamentReminderDurationSeconds { get; set; } = 15;

        /// <summary>
        /// In Auto mode, events whose total duration is at or below this threshold (in minutes)
        /// stay Always Visible; longer events automatically switch to non-intrusive reminders.
        /// </summary>
        public int AutoAlwaysThresholdMinutes { get; set; } = 15;

        // Per-sound Fishing SFX configurations (enable/disable, audio file, dB volume)
        public DropGameSoundConfig? CastSound { get; set; }
        public DropGameSoundConfig? BiteSound { get; set; }
        public DropGameSoundConfig? CatchCommonSound { get; set; }
        public DropGameSoundConfig? CatchRareSound { get; set; }
        public DropGameSoundConfig? CatchLegendarySound { get; set; }
        public DropGameSoundConfig? AccidentSound { get; set; }
        public DropGameSoundConfig? FrenzySound { get; set; }

        /// <summary>
        /// Optional per-fish custom sound volume overrides in dB (-100 to 0), keyed by fish base filename (case-insensitive).
        /// </summary>
        public Dictionary<string, double> CustomFishSoundVolumesDb { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        public void EnsureSoundConfigsInitialized(FishingSettings? legacy)
        {
            var defaultDb = AudioDecibels.GainToDb(legacy?.SoundVolume ?? 0.8);
            CastSound ??= CreateSoundConfig(legacy?.CastSoundPath, FishingAudioResolver.DefaultCastSoundUrl, defaultDb);
            BiteSound ??= CreateSoundConfig(legacy?.BiteSoundPath, FishingAudioResolver.DefaultBiteSoundUrl, defaultDb);
            CatchCommonSound ??= CreateSoundConfig(legacy?.CatchCommonSoundPath, FishingAudioResolver.DefaultCatchCommonSoundUrl, defaultDb);
            CatchRareSound ??= CreateSoundConfig(legacy?.CatchRareSoundPath, FishingAudioResolver.DefaultCatchRareSoundUrl, defaultDb);
            CatchLegendarySound ??= CreateSoundConfig(legacy?.CatchLegendarySoundPath, FishingAudioResolver.DefaultCatchLegendarySoundUrl, defaultDb);
            AccidentSound ??= CreateSoundConfig(legacy?.AccidentSoundPath, FishingAudioResolver.DefaultAccidentSoundUrl, defaultDb);
            FrenzySound ??= CreateSoundConfig(legacy?.FrenzySoundPath, FishingAudioResolver.DefaultFrenzySoundUrl, defaultDb);
        }

        private static DropGameSoundConfig CreateSoundConfig(string? configuredPath, string defaultPath, double defaultDb)
        {
            var config = new DropGameSoundConfig
            {
                Enabled = true,
                AudioFile = string.IsNullOrWhiteSpace(configuredPath) ? defaultPath : configuredPath.Trim()
            };
            config.EffectiveVolumeDb = defaultDb;
            return config;
        }

        private static DropGameSoundConfig? CloneSound(DropGameSoundConfig? src) => src == null
            ? null
            : new DropGameSoundConfig
            {
                Enabled = src.Enabled,
                AudioFile = src.AudioFile,
                Volume = src.Volume,
                VolumeDb = src.VolumeDb
            };

        public void Normalize()
        {
            FrenzyBannerMode = FrenzyBannerMode is ModeAuto or ModeAlways or ModeOnCast or ModePeriodic or ModeHidden
                ? FrenzyBannerMode
                : ModeAuto;
            TournamentOverlayMode = TournamentOverlayMode is ModeAuto or ModeAlways or ModeOnCast or ModePeriodic
                ? TournamentOverlayMode
                : ModeAuto;
            FrenzyReminderIntervalMinutes = Math.Clamp(FrenzyReminderIntervalMinutes, 1, 60);
            FrenzyReminderDurationSeconds = Math.Clamp(FrenzyReminderDurationSeconds, 5, 60);
            TournamentReminderIntervalMinutes = Math.Clamp(TournamentReminderIntervalMinutes, 1, 60);
            TournamentReminderDurationSeconds = Math.Clamp(TournamentReminderDurationSeconds, 5, 60);
            AutoAlwaysThresholdMinutes = Math.Clamp(AutoAlwaysThresholdMinutes, 1, 120);

            var normalizedCustom = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            if (CustomFishSoundVolumesDb != null)
            {
                foreach (var (key, db) in CustomFishSoundVolumesDb)
                {
                    if (!string.IsNullOrWhiteSpace(key))
                    {
                        normalizedCustom[key.Trim()] = AudioDecibels.ClampDb(db);
                    }
                }
            }
            CustomFishSoundVolumesDb = normalizedCustom;
        }

        public FishingOverlayDisplaySettings Clone()
        {
            var copy = (FishingOverlayDisplaySettings)MemberwiseClone();
            copy.CastSound = CloneSound(CastSound);
            copy.BiteSound = CloneSound(BiteSound);
            copy.CatchCommonSound = CloneSound(CatchCommonSound);
            copy.CatchRareSound = CloneSound(CatchRareSound);
            copy.CatchLegendarySound = CloneSound(CatchLegendarySound);
            copy.AccidentSound = CloneSound(AccidentSound);
            copy.FrenzySound = CloneSound(FrenzySound);
            copy.CustomFishSoundVolumesDb = CustomFishSoundVolumesDb != null
                ? new Dictionary<string, double>(CustomFishSoundVolumesDb, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            return copy;
        }
    }

    public interface IFishingOverlayDisplaySettingsService
    {
        Task<FishingOverlayDisplaySettings> GetAsync();
        FishingOverlayDisplaySettings? GetCached();
        Task SaveAsync(FishingOverlayDisplaySettings settings);
    }

    public class FishingOverlayDisplaySettingsService(
        IGameSettingsService gameSettingsService,
        IWebSocketMessenger? webSocketMessenger = null) : IFishingOverlayDisplaySettingsService
    {
        private const string GameName = "Fishing";
        private const string SettingKey = "OverlayDisplayJson";
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        private readonly Lock _lock = new();
        // Without this, concurrent saves can publish an older document to the cache than the one persisted last.
        private readonly SemaphoreSlim _saveLock = new(1, 1);
        private FishingOverlayDisplaySettings? _cached;
        private long _generation;

        public FishingOverlayDisplaySettings? GetCached()
        {
            lock (_lock)
            {
                return _cached?.Clone();
            }
        }

        public async Task<FishingOverlayDisplaySettings> GetAsync()
        {
            long generation;
            lock (_lock)
            {
                if (_cached != null) return _cached.Clone();
                generation = _generation;
            }

            var raw = await gameSettingsService.GetStringSetting(GameName, SettingKey, string.Empty);
            FishingOverlayDisplaySettings parsed;
            if (string.IsNullOrWhiteSpace(raw))
            {
                parsed = new FishingOverlayDisplaySettings();
            }
            else
            {
                try
                {
                    parsed = JsonSerializer.Deserialize<FishingOverlayDisplaySettings>(raw, JsonOptions)
                        ?? new FishingOverlayDisplaySettings();
                }
                catch
                {
                    parsed = new FishingOverlayDisplaySettings();
                }
            }

            parsed.Normalize();
            lock (_lock)
            {
                if (_generation == generation)
                {
                    _cached = parsed;
                }
                return (_cached ?? parsed).Clone();
            }
        }

        public async Task SaveAsync(FishingOverlayDisplaySettings settings)
        {
            var copy = settings.Clone();
            copy.Normalize();
            var json = JsonSerializer.Serialize(copy, JsonOptions);
            await _saveLock.WaitAsync();
            try
            {
                await gameSettingsService.SaveSetting(GameName, SettingKey, json);
                lock (_lock)
                {
                    _generation++;
                    _cached = copy;
                }
            }
            finally
            {
                _saveLock.Release();
            }

            if (webSocketMessenger != null)
            {
                var payload = JsonSerializer.Serialize(new { fishingOverlayConfig = copy }, JsonOptions);
                await webSocketMessenger.AddToQueue(WsTopics.Fishing, payload);
            }
        }
    }
}
