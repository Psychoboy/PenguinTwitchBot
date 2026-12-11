using System.Linq.Expressions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Services;

public class HomepageLayoutServiceTests
{
    private readonly ISettingsRepository _settings = Substitute.For<ISettingsRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly List<Setting> _stored = [];

    private HomepageLayoutService CreateService()
    {
        var scopeFactory = Substitute.For<IServiceScopeFactory>();
        var scope = Substitute.For<IServiceScope>();
        var provider = Substitute.For<IServiceProvider>();
        scopeFactory.CreateScope().Returns(scope);
        scope.ServiceProvider.Returns(provider);
        provider.GetService(typeof(IUnitOfWork)).Returns(_unitOfWork);
        _unitOfWork.Settings.Returns(_settings);
        _settings.GetAsync(Arg.Any<Expression<Func<Setting, bool>>>())
            .ReturnsForAnyArgs(_ => Task.FromResult(_stored.ToList()));
        return new HomepageLayoutService(scopeFactory);
    }

    [Fact]
    public async Task GetLayoutWithRevision_ReturnsDefaultLayoutWhenNothingSaved()
    {
        var (layout, revision) = await CreateService().GetLayoutWithRevisionAsync();

        Assert.Equal(HomepageLayoutService.DefaultRevision, revision);
        Assert.Equal(
            HomepageWidgetCatalog.CreateDefaultLayout().Widgets.Select(w => w.Type),
            layout.Widgets.Select(w => w.Type));
    }

    [Fact]
    public async Task GetLayoutWithRevision_RevisionTracksStoredJson()
    {
        _stored.Add(new Setting { Name = "HomepageLayout", StringSetting = """{"widgets":[{"type":"counters"}]}""" });

        var (layout, revision) = await CreateService().GetLayoutWithRevisionAsync();

        Assert.Equal(HomepageLayoutService.ComputeRevision(_stored[0].StringSetting), revision);
        Assert.NotEqual(HomepageLayoutService.DefaultRevision, revision);
        Assert.Equal("counters", Assert.Single(layout.Widgets).Type);
    }

    [Fact]
    public async Task TrySaveLayout_RejectsStaleRevision()
    {
        _stored.Add(new Setting { Name = "HomepageLayout", StringSetting = """{"widgets":[]}""" });

        var saved = await CreateService().TrySaveLayoutAsync(new HomepageLayoutConfig(), HomepageLayoutService.DefaultRevision);

        Assert.False(saved);
        await _unitOfWork.DidNotReceive().SaveChangesAsync();
    }

    [Fact]
    public async Task TrySaveLayout_SavesWhenRevisionMatches()
    {
        var saved = await CreateService().TrySaveLayoutAsync(
            new HomepageLayoutConfig { Widgets = [new HomepageWidgetConfig { Type = HomepageWidgetCatalog.Counters }] },
            HomepageLayoutService.DefaultRevision);

        Assert.True(saved);
        _settings.Received(1).Add(Arg.Is<Setting>(s => s.Name == "HomepageLayout" && s.StringSetting.Contains("counters")));
        await _unitOfWork.Received(1).SaveChangesAsync();
    }

    [Fact]
    public async Task TryResetLayout_RejectsStaleRevisionAndRemovesOtherwise()
    {
        var json = """{"widgets":[]}""";
        _stored.Add(new Setting { Name = "HomepageLayout", StringSetting = json });
        var service = CreateService();

        Assert.False(await service.TryResetLayoutAsync("stale"));
        Assert.True(await service.TryResetLayoutAsync(HomepageLayoutService.ComputeRevision(json)));

        _settings.Received(1).Remove(_stored[0]);
        await _unitOfWork.Received(1).SaveChangesAsync();
    }
}
