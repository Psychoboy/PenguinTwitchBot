using System.Net;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Fishing.PeopleFish;
using PenguinTwitchBot.Bot.Commands.Moderation;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.Test.Helpers;
using PenguinTwitchBot.TwitchApi.Models.Users;

namespace PenguinTwitchBot.Test.Bot.Commands.Fishing;

public sealed class PeopleFishServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _services;
    private readonly IPeopleFishStore _store = Substitute.For<IPeopleFishStore>();
    private readonly ITwitchService _twitch = Substitute.For<ITwitchService>();
    private readonly IKnownBots _knownBots = Substitute.For<IKnownBots>();
    private readonly IFishImageFiles _images = Substitute.For<IFishImageFiles>();
    private readonly List<string> _downloads = [];
    private readonly PeopleFishSettings _settings = new() { Enabled = true };
    private readonly PeopleFishService _service;

    public PeopleFishServiceTests()
    {
        _connection = SqliteTestDatabase.CreateConnection();
        _services = new ServiceCollection()
            .AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection))
            .AddScoped<IUnitOfWork, UnitOfWork>()
            .AddSingleton(_images)
            .BuildServiceProvider();
        _store.LoadAsync().Returns(_ => _settings);
        _twitch.GetUsersByIdsAsync(Arg.Any<IEnumerable<string>>()).Returns(new Dictionary<string, User>());
        _images.SaveAsync(Arg.Any<Stream>(), Arg.Any<string>()).Returns(call => call.ArgAt<string>(1) + ".webp");

        var http = Substitute.For<IHttpClientFactory>();
        http.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(new RecordingHandler(_downloads)));

        _service = new PeopleFishService(
            _services.GetRequiredService<IServiceScopeFactory>(), _store, _twitch, _knownBots,
            Substitute.For<IFishingService>(), http, NullLogger<PeopleFishService>.Instance, new FakeTimeProvider(Now));
    }

    [Fact]
    public async Task Sync_MakesOneFishPerPersonUsingTheHighestRole()
    {
        await AddViewers(
            Viewer("1", "modsub", mod: true, sub: true),
            Viewer("2", "vip", vip: true),
            Viewer("3", "sub", sub: true));

        var result = await _service.SyncAsync(refreshAvatars: false);

        Assert.Equal(3, result.Created);
        var fish = await PeopleFish();
        Assert.Equal(PeopleFishRoles.Moderator, fish["1"].PersonRole);
        Assert.Equal(FishRarity.Mythical, fish["1"].Rarity);
        Assert.Equal("Mods & VIPs", Assert.Single(fish["1"].Categories).Category);
        Assert.Equal(FishRarity.Legendary, fish["2"].Rarity);
        Assert.Equal("Subscribers", Assert.Single(fish["3"].Categories).Category);
    }

    [Fact]
    public async Task Sync_FallsBackToALowerRoleWhenTheHigherOneWasNotSeenRecently()
    {
        _settings.RoleSettings(PeopleFishRoles.Vip).SeenWithinDays = 7;
        _settings.RoleSettings(PeopleFishRoles.Subscriber).SeenWithinDays = 30;
        await AddViewers(Viewer("1", "vipsub", vip: true, sub: true, lastSeenDaysAgo: 10));

        await _service.SyncAsync(refreshAvatars: false);

        Assert.Equal(PeopleFishRoles.Subscriber, (await PeopleFish())["1"].PersonRole);
    }

    [Fact]
    public async Task Candidates_ExplainWhyPeopleAreLeftOut()
    {
        _settings.OptedOut.Add("1");
        _settings.RoleSettings(PeopleFishRoles.Moderator).Enabled = false;
        _knownBots.IsStreamerOrBot("botty").Returns(true);
        await AddViewers(
            Viewer("1", "optout", vip: true),
            Viewer("2", "banned", vip: true),
            Viewer("3", "botty", mod: true, vip: true),
            Viewer("4", "away", vip: true, lastSeenDaysAgo: 60),
            Viewer("5", "modonly", mod: true));
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.BannedViewers.Add(new BannedViewer { UserId = "2", Username = "banned" });
            await db.SaveChangesAsync();
        }

        var reasons = (await _service.GetCandidatesAsync()).ToDictionary(c => c.Viewer.UserId, c => c.Exclusion);
        var result = await _service.SyncAsync(refreshAvatars: false);

        Assert.Equal(PeopleFishExclusions.OptedOut, reasons["1"]);
        Assert.Equal(PeopleFishExclusions.Banned, reasons["2"]);
        Assert.Equal(PeopleFishExclusions.Bot, reasons["3"]);
        Assert.Equal(PeopleFishExclusions.NotSeenRecently, reasons["4"]);
        Assert.Equal(PeopleFishExclusions.RoleOff, reasons["5"]);
        Assert.Equal(0, result.Active);
        Assert.Empty(await PeopleFish());
    }

    [Fact]
    public async Task Sync_DisablesPeopleWhoLoseTheirRoleAndReusesTheFishWhenTheyComeBack()
    {
        await AddViewers(Viewer("1", "vip", vip: true));
        await _service.SyncAsync(refreshAvatars: false);
        var id = (await PeopleFish())["1"].Id;

        await SetVip("1", false);
        var removed = await _service.SyncAsync(refreshAvatars: false);
        Assert.Equal(1, removed.Disabled);
        Assert.False((await PeopleFish())["1"].Enabled);

        await SetVip("1", true);
        var back = await _service.SyncAsync(refreshAvatars: false);
        Assert.Equal(0, back.Created);
        var fish = (await PeopleFish())["1"];
        Assert.True(fish.Enabled);
        Assert.Equal(id, fish.Id);
    }

    [Fact]
    public async Task Sync_MovesSomeoneToTheirNewRolesCategory()
    {
        await AddViewers(Viewer("1", "vipsub", vip: true, sub: true));
        await _service.SyncAsync(refreshAvatars: false);

        await SetVip("1", false);
        await _service.SyncAsync(refreshAvatars: false);

        var fish = (await PeopleFish())["1"];
        Assert.Equal(PeopleFishRoles.Subscriber, fish.PersonRole);
        Assert.Equal("Subscribers", Assert.Single(fish.Categories).Category);
    }

    [Fact]
    public async Task Sync_WhenTurnedOff_DisablesEveryPeopleFish()
    {
        await AddViewers(Viewer("1", "vip", vip: true));
        await _service.SyncAsync(refreshAvatars: false);

        _settings.Enabled = false;
        await _service.SyncAsync(refreshAvatars: false);

        Assert.False((await PeopleFish())["1"].Enabled);
    }

    [Fact]
    public async Task Sync_KeepsOverriddenFields()
    {
        await AddViewers(Viewer("1", "vip", vip: true));
        await _service.SyncAsync(refreshAvatars: false);
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var row = await db.FishTypes.Include(f => f.Categories).SingleAsync(f => f.PersonUserId == "1");
            row.Name = "Custom";
            row.BaseGold = 5;
            row.PersonOverrides = PersonFishOverrides.Name | PersonFishOverrides.Gold;
            await db.SaveChangesAsync();
        }
        _settings.RoleSettings(PeopleFishRoles.Vip).BaseWeight = 99;

        await _service.SyncAsync(refreshAvatars: false);

        var fish = (await PeopleFish())["1"];
        Assert.Equal("Custom", fish.Name);
        Assert.Equal(5, fish.BaseGold);
        Assert.Equal(99, fish.BaseWeight);
    }

    [Fact]
    public async Task Sync_DownloadsNewAvatarsOnlyFromTwitchAndOnlyWhenChanged()
    {
        await AddViewers(Viewer("1", "vip", vip: true), Viewer("2", "evil", vip: true));
        Avatars(("1", "https://static-cdn.jtvnw.net/a.png"), ("2", "https://static-cdn.jtvnw.net.evil.com/a.png"));

        var first = await _service.SyncAsync(refreshAvatars: false);

        Assert.Equal(1, first.AvatarsUpdated);
        Assert.Equal(1, first.AvatarsFailed);
        Assert.Equal(["https://static-cdn.jtvnw.net/a.png"], _downloads);
        var fish = await PeopleFish();
        Assert.Equal("person_1.webp", fish["1"].ImageFileName);
        Assert.Equal("", fish["2"].ImageFileName);

        Avatars(("1", "https://static-cdn.jtvnw.net/a.png"));
        var unchanged = await _service.SyncAsync(refreshAvatars: true);
        Assert.Equal(0, unchanged.AvatarsUpdated);
        Assert.Single(_downloads);

        Avatars(("1", "https://static-cdn.jtvnw.net/b.png"));
        var changed = await _service.SyncAsync(refreshAvatars: true);
        Assert.Equal(1, changed.AvatarsUpdated);
        Assert.Equal("https://static-cdn.jtvnw.net/b.png", (await PeopleFish())["1"].PersonImageSource);
    }

    [Fact]
    public async Task Sync_LeavesAnOverriddenImageAlone()
    {
        await AddViewers(Viewer("1", "vip", vip: true));
        await _service.SyncAsync(refreshAvatars: false);
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var row = await db.FishTypes.SingleAsync(f => f.PersonUserId == "1");
            row.PersonOverrides = PersonFishOverrides.Image;
            await db.SaveChangesAsync();
        }
        Avatars(("1", "https://static-cdn.jtvnw.net/a.png"));

        await _service.SyncAsync(refreshAvatars: true);

        Assert.Empty(_downloads);
    }

    [Fact]
    public async Task Link_MakesAnExistingFishTheirsAndKeepsHowItWasMade()
    {
        await AddViewers(Viewer("1", "pesteh", mod: true));
        await _service.SyncAsync(refreshAvatars: false);
        var auto = (await PeopleFish())["1"].Id;
        var made = await AddFish(new FishType { Id = Guid.NewGuid(), Name = "Pesteh", Rarity = FishRarity.Epic, BaseGold = 42, ImageFileName = "pesteh.webp" });

        var suggestion = Assert.Single(await _service.GetLinkSuggestionsAsync());
        Assert.Equal((made, "1"), (suggestion.FishId, suggestion.UserId));

        Assert.Null(await _service.LinkAsync(made, "1"));

        var fish = (await PeopleFish())["1"];
        Assert.Equal(made, fish.Id);
        Assert.Equal(PeopleFishRoles.Moderator, fish.PersonRole);
        Assert.Equal((FishRarity.Epic, 42, "pesteh.webp"), (fish.Rarity, fish.BaseGold, fish.ImageFileName));
        var old = await FishById(auto);
        Assert.Null(old.PersonUserId);
        Assert.False(old.Enabled);
        Assert.Empty(await _service.GetLinkSuggestionsAsync());
    }

    [Fact]
    public async Task Link_RefusesAFishThatIsAlreadySomeonesOrAnUnknownViewer()
    {
        await AddViewers(Viewer("1", "vip", vip: true));
        await _service.SyncAsync(refreshAvatars: false);
        var theirs = (await PeopleFish())["1"].Id;
        var other = await AddFish(new FishType { Id = Guid.NewGuid(), Name = "Bass" });

        Assert.NotNull(await _service.LinkAsync(theirs, "1"));
        Assert.NotNull(await _service.LinkAsync(other, "nobody"));
    }

    [Fact]
    public async Task Unlink_TurnsItBackIntoANormalFishAndTheSyncMakesThemANewOne()
    {
        await AddViewers(Viewer("1", "vip", vip: true));
        var made = await AddFish(new FishType { Id = Guid.NewGuid(), Name = "Custom" });
        await _service.LinkAsync(made, "1");

        Assert.True(await _service.UnlinkAsync(made));

        Assert.Null((await FishById(made)).PersonUserId);
        Assert.NotEqual(made, (await PeopleFish())["1"].Id);
    }

    [Fact]
    public async Task Reset_PutsTheChosenFieldsBackToTheRoleDefaults()
    {
        await AddViewers(Viewer("1", "vip", vip: true));
        var made = await AddFish(new FishType { Id = Guid.NewGuid(), Name = "Custom", BaseGold = 5, Rarity = FishRarity.Common });
        await _service.LinkAsync(made, "1");

        await _service.ResetAsync(made, PersonFishOverrides.Gold);
        var goldOnly = await FishById(made);
        Assert.Equal((600, FishRarity.Common, "Custom"), (goldOnly.BaseGold, goldOnly.Rarity, goldOnly.Name));

        Avatars(("1", "https://static-cdn.jtvnw.net/a.png"));
        await _service.ResetAsync(made, (PersonFishOverrides)63);
        var all = await FishById(made);
        Assert.Equal(PersonFishOverrides.None, all.PersonOverrides);
        Assert.Equal((FishRarity.Legendary, "vip", "person_1.webp"), (all.Rarity, all.Name, all.ImageFileName));
    }

    [Fact]
    public async Task OptingOut_DisablesTheirFish()
    {
        await AddViewers(Viewer("1", "vip", vip: true));
        await _service.SyncAsync(refreshAvatars: false);

        await _service.SetOptedOutAsync("1", true);
        Assert.False((await PeopleFish())["1"].Enabled);

        await _service.SetOptedOutAsync("1", false);
        Assert.True((await PeopleFish())["1"].Enabled);
    }

    [Fact]
    public async Task SaveSettings_KeepsOptOutsMadeSinceTheFormWasOpened()
    {
        _settings.OptedOut.Add("1");

        await _service.SaveSettingsAsync(new PeopleFishSettings { Enabled = true });

        await _store.Received().SaveAsync(Arg.Is<PeopleFishSettings>(s => s.OptedOut.SequenceEqual(new[] { "1" })));
    }

    [Fact]
    public async Task Sync_DoesNotOverwriteAnotherFishsPictureWithTheSameFileName()
    {
        var other = await AddFish(new FishType { Id = Guid.NewGuid(), Name = "person_1", ImageFileName = "person_1.webp" });
        await AddViewers(Viewer("1", "vip", vip: true));
        Avatars(("1", "https://static-cdn.jtvnw.net/a.png"));

        await _service.SyncAsync(refreshAvatars: false);

        var fish = (await PeopleFish())["1"];
        Assert.StartsWith("person_1_", fish.ImageFileName);
        Assert.Equal("person_1.webp", (await FishById(other)).ImageFileName);
    }

    [Fact]
    public async Task Sync_CountsAStalledAvatarDownloadAsFailedAndFinishes()
    {
        var http = Substitute.For<IHttpClientFactory>();
        http.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(new StallingHandler()));
        using var service = new PeopleFishService(
            _services.GetRequiredService<IServiceScopeFactory>(), _store, _twitch, _knownBots,
            Substitute.For<IFishingService>(), http, NullLogger<PeopleFishService>.Instance, new FakeTimeProvider(Now))
        {
            AvatarDownloadTimeout = TimeSpan.FromMilliseconds(100),
        };
        await AddViewers(Viewer("1", "vip", vip: true));
        Avatars(("1", "https://static-cdn.jtvnw.net/a.png"));

        var result = await service.SyncAsync(refreshAvatars: false).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal((0, 1), (result.AvatarsUpdated, result.AvatarsFailed));
    }

    [Theory]
    [InlineData("https://static-cdn.jtvnw.net/x.png", true)]
    [InlineData("https://STATIC-CDN.jtvnw.net/x.png", true)]
    [InlineData("http://static-cdn.jtvnw.net/x.png", false)]
    [InlineData("https://static-cdn.jtvnw.net.evil.com/x.png", false)]
    [InlineData("https://evil.com/static-cdn.jtvnw.net/x.png", false)]
    [InlineData("not a url", false)]
    public void IsTwitchAvatarUrl_OnlyAllowsTheTwitchImageHost(string url, bool expected) =>
        Assert.Equal(expected, PeopleFishService.IsTwitchAvatarUrl(url));

    private void Avatars(params (string Id, string Url)[] avatars) =>
        _twitch.GetUsersByIdsAsync(Arg.Any<IEnumerable<string>>()).Returns(avatars.ToDictionary(
            a => a.Id, a => new User(a.Id, "login" + a.Id, "Display" + a.Id, "", DateTime.UtcNow, a.Url)));

    private static Viewer Viewer(string id, string name, bool mod = false, bool vip = false, bool sub = false, int lastSeenDaysAgo = 1) => new()
    {
        UserId = id,
        Username = name,
        DisplayName = name,
        isMod = mod,
        isVip = vip,
        isSub = sub,
        LastSeen = Now.UtcDateTime.AddDays(-lastSeenDaysAgo),
    };

    private async Task AddViewers(params Viewer[] viewers)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Viewers.AddRange(viewers);
        await db.SaveChangesAsync();
    }

    private async Task SetVip(string userId, bool value)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.Viewers.SingleAsync(v => v.UserId == userId)).isVip = value;
        await db.SaveChangesAsync();
    }

    private async Task<Guid> AddFish(FishType fish)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.FishTypes.Add(fish);
        await db.SaveChangesAsync();
        return fish.Id;
    }

    private async Task<FishType> FishById(Guid id)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.FishTypes.Include(f => f.Categories).SingleAsync(f => f.Id == id);
    }

    private async Task<Dictionary<string, FishType>> PeopleFish()
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.FishTypes.Include(f => f.Categories).Where(f => f.PersonUserId != null)
            .ToDictionaryAsync(f => f.PersonUserId!);
    }

    public void Dispose()
    {
        _service.Dispose();
        _services.Dispose();
        _connection.Dispose();
    }

    private sealed class StallingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new StallingStream()) });
    }

    private sealed class StallingStream : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }

    private sealed class RecordingHandler(List<string> downloads) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            downloads.Add(request.RequestUri!.ToString());
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) });
        }
    }
}
