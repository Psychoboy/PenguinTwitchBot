using System.Text.Json;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Database.Bot.Models.Overlay;

namespace PenguinTwitchBot.Bot.Overlay.EmoteEffects;

public interface IEmoteEffectsStore
{
    Task<EmoteEffectsSettings> LoadAsync();
    Task SaveAsync(EmoteEffectsSettings settings);
}

public sealed class EmoteEffectsStore(IServiceScopeFactory scopeFactory) : IEmoteEffectsStore
{
    public const string SettingKey = "emote_effects.v1";
    public static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };
    private static readonly string[] Providers = ["twitch", "bttv", "ffz", "7tv"];
    private static readonly string[] Ranks = ["viewer", "subscriber", "vip", "moderator"];
    private static readonly string[] CounterPositions = ["top-left", "top-right", "bottom-left", "bottom-right", "top-center", "bottom-center"];

    public async Task<EmoteEffectsSettings> LoadAsync()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var row = (await database.Settings.GetAsync(setting => setting.Name == SettingKey)).FirstOrDefault();
        var settings = row == null ? new EmoteEffectsSettings() : JsonSerializer.Deserialize<EmoteEffectsSettings>(row.StringSetting, JsonOptions) ?? new();
        Normalize(settings);
        return settings;
    }

    public async Task SaveAsync(EmoteEffectsSettings settings)
    {
        Validate(settings);
        await using var scope = scopeFactory.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var row = (await database.Settings.GetAsync(setting => setting.Name == SettingKey)).FirstOrDefault();
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        if (row == null)
            await database.Settings.AddAsync(new Setting { Name = SettingKey, DataType = Setting.DataTypeEnum.String, StringSetting = json });
        else
        {
            row.StringSetting = json;
            database.Settings.Update(row);
        }
        await database.SaveChangesAsync();
    }

    public static EmoteEffectsSettings Copy(EmoteEffectsSettings settings) =>
        JsonSerializer.Deserialize<EmoteEffectsSettings>(JsonSerializer.Serialize(settings, JsonOptions), JsonOptions)!;

    /// <summary>Fills in effects added after the settings were saved, so older documents keep working.</summary>
    public static void Normalize(EmoteEffectsSettings settings)
    {
        var saved = new Dictionary<string, EmoteEffectStyle>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, style) in settings.Effects ?? [])
            if (style != null) saved.TryAdd(key, style);
        settings.Effects = EmoteEffectKinds.All.ToDictionary(kind => kind, kind => saved.GetValueOrDefault(kind) ?? EmoteEffectStyle.DefaultFor(kind));
        settings.Providers = [.. (settings.Providers ?? []).OfType<string>()];
        settings.BlockedEmotes = [.. (settings.BlockedEmotes ?? []).OfType<string>()];
        settings.FallbackEmotes = [.. (settings.FallbackEmotes ?? []).OfType<string>()];
        settings.SplosionStyles = [.. (settings.SplosionStyles ?? []).OfType<string>().Distinct()];
        if (settings.SplosionStyles.Count == 0) settings.SplosionStyles = new EmoteEffectsSettings().SplosionStyles;
        settings.Combo ??= new();
        settings.Combo.Levels = [.. (settings.Combo.Levels ?? []).OfType<EmoteComboLevel>()];
        settings.Seasonal ??= new();
        settings.Seasonal.DateOverrides = [.. (settings.Seasonal.DateOverrides ?? []).OfType<EmoteSeasonDate>()];
    }

    public static void Validate(EmoteEffectsSettings settings)
    {
        Normalize(settings);
        if (settings.Version != 1) throw new ArgumentException("Unsupported emote effects settings.");
        if (!EmoteEffectKinds.IsKnown(settings.PassiveEffect)) throw new ArgumentException("Choose a valid effect for chat emotes.");
        if (settings.Providers.Any(provider => !Providers.Contains(provider))) throw new ArgumentException("Unknown emote provider.");
        if (!Ranks.Contains(settings.PassiveMinimumRank)) throw new ArgumentException("Choose a valid minimum rank.");
        Range(settings.MaxEmotesPerMessage, 1, 50, "Max emotes per message");
        Range(settings.PassiveUserCooldownSeconds, 0, 3600, "Per-user cooldown");
        Range(settings.SpawnBudgetPerSecond, 1, 500, "Emotes per second");
        Range(settings.MaxCountPerEffect, 1, 500, "Max emotes per effect");
        Range(settings.MaxSpellLength, 1, EmoteEffectsService.SpellMaxLength, "Max text length");
        if (settings.SplosionStyles.Any(kind => !EmoteEffectKinds.SplosionChoices.Contains(kind)))
            throw new ArgumentException("Choose valid styles for Emote Splosion.");
        if (settings.BlockedEmotes.Count > 500 || settings.FallbackEmotes.Count > 200)
            throw new ArgumentException("Too many entries in a list.");

        foreach (var (kind, style) in settings.Effects)
        {
            var label = EmoteEffectKinds.DisplayNames[kind];
            Range(style.Count, 1, 500, $"{label} count");
            Range(style.DurationMs, 500, 60000, $"{label} duration");
            Range(style.Size, 8, 1080, $"{label} size");
            Range(style.SizeVariance, 0, 90, $"{label} size variance");
            if (!double.IsFinite(style.Speed) || style.Speed < 0.1 || style.Speed > 5) throw new ArgumentException($"{label} speed must be between 0.1 and 5.");
            if (!EmoteSpinModes.All.Contains(style.Spin)) throw new ArgumentException($"{label} spin is not valid.");
            Range(style.Tilt, 0, 180, $"{label} tilt");
            Range(style.Randomness, 0, 100, $"{label} randomness");
        }

        var combo = settings.Combo;
        Range(combo.Threshold, 2, 1000, "Combo threshold");
        Range(combo.WindowSeconds, 1, 300, "Combo window");
        if (!CounterPositions.Contains(combo.CounterPosition)) throw new ArgumentException("Choose a valid combo counter position.");
        if (combo.Levels.Count > 20) throw new ArgumentException("Up to 20 combo levels are allowed.");
        foreach (var level in combo.Levels)
        {
            Range(level.Count, 2, 10000, "Combo level");
            if (!EmoteEffectKinds.IsKnown(level.Effect)) throw new ArgumentException("Choose a valid effect for each combo level.");
        }
        if (combo.Levels.Select(level => level.Count).Distinct().Count() != combo.Levels.Count)
            throw new ArgumentException("Each combo level needs a different count.");

        var seasonal = settings.Seasonal;
        if (!EmoteSeasons.All.Contains(seasonal.Mode)) throw new ArgumentException("Choose a valid season.");
        if (seasonal.Mode == EmoteSeasons.Custom && string.IsNullOrWhiteSpace(seasonal.CustomImage))
            throw new ArgumentException("Choose an image for the custom decoration.");
        Range(seasonal.Chance, 0, 100, "Decoration chance");
        Range(seasonal.Scale, 10, 300, "Decoration scale");
        Range(seasonal.OffsetX, -100, 100, "Decoration X offset");
        Range(seasonal.OffsetY, -100, 100, "Decoration Y offset");
        if (seasonal.DateOverrides.Count > 50) throw new ArgumentException("Up to 50 date overrides are allowed.");
        foreach (var range in seasonal.DateOverrides)
        {
            if (!ValidDay(range.StartMonth, range.StartDay) || !ValidDay(range.EndMonth, range.EndDay))
                throw new ArgumentException("Each date override needs a real start and end date.");
            if (range.Season == EmoteSeasons.Auto || !EmoteSeasons.All.Contains(range.Season))
                throw new ArgumentException("Choose a valid decoration for each date override.");
            if (range.Season == EmoteSeasons.Custom && string.IsNullOrWhiteSpace(range.CustomImage))
                throw new ArgumentException("Choose an image for each custom date override.");
        }
    }

    private static bool ValidDay(int month, int day) =>
        month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(2024, month);

    private static void Range(int value, int min, int max, string label)
    {
        if (value < min || value > max) throw new ArgumentException($"{label} must be between {min} and {max}.");
    }
}
