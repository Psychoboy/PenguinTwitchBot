using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Bot.Hubs;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Repository;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.Commands.Fishing
{
    public class FishingServiceTests : IDisposable
    {
        private readonly ServiceProvider _serviceProvider;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly FishingService _fishingService;
        private readonly FishingAnalyticsService _analyticsService;
        private readonly ApplicationDbContext _context;
        private readonly string _databaseName;
        private readonly IPointsSystem _pointsSystem;

        public FishingServiceTests()
        {
            // Use a consistent database name so all contexts share the same in-memory database
            _databaseName = $"FishingTestDb_{Guid.NewGuid()}";

            var services = new ServiceCollection();
            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddLogging(builder => builder.AddConsole().AddFilter("Microsoft.EntityFrameworkCore", LogLevel.None));

            _serviceProvider = services.BuildServiceProvider();
            _scopeFactory = _serviceProvider.GetRequiredService<IServiceScopeFactory>();
            _context = _serviceProvider.GetRequiredService<ApplicationDbContext>();

            var fishingLogger = Substitute.For<ILogger<FishingService>>();
            _pointsSystem = Substitute.For<IPointsSystem>();
            _pointsSystem.AddPointsByUserId(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<long>())
                .Returns(Task.FromResult(0L));
            _fishingService = new FishingService(_scopeFactory, fishingLogger, _pointsSystem);
            _analyticsService = new FishingAnalyticsService(_scopeFactory, _fishingService, Substitute.For<IFishingHabitsService>());
        }

        public void Dispose()
        {
            _context.Database.EnsureDeleted();
            _context.Dispose();
            _serviceProvider.Dispose();
        }

        private async Task SeedTestData()
        {
            var fishTypes = new List<FishType>
            {
                new() { Id = Guid.CreateVersion7(), Name = "Common Bass", Rarity = FishRarity.Common, BaseWeight = 10.0, BaseGold = 50, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Uncommon Trout", Rarity = FishRarity.Uncommon, BaseWeight = 15.0, BaseGold = 100, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Rare Salmon", Rarity = FishRarity.Rare, BaseWeight = 20.0, BaseGold = 200, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Epic Tuna", Rarity = FishRarity.Epic, BaseWeight = 50.0, BaseGold = 500, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Legendary Marlin", Rarity = FishRarity.Legendary, BaseWeight = 100.0, BaseGold = 1000, Enabled = true },
                new() { Id = Guid.CreateVersion7(), Name = "Invalid Fish", Rarity = FishRarity.Common, BaseWeight = 0, BaseGold = 10, Enabled = true }
            };
            _context.FishTypes.AddRange(fishTypes);

            var settings = new FishingSettings
            {
                Id = Guid.CreateVersion7(),
                Enabled = true,
                BoostMode = false,
                BoostModeRarityMultiplier = 2.0, // Default in FishingSettings.cs is 2.0
                DisplayDurationMs = 5000,
                RarityUncommonThreshold = 35,
                RarityRareThreshold = 60,
                RarityEpicThreshold = 110,
                RarityLegendaryThreshold = 201
            };
            _context.FishingSettings.Add(settings);
            await _context.SaveChangesAsync();
        }

        #region Diagnostic Tests

        [Fact]
        public async Task SavingAFishFromGetFishTypeById_KeepsItsCategories()
        {
            var fish = new FishType
            {
                Id = Guid.NewGuid(), Name = "Shark", Enabled = true,
                Categories = [new FishCategory { Id = Guid.NewGuid(), Category = "Saltwater" }],
            };
            _context.FishTypes.Add(fish);
            await _context.SaveChangesAsync();

            var loaded = await _fishingService.GetFishTypeById(fish.Id);
            loaded!.ImageFileName = "shark.webp";
            await _fishingService.UpdateFishType(loaded);

            var saved = await _fishingService.GetFishTypeById(fish.Id);
            Assert.Equal("Saltwater", Assert.Single(saved!.Categories).Category);
        }

        [Fact]
        public async Task PeopleFish_CannotBeDeletedOrSwitchedOnByAFishEdit()
        {
            var fish = new FishType { Id = Guid.NewGuid(), Name = "vip", Enabled = false, PersonUserId = "1" };
            _context.FishTypes.Add(fish);
            await _context.SaveChangesAsync();

            var stale = await _fishingService.GetFishTypeById(fish.Id);
            stale!.Enabled = true;
            await _fishingService.UpdateFishType(stale);
            await _fishingService.DeleteFishType(fish.Id);

            var saved = await _fishingService.GetFishTypeById(fish.Id);
            Assert.NotNull(saved);
            Assert.False(saved.Enabled);
        }

        [Fact]
        public async Task GetUserDexSummary_CountsPeopleFishPerCategoryApartFromSpecies()
        {
            FishType Person(string category, bool enabled = true) => new()
            {
                Id = Guid.NewGuid(), Name = Guid.NewGuid().ToString("N"), Enabled = enabled, PersonUserId = Guid.NewGuid().ToString(),
                Categories = [new FishCategory { Id = Guid.NewGuid(), Category = category }],
            };
            var bass = new FishType { Id = Guid.NewGuid(), Name = "Bass", Enabled = true };
            var trout = new FishType { Id = Guid.NewGuid(), Name = "Trout", Enabled = true };
            var vip = Person("Mods & VIPs");
            var mod = Person("Mods & VIPs");
            var sub = Person("Subscribers");
            var gone = Person("Subscribers", enabled: false);
            _context.FishTypes.AddRange(bass, trout, vip, mod, sub, gone);
            _context.FishCatches.AddRange(
                new FishCatch { Id = Guid.NewGuid(), UserId = "u1", FishTypeId = bass.Id },
                new FishCatch { Id = Guid.NewGuid(), UserId = "u1", FishTypeId = vip.Id },
                new FishCatch { Id = Guid.NewGuid(), UserId = "u1", FishTypeId = gone.Id });
            await _context.SaveChangesAsync();

            var summary = await _fishingService.GetUserDexSummaryAsync("u1");

            Assert.Equal((1, 2), (summary.CaughtSpeciesCount, summary.TotalSpeciesCount));
            Assert.Equal(
                [new FishingDexGroup("Mods & VIPs", 1, 2), new FishingDexGroup("Subscribers", 0, 1)],
                summary.PeopleGroups);
        }

        [Fact]
        public async Task Diagnostic_VerifyShopItemIsStoredCorrectly()
        {
            await SeedTestData();

            var rodId = Guid.CreateVersion7();
            var rod = new FishingShopItem
            {
                Id = rodId,
                Name = "Test Rod",
                EquipmentSlot = EquipmentSlot.Rod,
                Cost = 100,
                BoostType = FishingBoostType.GeneralRarityBoost,
                BoostAmount = 0.5,
                MaxUses = null,
                Enabled = true
            };
            _context.FishingShopItems.Add(rod);
            await _context.SaveChangesAsync();

            // Retrieve and verify
            var retrieved = await _context.FishingShopItems.FindAsync(rodId);
            Assert.NotNull(retrieved);
            Assert.Equal(FishingBoostType.GeneralRarityBoost, retrieved.BoostType);
            Assert.Equal(0.5, retrieved.BoostAmount);
        }

        #endregion

        #region Fish Weight Tests

        [Fact]
        public async Task AddFishType_BaseWeightBelowPointZeroFive_PersistsRoundedValue()
        {
            var fishType = new FishType
            {
                Name = "Tiny Minnow",
                Rarity = FishRarity.Common,
                BaseWeight = 0.01,
                BaseGold = 1,
                Enabled = true
            };

            await _fishingService.AddFishType(fishType);

            var savedFish = await _context.FishTypes.SingleAsync(f => f.Name == "Tiny Minnow");
            Assert.Equal(0.01, savedFish.BaseWeight);
        }

        [Fact]
        public async Task AddFishType_NegativeBaseWeight_Throws()
        {
            var fishType = new FishType
            {
                Name = "Impossible Minnow",
                Rarity = FishRarity.Common,
                BaseWeight = -0.01,
                BaseGold = 1,
                Enabled = true
            };

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _fishingService.AddFishType(fishType));
        }

        [Fact]
        public void CalculateWeight_BasePointZeroFiveWithoutBoosts_StaysBelowPointZeroNine()
        {
            var fishType = new FishType
            {
                Name = "Small Fry",
                Rarity = FishRarity.Common,
                BaseWeight = 0.05,
                BaseGold = 1,
                Enabled = true
            };

            for (var stars = 1; stars <= 3; stars++)
            {
                for (var attempt = 0; attempt < 100; attempt++)
                {
                    var weight = FishingCalculations.CalculateWeight(fishType, stars, new List<UserFishingBoost>());

                    Assert.InRange(weight, 0.01, 0.08);
                }
            }
        }

        #endregion

        #region Baseline Probability Tests

        [Fact]
        public async Task CalculateRarityProbabilities_NoBoosts_ReturnsBaselineProbabilities()
        {
            await SeedTestData();

            var result = await _analyticsService.CalculateRarityProbabilities(false, 1.0, new List<Guid>());

            Assert.NotNull(result);
            // Base weights: Common=50, Uncommon=30, Rare=15, Epic=4, Legendary=1
            // Total = 100
            Assert.Equal(50.0, result.Probabilities[FishRarity.Common], 2);
            Assert.Equal(30.0, result.Probabilities[FishRarity.Uncommon], 2);
            Assert.Equal(15.0, result.Probabilities[FishRarity.Rare], 2);
            Assert.Equal(4.0, result.Probabilities[FishRarity.Epic], 2);
            Assert.Equal(1.0, result.Probabilities[FishRarity.Legendary], 2);
        }

        #endregion

        #region Single Boost Type Tests

        [Fact]
        public async Task CalculateRarityProbabilities_SingleGeneralRarityBoost_IncreasesNonCommonRarities()
        {
            await SeedTestData();

            var rodId = Guid.CreateVersion7();
            var rod = new FishingShopItem
            {
                Id = rodId,
                Name = "Basic Rod",
                EquipmentSlot = EquipmentSlot.Rod,
                Cost = 100,
                BoostType = FishingBoostType.GeneralRarityBoost,
                BoostAmount = 0.5, // +50%
                MaxUses = null
            };
            _context.FishingShopItems.Add(rod);
            await _context.SaveChangesAsync();

            var result = await _analyticsService.CalculateRarityProbabilities(false, 1.0, new List<Guid> { rod.Id });

            // With progressive scaling (+50% boost):
            // Common=50, Uncommon=30*1.25=37.5, Rare=15*1.5=22.5, Epic=4*1.75=7.0, Legendary=1*2.0=2.0 -> Total=119
            Assert.True(result.Probabilities[FishRarity.Common] < 50.0, "Common should decrease as percentage");
            Assert.True(result.Probabilities[FishRarity.Uncommon] > 30.0, "Uncommon should increase");
            Assert.True(result.Probabilities[FishRarity.Rare] > 15.0, "Rare should increase");
            Assert.True(result.Probabilities[FishRarity.Legendary] > 1.0, "Legendary should increase");

            Assert.Equal(50.0 / 119.0 * 100.0, result.Probabilities[FishRarity.Common], 1);
            Assert.Equal(37.5 / 119.0 * 100.0, result.Probabilities[FishRarity.Uncommon], 1);
            Assert.Equal(22.5 / 119.0 * 100.0, result.Probabilities[FishRarity.Rare], 1);
            Assert.Equal(7.0 / 119.0 * 100.0, result.Probabilities[FishRarity.Epic], 1);
            Assert.Equal(2.0 / 119.0 * 100.0, result.Probabilities[FishRarity.Legendary], 1);
        }

        #endregion

        #region Multi-Boost Equipment Tests (Tackle Box)

        [Fact]
        public async Task CalculateRarityProbabilities_TackleBoxWithDualBoosts_AppliesOnlyRarityBoost()
        {
            await SeedTestData();

            // Tackle box with GeneralRarityBoost + WeightBoost
            // WeightBoost should NOT affect rarity probabilities
            var tackleBoxId = Guid.CreateVersion7();
            var tackleBox = new FishingShopItem
            {
                Id = tackleBoxId,
                Name = "Advanced Tackle Box",
                EquipmentSlot = EquipmentSlot.TackleBox,
                Cost = 500,
                BoostType = FishingBoostType.GeneralRarityBoost,
                BoostAmount = 0.3, // +30%
                BoostType2 = FishingBoostType.WeightBoost,
                BoostAmount2 = 0.25, // +25% (should not affect rarity)
                MaxUses = null
            };
            _context.FishingShopItems.Add(tackleBox);
            await _context.SaveChangesAsync();

            var result = await _analyticsService.CalculateRarityProbabilities(false, 1.0, new List<Guid> { tackleBox.Id });

            // With progressive scaling (+30% boost):
            // Common=50, Uncommon=30*1.15=34.5, Rare=15*1.3=19.5, Epic=4*1.45=5.8, Legendary=1*1.6=1.6 -> Total=111.4
            Assert.Equal(50.0 / 111.4 * 100.0, result.Probabilities[FishRarity.Common], 1);
            Assert.Equal(34.5 / 111.4 * 100.0, result.Probabilities[FishRarity.Uncommon], 1);
            Assert.Equal(19.5 / 111.4 * 100.0, result.Probabilities[FishRarity.Rare], 1);
            Assert.Equal(5.8 / 111.4 * 100.0, result.Probabilities[FishRarity.Epic], 1);
            Assert.Equal(1.6 / 111.4 * 100.0, result.Probabilities[FishRarity.Legendary], 1);
        }

        [Fact]
        public async Task CalculateRarityProbabilities_TackleBoxWithTripleBoosts_AppliesBothRarityBoosts()
        {
            await SeedTestData();

            // Item with 3 boosts: 2 GeneralRarityBoosts + 1 WeightBoost
            var ultimateBoxId = Guid.CreateVersion7();
            var ultimateBox = new FishingShopItem
            {
                Id = ultimateBoxId,
                Name = "Ultimate Tackle Box",
                EquipmentSlot = EquipmentSlot.TackleBox,
                Cost = 1000,
                BoostType = FishingBoostType.GeneralRarityBoost,
                BoostAmount = 0.4, // +40%
                BoostType2 = FishingBoostType.WeightBoost,
                BoostAmount2 = 0.3, // +30% (should not affect rarity)
                BoostType3 = FishingBoostType.GeneralRarityBoost,
                BoostAmount3 = 0.2, // +20%
                MaxUses = null
            };
            _context.FishingShopItems.Add(ultimateBox);
            await _context.SaveChangesAsync();

            var result = await _analyticsService.CalculateRarityProbabilities(false, 1.0, new List<Guid> { ultimateBox.Id });

            // Progressive multiplicative stacking (+40% and +20%):
            // Uncommon: 30 * 1.2 * 1.1 = 39.6, Rare: 15 * 1.4 * 1.2 = 25.2, Epic: 4 * 1.6 * 1.3 = 8.32, Legendary: 1 * 1.8 * 1.4 = 2.52
            // Total = 50 + 39.6 + 25.2 + 8.32 + 2.52 = 125.64
            Assert.Equal(50.0 / 125.64 * 100.0, result.Probabilities[FishRarity.Common], 1);
            Assert.Equal(39.6 / 125.64 * 100.0, result.Probabilities[FishRarity.Uncommon], 1);
            Assert.Equal(25.2 / 125.64 * 100.0, result.Probabilities[FishRarity.Rare], 1);
            Assert.Equal(8.32 / 125.64 * 100.0, result.Probabilities[FishRarity.Epic], 1);
            Assert.Equal(2.52 / 125.64 * 100.0, result.Probabilities[FishRarity.Legendary], 1);
        }

        #endregion

        #region Multiple Equipment Stacking Tests

        [Fact]
        public async Task CalculateRarityProbabilities_MultipleItems_BoostsStackMultiplicatively()
        {
            await SeedTestData();

            var rod = new FishingShopItem
            {
                Id = Guid.CreateVersion7(),
                Name = "Master Rod",
                EquipmentSlot = EquipmentSlot.Rod,
                Cost = 300,
                BoostType = FishingBoostType.GeneralRarityBoost,
                BoostAmount = 0.3, // +30%
                MaxUses = null
            };

            var reel = new FishingShopItem
            {
                Id = Guid.CreateVersion7(),
                Name = "Precision Reel",
                EquipmentSlot = EquipmentSlot.Reel,
                Cost = 250,
                BoostType = FishingBoostType.StarBoost, // Should not affect rarity
                BoostAmount = 0.2,
                BoostType2 = FishingBoostType.GeneralRarityBoost,
                BoostAmount2 = 0.1, // +10%
                MaxUses = null
            };

            _context.FishingShopItems.AddRange(rod, reel);
            await _context.SaveChangesAsync();

            var result = await _analyticsService.CalculateRarityProbabilities(false, 1.0, new List<Guid> { rod.Id, reel.Id });

            // Progressive multiplicative stacking (+30% and +10%):
            // Uncommon: 30 * 1.15 * 1.05 = 36.225, Rare: 15 * 1.3 * 1.1 = 21.45, Epic: 4 * 1.45 * 1.15 = 6.67, Legendary: 1 * 1.6 * 1.2 = 1.92
            // Total = 50 + 36.225 + 21.45 + 6.67 + 1.92 = 116.265
            Assert.Equal(50.0 / 116.265 * 100.0, result.Probabilities[FishRarity.Common], 1);
            Assert.Equal(36.225 / 116.265 * 100.0, result.Probabilities[FishRarity.Uncommon], 1);
            Assert.Equal(21.45 / 116.265 * 100.0, result.Probabilities[FishRarity.Rare], 1);
            Assert.Equal(6.67 / 116.265 * 100.0, result.Probabilities[FishRarity.Epic], 1);
            Assert.Equal(1.92 / 116.265 * 100.0, result.Probabilities[FishRarity.Legendary], 1);
        }

        #endregion

        #region Global Boost Mode Tests

        [Fact]
        public async Task CalculateRarityProbabilities_GlobalBoostMode_MultipliesNonCommonRarities()
        {
            await SeedTestData();

            var result = await _analyticsService.CalculateRarityProbabilities(true, 5.0, new List<Guid>());

            // With 5x global boost: Uncommon=30*5=150, Rare=15*5=75, Epic=4*5=20, Legendary=1*5=5
            // Common stays 50
            // Total = 50 + 150 + 75 + 20 + 5 = 300
            // Percentages: Common=16.67%, Uncommon=50%, Rare=25%, Epic=6.67%, Legendary=1.67%
            Assert.Equal(16.67, result.Probabilities[FishRarity.Common], 1);
            Assert.Equal(50.0, result.Probabilities[FishRarity.Uncommon], 1);
            Assert.Equal(25.0, result.Probabilities[FishRarity.Rare], 1);
            Assert.Equal(6.67, result.Probabilities[FishRarity.Epic], 1);
            Assert.Equal(1.67, result.Probabilities[FishRarity.Legendary], 1);
        }

        [Fact]
        public async Task CalculateRarityProbabilities_GlobalBoostWithEquipment_BothApply()
        {
            await SeedTestData();

            var rod = new FishingShopItem
            {
                Id = Guid.CreateVersion7(),
                Name = "Epic Rod",
                EquipmentSlot = EquipmentSlot.Rod,
                Cost = 500,
                BoostType = FishingBoostType.GeneralRarityBoost,
                BoostAmount = 0.5, // +50%
                MaxUses = null
            };
            _context.FishingShopItems.Add(rod);
            await _context.SaveChangesAsync();

            var result = await _analyticsService.CalculateRarityProbabilities(true, 3.0, new List<Guid> { rod.Id });

            // Global 3x + Progressive +50%:
            // Uncommon=90*1.25=112.5, Rare=45*1.5=67.5, Epic=12*1.75=21, Legendary=3*2.0=6, Common=50 -> Total=257
            Assert.Equal(50.0 / 257.0 * 100.0, result.Probabilities[FishRarity.Common], 1);
            Assert.Equal(112.5 / 257.0 * 100.0, result.Probabilities[FishRarity.Uncommon], 1);
            Assert.Equal(67.5 / 257.0 * 100.0, result.Probabilities[FishRarity.Rare], 1);
            Assert.Equal(21.0 / 257.0 * 100.0, result.Probabilities[FishRarity.Epic], 1);
            Assert.Equal(6.0 / 257.0 * 100.0, result.Probabilities[FishRarity.Legendary], 1);
        }

        #endregion

        #region Catch Probabilities Consistency Tests

        [Fact]
        public async Task CalculateProbabilities_BoostModeConsistency_BetweenMethods()
        {
            await SeedTestData();

            var rod = new FishingShopItem
            {
                Id = Guid.CreateVersion7(),
                Name = "Test Rod",
                EquipmentSlot = EquipmentSlot.Rod,
                Cost = 100,
                BoostType = FishingBoostType.GeneralRarityBoost,
                BoostAmount = 0.2,
                MaxUses = null
            };
            _context.FishingShopItems.Add(rod);
            await _context.SaveChangesAsync();

            var rarityProbs = await _analyticsService.CalculateRarityProbabilities(true, 5.0, new List<Guid> { rod.Id });
            var fishProbs = await _analyticsService.CalculateCatchProbabilities(true, 5.0, new List<Guid> { rod.Id });

            Assert.NotNull(rarityProbs);
            Assert.NotNull(fishProbs);
            Assert.NotEmpty(fishProbs);

            // For each rarity, sum of all fish OverallChance should equal the rarity tier probability
            foreach (var rarity in rarityProbs.Probabilities.Keys)
            {
                var fishInRarity = fishProbs.Values.Where(f => f.Rarity == rarity).ToList();
                if (fishInRarity.Any())
                {
                    var totalFishChance = fishInRarity.Sum(f => f.OverallChance);
                    Assert.Equal(rarityProbs.Probabilities[rarity], totalFishChance, 1);
                }
            }
        }

        [Fact]
        public async Task CalculateCatchProbabilities_AppliesAllBoostTypes()
        {
            await SeedTestData();

            var tackleBox = new FishingShopItem
            {
                Id = Guid.CreateVersion7(),
                Name = "Pro Tackle Box",
                EquipmentSlot = EquipmentSlot.TackleBox,
                Cost = 750,
                BoostType = FishingBoostType.GeneralRarityBoost,
                BoostAmount = 0.3,
                BoostType2 = FishingBoostType.WeightBoost,
                BoostAmount2 = 0.2,
                BoostType3 = FishingBoostType.GeneralRarityBoost,
                BoostAmount3 = 0.15,
                MaxUses = null
            };
            _context.FishingShopItems.Add(tackleBox);
            await _context.SaveChangesAsync();

            var result = await _analyticsService.CalculateCatchProbabilities(false, 1.0, new List<Guid> { tackleBox.Id });

            Assert.NotNull(result);
            Assert.NotEmpty(result);

            // Verify legendary fish has higher chance than baseline
            var legendaryFish = result.Values.FirstOrDefault(f => f.Rarity == FishRarity.Legendary);
            Assert.NotNull(legendaryFish);
            // With both rarity boosts (1.3 * 1.15 = 1.495), legendary should be ~1.495% of total
            Assert.True(legendaryFish.RarityChance > 1.0, $"Legendary rarity chance was {legendaryFish.RarityChance}%");
        }

        #endregion

        #region Specific Fish Boost Tests

        [Fact]
        public async Task CalculateCatchProbabilities_SpecificFishBoost_IncreasesWithinRarityChance()
        {
            await SeedTestData();

            var rareSalmonFish = await _context.FishTypes.FirstAsync(f => f.Name == "Rare Salmon");
            var salmonBait = new FishingShopItem
            {
                Id = Guid.CreateVersion7(),
                Name = "Salmon Bait",
                EquipmentSlot = EquipmentSlot.Bait,
                Cost = 100,
                BoostType = FishingBoostType.SpecificFishBoost,
                BoostAmount = 1.0, // +100% within-rarity weight for salmon
                TargetFishTypeId = rareSalmonFish.Id, // Rare Salmon
                IsConsumable = true,
                MaxUses = 5
            };
            _context.FishingShopItems.Add(salmonBait);
            await _context.SaveChangesAsync();

            var result = await _analyticsService.CalculateCatchProbabilities(false, 1.0, new List<Guid> { salmonBait.Id });

            var rareSalmon = result.Values.FirstOrDefault(f => f.FishName == "Rare Salmon");
            Assert.NotNull(rareSalmon);

            // Single-fish cross-rarity SpecificFishBoost (+100% = 2x on Rare Salmon only):
            // Rare Salmon weight doubles from 15 to 30 out of 115 total -> 30 / 115 = 26.087%
            Assert.Equal(30.0 / 115.0 * 100.0, rareSalmon.RarityChance, 1);
            Assert.Equal(30.0 / 115.0 * 100.0, rareSalmon.OverallChance, 1);
        }

        [Fact]
        public async Task CalculateCatchProbabilities_SpecificFishBoost_IncreasesWithinRarityWhenMultipleFishInTier()
        {
            await SeedTestData();

            var commonBassFish = await _context.FishTypes.FirstAsync(f => f.Name == "Common Bass");
            var commonBass2Id = Guid.CreateVersion7();
            var commonBass2 = new FishType
            {
                Id = commonBass2Id,
                Name = "Common Bass 2",
                Rarity = FishRarity.Common,
                BaseWeight = 2.0,
                BaseGold = 10,
                Enabled = true
            };
            _context.FishTypes.Add(commonBass2);
            await _context.SaveChangesAsync();

            var bassBait = new FishingShopItem
            {
                Id = Guid.CreateVersion7(),
                Name = "Bass Bait",
                EquipmentSlot = EquipmentSlot.Bait,
                Cost = 100,
                BoostType = FishingBoostType.SpecificFishBoost,
                BoostAmount = 1.0, // +100% within-rarity weight for bass (ID 1)
                TargetFishTypeId = commonBassFish.Id, // Common Bass
                IsConsumable = true,
                MaxUses = 5
            };
            _context.FishingShopItems.Add(bassBait);
            await _context.SaveChangesAsync();

            var result = await _analyticsService.CalculateCatchProbabilities(false, 1.0, new List<Guid> { bassBait.Id });

            var bass = result.Values.FirstOrDefault(f => f.FishId == commonBassFish.Id);
            var bass2 = result.Values.FirstOrDefault(f => f.FishId == commonBass2Id);
            Assert.NotNull(bass);
            Assert.NotNull(bass2);

            // Rarity chance is unchanged — still baseline Common %
            Assert.Equal(bass.RarityChance, bass2.RarityChance, 1);

            // Bass has 2x within-rarity weight vs bass2 (weight 2 vs weight 1 = 66.7% vs 33.3%)
            Assert.True(bass.WithinRarityChance > bass2.WithinRarityChance,
                $"Boosted bass should have higher within-rarity chance. Bass: {bass.WithinRarityChance:F2}%, Bass2: {bass2.WithinRarityChance:F2}%");

            // Overall chance should reflect that skew
            Assert.True(bass.OverallChance > bass2.OverallChance,
                $"Boosted bass should have higher overall chance. Bass: {bass.OverallChance:F2}%, Bass2: {bass2.OverallChance:F2}%");
        }

        [Fact]
        public async Task CalculateCatchProbabilities_MultipleSpecificBoostsSameFish_Stack()
        {
            await SeedTestData();

            var commonBassFish = await _context.FishTypes.FirstAsync(f => f.Name == "Common Bass");
            var commonBass2Id = Guid.CreateVersion7();
            var commonBass2 = new FishType
            {
                Id = commonBass2Id,
                Name = "Common Bass 2",
                Rarity = FishRarity.Common,
                BaseWeight = 2.0,
                BaseGold = 10,
                Enabled = true
            };
            _context.FishTypes.Add(commonBass2);

            var bassBait = new FishingShopItem
            {
                Id = Guid.CreateVersion7(),
                Name = "Bass Bait",
                EquipmentSlot = EquipmentSlot.Bait,
                Cost = 100,
                BoostType = FishingBoostType.SpecificFishBoost,
                BoostAmount = 0.5, // +50% weight multiplier
                TargetFishTypeId = commonBassFish.Id,
                IsConsumable = true,
                MaxUses = 5
            };

            var bassLure = new FishingShopItem
            {
                Id = Guid.CreateVersion7(),
                Name = "Bass Lure",
                EquipmentSlot = EquipmentSlot.Lure,
                Cost = 150,
                BoostType = FishingBoostType.SpecificFishBoost,
                BoostAmount = 0.75, // +75% weight multiplier
                TargetFishTypeId = commonBassFish.Id,
                IsConsumable = true,
                MaxUses = 3
            };

            _context.FishingShopItems.AddRange(bassBait, bassLure);
            await _context.SaveChangesAsync();

            // Single bait only
            var resultSingle = await _analyticsService.CalculateCatchProbabilities(false, 1.0, new List<Guid> { bassBait.Id });
            // Both bait + lure stacked
            var resultStacked = await _analyticsService.CalculateCatchProbabilities(false, 1.0, new List<Guid> { bassBait.Id, bassLure.Id });

            var bassSingle = resultSingle.Values.First(f => f.FishId == commonBassFish.Id);
            var bassStacked = resultStacked.Values.First(f => f.FishId == commonBassFish.Id);

            // Stacking two boosts should increase overall and within-rarity chance further
            Assert.True(bassStacked.WithinRarityChance > bassSingle.WithinRarityChance,
                $"Stacked boosts should give higher within-rarity chance. Single: {bassSingle.WithinRarityChance:F2}%, Stacked: {bassStacked.WithinRarityChance:F2}%");
            Assert.True(bassStacked.OverallChance > bassSingle.OverallChance,
                $"Stacked boosts should give higher overall chance. Single: {bassSingle.OverallChance:F2}%, Stacked: {bassStacked.OverallChance:F2}%");
        }

        #endregion

        #region Edge Cases and Safety Tests

        [Fact]
        public async Task CalculateRarityProbabilities_EmptyItemList_ReturnsBaseline()
        {
            await SeedTestData();

            var result = await _analyticsService.CalculateRarityProbabilities(false, 1.0, new List<Guid>());

            Assert.NotNull(result);
            Assert.Equal(50.0, result.Probabilities[FishRarity.Common], 2);
            Assert.Empty(result.ItemsEquipped);
        }

        [Fact]
        public async Task CalculateRarityProbabilities_NonExistentItemIds_IgnoresGracefully()
        {
            await SeedTestData();

            var result = await _analyticsService.CalculateRarityProbabilities(false, 1.0, new List<Guid> { Guid.NewGuid(), Guid.NewGuid() });

            Assert.NotNull(result);
            Assert.Equal(50.0, result.Probabilities[FishRarity.Common], 2);
        }

        #endregion

        #region Settings Tests

        [Fact]
        public async Task GetSettings_ReturnsSettings()
        {
            await SeedTestData();

            var settings = await _fishingService.GetSettings();

            Assert.NotNull(settings);
            Assert.True(settings.Enabled);
            Assert.Equal(2.0, settings.BoostModeRarityMultiplier);
        }

        #endregion

        #region Complex Combination Tests

        [Fact]
        public async Task ComplexScenario_MaxLoadout_CalculatesCorrectly()
        {
            await SeedTestData();

            // Simulate a full loadout with multiple items
            var items = new List<FishingShopItem>
            {
                new() { Id = Guid.CreateVersion7(), Name = "Epic Rod", EquipmentSlot = EquipmentSlot.Rod, Cost = 500,
                    BoostType = FishingBoostType.GeneralRarityBoost, BoostAmount = 0.35, MaxUses = null },
                new() { Id = Guid.CreateVersion7(), Name = "Pro Reel", EquipmentSlot = EquipmentSlot.Reel, Cost = 400,
                    BoostType = FishingBoostType.StarBoost, BoostAmount = 0.25,
                    BoostType2 = FishingBoostType.GeneralRarityBoost, BoostAmount2 = 0.15, MaxUses = null },
                new() { Id = Guid.CreateVersion7(), Name = "Ultimate Tackle Box", EquipmentSlot = EquipmentSlot.TackleBox, Cost = 1000,
                    BoostType = FishingBoostType.GeneralRarityBoost, BoostAmount = 0.3,
                    BoostType2 = FishingBoostType.WeightBoost, BoostAmount2 = 0.25,
                    BoostType3 = FishingBoostType.GeneralRarityBoost, BoostAmount3 = 0.1, MaxUses = null }
            };
            _context.FishingShopItems.AddRange(items);
            await _context.SaveChangesAsync();

            var itemIds = items.Select(i => i.Id).ToList();
            var result = await _analyticsService.CalculateRarityProbabilities(false, 1.0, itemIds);

            // Progressive multiplicative stacking (+35%, +15%, +30%, +10%):
            var uW = 30.0 * 1.175 * 1.075 * 1.15 * 1.05;
            var rW = 15.0 * 1.35 * 1.15 * 1.30 * 1.10;
            var eW = 4.0 * 1.525 * 1.225 * 1.45 * 1.15;
            var lW = 1.0 * 1.70 * 1.30 * 1.60 * 1.20;
            var tot = 50.0 + uW + rW + eW + lW;
            Assert.Equal(50.0 / tot * 100.0, result.Probabilities[FishRarity.Common], 1);
            Assert.Equal(uW / tot * 100.0, result.Probabilities[FishRarity.Uncommon], 1);
            Assert.Equal(rW / tot * 100.0, result.Probabilities[FishRarity.Rare], 1);
            Assert.Equal(eW / tot * 100.0, result.Probabilities[FishRarity.Epic], 1);
            Assert.Equal(lW / tot * 100.0, result.Probabilities[FishRarity.Legendary], 1);
        }

        [Fact]
        public async Task ComplexScenario_GlobalBoostPlusMaxLoadout_CalculatesCorrectly()
        {
            await SeedTestData();

            var rod = new FishingShopItem
            {
                Id = Guid.CreateVersion7(),
                Name = "Legendary Rod",
                EquipmentSlot = EquipmentSlot.Rod,
                Cost = 1000,
                BoostType = FishingBoostType.GeneralRarityBoost,
                BoostAmount = 0.5,
                MaxUses = null
            };

            var tackleBox = new FishingShopItem
            {
                Id = Guid.CreateVersion7(),
                Name = "Legendary Tackle Box",
                EquipmentSlot = EquipmentSlot.TackleBox,
                Cost = 1500,
                BoostType = FishingBoostType.GeneralRarityBoost,
                BoostAmount = 0.4,
                BoostType2 = FishingBoostType.WeightBoost,
                BoostAmount2 = 0.35,
                BoostType3 = FishingBoostType.GeneralRarityBoost,
                BoostAmount3 = 0.25,
                MaxUses = null
            };

            _context.FishingShopItems.AddRange(rod, tackleBox);
            await _context.SaveChangesAsync();

            var result = await _analyticsService.CalculateRarityProbabilities(true, 10.0, new List<Guid> { rod.Id, tackleBox.Id });

            // Global 10x + Progressive (+50%, +40%, +25%):
            var uW = 30.0 * 10.0 * 1.25 * 1.20 * 1.125;
            var rW = 15.0 * 10.0 * 1.50 * 1.40 * 1.25;
            var eW = 4.0 * 10.0 * 1.75 * 1.60 * 1.375;
            var lW = 1.0 * 10.0 * 2.00 * 1.80 * 1.50;
            var tot = 50.0 + uW + rW + eW + lW;
            Assert.Equal(50.0 / tot * 100.0, result.Probabilities[FishRarity.Common], 1);
            Assert.Equal(uW / tot * 100.0, result.Probabilities[FishRarity.Uncommon], 1);
            Assert.Equal(rW / tot * 100.0, result.Probabilities[FishRarity.Rare], 1);
            Assert.Equal(eW / tot * 100.0, result.Probabilities[FishRarity.Epic], 1);
            Assert.Equal(lW / tot * 100.0, result.Probabilities[FishRarity.Legendary], 1);
        }

        #endregion

        #region Bug Fix Validation Tests

        [Fact]
        public async Task CalculateCatchProbabilities_DuplicateFishNames_UsesFishIdAsKey()
        {
            await SeedTestData();

            var id10 = Guid.CreateVersion7();
            var id11 = Guid.CreateVersion7();
            // Add two fish with the same name but different IDs to test the dictionary key collision fix
            var duplicateNameFish = new List<FishType>
            {
                new() { Id = id10, Name = "Duplicate Bass", Rarity = FishRarity.Common, BaseWeight = 8.0, BaseGold = 40, Enabled = true },
                new() { Id = id11, Name = "Duplicate Bass", Rarity = FishRarity.Uncommon, BaseWeight = 12.0, BaseGold = 80, Enabled = true }
            };
            _context.FishTypes.AddRange(duplicateNameFish);
            await _context.SaveChangesAsync();

            var result = await _analyticsService.CalculateCatchProbabilities(new List<Guid>());

            // Verify that both fish are present in the result using fish ID as key (not name)
            Assert.True(result.ContainsKey(id10), "Fish with ID 10 should be present in results");
            Assert.True(result.ContainsKey(id11), "Fish with ID 11 should be present in results");

            // Verify that both fish maintain their distinct properties
            Assert.Equal("Duplicate Bass", result[id10].FishName);
            Assert.Equal("Duplicate Bass", result[id11].FishName);
            Assert.Equal(FishRarity.Common, result[id10].Rarity);
            Assert.Equal(FishRarity.Uncommon, result[id11].Rarity);

            // Verify no data loss - both fish should have different probabilities due to different rarities
            Assert.NotEqual(result[id10].OverallChance, result[id11].OverallChance);
        }

        [Fact]
        public async Task SelectRandomFish_SpecificFishBoostOnBoostType2_AppliesToCorrectFish()
        {
            await SeedTestData();

            var commonBassFish = await _context.FishTypes.FirstAsync(f => f.Name == "Common Bass");
            // Create specific fish boost item with BoostType2
            var specificFishBoost = new FishingShopItem
            {
                Id = Guid.CreateVersion7(),
                Name = "Bass Hunter Lure",
                EquipmentSlot = EquipmentSlot.Hook,
                Cost = 200,
                BoostType = FishingBoostType.WeightBoost, // Primary boost: weight
                BoostAmount = 0.1,
                BoostType2 = FishingBoostType.SpecificFishBoost, // Secondary boost: specific fish
                BoostAmount2 = 2.0, // +200% within-rarity weight for bass
                TargetFishTypeId = commonBassFish.Id, // Common Bass
                MaxUses = null
            };
            _context.FishingShopItems.Add(specificFishBoost);
            await _context.SaveChangesAsync();

            // Deterministic check (avoids Monte-Carlo sampling flakiness): Common tier has two fish
            // (Common Bass + Invalid Fish), so baseline within-rarity share is 50%, and a x3 weight
            // (1 + BoostAmount2 of 2.0) on bass shifts it to 3/(3+1) = 75%.
            var baseline = await _analyticsService.CalculateCatchProbabilities(false, 1.0, []);
            var boosted = await _analyticsService.CalculateCatchProbabilities(false, 1.0, [specificFishBoost.Id]);

            var baselineBass = baseline.Values.First(f => f.FishName == "Common Bass");
            var boostedBass = boosted.Values.First(f => f.FishName == "Common Bass");

            Assert.Equal(50.0, baselineBass.WithinRarityChance, 1);
            Assert.Equal(75.0, boostedBass.WithinRarityChance, 1);
        }

        [Fact]
        public async Task SelectRandomFish_SpecificFishBoostOnBoostType3_AppliesToCorrectFish()
        {
            await SeedTestData();

            var commonBassFish = await _context.FishTypes.FirstAsync(f => f.Name == "Common Bass");
            // Create specific fish boost item with BoostType3
            var specificFishBoost = new FishingShopItem
            {
                Id = Guid.CreateVersion7(),
                Name = "Bass Hunter Lure",
                EquipmentSlot = EquipmentSlot.Hook,
                Cost = 200,
                BoostType = FishingBoostType.WeightBoost, // Primary boost: weight
                BoostAmount = 0.1,
                BoostType3 = FishingBoostType.SpecificFishBoost, // Tertiary boost: specific fish
                BoostAmount3 = 2.0, // +200% within-rarity weight for bass
                TargetFishTypeId = commonBassFish.Id, // Common Bass
                MaxUses = null
            };
            _context.FishingShopItems.Add(specificFishBoost);
            await _context.SaveChangesAsync();

            // Deterministic check (avoids Monte-Carlo sampling flakiness): Common tier has two fish
            // (Common Bass + Invalid Fish), so baseline within-rarity share is 50%, and a x3 weight
            // (1 + BoostAmount3 of 2.0) on bass shifts it to 3/(3+1) = 75%.
            var baseline = await _analyticsService.CalculateCatchProbabilities(false, 1.0, []);
            var boosted = await _analyticsService.CalculateCatchProbabilities(false, 1.0, [specificFishBoost.Id]);

            var baselineBass = baseline.Values.First(f => f.FishName == "Common Bass");
            var boostedBass = boosted.Values.First(f => f.FishName == "Common Bass");

            Assert.Equal(50.0, baselineBass.WithinRarityChance, 1);
            Assert.Equal(75.0, boostedBass.WithinRarityChance, 1);
        }

        [Fact]
        public async Task CalculateCatchProbabilities_ConsistentWithSelectRandomFish_BothUseFishId()
        {
            await SeedTestData();

            var commonBassFish = await _context.FishTypes.FirstAsync(f => f.Name == "Common Bass");
            var commonBass2Id = Guid.CreateVersion7();
            // Add a second Common fish so within-rarity weighting is meaningful
            var commonBass2 = new FishType
            {
                Id = commonBass2Id,
                Name = "Common Bass 2",
                Rarity = FishRarity.Common,
                BaseWeight = 2.0,
                BaseGold = 10,
                Enabled = true
            };
            _context.FishTypes.Add(commonBass2);

            var specificFishBoostId = Guid.CreateVersion7();
            // Add a specific fish boost to test consistency
            var specificFishBoost = new FishingShopItem
            {
                Id = specificFishBoostId,
                Name = "Bass Targeting Lure",
                EquipmentSlot = null, // Consumable
                Cost = 100,
                BoostType = FishingBoostType.SpecificFishBoost,
                BoostAmount = 3.0, // 300% within-rarity weight for bass
                TargetFishTypeId = commonBassFish.Id, // Common Bass
                MaxUses = 5
            };
            _context.FishingShopItems.Add(specificFishBoost);
            await _context.SaveChangesAsync();

            // Get probability calculations
            var probabilities = await _analyticsService.CalculateCatchProbabilities(new List<Guid> { specificFishBoostId });

            // Verify the result uses fish ID as key and includes all enabled fish
            var enabledFishIds = _context.FishTypes.Where(f => f.Enabled).Select(f => f.Id).ToList();
            foreach (var fishId in enabledFishIds)
            {
                Assert.True(probabilities.ContainsKey(fishId),
                    $"Probability calculation should include fish with ID {fishId}");
            }

            // Rarity chances are unchanged by SpecificFishBoost
            var bassProb = probabilities[commonBassFish.Id];   // Common Bass (boosted)
            var bass2Prob = probabilities[commonBass2Id]; // Common Bass 2 (unboosted, same rarity)
            Assert.Equal(bassProb.RarityChance, bass2Prob.RarityChance, 1);

            // The within-rarity boost should make bass significantly more likely than bass2
            // Bass weight = 4.0, bass2 weight = 1.0 → bass gets 4x within-rarity share
            Assert.True(bassProb.WithinRarityChance > bass2Prob.WithinRarityChance * 2,
                $"Bass with specific boost should have much higher within-rarity chance. Bass: {bassProb.WithinRarityChance:F2}%, Bass2: {bass2Prob.WithinRarityChance:F2}%");
            Assert.True(bassProb.OverallChance > bass2Prob.OverallChance * 2,
                $"Bass with specific boost should have much higher overall chance. Bass: {bassProb.OverallChance:F2}%, Bass2: {bass2Prob.OverallChance:F2}%");
        }

        #endregion
    }
}
