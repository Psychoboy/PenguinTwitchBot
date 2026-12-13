using LinqToDB.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Models;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.Test.Helpers;

namespace PenguinTwitchBot.Test.Bot.Core;

public sealed class LeaderboardsSearchTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _provider;

    public LeaderboardsSearchTests()
    {
        LinqToDBForEFTools.Initialize();
        _connection = SqliteTestDatabase.CreateConnection();
        var services = new ServiceCollection();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        _provider = services.BuildServiceProvider();

        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Viewers.AddRange(
            new Viewer { UserId = "1", Username = "penguinfan", DisplayName = "IcyWaddler" },
            new Viewer { UserId = "2", Username = "otheruser", DisplayName = "OtherUser" });
        db.ViewersTime.AddRange(
            new ViewerTime { UserId = "1", Username = "penguinfan", Time = 500 },
            new ViewerTime { UserId = "2", Username = "otheruser", Time = 900 });
        db.ViewerMessageCounts.AddRange(
            new ViewerMessageCount { UserId = "1", Username = "penguinfan", MessageCount = 50 },
            new ViewerMessageCount { UserId = "2", Username = "otheruser", MessageCount = 10 });
        db.SaveChanges();
    }

    public void Dispose()
    {
        _provider.Dispose();
        _connection.Dispose();
    }

    private Leaderboards Create()
    {
        var scopeFactory = _provider.GetRequiredService<IServiceScopeFactory>();
        return new Leaderboards(scopeFactory, new DisplayNameResolver(scopeFactory));
    }

    [Fact]
    public async Task DisplayNameResolver_RetriesMissesSoonButKeepsHitsCached()
    {
        var clock = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
        var resolver = new DisplayNameResolver(_provider.GetRequiredService<IServiceScopeFactory>(), clock);
        Assert.Empty(await resolver.ByUserIdsAsync(["3"]));
        Assert.Equal("IcyWaddler", (await resolver.ByUserIdsAsync(["1"]))["1"]);

        using (var scope = _provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Viewers.Add(new Viewer { UserId = "3", Username = "newbie", DisplayName = "Newbie" });
            (await db.Viewers.SingleAsync(v => v.UserId == "1")).DisplayName = "Renamed";
            await db.SaveChangesAsync();
        }

        clock.Advance(TimeSpan.FromSeconds(31));
        Assert.Equal("Newbie", (await resolver.ByUserIdsAsync(["3"]))["3"]);
        Assert.Equal("IcyWaddler", (await resolver.ByUserIdsAsync(["1"]))["1"]);
    }

    [Theory]
    [InlineData("waddler")]
    [InlineData("PENGUIN")]
    public async Task GetTime_MatchesDisplayNameOrUsernameCaseInsensitively(string search)
    {
        var result = await Create().GetTime(new PaginationFilter { Page = 0, Count = 10, Filter = search });

        var entry = Assert.Single(result.Data);
        Assert.Equal("IcyWaddler", entry.Name);
        Assert.Equal(2, entry.Rank);
        Assert.Equal(1, result.TotalItems);
    }

    [Fact]
    public async Task GetLoudest_MatchesDisplayName()
    {
        var result = await Create().GetLoudest(new PaginationFilter { Page = 0, Count = 10, Filter = "Icy" });

        var entry = Assert.Single(result.Data);
        Assert.Equal("IcyWaddler", entry.Name);
        Assert.Equal(1, entry.Rank);
        Assert.Equal(1, result.TotalItems);
    }
}
