using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    /// <summary>
    /// Resolves fishing overlay audio URLs with zero browser HEAD probing.
    /// Priority for catches: per-fish custom audio in /fishes/ > global FishingSettings override > bundled /audio/fishing/*.mp3.
    /// </summary>
    public class FishingAudioResolver : IFishingAudioResolver
    {
        public const string DefaultCastSoundUrl = "/media/fishing_cast.mp3";
        public const string DefaultBiteSoundUrl = "/media/fishing_bite.mp3";
        public const string DefaultCatchCommonSoundUrl = "/media/fishing_catch_common.mp3";
        public const string DefaultCatchRareSoundUrl = "/media/fishing_catch_rare.mp3";
        public const string DefaultCatchLegendarySoundUrl = "/media/fishing_catch_legendary.mp3";
        public const string DefaultAccidentSoundUrl = "/media/fishing_accident.mp3";
        public const string DefaultFrenzySoundUrl = "/media/fishing_frenzy.mp3";

        private static readonly string[] SupportedAudioExtensions = [".mp3", ".wav", ".ogg", ".webm"];
        private static readonly string[] ImageSizeSuffixes = ["_thumbnail", "_small", "_medium", "_large"];

        private readonly string _fishesDirectory;
        private readonly IFishingOverlayDisplaySettingsService? _overlayDisplaySettingsService;
        private readonly ConcurrentDictionary<string, string?> _customAudioCache = new(StringComparer.OrdinalIgnoreCase);

        public FishingAudioResolver(
            IWebHostEnvironment env,
            IFishingOverlayDisplaySettingsService? overlayDisplaySettingsService = null)
            : this(Path.Combine(env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"), "fishes"), overlayDisplaySettingsService)
        {
        }

        internal FishingAudioResolver(string fishesDirectory, IFishingOverlayDisplaySettingsService? overlayDisplaySettingsService = null)
        {
            _fishesDirectory = fishesDirectory;
            _overlayDisplaySettingsService = overlayDisplaySettingsService;
        }

        public ResolvedFishingAudioUrls ResolveForCatch(FishingSettings? settings, FishRarity rarity, string? fishImageFileName) =>
            ResolveForCatch(settings, rarity, fishImageFileName, null);

        public ResolvedFishingAudioUrls ResolveForCatch(FishingSettings? settings, FishRarity rarity, string? fishImageFileName, string? fishName)
        {
            var soundEnabled = settings?.SoundEnabled ?? true;
            var soundVolume = Math.Clamp(settings?.SoundVolume ?? 0.8, 0.0, 1.0);
            var overlay = _overlayDisplaySettingsService?.GetCached();

            var (castUrl, castVol) = ResolveConfiguredSound(overlay?.CastSound, settings?.CastSoundPath, DefaultCastSoundUrl, soundVolume);
            var (biteUrl, biteVol) = ResolveConfiguredSound(overlay?.BiteSound, settings?.BiteSoundPath, DefaultBiteSoundUrl, soundVolume);
            var (accidentUrl, accidentVol) = ResolveConfiguredSound(overlay?.AccidentSound, settings?.AccidentSoundPath, DefaultAccidentSoundUrl, soundVolume);
            var (frenzyUrl, frenzyVol) = ResolveConfiguredSound(overlay?.FrenzySound, settings?.FrenzySoundPath, DefaultFrenzySoundUrl, soundVolume);

            var sanitizedFishName = SanitizeFishName(fishName);
            var customFishAudio = FindCustomFishAudioUrl(fishImageFileName) ?? FindCustomFishAudioUrlByStem(sanitizedFishName);
            string catchUrl;
            double catchVol;
            if (!string.IsNullOrWhiteSpace(customFishAudio))
            {
                catchUrl = customFishAudio;
                var customVolumeKey = ExtractBaseFileName(Uri.UnescapeDataString(customFishAudio));
                var imageBaseName = string.IsNullOrWhiteSpace(fishImageFileName) ? string.Empty : ExtractBaseFileName(fishImageFileName);
                var nameBaseName = string.IsNullOrWhiteSpace(sanitizedFishName) ? string.Empty : sanitizedFishName;
                if (overlay?.CustomFishSoundVolumesDb != null &&
                    ((!string.IsNullOrWhiteSpace(customVolumeKey) && overlay.CustomFishSoundVolumesDb.TryGetValue(customVolumeKey, out var customDb)) ||
                     (!string.IsNullOrWhiteSpace(imageBaseName) && overlay.CustomFishSoundVolumesDb.TryGetValue(imageBaseName, out customDb)) ||
                     (!string.IsNullOrWhiteSpace(nameBaseName) && overlay.CustomFishSoundVolumesDb.TryGetValue(nameBaseName, out customDb))))
                {
                    catchVol = AudioDecibels.DbToGain(customDb);
                }
                else
                {
                    catchVol = soundVolume;
                }
            }
            else
            {
                (catchUrl, catchVol) = rarity switch
                {
                    FishRarity.Legendary or FishRarity.Mythical =>
                        ResolveConfiguredSound(overlay?.CatchLegendarySound, settings?.CatchLegendarySoundPath, DefaultCatchLegendarySoundUrl, soundVolume),
                    FishRarity.Rare or FishRarity.Epic =>
                        ResolveConfiguredSound(overlay?.CatchRareSound, settings?.CatchRareSoundPath, DefaultCatchRareSoundUrl, soundVolume),
                    _ =>
                        ResolveConfiguredSound(overlay?.CatchCommonSound, settings?.CatchCommonSoundPath, DefaultCatchCommonSoundUrl, soundVolume)
                };
            }

            return new ResolvedFishingAudioUrls(
                soundEnabled,
                soundVolume,
                castUrl,
                biteUrl,
                catchUrl,
                accidentUrl,
                frenzyUrl,
                castVol,
                biteVol,
                catchVol,
                accidentVol,
                frenzyVol);
        }

        public string ResolveFrenzySoundUrl(FishingSettings? settings)
        {
            var overlay = _overlayDisplaySettingsService?.GetCached();
            if (overlay?.FrenzySound != null)
            {
                if (!overlay.FrenzySound.Enabled || string.IsNullOrWhiteSpace(overlay.FrenzySound.AudioFile))
                {
                    return string.Empty;
                }

                return NormalizeSoundPath(overlay.FrenzySound.AudioFile, string.Empty);
            }

            return NormalizeSoundPath(settings?.FrenzySoundPath, DefaultFrenzySoundUrl);
        }

        public (bool Enabled, string Url, double Volume) ResolveFrenzyAudio(FishingSettings? settings)
        {
            var masterEnabled = settings?.SoundEnabled ?? true;
            var fallbackVolume = Math.Clamp(settings?.SoundVolume ?? 0.8, 0.0, 1.0);
            if (!masterEnabled)
            {
                return (false, string.Empty, 0.0);
            }

            var overlay = _overlayDisplaySettingsService?.GetCached();
            if (overlay?.FrenzySound != null)
            {
                if (!overlay.FrenzySound.Enabled || string.IsNullOrWhiteSpace(overlay.FrenzySound.AudioFile))
                {
                    return (false, string.Empty, 0.0);
                }

                var gain = AudioDecibels.DbToGain(overlay.FrenzySound.EffectiveVolumeDb);
                return (gain > 0, NormalizeSoundPath(overlay.FrenzySound.AudioFile, string.Empty), gain);
            }

            return (true, NormalizeSoundPath(settings?.FrenzySoundPath, DefaultFrenzySoundUrl), fallbackVolume);
        }

        private static (string Url, double Volume) ResolveConfiguredSound(
            DropGameSoundConfig? config,
            string? legacyPath,
            string defaultUrl,
            double fallbackVolume)
        {
            if (config != null)
            {
                if (!config.Enabled || string.IsNullOrWhiteSpace(config.AudioFile))
                {
                    return (string.Empty, 0.0);
                }

                return (
                    NormalizeSoundPath(config.AudioFile, string.Empty),
                    AudioDecibels.DbToGain(config.EffectiveVolumeDb));
            }

            return (NormalizeSoundPath(legacyPath, defaultUrl), fallbackVolume);
        }

        public string? FindCustomFishAudioUrl(string? fishImageFileName)
        {
            if (string.IsNullOrWhiteSpace(fishImageFileName))
            {
                return null;
            }

            var baseName = ExtractBaseFileName(fishImageFileName);
            if (string.IsNullOrWhiteSpace(baseName))
            {
                return null;
            }

            return _customAudioCache.GetOrAdd(baseName, LookupOnDisk);
        }

        public string? FindCustomFishAudioUrlByStem(string? stem)
        {
            if (string.IsNullOrWhiteSpace(stem))
            {
                return null;
            }

            return _customAudioCache.GetOrAdd(stem.Trim(), LookupOnDisk);
        }

        public void InvalidateCache() => _customAudioCache.Clear();

        internal static HashSet<string> GetCandidateStems(string baseName)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                baseName,
                baseName.Replace(' ', '_'),
                baseName.Replace('_', ' ')
            };
        }

        private string? LookupOnDisk(string baseName)
        {
            if (!Directory.Exists(_fishesDirectory))
            {
                return null;
            }

            var candidateNames = GetCandidateStems(baseName);

            // Fast path: exact filename match
            foreach (var name in candidateNames)
            {
                foreach (var ext in SupportedAudioExtensions)
                {
                    var candidate = Path.Combine(_fishesDirectory, name + ext);
                    if (File.Exists(candidate))
                    {
                        return "/fishes/" + Uri.EscapeDataString(name + ext);
                    }
                }
            }

            // Case-insensitive fallback for Linux filesystems
            foreach (var filePath in Directory.EnumerateFiles(_fishesDirectory))
            {
                var ext = Path.GetExtension(filePath);
                if (!SupportedAudioExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                var fileStem = Path.GetFileNameWithoutExtension(filePath);
                if (candidateNames.Contains(fileStem))
                {
                    return "/fishes/" + Uri.EscapeDataString(Path.GetFileName(filePath));
                }
            }

            return null;
        }

        internal static string? SanitizeFishName(string? fishName)
        {
            if (string.IsNullOrWhiteSpace(fishName))
            {
                return null;
            }

            var invalid = Path.GetInvalidFileNameChars();
            var sanitized = string.Join("_", fishName.Split(invalid, StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.');
            return sanitized.ToLowerInvariant().Replace(" ", "_");
        }

        internal static string ExtractBaseFileName(string imageFileName)
        {
            var fileName = Path.GetFileName(imageFileName.Trim());
            var dotIdx = fileName.LastIndexOf('.');
            var noExt = dotIdx > 0 ? fileName[..dotIdx] : fileName;

            foreach (var suffix in ImageSizeSuffixes)
            {
                if (noExt.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return noExt[..^suffix.Length];
                }
            }

            return noExt;
        }

        private static string NormalizeSoundPath(string? customPath, string fallback)
        {
            if (string.IsNullOrWhiteSpace(customPath))
            {
                return fallback;
            }

            var trimmed = customPath.Trim();
            if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith('/'))
            {
                return trimmed;
            }

            return "/" + trimmed;
        }
    }
}
