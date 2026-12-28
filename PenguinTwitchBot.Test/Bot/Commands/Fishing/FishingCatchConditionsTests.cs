using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Hubs;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Test.Helpers;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.Commands.Fishing
{
    public class FishingCatchConditionsTests : IDisposable
    {
        private readonly SqliteConnection _connection = SqliteTestDatabase.CreateConnection();
        private readonly ServiceProvider _serviceProvider;
        private readonly ApplicationDbContext _context;
        private readonly FishType _fish = new() { Id = Guid.CreateVersion7(), Name = "Minnow", Rarity = FishRarity.Common, BaseGold = 10, BaseWeight = 0.5, Enabled = true };
        private readonly FishType _pike = new() { Id = Guid.CreateVersion7(), Name = "Pike", Rarity = FishRarity.Common, BaseGold = 20, BaseWeight = 5, Enabled = true };

        public FishingCatchConditionsTests()
        {
            var services = new ServiceCollection();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            _serviceProvider = services.BuildServiceProvider();
            _context = _serviceProvider.GetRequiredService<ApplicationDbContext>();
            _context.FishTypes.AddRange(_fish, _pike);
            _context.SaveChanges();
        }

        public void Dispose()
        {
            _context.Dispose();
            _serviceProvider.Dispose();
            _connection.Dispose();
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(true, true)]
        public async Task Catch_RecordsWhichBonusesWereActive(bool frenzy, bool boostMode)
        {
            var fishingService = Substitute.For<IFishingService>();
            fishingService.GetAllFishTypes().Returns([_fish]);
            fishingService.GetSettings().Returns(new FishingSettings { BoostMode = boostMode, LineSnapChance = 0, RodSnapChance = 0, ExtraCatchChance = 0, PredatorChance = 0 });

            var inventory = Substitute.For<IFishingInventoryService>();
            inventory.GetUserEquippedItems("123").Returns([]);

            var frenzyService = Substitute.For<IFishingFrenzyService>();
            frenzyService.GetActiveFrenzy().Returns(frenzy ? new FishingFrenzyState { EndsAtUtc = DateTime.UtcNow.AddMinutes(5) } : null);

            var sut = new FishingGameplayService(
                _serviceProvider.GetRequiredService<IServiceScopeFactory>(),
                Substitute.For<ILogger<FishingGameplayService>>(),
                Substitute.For<IHubContext<MainHub>>(),
                fishingService,
                inventory,
                frenzyService);

            await sut.PerformFishingAttempt("123", "viewer");

            var saved = await _context.FishCatches.AsNoTracking().SingleAsync();
            Assert.Equal(frenzy, saved.FrenzyActive);
            Assert.Equal(boostMode, saved.BoostModeActive);
            Assert.False(saved.IsExtraCatch);
            Assert.Null(saved.EatenFishTypeId);
        }
    
        private IFishingService _lastFishingService = null!;

        private (FishingGameplayService Sut, IFishingInventoryService Inventory) Create(FishingSettings settings, List<FishType> fish)
        {
            var fishingService = _lastFishingService = Substitute.For<IFishingService>();
            fishingService.GetAllFishTypes().Returns(fish);
            fishingService.GetSettings().Returns(settings);
            var inventory = Substitute.For<IFishingInventoryService>();
            inventory.GetUserEquippedItems("123").Returns([]);
            inventory.ConsumeItemDurability(Arg.Any<string>(), Arg.Any<IEnumerable<Guid>>(), Arg.Any<double>()).Returns([]);
            var sut = new FishingGameplayService(
                _serviceProvider.GetRequiredService<IServiceScopeFactory>(),
                Substitute.For<ILogger<FishingGameplayService>>(),
                Substitute.For<IHubContext<MainHub>>(),
                fishingService,
                inventory);
            return (sut, inventory);
        }

        [Fact]
        public async Task ExtraCatch_SavesASecondCatchAndUsesGearOnce()
        {
            var (sut, inventory) = Create(new FishingSettings { LineSnapChance = 0, RodSnapChance = 0, ExtraCatchChance = 1, PredatorChance = 0 }, [_fish]);

            var result = await sut.PerformFishingAttempt("123", "viewer");

            Assert.False(result.IsExtraCatch);
            Assert.NotNull(result.ExtraCatch?.FishCatch);
            Assert.True(result.ExtraCatch!.IsExtraCatch);
            Assert.Null(result.ExtraCatch.ExtraCatch);
            Assert.Equal(2, await _context.FishCatches.CountAsync());
            Assert.Equal(result.ExtraCatch.FishCatch!.Id, (await _context.FishCatches.AsNoTracking().SingleAsync(x => x.IsExtraCatch == true)).Id);
            await inventory.Received(1).ConsumeItemUses("123", Arg.Any<IEnumerable<Guid>>());
            await inventory.Received(1).ConsumeItemDurability("123", Arg.Any<IEnumerable<Guid>>(), Arg.Any<double>());
        }

        [Fact]
        public async Task ExtraCatch_FailingAfterItIsSaved_IsStillReturnedForSettlement()
        {
            var (sut, inventory) = Create(new FishingSettings { LineSnapChance = 0, RodSnapChance = 0, ExtraCatchChance = 1, PredatorChance = 0 }, [_fish]);
            inventory.ConsumeItemDurability(Arg.Any<string>(), Arg.Any<IEnumerable<Guid>>(), Arg.Any<double>()).Returns(_ =>
            {
                _context.Database.ExecuteSqlRaw("DROP TABLE \"FishingTournaments\"");
                return new List<FishingBrokenItemInfo>();
            });

            var result = await sut.PerformFishingAttempt("123", "viewer", deferRewards: true);

            Assert.NotNull(result.ExtraCatch?.FishCatch);
            Assert.True(result.ExtraCatch!.IsExtraCatch);
            Assert.Equal(2, await _context.FishCatches.CountAsync());
        }

        [Fact]
        public async Task ExtraCatch_FailingAfterItIsSaved_KeepsTheFishItAte()
        {
            void RenameTable(string from, string to) => _context.Database.ExecuteSqlRaw($"ALTER TABLE \"{from}\" RENAME TO \"{to}\"");
            var (sut, inventory) = Create(new FishingSettings { LineSnapChance = 0, RodSnapChance = 0, ExtraCatchChance = 1, PredatorChance = 1 }, [_fish, _pike]);
            inventory.ConsumeItemDurability(Arg.Any<string>(), Arg.Any<IEnumerable<Guid>>(), Arg.Any<double>()).Returns(_ =>
            {
                RenameTable("FishingTournaments", "Hidden");
                return new List<FishingBrokenItemInfo>();
            });

            // Nothing eats a Pike, so cast until the extra catch hooks a Minnow.
            FishingAttemptResult extra;
            var casts = 0;
            do
            {
                extra = (await sut.PerformFishingAttempt("123", "viewer")).ExtraCatch!;
                RenameTable("Hidden", "FishingTournaments");
            } while (extra.FishCatch!.EatenFishTypeId == null && ++casts < 50);

            Assert.Equal(_fish.Id, extra.FishCatch.EatenFishTypeId);
            Assert.Equal(_fish.Id, extra.EatenFish?.Id);
        }

        [Fact]
        public async Task ExtraCatch_FailingAfterItIsSaved_IsStillPaidWithoutDeferredRewards()
        {
            var (sut, inventory) = Create(new FishingSettings { LineSnapChance = 0, RodSnapChance = 0, ExtraCatchChance = 1, PredatorChance = 0 }, [_fish]);
            inventory.ConsumeItemDurability(Arg.Any<string>(), Arg.Any<IEnumerable<Guid>>(), Arg.Any<double>()).Returns(_ =>
            {
                _context.Database.ExecuteSqlRaw("DROP TABLE \"FishingTournaments\"");
                return new List<FishingBrokenItemInfo>();
            });

            var result = await sut.PerformFishingAttempt("123", "viewer");

            Assert.NotNull(result.ExtraCatch?.FishCatch);
            var paid = _lastFishingService.ReceivedCalls()
                .Where(c => c.GetMethodInfo().Name == nameof(IFishingService.AddGoldToUser))
                .Select(c => (int)c.GetArguments()[2]!)
                .Order()
                .ToList();
            Assert.Equal(new[] { result.FishCatch!.GoldEarned, result.ExtraCatch!.FishCatch!.GoldEarned }.Order(), paid);
        }

        [Fact]
        public async Task DeferredSettlement_CanBeRetriedWhenTheGoldWriteFails()
        {
            var (sut, _) = Create(new FishingSettings(), [_fish]);
            var catchId = Guid.NewGuid();
            _lastFishingService.AddGoldToUser("123", "viewer", 25).Returns(Task.FromException<bool>(new InvalidOperationException("db down")), Task.FromResult(true));

            await Assert.ThrowsAsync<InvalidOperationException>(() => sut.AwardDeferredCatchRewardsAsync(catchId, "123", "viewer", 25, []));
            await sut.AwardDeferredCatchRewardsAsync(catchId, "123", "viewer", 25, []);
            await sut.AwardDeferredCatchRewardsAsync(catchId, "123", "viewer", 25, []);

            await _lastFishingService.Received(2).AddGoldToUser("123", "viewer", 25);
        }

        [Fact]
        public async Task Predator_KeepsOnlyTheBiggerFish()
        {
            var (sut, _) = Create(new FishingSettings { LineSnapChance = 0, RodSnapChance = 0, ExtraCatchChance = 0, PredatorChance = 1 }, [_fish, _pike]);

            var results = new List<FishingAttemptResult>();
            for (var i = 0; i < 20; i++) results.Add(await sut.PerformFishingAttempt("123", "viewer"));

            Assert.All(results, r => Assert.Equal(_pike.Id, r.FishCatch!.FishTypeId));
            Assert.All(results.Where(r => r.EatenFish != null), r => Assert.Equal(_fish.Id, r.EatenFish!.Id));
            Assert.Contains(results, r => r.EatenFish != null);
            Assert.Equal(20, await _context.FishCatches.CountAsync());
            var saved = await _context.FishCatches.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.EatenFishTypeId);
            Assert.All(results, r => Assert.Equal(r.EatenFish?.Id, saved[r.FishCatch!.Id]));
        }
    }
}
