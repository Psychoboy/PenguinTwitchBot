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

        public FishingCatchConditionsTests()
        {
            var services = new ServiceCollection();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            _serviceProvider = services.BuildServiceProvider();
            _context = _serviceProvider.GetRequiredService<ApplicationDbContext>();
            _context.FishTypes.Add(_fish);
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
            fishingService.GetSettings().Returns(new FishingSettings { BoostMode = boostMode, LineSnapChance = 0, RodSnapChance = 0 });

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
        }
    }
}
