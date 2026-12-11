using System.Reflection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Services;

public class SpaHostEndpointTests
{
    [Theory]
    [InlineData("/")]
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
    public void IsSpaRoute_RejectsUnknownPaths(string path)
    {
        Assert.False(SpaHostEndpoint.IsSpaRoute(path));
    }

    [Theory]
    [InlineData("/aliases", null, "/commands/aliases")]
    [InlineData("/ALIASES/", null, "/commands/aliases")]
    [InlineData("/timergroups", "?x=1", "/actions/timers?x=1")]
    [InlineData("/viewers/edit", "?name=someone", "/community/viewers/edit?name=someone")]
    [InlineData("/giveaway/manage", null, "/giveaway/draw")]
    [InlineData("/aliases/3f2504e0-4f89-11d3-9a0c-0305e82c3301", null, "/commands/aliases")]
    [InlineData("/commands/default/3f2504e0-4f89-11d3-9a0c-0305e82c3301", null, "/commands/default")]
    [InlineData("/audiocommands/3f2504e0-4f89-11d3-9a0c-0305e82c3301", "?a=b", "/actions/audiocommands?commandId=3f2504e0-4f89-11d3-9a0c-0305e82c3301&a=b")]
    public void GetLegacyRedirect_MapsOldBlazorUrls(string path, string? query, string expected)
    {
        Assert.Equal(expected, SpaHostEndpoint.GetLegacyRedirect(path, query));
    }

    [Theory]
    [InlineData("/commands")]
    [InlineData("/aliases/not-a-guid")]
    [InlineData("/unknown")]
    public void GetLegacyRedirect_IgnoresOtherPaths(string path)
    {
        Assert.Null(SpaHostEndpoint.GetLegacyRedirect(path));
    }

    [Fact]
    public void LegacyRedirectTargets_AreSpaRoutes()
    {
        var targets = SpaHostEndpoint.LegacyRedirects.Values
            .Concat(SpaHostEndpoint.LegacyGuidRedirects.Values)
            .Select(t => t.Split('?')[0]);

        Assert.All(targets, t => Assert.True(SpaHostEndpoint.IsSpaRoute(t), t));
    }

    [Fact]
    public void EveryBlazorPageRoute_IsServedBySpaOrRedirected()
    {
        var sampleId = "3f2504e0-4f89-11d3-9a0c-0305e82c3301";
        var templates = typeof(SpaHostEndpoint).Assembly.GetTypes()
            .SelectMany(t => t.GetCustomAttributes<Microsoft.AspNetCore.Components.RouteAttribute>())
            .Select(a => a.Template)
            .Distinct()
            .ToList();

        Assert.NotEmpty(templates);
        var unreachable = templates
            .Select(t => System.Text.RegularExpressions.Regex.Replace(t, @"\{[^}]+:guid\}", sampleId))
            .Where(path => !SpaHostEndpoint.IsSpaRoute(path) && SpaHostEndpoint.GetLegacyRedirect(path) is null)
            .ToList();

        Assert.Empty(unreachable);
    }

    [Theory]
    [InlineData("/commands", StatusCodes.Status200OK)]
    [InlineData("/", StatusCodes.Status200OK)]
    [InlineData("/no-such-page", StatusCodes.Status404NotFound)]
    public void ResolveFallbackStatusCode_UsesRouteMatch(string path, int expected)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;

        Assert.Equal(expected, SpaHostEndpoint.ResolveFallbackStatusCode(context));
    }

    [Fact]
    public void ResolveFallbackStatusCode_KeepsReExecutedStatus()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/NotFoundItem";
        context.Features.Set<IStatusCodeReExecuteFeature>(new ReExecuteFeature(StatusCodes.Status403Forbidden));

        Assert.Equal(StatusCodes.Status403Forbidden, SpaHostEndpoint.ResolveFallbackStatusCode(context));
    }

    [Fact]
    public void ResolveFallbackStatusCode_ReportsServerErrors()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/Error";
        context.Features.Set<IExceptionHandlerFeature>(new ExceptionHandlerFeature { Error = new InvalidOperationException() });

        Assert.Equal(StatusCodes.Status500InternalServerError, SpaHostEndpoint.ResolveFallbackStatusCode(context));
    }

    private sealed class ReExecuteFeature(int originalStatusCode) : IStatusCodeReExecuteFeature
    {
        public string OriginalPathBase { get; set; } = string.Empty;
        public string OriginalPath { get; set; } = "/missing.png";
        public string? OriginalQueryString { get; set; }
        public int OriginalStatusCode => originalStatusCode;
    }

    [Fact]
    public void InjectBuildId_AddsMetaTagBeforeHead()
    {
        var html = SpaHostEndpoint.InjectBuildId("<html><head><title>x</title></head><body></body></html>", "abc123");

        Assert.Contains("<meta name=\"ptb-build-id\" content=\"abc123\"></head>", html);
        Assert.Equal("<head></head>", SpaHostEndpoint.InjectBuildId("<head></head>", string.Empty));
    }
}
