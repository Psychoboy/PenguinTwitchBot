using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Test.Helpers;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.Commands.Fishing
{
    public class FishingAnalyticsServiceTests : IDisposable
    {
        private readonly ServiceProvider _serviceProvider;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ApplicationDbContext _context;
        private readonly SqliteConnection _connection;
        private readonly IFishingService _fishingService;
        private readonly IFishingHabitsService _habitsService = Substitute.For<IFishingHabitsService>();
        private readonly FishingAnalyticsService _sut;
        private readonly FishingSettings _settings;

        public FishingAnalyticsServiceTests()
        {
            _connection = SqliteTestDatabase.CreateConnection();

            var services = new ServiceCollection();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddLogging(builder => builder.AddConsole().AddFilter("Microsoft.EntityFrameworkCore", LogLevel.None));

            _serviceProvider = services.BuildServiceProvider();
            _scopeFactory = _serviceProvider.GetRequiredService<IServiceScopeFactory>();
            _context = _serviceProvider.GetRequiredService<ApplicationDbContext>();

            _fishingService = Substitute.For<IFishingService>();
            var settings = _settings = new FishingSettings
            {
                Id = Guid.CreateVersion7(),
                LineSnapChance = 0.02,
                RodSnapChance = 0.001,
                ReelJamChance = 0.01,
                TackleBoxLostChance = 0.005,
                NetBreakChance = 0.01,
                RepairCostMultiplier = 0.25,
                BoostMode = false,
                ExtraCatchChance = 0,
                PredatorChance = 0
            };
            _fishingService.GetSettings().Returns(Task.FromResult<FishingSettings?>(settings));

            _habitsService.GetPricingSettings().Returns(new FishingPricingSettings());
            _habitsService.GetHabits(Arg.Any<int>()).Returns((FishingHabits.CreateDefault(DateTime.UtcNow), FishingHabitsSource.Default));

            _sut = new FishingAnalyticsService(_scopeFactory, _fishingService, _habitsService);

            SeedDatabase();
        }

        public void Dispose()
        {
            _context.Dispose();
            _connection.Dispose();
            _serviceProvider.Dispose();
        }

        private void SeedDatabase()
        {
            var fishTypes = new List<FishType>
            {
                new() { Id = Guid.CreateVersion7(), Name = "Minnow", Rarity = FishRarity.Common, BaseGold = 10, BaseWeight = 0.5, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Bass", Rarity = FishRarity.Uncommon, BaseGold = 35, BaseWeight = 2.0, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Salmon", Rarity = FishRarity.Rare, BaseGold = 75, BaseWeight = 5.0, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Tuna", Rarity = FishRarity.Epic, BaseGold = 150, BaseWeight = 25.0, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Shark", Rarity = FishRarity.Legendary, BaseGold = 300, BaseWeight = 100.0, Enabled = true }
            };
            _context.FishTypes.AddRange(fishTypes);

            var shopItems = new List<FishingShopItem>
            {
                new() { Id = Guid.CreateVersion7(), Name = "Bamboo Rod", Cost = 150, EquipmentSlot = EquipmentSlot.Rod, BoostType = FishingBoostType.GeneralRarityBoost, BoostAmount = 0.05, MaxDurability = 100, DurabilityLossPerUse = 1, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Fiberglass Rod", Cost = 400, EquipmentSlot = EquipmentSlot.Rod, BoostType = FishingBoostType.GeneralRarityBoost, BoostAmount = 0.10, MaxDurability = 150, DurabilityLossPerUse = 1, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Legendary Rod", Cost = 2500, EquipmentSlot = EquipmentSlot.Rod, BoostType = FishingBoostType.GeneralRarityBoost, BoostAmount = 0.25, MaxDurability = 300, DurabilityLossPerUse = 1, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Basic Reel", Cost = 200, EquipmentSlot = EquipmentSlot.Reel, BoostType = FishingBoostType.StarBoost, BoostAmount = 0.05, MaxDurability = 100, DurabilityLossPerUse = 1, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Monofilament Line", Cost = 175, EquipmentSlot = EquipmentSlot.Line, BoostType = FishingBoostType.WeightBoost, BoostAmount = 0.10, MaxDurability = 50, DurabilityLossPerUse = 1, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Standard Hook", Cost = 150, EquipmentSlot = EquipmentSlot.Hook, BoostType = FishingBoostType.StarBoost, BoostAmount = 0.05, MaxDurability = 50, DurabilityLossPerUse = 1, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Basic Tackle Box", Cost = 300, EquipmentSlot = EquipmentSlot.TackleBox, BoostType = FishingBoostType.GeneralRarityBoost, BoostAmount = 0.05, MaxDurability = 200, DurabilityLossPerUse = 1, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Landing Net", Cost = 350, EquipmentSlot = EquipmentSlot.Net, BoostType = FishingBoostType.WeightBoost, BoostAmount = 0.15, MaxDurability = 150, DurabilityLossPerUse = 1, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Worms", Cost = 75, EquipmentSlot = EquipmentSlot.Bait, BoostType = FishingBoostType.GeneralRarityBoost, BoostAmount = 0.15, IsConsumable = true, MaxUses = 5, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Titanium Wire", Cost = 2800, EquipmentSlot = EquipmentSlot.Line, BoostType = FishingBoostType.WeightBoost, BoostAmount = 0.45, DisableBreaking = true, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Carbon Fiber Rod", Cost = 1000, EquipmentSlot = EquipmentSlot.Rod, BoostType = FishingBoostType.GeneralRarityBoost, BoostAmount = 0.15, MaxDurability = 100, DurabilityLossPerUse = 2, DisableBreaking = true, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Master Reel", Cost = 3500, EquipmentSlot = EquipmentSlot.Reel, BoostType = FishingBoostType.StarBoost, BoostAmount = 0.20, MaxDurability = 300, DurabilityLossPerUse = 1, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Diamond Hook", Cost = 3000, EquipmentSlot = EquipmentSlot.Hook, BoostType = FishingBoostType.StarBoost, BoostAmount = 0.20, MaxDurability = 200, DurabilityLossPerUse = 1, Enabled = true }
            };
            _context.FishingShopItems.AddRange(shopItems);

            _context.FishingGolds.AddRange(
                new FishingGold { UserId = "u1", TotalGold = 500 },
                new FishingGold { UserId = "u2", TotalGold = 1200 },
                new FishingGold { UserId = "u3", TotalGold = 3500 }
            );

            _context.SaveChanges();
        }

        [Fact]
        public async Task CalculateRecommendedPricing_ReturnsValidPricesForProgression()
        {
            var pricing = await _sut.CalculateRecommendedPricing(targetWeeksForEndgame: 26);

            Assert.NotNull(pricing);
            Assert.NotEmpty(pricing);
            Assert.True(pricing.ContainsKey("Bamboo Rod"));
            Assert.True(pricing.ContainsKey("Legendary Rod"));

            // Higher tier items should cost more than lower tier items
            Assert.True(pricing["Legendary Rod"] > pricing["Bamboo Rod"]);
        }

        [Fact]
        public async Task CalculateRecommendedPricing_IncludesCustomItemsAndSkipsConsumables()
        {
            _context.FishingShopItems.Add(new FishingShopItem { Id = Guid.CreateVersion7(), Name = "Penguin Rod", Cost = 5000, EquipmentSlot = EquipmentSlot.Rod, BoostAmount = 0.3, Enabled = true });
            await _context.SaveChangesAsync();

            var pricing = await _sut.CalculateRecommendedPricing(10);

            Assert.True(pricing["Penguin Rod"] > pricing["Legendary Rod"]);
            Assert.DoesNotContain("Worms", pricing.Keys);
        }

        [Fact]
        public async Task CalculateRecommendedPricing_LongerTargetRaisesPrices()
        {
            var shorter = await _sut.CalculateRecommendedPricing(8);
            var longer = await _sut.CalculateRecommendedPricing(40);

            Assert.All(shorter, x => Assert.True(longer[x.Key] > x.Value));
        }

        [Theory]
        [InlineData(FishingPlayerGroups.Casual)]
        [InlineData(FishingPlayerGroups.Regular)]
        [InlineData(FishingPlayerGroups.Heavy)]
        public async Task PlanPricing_FinishesAtTheTargetForTheChosenPlayers(string group)
        {
            var plan = await _sut.PlanPricing(new FishingPricingSettings { TargetWeeks = 40, PlayerGroup = group });

            var last = plan.Sets[^1].Weeks;
            Assert.InRange(last.Single(x => x.Group == group).RecommendedWeeks!.Value, 39, 41);
            Assert.True(last[0].RecommendedWeeks > last[1].RecommendedWeeks);
            Assert.True(last[1].RecommendedWeeks > last[2].RecommendedWeeks);
        }

        [Fact]
        public async Task PlanPricing_BonusTimeRaisesPrices()
        {
            var none = await _sut.PlanPricing(new FishingPricingSettings { BonusTimePercent = 0 });
            var half = await _sut.PlanPricing(new FishingPricingSettings { BonusTimePercent = 50, BonusLuckMultiplier = 3 });

            Assert.True(half.Prices["Legendary Rod"] > none.Prices["Legendary Rod"]);
        }

        [Fact]
        public async Task PlanPricing_UsesRecordedBonusTimeUnlessSet()
        {
            var habits = FishingHabits.CreateDefault(DateTime.UtcNow) with { BonusTimePercent = 25 };
            _habitsService.GetHabits(Arg.Any<int>()).Returns((habits, FishingHabitsSource.Recent));

            Assert.Equal(25, (await _sut.PlanPricing(new FishingPricingSettings())).BonusTimePercent);
            Assert.Equal(0, (await _sut.PlanPricing(new FishingPricingSettings { BonusTimePercent = 0 })).BonusTimePercent);
        }

        [Fact]
        public async Task PlanPricing_WithCastsThatAlwaysFail_HasNoFinishDate()
        {
            _fishingService.GetSettings().Returns(new FishingSettings { LineSnapChance = 1 });

            var plan = await _sut.PlanPricing(new FishingPricingSettings());

            Assert.All(plan.Sets.SelectMany(x => x.Weeks), x => Assert.Null(x.RecommendedWeeks));
        }

        [Fact]
        public async Task TryOdds_WithoutChanges_MatchesTheLiveSettings()
        {
            var result = await _sut.TryOdds(null);

            Assert.Equal([0, 1, 2, 3, 4], result.Sets.Select(x => x.Set));
            Assert.Empty(result.Sets[0].Items);
            Assert.All(result.Sets, x => Assert.Equal(x.CurrentNet, x.Changed.Net, 6));
            Assert.All(result.Weeks, x => Assert.Equal(x.CurrentWeeks, x.ChangedWeeks));
            Assert.Equal(0.25, result.Current.RepairCostMultiplier);
        }

        [Fact]
        public async Task TryOdds_MoreAccidents_LeaveLessGoldAndTakeLonger()
        {
            var current = (await _sut.TryOdds(null)).Current;

            var result = await _sut.TryOdds(current with { LineSnapChance = 0.2 });

            Assert.All(result.Sets, x => Assert.True(x.Changed.Net < x.CurrentNet));
            Assert.All(result.Weeks, x => Assert.True(x.ChangedWeeks > x.CurrentWeeks));
        }

        [Fact]
        public async Task TryOdds_AgreesWithThePricingPlan()
        {
            var plan = await _sut.PlanPricing(new FishingPricingSettings());
            var result = await _sut.TryOdds(null);

            Assert.Equal(plan.Sets[^1].Weeks.Select(x => x.CurrentWeeks), result.Weeks.Select(x => x.CurrentWeeks));
        }

        private async Task<double> EarnedPerCastWithoutGear() => (await _sut.TryOdds(null)).Sets[0].Changed.Earned;

        [Fact]
        public async Task GoldPerCast_CountsExtraCatches()
        {
            var baseline = await EarnedPerCastWithoutGear();
            _settings.ExtraCatchChance = 1;

            Assert.Equal(baseline * 2, await EarnedPerCastWithoutGear(), 6);
        }

        [Fact]
        public async Task GoldPerCast_CountsPredatorsSwappingInBiggerFish()
        {
            var baseline = await EarnedPerCastWithoutGear();
            _settings.PredatorChance = 1;

            Assert.True(await EarnedPerCastWithoutGear() > baseline);
        }

        [Fact]
        public async Task Simulation_LandsTheExtraCatch()
        {
            _settings.LineSnapChance = _settings.RodSnapChance = _settings.ReelJamChance = _settings.TackleBoxLostChance = _settings.NetBreakChance = 0;
            _settings.ExtraCatchChance = 1;

            var result = await _sut.SimulateFishing(50, []);

            Assert.Equal(100, result.SuccessfulCatches);
        }
    }
}
