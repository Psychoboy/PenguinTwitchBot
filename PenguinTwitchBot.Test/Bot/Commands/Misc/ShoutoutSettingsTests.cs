using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MockQueryable.NSubstitute;
using NSubstitute;
using PenguinTwitchBot.Application.Clips;
using PenguinTwitchBot.Application.Notifications;
using PenguinTwitchBot.Bot.Ai;
using PenguinTwitchBot.Bot.Alerts;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Commands.Shoutout;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.TwitchApi.Models.Clips;
using PenguinTwitchBot.TwitchApi.Models.Users;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.Commands.Misc;

public class ShoutoutSettingsTests
{
    private static readonly DateTime Now = new(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc);

    private static Clip MakeClip(string id, float duration = 30, int views = 1, int ageDays = 100, string title = "Title") =>
        new(id, "", "", title, views, Now.AddDays(-ageDays), "en", "", "Buddy", "1", "", "", duration);

    [Fact]
    public void Defaults_AreValid() => Assert.Null(new ShoutoutSettings().Validate());

    [Fact]
    public void Validate_RejectsBadValues()
    {
        var valid = new ShoutoutSettings();
        ShoutoutSettings[] invalid =
        [
            valid with { CooldownHours = 0 },
            valid with { DefaultMessage = " " },
            valid with { UnknownGameText = null! },
            valid with { ClipSelection = "worst" },
            valid with { PreferredClipAgeDays = -1 },
            valid with { MaxClipSeconds = 61 },
            valid with { Theme = "missing" },
            valid with { Volume = 101 },
        ];

        Assert.All(invalid, settings => Assert.NotNull(settings.Validate()));
    }

    [Fact]
    public void Validate_RejectsBadThemes()
    {
        var theme = new ClipTheme("mine", "Mine");
        Assert.Null(new ShoutoutSettings(Theme: "mine", Themes: [theme with { IntroMedia = "/media/in.webm", OutroMedia = "https://example.com/a.gif" }]).Validate());

        ClipTheme[] invalid =
        [
            theme with { Id = "random" },
            theme with { Id = "Bad Id" },
            theme with { Name = " " },
            theme with { Style = "missing" },
            theme with { Animation = "missing" },
            theme with { AccentColor = "red;}" },
            theme with { AccentColor = "#9146ff\n" },
            theme with { TextColor = null! },
            theme with { CornerRadius = -1 },
            theme with { Font = "missing" },
            theme with { AvatarCorner = "bottom-right" },
            theme with { CaptionText = new string('x', ClipTheme.MaxCaptionLength + 1) },
            theme with { IntroMedia = "javascript:alert(1)" },
            theme with { OutroMedia = "//example.com/a.mp4" },
            theme with { IntroImageSeconds = 31 },
        ];

        Assert.All(invalid, x => Assert.NotNull(new ShoutoutSettings(Themes: [x]).Validate()));
        Assert.NotNull(new ShoutoutSettings(Themes: [theme, theme]).Validate());
        Assert.NotNull(new ShoutoutSettings(Theme: "mine").Validate());
    }

    [Fact]
    public void ResolveTheme_UsesEditedBuiltInsAndCustomThemes()
    {
        var editedNeon = new ClipTheme("neon", "Neon", "neon", AccentColor: "#00ff00");
        var custom = new ClipTheme("mine", "Mine", "glass");
        var settings = new ShoutoutSettings(Theme: "neon", Themes: [custom, editedNeon]);

        Assert.Equal(editedNeon, settings.ResolveTheme());
        Assert.Equal(custom, (settings with { Theme = "mine" }).ResolveTheme());
        Assert.Equal(ClipTheme.BuiltIn.Count + 1, settings.GetAllThemes().Count);
        Assert.Contains((settings with { Theme = ClipTheme.RandomId }).ResolveTheme(), settings.GetAllThemes());
    }

    [Fact]
    public void StoredJson_MissingNewerFields_UsesDefaults()
    {
        var settings = JsonSerializer.Deserialize<ShoutoutSettings>("""{"Theme":"neon"}""");

        Assert.Equal(new ShoutoutSettings(Theme: "neon"), settings);
    }

    [Fact]
    public void Selector_SkipsLongClipsAndPicksMostViewed()
    {
        var settings = new ShoutoutSettings(ClipSelection: ShoutoutClipSelections.MostViewed, MaxClipSeconds: 30);

        var clip = ShoutoutClipSelector.Select(
            [MakeClip("long", duration: 45, views: 99), MakeClip("low", views: 2), MakeClip("top", views: 50)], settings, Now);

        Assert.Equal("top", clip?.Id);
        Assert.Null(ShoutoutClipSelector.Select([MakeClip("long", duration: 45)], settings, Now));
    }

    [Fact]
    public void Selector_PrefersRecentClipsButFallsBackToOlderOnes()
    {
        var settings = new ShoutoutSettings(PreferredClipAgeDays: 30);

        Assert.Equal("new", ShoutoutClipSelector.Select([MakeClip("old"), MakeClip("new", ageDays: 5)], settings, Now)?.Id);
        Assert.Equal("old", ShoutoutClipSelector.Select([MakeClip("old")], settings, Now)?.Id);
    }

