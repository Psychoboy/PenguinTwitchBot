using PenguinTwitchBot.Database.Bot.Models.Fishing;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public sealed record ResolvedFishingAudioUrls(
        bool SoundEnabled,
        double SoundVolume,
        string CastSoundUrl,
        string BiteSoundUrl,
        string CatchSoundUrl,
        string AccidentSoundUrl,
        string FrenzySoundUrl,
        double? CastSoundVolume = null,
        double? BiteSoundVolume = null,
        double? CatchSoundVolume = null,
        double? AccidentSoundVolume = null,
        double? FrenzySoundVolume = null);

    public interface IFishingAudioResolver
    {
        ResolvedFishingAudioUrls ResolveForCatch(FishingSettings? settings, FishRarity rarity, string? fishImageFileName);
        ResolvedFishingAudioUrls ResolveForCatch(FishingSettings? settings, FishRarity rarity, string? fishImageFileName, string? fishName) =>
            ResolveForCatch(settings, rarity, fishImageFileName);
        string ResolveFrenzySoundUrl(FishingSettings? settings);
        string? FindCustomFishAudioUrl(string? fishImageFileName);
        void InvalidateCache();
    }
}
