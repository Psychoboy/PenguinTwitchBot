using System.Net;
using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Controllers;
using PenguinTwitchBot.Models.Themes;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Services;

public sealed class SpaRoutingTests : IAsyncLifetime
{
    private readonly string _webRoot = Path.Combine(Path.GetTempPath(), $"ptb-spa-{Guid.NewGuid():N}");
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Path.Combine(_webRoot, "app"));
        await File.WriteAllTextAsync(Path.Combine(_webRoot, "app", "index.html"), "<html><head></head><body>spa</body></html>");

        var theme = new CustomThemeModel();
        var resolver = Substitute.For<IThemePreferenceResolver>();
        resolver.ResolveAsync(default!).ReturnsForAnyArgs(new ResolvedThemeState(theme, true, [theme]));
        var css = Substitute.For<IThemeCssGenerator>();
        css.InjectThemeIntoHtml(default!, default!, default).ReturnsForAnyArgs(c => c.ArgAt<string>(0));

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = _webRoot, WebRootPath = _webRoot });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddAuthorization();
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(HomeController).Assembly);
        builder.Services.AddSingleton(resolver);
        builder.Services.AddSingleton(css);
        builder.Services.AddSingleton(Substitute.For<ISpaBuildVersionProvider>());
        builder.Services.AddSingleton(Substitute.For<IWebSocketMessenger>());

        _app = builder.Build();
        _app.UseRouting();
        _app.UseAuthorization();
        _app.MapControllers();
        _app.MapSpaEndpoints();
        _app.MapSpaFallback();
        await _app.StartAsync();
        _client = new HttpClient { BaseAddress = new Uri(_app.Urls.Single()) };
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
        Directory.Delete(_webRoot, true);
    }

    [Theory]
    [InlineData("GET", "/", HttpStatusCode.OK)]
    [InlineData("HEAD", "/", HttpStatusCode.OK)]
    [InlineData("POST", "/", HttpStatusCode.OK)]
    [InlineData("OPTIONS", "/", HttpStatusCode.OK)]
    [InlineData("HEAD", "/commands", HttpStatusCode.OK)]
    [InlineData("GET", "/ws", HttpStatusCode.BadRequest)]
    [InlineData("GET", "/home", HttpStatusCode.NotFound)]
    [InlineData("GET", "/Home/Index", HttpStatusCode.NotFound)]
    [InlineData("GET", "/home/ytplayer", HttpStatusCode.NotFound)]
    public async Task RequestsReachTheExpectedEndpoint(string method, string path, HttpStatusCode expected)
    {
        using var response = await _client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public void EveryControllerActionHasItsOwnRoute()
    {
        var unrouted = typeof(HomeController).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => !m.IsSpecialName && !m.IsDefined(typeof(NonActionAttribute)))
            .Where(m => !HasRoute(m) && !HasRoute(m.DeclaringType!))
            .Select(m => $"{m.DeclaringType!.Name}.{m.Name}");

        Assert.Empty(unrouted);

        static bool HasRoute(MemberInfo member) => member.GetCustomAttributes().OfType<IRouteTemplateProvider>().Any();
    }
}
