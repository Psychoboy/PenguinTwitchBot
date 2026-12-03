using Moq;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Services.Chat;
using PenguinTwitchBot.Database.Bot.Models;
using Xunit;

namespace PenguinTwitchBot.Test;

public class ChatColorServiceTests
{
    [Fact]
    public void GetOrAssignColor_RemembersTwitchChatColorForSubsequentWebJoins()
    {
        var colorService = new ChatColorService();

        // Viewer chats with their Twitch color
        var chatColor = colorService.GetOrAssignColor("user-1", "#FF69B4");
        Assert.Equal("#FF69B4", chatColor);

        // Viewer later joins a game via web UI (twitchColor is null) -> gets their remembered Twitch color
        var webColor = colorService.GetOrAssignColor("user-1", null);
        Assert.Equal("#FF69B4", webColor);

        // Viewer changes their Twitch color and chats again -> remembered color updates
        var updatedChatColor = colorService.GetOrAssignColor("user-1", "#1E90FF");
        Assert.Equal("#1E90FF", updatedChatColor);
        Assert.Equal("#1E90FF", colorService.GetOrAssignColor("user-1", null));
    }

    [Fact]
    public async Task DropGameUserKey_ResolveViewerIdentityAsync_PopulatesUserIdNameAndDisplayName()
    {
        var viewerFeature = new Mock<IViewerFeature>();
        viewerFeature.Setup(v => v.GetViewerByUserName("superpenguintv"))
            .ReturnsAsync(new Viewer { UserId = "987654", Username = "superpenguintv", DisplayName = "SuperPenguinTV" });

        var args = new CommandEventArgs
        {
            Name = "superpenguintv",
            DisplayName = "superpenguintv",
            UserId = string.Empty
        };

        await DropGameUserKey.ResolveViewerIdentityAsync(viewerFeature.Object, args);

        Assert.Equal("987654", args.UserId);
        Assert.Equal("superpenguintv", args.Name);
        Assert.Equal("SuperPenguinTV", args.DisplayName);
        Assert.Equal("987654", DropGameUserKey.Resolve(args.UserId, args.Name));
    }
}
