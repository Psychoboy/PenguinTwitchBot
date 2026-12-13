using Microsoft.EntityFrameworkCore;
using PenguinTwitchBot.Bot.Commands.ChannelPoints;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Bot.Analytics;

public interface IUsageAnalyticsQueryService
{
    Task<AnalyticsSummaryDto> GetSummaryAsync(UsageArea area, int days, int top, CancellationToken ct = default);
    Task<AnalyticsViewerDto> GetViewerAsync(string userId, int days, int top, CancellationToken ct = default);
}

public sealed class UsageAnalyticsQueryService(
    IServiceScopeFactory scopeFactory,
    IUsageTracker tracker,
    IUsageAnalyticsSettingsService settingsService,
    ILogger<UsageAnalyticsQueryService> logger,
    IChannelPoints? channelPoints = null,
    IEmoteService? emoteService = null,
    IDisplayNameResolver? displayNameResolver = null) : IUsageAnalyticsQueryService
{
    public const string FishCaughtCategory = "FishCaught";

    public async Task<AnalyticsSummaryDto> GetSummaryAsync(UsageArea area, int days, int top, CancellationToken ct = default)
    {
        await tracker.FlushAsync(ct);
        var (from, to) = Range(days);
        var categories = UsageCategories.AreaByCategory.Where(p => p.Value == area).Select(p => p.Key).ToList();

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var rows = db.UsageDailyCounts.AsNoTracking().Where(r => r.Day >= from && r.Day <= to && categories.Contains(r.Category));

        var itemTotals = await rows
            .GroupBy(r => new { r.Category, r.Item })
            .Select(g => new { g.Key.Category, g.Key.Item, Count = g.Sum(r => r.Count) })
            .ToListAsync(ct);

        var categoryDtos = await AttachEmoteImagesAsync(db, categories
            .Select(c => BuildCategory(c, itemTotals.Where(i => i.Category == c).Select(i => (i.Item, i.Count)), top))
            .ToList(), ct);

        var daily = await rows.GroupBy(r => r.Day).Select(g => new { Day = g.Key, Count = g.Sum(r => r.Count) }).ToListAsync(ct);
        var dailyDtos = daily.OrderBy(d => d.Day).Select(d => new AnalyticsDailyPointDto(d.Day.ToString("yyyy-MM-dd"), d.Count)).ToList();

        var viewers = await rows
            .Where(r => r.UserId != "")
            .GroupBy(r => r.UserId)
            .Select(g => new { UserId = g.Key, Count = g.Sum(r => r.Count) })
            .OrderByDescending(v => v.Count)
            .Take(top)
            .ToListAsync(ct);
        var viewerNames = displayNameResolver == null ? new Dictionary<string, string>() : await displayNameResolver.ByUserIdsAsync(viewers.Select(v => v.UserId), ct);
        var viewerDtos = viewers.Select(v => new AnalyticsItemCountDto(v.UserId, v.Count, DisplayName: viewerNames.Get(v.UserId))).ToList();

        var usedByCategory = itemTotals
            .GroupBy(i => i.Category)
            .ToDictionary(g => g.Key, g => g.Select(i => i.Item).ToHashSet(StringComparer.OrdinalIgnoreCase));
        HashSet<string> Used(params string[] cats) =>
            cats.SelectMany(c => usedByCategory.TryGetValue(c, out var set) ? set : []).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var unused = new List<AnalyticsUnusedGroupDto>();
        switch (area)
        {
            case UsageArea.Commands:
                await AddCommandGroupsAsync(db, Used(UsageCategories.Command), Used(UsageCategories.Reward), unused, ct);
                break;
            case UsageArea.Games:
                var modules = await db.DefaultCommands.AsNoTracking().Where(c => !c.Disabled && !c.DisabledByFeature).Select(c => c.ModuleName).Distinct().ToListAsync(ct);
                var games = modules.Select(UsageGameNames.Resolve).OfType<string>().Distinct();
                unused.Add(Group("Games nobody played", games, Used(UsageCategories.Minigame)));
                break;
            case UsageArea.Actions:
                var actions = await db.Actions.AsNoTracking().Where(a => a.Enabled).Select(a => a.Name).ToListAsync(ct);
                unused.Add(Group("Actions that never ran", actions, Used(UsageCategories.Action)));
                var subTypes = await db.SubActions.AsNoTracking().Where(s => s.Enabled).Select(s => s.SubActionTypes).Distinct().ToListAsync(ct);
                unused.Add(Group("Sub-action types that never ran", subTypes.Select(t => t.ToString()), Used(UsageCategories.SubAction)));
                break;
            case UsageArea.Fishing:
                var catchesFrom = tracker.LocalDayStartUtc(from);
                var catchesTo = tracker.LocalDayStartUtc(to.AddDays(1));
                var catches = await db.FishCatches.AsNoTracking()
                    .Where(c => c.CaughtAt >= catchesFrom && c.CaughtAt < catchesTo)
                    .GroupBy(c => c.FishType!.Name)
                    .Select(g => new { Name = g.Key, Count = g.LongCount() })
                    .ToListAsync(ct);
                categoryDtos.Insert(0, BuildCategory(FishCaughtCategory, catches.Select(c => (c.Name, c.Count)), top));
                var shopItems = await db.FishingShopItems.AsNoTracking().Select(i => i.Name).ToListAsync(ct);
                unused.Add(Group("Shop items never bought or used", shopItems, Used(UsageCategories.FishingPurchase, UsageCategories.FishingItemUsed)));
                var fishTypes = await db.FishTypes.AsNoTracking().Where(f => f.Enabled).Select(f => f.Name).ToListAsync(ct);
                unused.Add(Group("Fish nobody caught", fishTypes, catches.Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase)));
                break;
        }

        return new AnalyticsSummaryDto(
            area.ToString(),
            settingsService.Current.IsEnabled(area),
            from.ToString("yyyy-MM-dd"),
            to.ToString("yyyy-MM-dd"),
            categoryDtos,
            dailyDtos,
            viewerDtos,
            unused);
    }

    public async Task<AnalyticsViewerDto> GetViewerAsync(string userId, int days, int top, CancellationToken ct = default)
    {
        await tracker.FlushAsync(ct);
        var (from, to) = Range(days);
        var id = userId.Trim();

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var totals = await db.UsageDailyCounts.AsNoTracking()
            .Where(r => r.Day >= from && r.Day <= to && r.UserId == id)
            .GroupBy(r => new { r.Category, r.Item })
            .Select(g => new { g.Key.Category, g.Key.Item, Count = g.Sum(r => r.Count) })
            .ToListAsync(ct);

        var categories = await AttachEmoteImagesAsync(db, totals
            .GroupBy(t => t.Category)
            .Select(g => BuildCategory(g.Key, g.Select(i => (i.Item, i.Count)), top))
            .OrderByDescending(c => c.Total)
            .ToList(), ct);
        var displayName = displayNameResolver == null ? id : await displayNameResolver.ForUserIdAsync(id, id, ct);
        return new AnalyticsViewerDto(id, displayName, from.ToString("yyyy-MM-dd"), to.ToString("yyyy-MM-dd"), categories);
    }

    private async Task AddCommandGroupsAsync(ApplicationDbContext db, HashSet<string> usedCommands, HashSet<string> usedRewards, List<AnalyticsUnusedGroupDto> unused, CancellationToken ct)
    {
        var configured = new List<string>();
        configured.AddRange(await db.DefaultCommands.AsNoTracking().Where(c => !c.Disabled && !c.DisabledByFeature).Select(c => c.CustomCommandName).ToListAsync(ct));
        configured.AddRange(await db.ExternalCommands.AsNoTracking().Where(c => !c.Disabled).Select(c => c.CommandName).ToListAsync(ct));
        configured.AddRange(await db.ActionCommands.AsNoTracking().Where(c => !c.Disabled).Select(c => c.CommandName).ToListAsync(ct));
        configured.AddRange(await db.AudioCommands.AsNoTracking().Where(c => !c.Disabled).Select(c => c.CommandName).ToListAsync(ct));
        configured.AddRange(await db.PointCommands.AsNoTracking().Where(c => !c.Disabled).Select(c => c.CommandName).ToListAsync(ct));
        unused.Add(Group("Commands nobody used", configured, usedCommands));

        var known = configured.ToHashSet(StringComparer.OrdinalIgnoreCase);
        known.UnionWith(await db.Aliases.AsNoTracking().Select(a => a.AliasName).ToListAsync(ct));
        unused.Add(new AnalyticsUnusedGroupDto(
            "Typed but not a command (typos?)",
            usedCommands.Where(c => !known.Contains(c)).Order(StringComparer.OrdinalIgnoreCase).ToList()));

        if (channelPoints == null) return;
        try
        {
            var rewards = (await channelPoints.GetAllChannelPoints()).Where(r => r.IsEnabled).Select(r => r.Title);
            unused.Add(Group("Channel point rewards nobody redeemed", rewards, usedRewards));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not load channel point rewards for usage analytics");
        }
    }

    private async Task<List<AnalyticsCategoryDto>> AttachEmoteImagesAsync(ApplicationDbContext db, List<AnalyticsCategoryDto> categories, CancellationToken ct)
    {
        var names = categories.Where(c => c.Category == UsageCategories.Emote).SelectMany(c => c.TopItems).Select(i => i.Name).Distinct().ToList();
        if (names.Count == 0)
        {
            return categories;
        }

        var images = await db.UsageEmoteImages.AsNoTracking()
            .Where(e => names.Contains(e.Name))
            .ToDictionaryAsync(e => e.Name, e => e.ImageUrl, StringComparer.Ordinal, ct);

        if (emoteService != null && names.Any(n => !images.ContainsKey(n)))
        {
            try
            {
                foreach (var (name, url) in await emoteService.GetEmotesAsync())
                {
                    images.TryAdd(name, url);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not load emote images for usage analytics");
            }
        }

        return categories
            .Select(c => c.Category != UsageCategories.Emote ? c : c with
            {
                TopItems = c.TopItems.Select(i => i with { ImageUrl = images.GetValueOrDefault(i.Name) }).ToList()
            })
            .ToList();
    }

    private (DateTime From, DateTime To) Range(int days)
    {
        var to = tracker.Today();
        return (to.AddDays(-(Math.Clamp(days, 1, UsageAnalyticsSettings.MaxRetentionDays) - 1)), to);
    }

    private static AnalyticsCategoryDto BuildCategory(string category, IEnumerable<(string Item, long Count)> items, int top)
    {
        var list = items.ToList();
        return new AnalyticsCategoryDto(
            category,
            list.Sum(i => i.Count),
            list.OrderByDescending(i => i.Count).ThenBy(i => i.Item, StringComparer.OrdinalIgnoreCase)
                .Take(top).Select(i => new AnalyticsItemCountDto(i.Item, i.Count)).ToList());
    }

    private static AnalyticsUnusedGroupDto Group(string label, IEnumerable<string> configured, HashSet<string> used) =>
        new(label, configured
            .Where(n => !string.IsNullOrWhiteSpace(n) && !used.Contains(n))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList());
}
