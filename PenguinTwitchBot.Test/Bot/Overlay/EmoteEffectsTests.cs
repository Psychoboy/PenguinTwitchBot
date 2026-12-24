using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using PenguinTwitchBot.Application.Notifications;
using PenguinTwitchBot.Bot.Actions.SubActions.Handlers;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Alias.Requests;
using PenguinTwitchBot.Bot.Commands.Moderation;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Models.Chat;
using PenguinTwitchBot.Bot.Models.Commands;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.Overlay.EmoteEffects;
using PenguinTwitchBot.Bot.WebSocketEvents;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Overlay;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Bot.Overlay;

public class EmoteEffectsTests
{
    private const string KappaUrl = "https://static-cdn.jtvnw.net/emoticons/v2/25/default/dark/1.0";
    private const string CatJamUrl = "https://cdn.7tv.app/emote/abc/1x.webp";

    private sealed class MemoryStore(EmoteEffectsSettings settings) : IEmoteEffectsStore
    {
        public EmoteEffectsSettings Settings { get; private set; } = settings;
        public Task<EmoteEffectsSettings> LoadAsync() => Task.FromResult(EmoteEffectsStore.Copy(Settings));
        public Task SaveAsync(EmoteEffectsSettings settings)
        {
            Settings = EmoteEffectsStore.Copy(settings);
            return Task.CompletedTask;
        }
    }

    private sealed class HarnessState
    {
        public bool Connected { get; set; } = true;
    }

    private sealed class Harness
    {
        public required EmoteEffectsService Service { get; init; }
        public required List<WsEvent> Sent { get; init; }
        public required Mock<IDefaultCommandTriggerService> Triggers { get; init; }
        public required FakeTimeProvider Clock { get; init; }
        public required List<DefaultCommand> Registered { get; init; }
        public required Mock<IServiceBackbone> Backbone { get; init; }
        public required HarnessState State { get; init; }

        public List<WsEvent> Spawns => Sent.Where(e => e.Event.Type == "Spawn").ToList();
        public List<WsEvent> Combos => Sent.Where(e => e.Event.Type == "Combo").ToList();
    }

