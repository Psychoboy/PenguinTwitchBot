using System.Text.Json;
using System.Text.Json.Serialization;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Bot.Commands.Fishing.PeopleFish;

public interface IPeopleFishStore
{
    Task<PeopleFishSettings> LoadAsync();
    Task SaveAsync(PeopleFishSettings settings);
}

public sealed class PeopleFishStore(IServiceScopeFactory scopeFactory) : IPeopleFishStore
{
    public const string SettingKey = "fishing.people_fish.v1";
    public const int MaxCategoryLength = 128;
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public async Task<PeopleFishSettings> LoadAsync()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var row = (await database.Settings.GetAsync(setting => setting.Name == SettingKey)).FirstOrDefault();
        var settings = row == null ? new PeopleFishSettings() : JsonSerializer.Deserialize<PeopleFishSettings>(row.StringSetting, JsonOptions) ?? new();
        Normalize(settings);
        return settings;
    }

    public async Task SaveAsync(PeopleFishSettings settings)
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

    public static void Normalize(PeopleFishSettings settings)
    {
        var saved = new Dictionary<string, PeopleFishRoleSettings>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, role) in settings.Roles ?? [])
            if (role != null) saved.TryAdd(key, role);
        settings.Roles = PeopleFishRoles.All.ToDictionary(role => role, role => saved.GetValueOrDefault(role) ?? PeopleFishRoleSettings.DefaultFor(role));
        foreach (var role in settings.Roles.Values) role.Category = (role.Category ?? "").Trim();

        var priority = (settings.RolePriority ?? []).OfType<string>()
            .Select(role => role.ToLowerInvariant()).Where(PeopleFishRoles.IsKnown).Distinct().ToList();
        priority.AddRange(PeopleFishRoles.All.Where(role => !priority.Contains(role)));
        settings.RolePriority = priority;
        settings.OptedOut = [.. (settings.OptedOut ?? []).OfType<string>().Select(id => id.Trim()).Where(id => id.Length > 0).Distinct()];
    }

    public static void Validate(PeopleFishSettings settings)
    {
        Normalize(settings);
        if (settings.Version != 1) throw new ArgumentException("Unsupported people fish settings.");
        Range(settings.AvatarRefreshHours, 1, 720, "Avatar refresh (hours)");
        foreach (var (key, role) in settings.Roles)
        {
            var label = key switch { PeopleFishRoles.Moderator => "Moderators", PeopleFishRoles.Vip => "VIPs", _ => "Subscribers" };
            if (!Enum.IsDefined(role.Rarity)) throw new ArgumentException($"{label}: choose a valid rarity.");
            if (role.Category.Length == 0) throw new ArgumentException($"{label}: enter a category.");
            if (role.Category.Length > MaxCategoryLength) throw new ArgumentException($"{label}: the category can be up to {MaxCategoryLength} characters.");
            Range(role.SharePercent, 1, 100, $"{label} share of tier");
            Range(role.BaseGold, 1, 1_000_000, $"{label} gold");
            if (role.BaseWeight is <= 0 or > 1_000_000 || double.IsNaN(role.BaseWeight)) throw new ArgumentException($"{label} weight must be between 0 and 1,000,000.");
            Range(role.SeenWithinDays, 0, 3650, $"{label} seen within (days)");
        }
    }

    private static void Range(int value, int min, int max, string label)
    {
        if (value < min || value > max) throw new ArgumentException($"{label} must be between {min} and {max}.");
    }
}
