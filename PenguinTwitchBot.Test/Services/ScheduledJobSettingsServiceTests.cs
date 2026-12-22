using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Services;

public class ScheduledJobSettingsServiceTests
{
    [Fact]
    public async Task CoreJobs_AreAlwaysEnabled()
    {
        var scopeFactory = Substitute.For<IServiceScopeFactory>();
        var settings = new ScheduledJobSettingsService(scopeFactory);

        Assert.True(await settings.GetJobEnabledAsync(IScheduledJobSettingsService.UpdateRolesJobName, false));
        scopeFactory.DidNotReceiveWithAnyArgs().CreateScope();
    }
}
