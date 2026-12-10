using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Services;

public class SpaHostEndpointTests
{
    [Theory]
    [InlineData("/raidhistory")]
    [InlineData("/community/auto-shoutouts")]
    [InlineData("/blacklist")]
    [InlineData("/settings/channel-points")]
    [InlineData("/voices?tab=library")]
    [InlineData("/blacklist/3f2504e0-4f89-11d3-9a0c-0305e82c3301")]
    [InlineData("/viewplaylist/3f2504e0-4f89-11d3-9a0c-0305e82c3301")]
    [InlineData("/community/viewers")]
    [InlineData("/community/viewers/edit?name=someone")]
    [InlineData("/community/subscribers")]
    [InlineData("/community/connected-viewers")]
    [InlineData("/community/known-bots")]
    [InlineData("/community/quotes")]
    [InlineData("/settings/points")]
    [InlineData("/settings/loyalty-bonuses")]
    [InlineData("/settings/raidrewards")]
    [InlineData("/settings/announcements")]
    [InlineData("/obs/connections")]
    [InlineData("/tools/followers")]
    [InlineData("/settings/websockets")]
    [InlineData("/validation-status")]
    [InlineData("/backups")]
    [InlineData("/settings/updates")]
    [InlineData("/settings/bot-auth")]
    [InlineData("/settings/integrations")]
    [InlineData("/settings/app")]
    [InlineData("/settings/themes")]
    public void IsSpaRoute_RecognizesMigratedPages(string path)
    {
        Assert.True(SpaHostEndpoint.IsSpaRoute(path));
    }

    [Theory]
    [InlineData("/blacklist/not-a-guid")]
    [InlineData("/blacklist/3f2504e0-4f89-11d3-9a0c-0305e82c3301/extra")]
    [InlineData("/viewplaylist/")]
    [InlineData("/community/viewers/unknown")]
    [InlineData("/viewers")]
    public void IsSpaRoute_LeavesOtherPathsToBlazor(string path)
    {
        Assert.False(SpaHostEndpoint.IsSpaRoute(path));
    }
}