    [Fact]
    public void ClipAlert_EscapesCaptionAndKeepsClipFormat()
    {
        var user = new User("1", "buddy", "Buddy", "", Now, null, null, null, null);
        var request = new ClipNotification(MakeClip("c1", title: "The \"big\" one"), user, "game.jpg", "Chess");
        var settings = new ShoutoutSettings(
            Theme: "mine",
            Volume: 25,
            Themes: [new ClipTheme("mine", "Mine", "glass", CaptionText: "(name) in (game): (title)", IntroMedia: "/media/in.webm")]);

        var json = new ClipAlert
        {
            ClipFile = "c1.mp4",
            Duration = 12.5f,
            StreamerName = "Buddy",
            StreamerAvatarUrl = "avatar.png",
            GameImageUrl = "game.jpg",
            Display = ClipHandler.BuildDisplay(settings, request),
        }.Generate();

        using var document = JsonDocument.Parse(json);
        Assert.Equal("c1.mp4,12.5,Buddy,avatar.png,game.jpg", document.RootElement.GetProperty("clip").GetString());
        var display = document.RootElement.GetProperty("display");
        Assert.Equal($"{user.DisplayName} in Chess: The \"big\" one", display.GetProperty("caption").GetString());
        Assert.Equal("glass", display.GetProperty("theme").GetProperty("style").GetString());
        Assert.Equal("/media/in.webm", display.GetProperty("theme").GetProperty("introMedia").GetString());
        Assert.Equal(25, display.GetProperty("volume").GetInt32());
    }

    [Fact]
    public async Task Controller_RejectsInvalidAndTrimsValidSettings()
    {
        var service = Substitute.For<IShoutoutSettingsService>();
        var controller = new ShoutoutSettingsController(service);

        var invalid = await controller.Update(new ShoutoutSettings(Theme: "missing"));
        Assert.Equal(400, Assert.IsType<ObjectResult>(invalid.Result).StatusCode);
        await service.DidNotReceiveWithAnyArgs().SaveAsync(default!);

        await controller.Update(new ShoutoutSettings(Themes: [new ClipTheme("mine", " Mine ", CaptionText: "  Hi (name)  ")]));
        var expected = new ClipTheme("mine", "Mine", CaptionText: "Hi (name)");
        await service.Received(1).SaveAsync(Arg.Is<ShoutoutSettings>(x => x.Themes!.Single() == expected));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task AutoShoutout_HonorsTheStreamersAiToggle(bool useAi, int expectedAiCalls)
    {
        var entry = new AutoShoutout { Id = Guid.NewGuid(), Name = "buddy", UseAi = useAi, CustomMessage = "Hi (name), enjoy (game)" };
        var fixture = new SystemFixture(entry, new ShoutoutSettings(UnknownGameText: "mystery", SendTwitchShoutout: false));

        await fixture.System.OnChatMessage(new ChatMessageEventArgs { Name = "buddy" });

        await fixture.Ai.ReceivedWithAnyArgs(expectedAiCalls).GetShoutoutForStreamer(default!, default!, default!, default!, default!);
        await fixture.Backbone.Received(1).SendChatMessage("Hi buddy, enjoy mystery", false);
        await fixture.Twitch.DidNotReceiveWithAnyArgs().ShoutoutStreamer(default!);
    }

    [Fact]
    public async Task AutoShoutout_FiresTheShoutoutTriggerWithWhoWasShoutedOut()
    {
        var entry = new AutoShoutout { Id = Guid.NewGuid(), Name = "buddy" };
        var fixture = new SystemFixture(entry, new ShoutoutSettings(UnknownGameText: "mystery", SendChatMessage: false, SendTwitchShoutout: false));

        await fixture.System.OnChatMessage(new ChatMessageEventArgs { Name = "buddy", UserId = "1" });

        await fixture.Triggers.Received(1).TriggerDefaultCommandEventAsync(
            ShoutoutSystem.TriggerCommandName,
            PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations.DefaultCommandEventTypes.ShoutoutSent,
            Arg.Is<CommandEventArgs>(args => args.UserId == "1"),
            Arg.Is<Dictionary<string, string>>(vars => vars["ShoutoutUser"] == "buddy" && vars["ShoutoutGame"] == "mystery" && vars["ShoutoutSource"] == "auto"));
    }

    private sealed class SystemFixture
    {
        public IShoutoutAi Ai { get; } = Substitute.For<IShoutoutAi>();
        public IServiceBackbone Backbone { get; } = Substitute.For<IServiceBackbone>();
        public ITwitchService Twitch { get; } = Substitute.For<ITwitchService>();
        public IDefaultCommandTriggerService Triggers { get; } = Substitute.For<IDefaultCommandTriggerService>();
        public ShoutoutSystem System { get; }

        public SystemFixture(AutoShoutout entry, ShoutoutSettings settings)
        {
            var unitOfWork = Substitute.For<IUnitOfWork>();
            unitOfWork.AutoShoutouts.Find(default!).ReturnsForAnyArgs(_ => new List<AutoShoutout> { entry }.BuildMockDbSet());
            var provider = new ServiceCollection().AddSingleton(unitOfWork).AddSingleton(Ai).BuildServiceProvider();
            var settingsService = Substitute.For<IShoutoutSettingsService>();
            settingsService.GetAsync().Returns(settings);
            Backbone.IsOnline.Returns(true);
            Twitch.GetUserId("buddy").Returns("1");

            System = new ShoutoutSystem(
                NullLogger<ShoutoutSystem>.Instance,
                provider.GetRequiredService<IServiceScopeFactory>(),
                Twitch,
                Backbone,
                Substitute.For<ICommandHandler>(),
                Substitute.For<IPenguinDispatcher>(),
                Substitute.For<IClipService>(),
                settingsService,
                Triggers);
        }
    }
}