    private static async Task<Harness> CreateAsync(EmoteEffectsSettings? settings = null, Mock<IKnownBots>? knownBots = null)
    {
        var registered = new List<DefaultCommand>();
        var commands = new Mock<ICommandHandler>();
        commands.Setup(handler => handler.GetDefaultCommandFromDb(It.IsAny<string>())).ReturnsAsync((DefaultCommand?)null);
        commands.Setup(handler => handler.AddDefaultCommand(It.IsAny<DefaultCommand>()))
            .Callback<DefaultCommand>(registered.Add).ReturnsAsync((DefaultCommand command) => command);
        EmoteEffectsService? owner = null;
        var otherCommands = Mock.Of<IBaseCommandService>();
        commands.Setup(handler => handler.GetCommand(It.IsAny<string>()))
            .Returns((string name) => new Command(new DefaultCommand { CommandName = name },
                name.StartsWith("emote", StringComparison.Ordinal) ? owner! : otherCommands));
        var dispatcher = new Mock<IPenguinDispatcher>();
        dispatcher.Setup(d => d.Send(It.Is<GetAliasByName>(request => request.Name == "spam"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AliasModel { AliasName = "spam", CommandName = "emotesplosion" });

        var sent = new List<WsEvent>();
        var messenger = new Mock<IWebSocketMessenger>();
        var harnessState = new HarnessState();
        messenger.Setup(m => m.TryAddToQueue(It.IsAny<WsEvent>()))
            .ReturnsAsync((WsEvent evt) =>
            {
                if (!harnessState.Connected) return false;
                sent.Add(evt);
                return true;
            });

        var emotes = new Mock<IEmoteService>();
        var known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Kappa"] = KappaUrl, ["catJAM"] = CatJamUrl };
        emotes.Setup(e => e.GetEmotesAsync()).ReturnsAsync(known);
        emotes.Setup(e => e.ResolveEmoteUrlAsync(It.IsAny<string>())).ReturnsAsync((string name) => known.TryGetValue(name, out var url) ? url : null);
        emotes.Setup(e => e.GetChannelEmotePrioritiesAsync()).ReturnsAsync(new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["catJAM"] = 1 });

        var triggers = new Mock<IDefaultCommandTriggerService>();
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.Zero));
        var backbone = new Mock<IServiceBackbone>();
        var service = owner = new EmoteEffectsService(backbone.Object, commands.Object, dispatcher.Object,
            new MemoryStore(settings ?? new EmoteEffectsSettings()), messenger.Object, emotes.Object, (knownBots ?? new Mock<IKnownBots>()).Object,
            triggers.Object, NullLogger<EmoteEffectsService>.Instance, clock);
        await service.StartAsync(CancellationToken.None);
        return new Harness { Service = service, Sent = sent, Triggers = triggers, Clock = clock, Registered = registered, Backbone = backbone, State = harnessState };
    }

    private static ChatMessageEventArgs Message(string userId, params ChatOverlayFragment[] fragments) => new()
    {
        UserId = userId,
        Name = "viewer" + userId,
        DisplayName = "Viewer" + userId,
        Message = string.Concat(fragments.Select(f => f.Text)),
        Fragments = [.. fragments],
    };

    private static ChatOverlayFragment Kappa() => new() { Type = "emote", Text = "Kappa", EmoteUrl = KappaUrl, EmoteProvider = "twitch" };
    private static ChatOverlayFragment Text(string text) => new() { Type = "text", Text = text };

    [Fact]
    public async Task Extractor_FindsTwitchFragmentsAndThirdPartyWords()
    {
        var emotes = new Mock<IEmoteService>();
        emotes.Setup(e => e.GetEmotesAsync()).ReturnsAsync(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["catJAM"] = CatJamUrl });

        var found = await ChatEmoteExtractor.ExtractAsync([Kappa(), Text(" catJAM catjam hello")], emotes.Object);

        Assert.Equal(["Kappa", "catJAM"], found.Select(e => e.Name));
        Assert.Equal(["twitch", "7tv"], found.Select(e => e.Provider));
    }

    [Theory]
    [InlineData("https://cdn.betterttv.net/emote/1/1x", "bttv")]
    [InlineData("https://cdn.frankerfacez.com/emote/1/1", "ffz")]
    [InlineData("https://cdn.7tv.app/emote/1/1x.webp", "7tv")]
    [InlineData(KappaUrl, "twitch")]
    [InlineData("https://evil.example/cdn.betterttv.net/emote/1/1x", "twitch")]
    [InlineData("https://cdn.7tv.app.evil.example/emote/1/1x.webp", "twitch")]
    [InlineData("not a url", "twitch")]
    public void ProviderFromUrl_ReadsTheHost(string url, string provider) =>
        Assert.Equal(provider, ChatEmoteExtractor.ProviderFromUrl(url));

    [Fact]
    public async Task Chat_SpawnsFloatPerEmote_UpToTheMessageCap()
    {
        var settings = new EmoteEffectsSettings { MaxEmotesPerMessage = 1 };
        var harness = await CreateAsync(settings);

        await harness.Service.HandleChatAsync(Message("1", Kappa(), Text(" catJAM "), Kappa()));

        var spawn = Assert.Single(harness.Spawns);
        Assert.Equal(EmoteEffectKinds.Float, spawn.Data["effect"]);
        Assert.Equal(EmoteEffectSources.Passive, spawn.Data["source"]);
    }

    [Fact]
    public async Task Chat_RepeatsFloatEachTime_ButCountOnceForCombos()
    {
        var settings = new EmoteEffectsSettings { MaxEmotesPerMessage = 2 };
        settings.Combo.Threshold = 2;
        var harness = await CreateAsync(settings);

        await harness.Service.HandleChatAsync(Message("1", Kappa(), Text(" "), Kappa(), Text(" "), Kappa()));

        Assert.Equal(2, harness.Spawns.Count(spawn => (string)spawn.Data["source"] == EmoteEffectSources.Passive));
        Assert.Empty(harness.Combos);

        settings.CountDuplicates = false;
        var once = await CreateAsync(settings);
        await once.Service.HandleChatAsync(Message("1", Kappa(), Text(" "), Kappa(), Text(" "), Kappa()));
        Assert.Single(once.Spawns);
    }

    [Fact]
    public async Task Chat_ShowsOneCopyPerEmoteWhateverTheEffect_ExceptSpell()
    {
        var harness = await CreateAsync(new EmoteEffectsSettings { PassiveEffect = EmoteEffectKinds.Rain });
        await harness.Service.HandleChatAsync(Message("1", Kappa()));
        Assert.Equal(1, Assert.Single(harness.Spawns).Data["count"]);

        var spell = await CreateAsync(new EmoteEffectsSettings { PassiveEffect = EmoteEffectKinds.Spell });
        await spell.Service.HandleChatAsync(Message("1", Kappa()));
        Assert.Equal("KAPPA", Assert.Single(spell.Spawns).Data["text"]);
    }

    [Fact]
    public async Task Commands_StartAtModerator()
    {
        var harness = await CreateAsync();

        Assert.Contains(harness.Registered, c => c.CommandName == "emoteballs");
        Assert.Contains(harness.Registered, c => c.CommandName == "emotefloatdown");
        Assert.Contains(harness.Registered, c => c.CommandName == "emotefloatup");
        Assert.All(harness.Registered, c => Assert.Equal(PenguinTwitchBot.Database.Bot.Models.Rank.Moderator, c.MinimumRank));
    }

    [Fact]
    public async Task Chat_RespectsProviderFilterBlockListAndCommands()
    {
        var settings = new EmoteEffectsSettings { Providers = ["twitch"], BlockedEmotes = ["kappa"] };
        var harness = await CreateAsync(settings);

        await harness.Service.HandleChatAsync(Message("1", Kappa(), Text(" catJAM")));
        await harness.Service.HandleChatAsync(Message("2", Text("!emoterain "), Kappa()));

        Assert.Empty(harness.Spawns);
    }

    [Fact]
    public async Task Chat_FloatsEmotesInOtherCommandsButNotEmoteEffectCommands()
    {
        var harness = await CreateAsync();

        await harness.Service.HandleChatAsync(Message("1", Text("!emoterain "), Kappa()));
        await harness.Service.HandleChatAsync(Message("2", Text("!spam "), Kappa()));
        await harness.Service.HandleChatAsync(Message("3", Text("!hug someone "), Kappa()));

        var spawn = Assert.Single(harness.Spawns);
        Assert.Equal(EmoteEffectSources.Passive, spawn.Data["source"]);
    }

    [Fact]
    public async Task Chat_PerViewerCooldownUsesUserId()
    {
        var harness = await CreateAsync(new EmoteEffectsSettings { PassiveUserCooldownSeconds = 10 });

        await harness.Service.HandleChatAsync(Message("1", Kappa()));
        await harness.Service.HandleChatAsync(Message("1", Kappa()));
        await harness.Service.HandleChatAsync(Message("2", Kappa()));
        harness.Clock.Advance(TimeSpan.FromSeconds(11));
        await harness.Service.HandleChatAsync(Message("1", Kappa()));

        Assert.Equal(3, harness.Spawns.Count);
    }

    [Fact]
    public async Task Chat_IgnoresKnownBots()
    {
        var bots = new Mock<IKnownBots>();
        bots.Setup(b => b.IsKnownBot("viewer1")).Returns(true);
        var harness = await CreateAsync(knownBots: bots);

        await harness.Service.HandleChatAsync(Message("1", Kappa()));

        Assert.Empty(harness.Spawns);
    }

    [Fact]
    public async Task Chat_ShowsKnownBotsWhenTheSwitchIsOff_ButNeverTheBotItself()
    {
        var bots = new Mock<IKnownBots>();
        bots.Setup(b => b.IsKnownBot(It.IsAny<string>())).Returns(true);
        bots.Setup(b => b.IsStreamerOrBot("viewer2")).Returns(true);
        var harness = await CreateAsync(new EmoteEffectsSettings { IgnoreKnownBots = false }, bots);

        await harness.Service.HandleChatAsync(Message("1", Kappa()));
        await harness.Service.HandleChatAsync(Message("2", Kappa()));

        Assert.Single(harness.Spawns);
    }

    [Fact]
    public async Task Spawn_BudgetCapsBurstsAndRefillsOverTime()
    {
        var harness = await CreateAsync(new EmoteEffectsSettings { SpawnBudgetPerSecond = 10, MaxCountPerEffect = 500 });
        var emote = new EmoteImage("Kappa", KappaUrl);

        Assert.Equal(20, await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Rain, [emote], EmoteEffectSources.Command, Count: 50)));
        Assert.Equal(0, await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Rain, [emote], EmoteEffectSources.Command, Count: 5)));
        harness.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(5, await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Rain, [emote], EmoteEffectSources.Command, Count: 5)));
        Assert.Equal(50, await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Rain, [emote], EmoteEffectSources.SubAction, Count: 50, IgnoreLimits: true)));
    }

    [Fact]
    public async Task Spawn_CapsCountAndStampsFreshness()
    {
        var harness = await CreateAsync(new EmoteEffectsSettings { MaxCountPerEffect = 12 });

        await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Explode, [new("Kappa", KappaUrl)], EmoteEffectSources.Command, Count: 99));

        var spawn = Assert.Single(harness.Spawns);
        Assert.Equal(12, spawn.Data["count"]);
        Assert.Equal(harness.Clock.GetUtcNow().ToUnixTimeMilliseconds(), spawn.Data["sentAt"]);
        Assert.Equal(5000, spawn.Data["maxAgeMs"]);
    }

    [Fact]
    public async Task Splosion_PicksAChosenStyleWithItsOwnCountPastTheCaps()
    {
        var settings = new EmoteEffectsSettings { MaxCountPerEffect = 12, SpawnBudgetPerSecond = 10, SplosionStyles = [EmoteEffectKinds.Cube] };
        settings.Effects[EmoteEffectKinds.Splosion].Count = 180;
        var harness = await CreateAsync(settings);

        Assert.Equal(180, await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Splosion, [new("Kappa", KappaUrl)], EmoteEffectSources.Command)));

        var spawn = Assert.Single(harness.Spawns);
        Assert.Equal(EmoteEffectKinds.Cube, spawn.Data["effect"]);
        Assert.Equal(EmoteEffectStyle.DefaultFor(EmoteEffectKinds.Cube).DurationMs, spawn.Data["durationMs"]);
        Assert.Equal(12, await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Splosion, [new("Kappa", KappaUrl)], EmoteEffectSources.Combo)));
    }

    [Fact]
    public void Validate_RejectsSplosionStylesItCannotPlay()
    {
        Assert.Throws<ArgumentException>(() => EmoteEffectsStore.Validate(new EmoteEffectsSettings { SplosionStyles = [EmoteEffectKinds.Spell] }));
        var empty = new EmoteEffectsSettings { SplosionStyles = [] };
        EmoteEffectsStore.Validate(empty);
        Assert.Equal(new EmoteEffectsSettings().SplosionStyles, empty.SplosionStyles);
    }

    [Fact]
    public async Task Spawn_UsesRandomChannelEmotesWhenNoneGiven()
    {
        var harness = await CreateAsync();

        await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Rain, [], EmoteEffectSources.Command));

        var emotes = (List<Dictionary<string, string>>)Assert.Single(harness.Spawns).Data["emotes"];
        Assert.Equal("catJAM", Assert.Single(emotes)["name"]);
    }

    [Fact]
    public void Interleave_KeepsEveryDifferentEmoteBeforeRepeats()
    {
        var emotes = Enumerable.Repeat(new EmoteImage("Kappa", KappaUrl), 60).Append(new EmoteImage("catJAM", KappaUrl));

        var kept = EmoteEffectsService.Interleave(emotes).Take(50).ToList();

        Assert.Equal(["Kappa", "catJAM", "Kappa"], kept.Take(3).Select(emote => emote.Name));
        Assert.Equal(50, kept.Count);
    }

    [Fact]
    public async Task Spawn_SpellNeedsText()
    {
        var harness = await CreateAsync();
        var emote = new EmoteImage("Kappa", KappaUrl);

        Assert.Equal(0, await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Spell, [emote], EmoteEffectSources.Command, Text: "  ")));
        Assert.True(await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Spell, [emote], EmoteEffectSources.Command, Text: "hype!")) > 0);
        Assert.Equal("HYPE!", Assert.Single(harness.Spawns).Data["text"]);
    }

    [Fact]
    public async Task Spawn_SpellFromAnActionIsNotCutToTheChatLength_AndGetsEnoughEmotes()
    {
        var harness = await CreateAsync(new EmoteEffectsSettings { MaxSpellLength = 4 });
        var emote = new EmoteImage("Kappa", KappaUrl);

        await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Spell, [emote], EmoteEffectSources.SubAction, Text: "PenguinFan RAID"));
        await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Spell, [emote], EmoteEffectSources.Command, Text: "PenguinFan RAID"));

        Assert.Equal("PENGUINFAN RAID", harness.Spawns[0].Data["text"]);
        Assert.Equal(14 * 20, harness.Spawns[0].Data["count"]);
        Assert.Equal("PENG", harness.Spawns[1].Data["text"]);
    }

    [Theory]
    [InlineData("hype", 12, "HYPE")]
    [InlineData("  <b>gg</b> ez ", 12, "BGGB EZ")]
    [InlineData("abcdefghijklmnop", 5, "ABCDE")]
    [InlineData("!!!", 5, "")]
    public void CleanSpellText_KeepsLettersDigitsAndSpaces(string input, int max, string expected) =>
        Assert.Equal(expected, EmoteEffectsService.CleanSpellText(input, max));

    [Fact]
    public async Task Combo_CountsStreakFiresLevelsAndTrigger()
    {
        var settings = new EmoteEffectsSettings();
        settings.Combo.Threshold = 3;
        settings.Combo.Levels = [new() { Count = 4, Effect = EmoteEffectKinds.Explode }];
        settings.PassiveEnabled = false;
        var harness = await CreateAsync(settings);

        for (var i = 0; i < 4; i++)
            await harness.Service.HandleChatAsync(Message(i.ToString(), Kappa(), Kappa()));

        Assert.Equal([3, 4], harness.Combos.Select(c => (int)c.Data["count"]));
        var levelSpawn = Assert.Single(harness.Spawns);
        Assert.Equal(EmoteEffectKinds.Explode, levelSpawn.Data["effect"]);
        harness.Triggers.Verify(t => t.TriggerDefaultCommandEventAsync(EmoteEffectsService.ComboCommandName, DefaultCommandEventTypes.EmoteCombo,
            It.IsAny<CommandEventArgs>(), It.Is<Dictionary<string, string>>(v => v["Emote"] == "Kappa" && v["EmoteUrl"] == KappaUrl)), Times.Exactly(2));
    }

    [Fact]
    public async Task Combo_ResetsAfterTheWindowAndCanBeTurnedOff()
    {
        var settings = new EmoteEffectsSettings { PassiveEnabled = false };
        settings.Combo.Threshold = 2;
        settings.Combo.WindowSeconds = 5;
        var harness = await CreateAsync(settings);

        await harness.Service.HandleChatAsync(Message("1", Kappa()));
        harness.Clock.Advance(TimeSpan.FromSeconds(6));
        await harness.Service.HandleChatAsync(Message("2", Kappa()));
        Assert.Empty(harness.Combos);

        settings.Combo.Enabled = false;
        await harness.Service.SaveSettingsAsync(settings);
        await harness.Service.HandleChatAsync(Message("3", Kappa()));
        await harness.Service.HandleChatAsync(Message("4", Kappa()));
        Assert.Empty(harness.Combos);
        harness.Triggers.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Combo_CounterAndTriggerFollowTheirSwitches()
    {
        var settings = new EmoteEffectsSettings { PassiveEnabled = false };
        settings.Combo.Threshold = 2;
        settings.Combo.ShowCounter = false;
        settings.Combo.FireTrigger = false;
        var harness = await CreateAsync(settings);

        await harness.Service.HandleChatAsync(Message("1", Kappa()));
        await harness.Service.HandleChatAsync(Message("2", Kappa()));

        Assert.Empty(harness.Combos);
        harness.Triggers.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(12, 1, EmoteSeasons.Christmas)]
    [InlineData(12, 26, EmoteSeasons.Christmas)]
    [InlineData(12, 27, EmoteSeasons.NewYear)]
    [InlineData(1, 2, EmoteSeasons.NewYear)]
    [InlineData(1, 3, EmoteSeasons.Off)]
    [InlineData(2, 14, EmoteSeasons.Valentines)]
    [InlineData(3, 17, EmoteSeasons.StPatricks)]
    [InlineData(10, 31, EmoteSeasons.Halloween)]
    [InlineData(7, 4, EmoteSeasons.Off)]
    public void Season_ForDate(int month, int day, string expected) =>
        Assert.Equal(expected, EmoteSeasons.ForDate(new DateOnly(2026, month, day)));

    [Theory]
    [InlineData(12, 30, 1, 3, 1, 2, true)]
    [InlineData(12, 30, 1, 3, 1, 4, false)]
    [InlineData(7, 1, 7, 1, 7, 1, true)]
    [InlineData(3, 1, 3, 5, 3, 6, false)]
    public void SeasonDate_ContainsWrapsPastNewYear(int startMonth, int startDay, int endMonth, int endDay, int month, int day, bool expected) =>
        Assert.Equal(expected, new EmoteSeasonDate { StartMonth = startMonth, StartDay = startDay, EndMonth = endMonth, EndDay = endDay }
            .Contains(new DateOnly(2026, month, day)));

    [Fact]
    public async Task Seasonal_DateOverridesWinInAutoOnly()
    {
        var settings = new EmoteEffectsSettings();
        settings.Seasonal.DateOverrides =
        [
            new() { StartMonth = 6, StartDay = 30, EndMonth = 7, EndDay = 2, Season = EmoteSeasons.Custom, CustomImage = "https://example.com/cake.png" },
            new() { StartMonth = 7, StartDay = 1, EndMonth = 7, EndDay = 1, Season = EmoteSeasons.Halloween },
        ];
        var harness = await CreateAsync(settings);

        var payload = harness.Service.SettingsPayload(settings);
        Assert.Equal(EmoteSeasons.Custom, payload["season"]);
        Assert.Equal("https://example.com/cake.png", payload["customImage"]);

        settings.Seasonal.Mode = EmoteSeasons.Christmas;
        Assert.Equal(EmoteSeasons.Christmas, harness.Service.CurrentSeason(settings));
    }

    [Fact]
    public void Validate_RejectsBadValues()
    {
        Assert.Throws<ArgumentException>(() => EmoteEffectsStore.Validate(new EmoteEffectsSettings { PassiveEffect = "nope" }));
        Assert.Throws<ArgumentException>(() => EmoteEffectsStore.Validate(new EmoteEffectsSettings { Providers = ["youtube"] }));
        var duplicateLevels = new EmoteEffectsSettings();
        duplicateLevels.Combo.Levels = [new() { Count = 10 }, new() { Count = 10 }];
        Assert.Throws<ArgumentException>(() => EmoteEffectsStore.Validate(duplicateLevels));
        var customWithoutImage = new EmoteEffectsSettings();
        customWithoutImage.Seasonal.Mode = EmoteSeasons.Custom;
        Assert.Throws<ArgumentException>(() => EmoteEffectsStore.Validate(customWithoutImage));
        var badTilt = new EmoteEffectsSettings();
        badTilt.Effects[EmoteEffectKinds.Rain].Tilt = 181;
        Assert.Throws<ArgumentException>(() => EmoteEffectsStore.Validate(badTilt));
        var badDate = new EmoteEffectsSettings();
        badDate.Seasonal.DateOverrides = [new() { StartMonth = 2, StartDay = 30, EndMonth = 3, EndDay = 1 }];
        Assert.Throws<ArgumentException>(() => EmoteEffectsStore.Validate(badDate));
        var autoOverride = new EmoteEffectsSettings();
        autoOverride.Seasonal.DateOverrides = [new() { Season = EmoteSeasons.Auto }];
        Assert.Throws<ArgumentException>(() => EmoteEffectsStore.Validate(autoOverride));
        var badRandomness = new EmoteEffectsSettings();
        badRandomness.Effects[EmoteEffectKinds.Rain].Randomness = -1;
        Assert.Throws<ArgumentException>(() => EmoteEffectsStore.Validate(badRandomness));
        EmoteEffectsStore.Validate(new EmoteEffectsSettings());
    }

    [Fact]
    public async Task Spawn_BlockListAppliesToFallbackAndPickedEmotes()
    {
        var settings = new EmoteEffectsSettings { BlockedEmotes = ["Kappa", CatJamUrl], FallbackEmotes = ["Kappa"] };
        var harness = await CreateAsync(settings);

        Assert.Equal(0, await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Rain, [], EmoteEffectSources.Command)));
        Assert.Equal(0, await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Rain, [new("catJAM", CatJamUrl)], EmoteEffectSources.SubAction, IgnoreLimits: true)));
        Assert.Empty(harness.Spawns);
    }

    [Fact]
    public async Task Spawn_GiantStampChargesOne()
    {
        var harness = await CreateAsync();

        Assert.Equal(1, await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Stamp, [new("Kappa", KappaUrl)], EmoteEffectSources.Command, Count: 40)));
        Assert.Equal(1, Assert.Single(harness.Spawns).Data["count"]);
    }

    [Fact]
    public async Task Spawn_ReturnsZeroAndRefundsWhenNoOverlayIsConnected()
    {
        var harness = await CreateAsync(new EmoteEffectsSettings { SpawnBudgetPerSecond = 10 });
        var emote = new EmoteImage("Kappa", KappaUrl);
        harness.State.Connected = false;

        Assert.Equal(0, await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Rain, [emote], EmoteEffectSources.Command, Count: 20)));
        Assert.False(await harness.Service.ClearAsync());

        harness.State.Connected = true;
        Assert.Equal(20, await harness.Service.SpawnAsync(new EmoteSpawnRequest(EmoteEffectKinds.Rain, [emote], EmoteEffectSources.Command, Count: 20)));
    }

    [Fact]
    public void Normalize_KeepsDifferentlyCasedKeysAndDropsNulls()
    {
        var settings = new EmoteEffectsSettings
        {
            Effects = new() { ["Rain"] = new() { Count = 7 } },
            BlockedEmotes = [null!, "Kappa"],
        };
        settings.Combo.Levels = [null!];

        EmoteEffectsStore.Normalize(settings);

        Assert.Equal(7, settings.Effects["rain"].Count);
        Assert.Equal(["Kappa"], settings.BlockedEmotes);
        Assert.Empty(settings.Combo.Levels);
    }

    [Fact]
    public void Normalize_AddsNewEffectsAndDropsUnknownOnes()
    {
        var settings = new EmoteEffectsSettings { Effects = new() { ["rain"] = new() { Count = 7 }, ["gone"] = new() } };

        EmoteEffectsStore.Normalize(settings);

        Assert.Equal(EmoteEffectKinds.All.Count, settings.Effects.Count);
        Assert.Equal(7, settings.Effects["rain"].Count);
        Assert.False(settings.Effects.ContainsKey("gone"));
    }

    [Fact]
    public async Task Command_UsesMessageEmotesAndCount()
    {
        var harness = await CreateAsync();

        var result = await harness.Service.OnCommand(null, new CommandEventArgs
        {
            Command = "emoterain",
            Args = ["Kappa", "7"],
            Fragments = [Text("!emoterain "), Kappa(), Text(" 7")],
        });

        Assert.True(result.IsSuccess);
        var spawn = Assert.Single(harness.Spawns);
        Assert.Equal(EmoteEffectKinds.Rain, spawn.Data["effect"]);
        Assert.Equal(7, spawn.Data["count"]);
        Assert.Equal("Kappa", Assert.Single((List<Dictionary<string, string>>)spawn.Data["emotes"])["name"]);
    }

    [Fact]
    public async Task Command_SpellWithoutTextFailsWithoutCooldown()
    {
        var harness = await CreateAsync();

        var result = await harness.Service.OnCommand(null, new CommandEventArgs { Command = "emotetext", Fragments = [Text("!emotetext")] });

        Assert.True(result.IsFailure);
        Assert.False(result.ShouldApplyCooldown);
        Assert.Empty(harness.Spawns);
    }

    [Fact]
    public async Task Command_SpellTooLongIsCutWithoutAReply()
    {
        var harness = await CreateAsync(new EmoteEffectsSettings { MaxSpellLength = 12 });

        await harness.Service.OnCommand(null, new CommandEventArgs
        {
            Command = "emotetext",
            Args = ["Thornberg", "Media"],
            Fragments = [Text("!emotetext Thornberg Media")]
        });

        Assert.Equal("THORNBERG ME", Assert.Single(harness.Spawns).Data["text"]);
        harness.Backbone.Verify(b => b.ResponseWithMessage(It.IsAny<CommandEventArgs>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Command_CanRequireEmotesInsteadOfUsingTheFallback()
    {
        var fallback = await CreateAsync();
        await fallback.Service.OnCommand(null, new CommandEventArgs { Command = "emoterain", Fragments = [Text("!emoterain")] });
        Assert.Single(fallback.Spawns);

        var harness = await CreateAsync(new EmoteEffectsSettings { CommandsRequireEmotes = true });
        var result = await harness.Service.OnCommand(null, new CommandEventArgs { Command = "emoterain", Fragments = [Text("!emoterain")] });
        Assert.True(result.IsFailure);
        Assert.False(result.ShouldApplyCooldown);
        Assert.Empty(harness.Spawns);
        harness.Backbone.Verify(b => b.ResponseWithMessage(It.IsAny<CommandEventArgs>(), It.Is<string>(m => m.StartsWith("Usage: !emoterain"))), Times.Once);

        await harness.Service.OnCommand(null, new CommandEventArgs { Command = "emoterain", Fragments = [Text("!emoterain "), Kappa()] });
        Assert.Single(harness.Spawns);
    }

    [Fact]
    public async Task Command_UsageReplyCanBeTurnedOff()
    {
        var harness = await CreateAsync(new EmoteEffectsSettings { CommandsRequireEmotes = true, ReplyWithUsage = false });

        var result = await harness.Service.OnCommand(null, new CommandEventArgs { Command = "emoterain", Fragments = [Text("!emoterain")] });

        Assert.True(result.IsFailure);
        harness.Backbone.Verify(b => b.ResponseWithMessage(It.IsAny<CommandEventArgs>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Command_ClearSendsClear()
    {
        var harness = await CreateAsync();

        await harness.Service.OnCommand(null, new CommandEventArgs { Command = EmoteEffectsService.ClearCommandName });

        Assert.Single(harness.Sent, e => e.Event.Type == "Clear");
    }

    [Fact]
    public async Task SubActionHandler_ResolvesPickedEmotesAndVariables()
    {
        var harness = await CreateAsync();
        var handler = new EmoteEffectHandler(harness.Service);
        var subAction = new EmoteEffectType { Effect = EmoteEffectKinds.Explode, Emotes = "Kappa, %Emote%, Unknown, https://example.com/a.png", Count = "$math(%Amount% * 2)$", IgnoreLimits = true };
        var variables = new ConcurrentDictionary<string, string> { ["Emote"] = "catJAM", ["Amount"] = "4" };

        await handler.ExecuteAsync(subAction, variables);

        var spawn = Assert.Single(harness.Spawns);
        Assert.Equal(8, spawn.Data["count"]);
        Assert.Equal(EmoteEffectSources.SubAction, spawn.Data["source"]);
        var names = ((List<Dictionary<string, string>>)spawn.Data["emotes"]).Select(e => e["name"]);
        Assert.Equal(["Kappa", "catJAM", "https://example.com/a.png"], names);
    }

    [Theory]
    [InlineData("rain", "", "", null)]
    [InlineData("nope", "", "", "Choose an effect.")]
    [InlineData("spell", "", "", "Spell Text needs the text to draw.")]
    [InlineData("rain", "", "999", "Count must be empty or a whole number between 1 and 500.")]
    [InlineData("rain", "", "%Amount%", null)]
    public void SubActionType_Validates(string effect, string text, string count, string? expected)
    {
        var type = new EmoteEffectType();
        Assert.Equal(expected, type.Validate(new Dictionary<string, object?> { ["Effect"] = effect, ["SpellText"] = text, ["Count"] = count }));
    }
}
