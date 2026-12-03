using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Moq;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.TwitchApi.Models.Users;
using Xunit;

namespace PenguinTwitchBot.Test;

public class ViewerClaimSyncServiceTests
{
    private static ClaimsPrincipal CreatePrincipal(string userId, string login, string displayName, string profilePic = "https://img/old.png")
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new("UserId", userId),
            new(ClaimTypes.Name, login),
            new("DisplayName", displayName),
            new("ProfilePicture", profilePic),
            new(ClaimTypes.Role, "Viewer"),
            new(ClaimTypes.Role, "Subscriber")
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    [Fact]
    public async Task UpdatesClaimsAndViewerDb_WhenTwitchAccountRenamed()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var viewer = new Viewer { UserId = "123", Username = "oldname", DisplayName = "OldName" };

        var viewerFeature = new Mock<IViewerFeature>();
        viewerFeature.Setup(v => v.GetViewerByUserId("123")).ReturnsAsync(viewer);

        var twitchService = new Mock<ITwitchService>();
        twitchService.Setup(t => t.GetUserById("123")).ReturnsAsync(
            new User("123", "newname", "NewName", "", DateTime.UtcNow, ProfileImageUrl: "https://img/new.png"));

        var svc = new ViewerClaimSyncService(
            cache,
            viewerFeature.Object,
            twitchService.Object,
            Mock.Of<ILogger<ViewerClaimSyncService>>());

        var principal = CreatePrincipal("123", "oldname", "OldName");
        var updated = await svc.TryBuildUpdatedPrincipalAsync(principal);

        Assert.NotNull(updated);
        Assert.Equal("newname", updated!.FindFirst(ClaimTypes.Name)?.Value);
        Assert.Equal("NewName", updated.FindFirst("DisplayName")?.Value);
        Assert.Equal("https://img/new.png", updated.FindFirst("ProfilePicture")?.Value);
        Assert.Equal("123", updated.FindFirst(ClaimTypes.NameIdentifier)?.Value);
        Assert.True(updated.IsInRole("Subscriber"));
        Assert.Equal("newname", viewer.Username);
        Assert.Equal("NewName", viewer.DisplayName);
        viewerFeature.Verify(v => v.SaveViewer(viewer), Times.Once);

        // Subsequent call within cache window returns null without hitting Helix or DB again
        var cachedCall = await svc.TryBuildUpdatedPrincipalAsync(updated);
        Assert.Null(cachedCall);
        twitchService.Verify(t => t.GetUserById("123"), Times.Once);
    }

    [Fact]
    public async Task IgnoresEmptyStringsAndReturnsNull_WhenUnchanged()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var viewerFeature = new Mock<IViewerFeature>();
        viewerFeature.Setup(v => v.GetViewerByUserId("456"))
            .ReturnsAsync(new Viewer { UserId = "456", Username = "", DisplayName = "   " });

        var twitchService = new Mock<ITwitchService>();
        twitchService.Setup(t => t.GetUserById("456")).ReturnsAsync(
            new User("456", "", "", "", DateTime.UtcNow));

        var svc = new ViewerClaimSyncService(
            cache,
            viewerFeature.Object,
            twitchService.Object,
            Mock.Of<ILogger<ViewerClaimSyncService>>());

        var principal = CreatePrincipal("456", "keepme", "KeepMe");
        var updated = await svc.TryBuildUpdatedPrincipalAsync(principal);

        Assert.Null(updated);
    }

    [Fact]
    public async Task FallsBackToViewerDb_WhenHelixThrows()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var viewerFeature = new Mock<IViewerFeature>();
        viewerFeature.Setup(v => v.GetViewerByUserId("789"))
            .ReturnsAsync(new Viewer { UserId = "789", Username = "renamedindb", DisplayName = "RenamedInDb" });

        var twitchService = new Mock<ITwitchService>();
        twitchService.Setup(t => t.GetUserById("789")).ThrowsAsync(new HttpRequestException("Twitch down"));

        var svc = new ViewerClaimSyncService(
            cache,
            viewerFeature.Object,
            twitchService.Object,
            Mock.Of<ILogger<ViewerClaimSyncService>>());

        var principal = CreatePrincipal("789", "olddb", "OldDb");
        var updated = await svc.TryBuildUpdatedPrincipalAsync(principal);

        Assert.NotNull(updated);
        Assert.Equal("renamedindb", updated!.FindFirst(ClaimTypes.Name)?.Value);
        Assert.Equal("RenamedInDb", updated.FindFirst("DisplayName")?.Value);
    }
}
