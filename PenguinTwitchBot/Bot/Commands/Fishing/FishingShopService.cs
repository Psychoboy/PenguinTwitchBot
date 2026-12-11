using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Repository;
using Microsoft.EntityFrameworkCore;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public class FishingShopService : IFishingShopService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<FishingShopService> _logger;

        // Cached on this singleton service; invalidated whenever shop items are mutated.
        private volatile Dictionary<Guid, EquipmentTier>? _tierMapCache;

        public FishingShopService(IServiceScopeFactory scopeFactory, ILogger<FishingShopService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        public async Task<List<FishingShopItem>> GetAllShopItems()
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.FishingShopItems.GetAsync(includeProperties: "TargetFishType");
        }

        public async Task<FishingShopItem?> GetShopItemById(Guid id)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.FishingShopItems
                .Find(s => s.Id == id)
                .Include(s => s.TargetFishType)
                .FirstOrDefaultAsync();
        }

        public async Task AddShopItem(FishingShopItem item)
        {
            FishingValueRules.NormalizeAndValidate(item);
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.FishingShopItems.Add(item);
            await db.SaveChangesAsync();
            InvalidateTierCache();
        }

        public async Task UpdateShopItem(FishingShopItem item)
        {
            FishingValueRules.NormalizeAndValidate(item);
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.FishingShopItems.Update(item);
            await db.SaveChangesAsync();
            InvalidateTierCache();
        }

        public async Task DeleteShopItem(Guid id)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var item = await db.FishingShopItems.GetByIdAsync(id);
            if (item != null)
            {
                db.FishingShopItems.Remove(item);
                await db.SaveChangesAsync();
                InvalidateTierCache();
            }
        }

        public async Task<int> UpdateShopItemPrices(Dictionary<string, int> priceUpdates)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var itemNames = priceUpdates.Keys.ToList();

            // Single query to get all items at once (avoids N+1 problem)
            var items = await db.FishingShopItems.GetAsync(i => itemNames.Contains(i.Name));

            var updatedCount = 0;
            foreach (var item in items)
            {
                if (priceUpdates.TryGetValue(item.Name, out var newPrice) && item.Cost != newPrice)
                {
                    item.Cost = newPrice;
                    updatedCount++;
                }
            }

            if (updatedCount > 0)
            {
                await db.SaveChangesAsync();
                InvalidateTierCache();
            }

            return updatedCount;
        }

        public async Task<int> ApplyPriceMultiplier(double multiplier, bool permanentOnly = false, EquipmentSlot? slot = null)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var query = db.FishingShopItems.Query();

            // Filter by permanent items if specified
            if (permanentOnly)
            {
                query = query.Where(i => !i.MaxUses.HasValue);
            }

            // Filter by equipment slot if specified
            if (slot.HasValue)
            {
                query = query.Where(i => i.EquipmentSlot == slot.Value);
            }

            var items = await query.ToListAsync();
            var updatedCount = 0;

            foreach (var item in items)
            {
                var newPrice = (int)Math.Clamp(Math.Round(item.Cost * multiplier), 1, int.MaxValue);
                if (newPrice != item.Cost)
                {
                    item.Cost = newPrice;
                    updatedCount++;
                }
            }

            if (updatedCount > 0)
            {
                await db.SaveChangesAsync();
                InvalidateTierCache();
            }

            return updatedCount;
        }

        public async Task<int> GenerateDefaultShopItems(bool updateExisting = false)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var generator = new FishingShopItemGenerator();
            var changedCount = await generator.GenerateDefaultItems(db, updateExisting);
            if (changedCount > 0)
            {
                InvalidateTierCache();
            }

            return changedCount;
        }

        /// <summary>
        /// Returns the cached tier map, computing and caching it on first use or after invalidation.
        /// Guaranteed to contain an entry for every non-deleted shop item, so callers never need a fallback.
        /// </summary>
        public async Task<Dictionary<Guid, EquipmentTier>> GetTierMap()
        {
            var cached = _tierMapCache;
            if (cached != null)
            {
                return cached;
            }

            var allItems = await GetAllShopItems();
            var computed = CalculateDynamicTiers(allItems);
            _tierMapCache = computed;
            return computed;
        }

        private void InvalidateTierCache() => _tierMapCache = null;

        /// <summary>
        /// Calculates dynamic tiers for all shop items based on price rankings within each equipment slot.
        /// Returns a dictionary mapping item ID to its calculated tier.
        /// </summary>
        public async Task<Dictionary<Guid, EquipmentTier>> CalculateDynamicTiers()
        {
            var allItems = await GetAllShopItems();
            return CalculateDynamicTiers(allItems);
        }

        /// <summary>
        /// Calculates dynamic tiers from pre-fetched shop items (avoids extra DB query).
        /// Pre-groups by slot to avoid O(n�) complexity.
        /// Guarantees every item in <paramref name="allItems"/> gets a tier entry (no fallback needed).
        /// </summary>
        public Dictionary<Guid, EquipmentTier> CalculateDynamicTiers(List<FishingShopItem> allItems)
        {
            var tierMap = new Dictionary<Guid, EquipmentTier>();

            // Pre-group by equipment slot to avoid O(n�) - each slot is sorted once
            var itemsBySlot = allItems
                .Where(i => !i.MaxUses.HasValue && i.Enabled && i.EquipmentSlot.HasValue)
                .GroupBy(i => i.EquipmentSlot!.Value)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(i => i.Cost).ToList()
                );

            // Assign tiers within each slot group
            foreach (var (slot, itemsInSlot) in itemsBySlot)
            {
                var totalItems = itemsInSlot.Count;
                if (totalItems == 0) continue;

                // Calculate quartile cutoffs
                var topCutoff = Math.Max(1, (int)Math.Ceiling(totalItems * 0.25));
                var highCutoff = Math.Max(2, (int)Math.Ceiling(totalItems * 0.50));
                var midCutoff = Math.Max(3, (int)Math.Ceiling(totalItems * 0.75));

                for (int rank = 0; rank < totalItems; rank++)
                {
                    var item = itemsInSlot[rank];
                    var tier = rank < topCutoff ? EquipmentTier.Top
                             : rank < highCutoff ? EquipmentTier.High
                             : rank < midCutoff ? EquipmentTier.Mid
                             : EquipmentTier.Entry;

                    tierMap[item.Id] = tier;
                }
            }

            // Limited-use items always tier as Consumable
            foreach (var item in allItems.Where(i => i.MaxUses.HasValue))
            {
                tierMap[item.Id] = EquipmentTier.Consumable;
            }

            // Catch-all for anything not ranked above (no slot, or disabled/excluded from its slot's ranking)
            // so every item is guaranteed a tier and callers never need a fallback.
            foreach (var item in allItems)
            {
                if (!tierMap.ContainsKey(item.Id))
                {
                    tierMap[item.Id] = EquipmentTier.Entry;
                }
            }

            return tierMap;
        }
    }
}
