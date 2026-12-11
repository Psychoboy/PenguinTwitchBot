using System.Linq.Expressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PenguinTwitchBot.Bot.Commands.TTS;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Services;

public class GoogleVoiceCatalogServiceTests
{
    private sealed record Fixture(GoogleVoiceCatalogService Sut, List<Setting> Store, ITTSService Tts, IUnitOfWork Db, string ContentRoot);

    private static Fixture CreateSut(bool withCredentials = false)
    {
        var store = new List<Setting>();
        var db = Substitute.For<IUnitOfWork>();
        var settingsRepo = Substitute.For<ISettingsRepository>();
        db.Settings.Returns(settingsRepo);
        settingsRepo.GetAsync(Arg.Any<Expression<Func<Setting, bool>>>())
            .Returns(callInfo => Task.FromResult(store.Where(callInfo.Arg<Expression<Func<Setting, bool>>>().Compile()).ToList()));
        settingsRepo.AddAsync(Arg.Any<Setting>())
            .Returns(callInfo =>
            {
                store.Add(callInfo.Arg<Setting>());
                return ValueTask.FromResult<EntityEntry<Setting>>(null!);
            });

        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(IUnitOfWork)).Returns(db);
        var scope = Substitute.For<IServiceScope>();
        scope.ServiceProvider.Returns(serviceProvider);
        var scopeFactory = Substitute.For<IServiceScopeFactory>();
        scopeFactory.CreateScope().Returns(scope);

        var contentRoot = Path.Combine(Path.GetTempPath(), $"ptb-gtts-{Guid.NewGuid():N}");
        if (withCredentials)
        {
            Directory.CreateDirectory(contentRoot);
            File.WriteAllText(Path.Combine(contentRoot, "gtts.json"), "{}");
        }
        var environment = Substitute.For<IWebHostEnvironment>();
        environment.ContentRootPath.Returns(contentRoot);

        var tts = Substitute.For<ITTSService>();
        var sut = new GoogleVoiceCatalogService(environment, scopeFactory, tts, NullLogger<GoogleVoiceCatalogService>.Instance);
        return new Fixture(sut, store, tts, db, contentRoot);
    }

    private static RegisteredVoice Voice(string name, string language) =>
        new() { Type = BaseVoice.VoiceType.Google, Name = name, LanguageCode = language, Sex = BaseVoice.SexType.Female };

    [Fact]
    public void IsConfigured_FollowsCredentialFile()
    {
        var without = CreateSut();
        var with = CreateSut(withCredentials: true);
        try
        {
            Assert.False(without.Sut.IsConfigured);
            Assert.True(with.Sut.IsConfigured);
        }
        finally
        {
            Directory.Delete(with.ContentRoot, true);
        }
    }

    [Fact]
    public async Task GetAsync_ReturnsEmptyWhenNothingCached()
    {
        var fixture = CreateSut();

        var catalog = await fixture.Sut.GetAsync();

        Assert.Null(catalog.RefreshedUtc);
        Assert.Empty(catalog.Voices);
        await fixture.Tts.DidNotReceive().FetchGoogleVoicesAsync();
    }

    [Fact]
    public async Task GetAsync_IgnoresUnreadableCache()
    {
        var fixture = CreateSut();
        fixture.Store.Add(new Setting { Name = "GoogleTtsVoiceCatalog", StringSetting = "not json" });

        var catalog = await fixture.Sut.GetAsync();

        Assert.Empty(catalog.Voices);
    }

    [Fact]
    public async Task RefreshAsync_PersistsSortedVoicesThatSurviveARestart()
    {
        var fixture = CreateSut();
        fixture.Tts.FetchGoogleVoicesAsync().Returns([Voice("fr-FR-Neural2-A", "fr-FR"), Voice("en-US-Neural2-B", "en-US"), Voice("en-US-Neural2-A", "en-US")]);

        var refreshed = await fixture.Sut.RefreshAsync();

        Assert.Equal(["en-US-Neural2-A", "en-US-Neural2-B", "fr-FR-Neural2-A"], refreshed.Voices.Select(v => v.Name));
        Assert.NotNull(refreshed.RefreshedUtc);
        var setting = Assert.Single(fixture.Store);
        Assert.Equal(Setting.DataTypeEnum.String, setting.DataType);
        await fixture.Db.Received(1).SaveChangesAsync();

        var restarted = new GoogleVoiceCatalogService(
            Substitute.For<IWebHostEnvironment>(),
            ScopeFactoryFor(fixture.Db),
            Substitute.For<ITTSService>(),
            NullLogger<GoogleVoiceCatalogService>.Instance);
        var reloaded = await restarted.GetAsync();
        Assert.Equal(refreshed.Voices.Select(v => v.Name), reloaded.Voices.Select(v => v.Name));
        Assert.All(reloaded.Voices, v => Assert.Equal(BaseVoice.VoiceType.Google, v.Type));
        Assert.Equal(DateTimeKind.Utc, reloaded.RefreshedUtc!.Value.Kind);
    }

    [Fact]
    public async Task RefreshAsync_KeepsPreviousCatalogWhenGoogleFails()
    {
        var fixture = CreateSut();
        fixture.Tts.FetchGoogleVoicesAsync().Returns([Voice("en-US-Neural2-A", "en-US")]);
        var first = await fixture.Sut.RefreshAsync();

        fixture.Tts.FetchGoogleVoicesAsync().ThrowsAsync(new HttpRequestException("offline"));

        await Assert.ThrowsAsync<HttpRequestException>(() => fixture.Sut.RefreshAsync());
        var current = await fixture.Sut.GetAsync();
        Assert.Same(first, current);
    }

    private static IServiceScopeFactory ScopeFactoryFor(IUnitOfWork db)
    {
        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(IUnitOfWork)).Returns(db);
        var scope = Substitute.For<IServiceScope>();
        scope.ServiceProvider.Returns(serviceProvider);
        var scopeFactory = Substitute.For<IServiceScopeFactory>();
        scopeFactory.CreateScope().Returns(scope);
        return scopeFactory;
    }
}
