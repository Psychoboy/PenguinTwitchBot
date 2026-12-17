using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PenguinTwitchBot.Bot.Commands.ChannelPoints;
using PenguinTwitchBot.Bot.Commands.TTS;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.TwitchApi.Models.ChannelPoints;

namespace PenguinTwitchBot.Test.Controllers;

public class SettingsAdminControllersTests
{
    private static int StatusOf(IActionResult result) => Assert.IsType<ObjectResult>(result).StatusCode ?? 0;

    private static int StatusOf<T>(ActionResult<T> result) => Assert.IsType<ObjectResult>(result.Result).StatusCode ?? 0;

    private static ChannelPointReward Reward(string id, string title) =>
        new(id, title, true, false, 100, null, false, null, false, null, null, null, null, true, 30);

    private static SaveChannelPointRewardRequest RewardRequest(
        string title = "Hydrate",
        int cost = 100,
        bool maxPerStreamEnabled = false,
        int? maxPerStream = null,
        bool cooldownEnabled = false,
        int? cooldown = null,
        string? color = null) =>
        new(title, cost, null, true, false, false, false, maxPerStreamEnabled, maxPerStream, false, null, cooldownEnabled, cooldown, color);

    private static ChannelPointsController CreateChannelPoints(IChannelPoints channelPoints) =>
        new(channelPoints, NullLogger<ChannelPointsController>.Instance);

    [Fact]
    public async Task ChannelPoints_GetAll_MarksOwnedAndExternalWithoutDuplicates()
    {
        var channelPoints = Substitute.For<IChannelPoints>();
        channelPoints.GetOwnedChannelPoints().Returns([Reward("a", "Zebra")]);
        channelPoints.GetAllChannelPoints().Returns([Reward("a", "Zebra"), Reward("b", "apple")]);

        var result = await CreateChannelPoints(channelPoints).GetAll();

        var rows = Assert.IsAssignableFrom<IReadOnlyList<ChannelPointRewardDto>>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(["apple", "Zebra"], rows.Select(r => r.Title));
        Assert.False(rows[0].IsOwned);
        Assert.True(rows[1].IsOwned);
        Assert.True(rows[1].IsGlobalCooldownEnabled);
        Assert.False(rows[1].IsMaxPerStreamEnabled);
    }

    [Fact]
    public async Task ChannelPoints_Update_RejectsRewardsNotOwnedByTheBot()
    {
        var channelPoints = Substitute.For<IChannelPoints>();
        channelPoints.GetOwnedChannelPoints().Returns([Reward("a", "Mine")]);
        channelPoints.GetAllChannelPoints().Returns([Reward("a", "Mine"), Reward("b", "Theirs")]);
        var controller = CreateChannelPoints(channelPoints);

        var external = await controller.Update("b", RewardRequest());
        var missing = await controller.Update("zzz", RewardRequest());
        var deleteExternal = await controller.Delete("b");

        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(external));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(missing));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(deleteExternal));
        await channelPoints.DidNotReceiveWithAnyArgs().UpdateChannelPointReward(default!, default!);
        await channelPoints.DidNotReceiveWithAnyArgs().DeleteChannelPointReward(default!);
    }

    [Fact]
    public async Task ChannelPoints_Update_SendsLimitsOnlyWhenEnabled()
    {
        var channelPoints = Substitute.For<IChannelPoints>();
        channelPoints.GetOwnedChannelPoints().Returns([Reward("a", "Mine")]);
        channelPoints.UpdateChannelPointReward(default!, default!).ReturnsForAnyArgs(true);
        var controller = CreateChannelPoints(channelPoints);

        var result = await controller.Update("a", RewardRequest(maxPerStream: 5, cooldownEnabled: true, cooldown: 60, color: "#9146ff"));

        Assert.IsType<NoContentResult>(result);
        await channelPoints.Received(1).UpdateChannelPointReward("a", Arg.Is<UpdateCustomRewardRequest>(r =>
            r.MaxPerStream == null && r.GlobalCooldownSeconds == 60 && r.BackgroundColor == "#9146FF"));
    }

    [Fact]
    public async Task ChannelPoints_UpdateAndDelete_MapTwitchFailureToBadGateway()
    {
        var channelPoints = Substitute.For<IChannelPoints>();
        channelPoints.GetOwnedChannelPoints().Returns([Reward("a", "Mine")]);
        channelPoints.UpdateChannelPointReward(default!, default!).ReturnsForAnyArgs(false);
        channelPoints.DeleteChannelPointReward(default!).ReturnsForAnyArgs(false);
        var controller = CreateChannelPoints(channelPoints);

        var update = await controller.Update("a", RewardRequest());
        var delete = await controller.Delete("a");

        Assert.Equal(StatusCodes.Status502BadGateway, StatusOf(update));
        Assert.Equal(StatusCodes.Status502BadGateway, StatusOf(delete));
    }

    [Fact]
    public async Task ChannelPoints_Delete_ReturnsNoContentWhenTwitchAccepts()
    {
        var channelPoints = Substitute.For<IChannelPoints>();
        channelPoints.GetOwnedChannelPoints().Returns([Reward("a", "Mine")]);
        channelPoints.DeleteChannelPointReward("a").Returns(true);

        var result = await CreateChannelPoints(channelPoints).Delete("a");

        Assert.IsType<NoContentResult>(result);
    }

    [Theory]
    [InlineData("", 100, false, null, false, null, null)]
    [InlineData("This title is far too long for twitch to accept it ok", 100, false, null, false, null, null)]
    [InlineData("Hydrate", 0, false, null, false, null, null)]
    [InlineData("Hydrate", 100, true, 0, false, null, null)]
    [InlineData("Hydrate", 100, false, null, true, null, null)]
    [InlineData("Hydrate", 100, false, null, true, ChannelPointsController.MaxGlobalCooldownSeconds + 1, null)]
    [InlineData("Hydrate", 100, false, null, false, null, "purple")]
    public async Task ChannelPoints_Create_RejectsInvalidRequests(
        string title, int cost, bool maxEnabled, int? max, bool cooldownEnabled, int? cooldown, string? color)
    {
        var channelPoints = Substitute.For<IChannelPoints>();

        var result = await CreateChannelPoints(channelPoints).Create(RewardRequest(title, cost, maxEnabled, max, cooldownEnabled, cooldown, color));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await channelPoints.DidNotReceiveWithAnyArgs().CreateChannelPointReward(default!);
    }

    [Fact]
    public async Task ChannelPoints_Create_MapsTwitchFailureToBadGateway()
    {
        var channelPoints = Substitute.For<IChannelPoints>();
        channelPoints.CreateChannelPointReward(Arg.Any<CreateChannelPointRewardRequest>()).ThrowsAsync(new InvalidOperationException("duplicate"));

        var result = await CreateChannelPoints(channelPoints).Create(RewardRequest());

        Assert.Equal(StatusCodes.Status502BadGateway, StatusOf(result));
    }

    private sealed record VoicesFixture(VoicesController Controller, ITTSService Tts, IPiperService Piper, IGoogleVoiceCatalogService Google, ITTSSettingsService Settings);

    private static VoicesFixture CreateVoicesFixture(bool ttsEnabled = true, bool googleConfigured = true)
    {
        var tts = Substitute.For<ITTSService>();
        var piper = Substitute.For<IPiperService>();
        var google = Substitute.For<IGoogleVoiceCatalogService>();
        google.IsConfigured.Returns(googleConfigured);
        google.GetAsync().Returns(new GoogleVoiceCatalog(null, []));
        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        features.IsEnabled(FeatureKeys.TTS).Returns(ttsEnabled);
        tts.IsPiperVoiceCompatible(Arg.Any<string>()).Returns(true);
        var settings = Substitute.For<ITTSSettingsService>();
        settings.GetPronunciationsAsync().Returns(Array.Empty<TtsPronunciation>());
        var controller = new VoicesController(tts, piper, google, features, settings, Substitute.For<PenguinTwitchBot.Bot.Commands.Features.IViewerFeature>(), Substitute.For<IDisplayNameResolver>(), NullLogger<VoicesController>.Instance);
        return new VoicesFixture(controller, tts, piper, google, settings);
    }

    private static (VoicesController Controller, ITTSService Tts) CreateVoices(bool ttsEnabled = true)
    {
        var fixture = CreateVoicesFixture(ttsEnabled);
        return (fixture.Controller, fixture.Tts);
    }

    private static PreviewVoiceRequest Preview(string type = "Kokoro", string name = "af_heart", string? text = null) =>
        new(type, name, null, "Female", text);

    [Fact]
    public async Task Voices_UpdatePronunciations_TrimsAndStripsAtSign()
    {
        var fixture = CreateVoicesFixture();

        var result = await fixture.Controller.UpdatePronunciations(new UpdatePronunciationsRequest([new TtsPronunciationDto(" @bu11etman ", " bulletman ")]));

        Assert.IsType<NoContentResult>(result);
        await fixture.Settings.Received(1).SetPronunciationsAsync(Arg.Is<IReadOnlyList<TtsPronunciation>>(l =>
            l.Count == 1 && l[0].Word == "bu11etman" && l[0].SpokenAs == "bulletman"));
    }

    [Theory]
    [InlineData("", "bulletman")]
    [InlineData("bu11etman", " ")]
    public async Task Voices_UpdatePronunciations_RejectsBlankEntries(string word, string spokenAs)
    {
        var fixture = CreateVoicesFixture();

        var result = await fixture.Controller.UpdatePronunciations(new UpdatePronunciationsRequest([new TtsPronunciationDto(word, spokenAs)]));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await fixture.Settings.DidNotReceiveWithAnyArgs().SetPronunciationsAsync(default!);
    }

    [Fact]
    public async Task Voices_UpdatePronunciations_RejectsDuplicateWordsIgnoringCase()
    {
        var fixture = CreateVoicesFixture();

        var result = await fixture.Controller.UpdatePronunciations(new UpdatePronunciationsRequest(
            [new TtsPronunciationDto("Bu11etman", "bulletman"), new TtsPronunciationDto("bu11etman", "bullet man")]));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
    }

    [Fact]
    public async Task Voices_GetState_ReportsFeatureFlagAndMapsEnumsToStrings()
    {
        var (controller, tts) = CreateVoices(ttsEnabled: false);
        tts.GetRegisteredVoices().Returns([new RegisteredVoice { Id = Guid.NewGuid(), Type = BaseVoice.VoiceType.Kokoro, Name = "af_heart", Sex = BaseVoice.SexType.Female }]);
        tts.GetUserRegisteredVoices().Returns([]);
        tts.GetKokoroThreads().Returns(3);

        var result = await controller.GetState();

        var dto = Assert.IsType<VoicesStateDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.False(dto.TtsEnabled);
        Assert.Equal(3, dto.KokoroThreads);
        Assert.Equal(Environment.ProcessorCount, dto.MaxKokoroThreads);
        var voice = Assert.Single(dto.RegisteredVoices);
        Assert.Equal("Kokoro", voice.Type);
        Assert.Equal("Female", voice.Sex);
    }

    [Fact]
    public async Task Voices_RegisterVoice_RejectsDuplicatesAndUnsupportedEngines()
    {
        var (controller, tts) = CreateVoices();
        tts.GetRegisteredVoices().Returns([new RegisteredVoice { Name = "af_heart", Type = BaseVoice.VoiceType.Kokoro }]);

        var duplicate = await controller.RegisterVoice(new VoiceDto("Kokoro", "af_heart", "en-US", "Female"));
        var windows = await controller.RegisterVoice(new VoiceDto("Windows", "David", "en-US", "Male"));
        var created = await controller.RegisterVoice(new VoiceDto("google", "en-US-Neural2-A", "en-US", "bogus"));

        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(duplicate));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(windows));
        Assert.IsType<NoContentResult>(created);
        await tts.Received(1).RegisterVoice(Arg.Is<RegisteredVoice>(v =>
            v.Type == BaseVoice.VoiceType.Google && v.Name == "en-US-Neural2-A" && v.Sex == BaseVoice.SexType.None));
    }

    [Fact]
    public async Task Voices_RegisterVoice_RejectsIncompatiblePiperModels()
    {
        var (controller, tts) = CreateVoices();
        tts.IsPiperVoiceCompatible("broken").Returns(false);

        var result = await controller.RegisterVoice(new VoiceDto("Piper", "broken", "en-US", "Male"));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await tts.DidNotReceiveWithAnyArgs().RegisterVoice(default!);
    }

    [Fact]
    public async Task Voices_AssignUserVoice_RequiresUsername()
    {
        var (controller, tts) = CreateVoices();

        var blank = await controller.AssignUserVoice(new AssignUserVoiceRequest(" @ ", new VoiceDto("Kokoro", "af_heart", null, "Female")));
        var ok = await controller.AssignUserVoice(new AssignUserVoiceRequest(" @Viewer1 ", new VoiceDto("Kokoro", "af_heart", null, "Female")));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(blank));
        Assert.IsType<NoContentResult>(ok);
        await tts.Received(1).RegisterUserVoice(Arg.Is<UserRegisteredVoice>(v => v.Username == "Viewer1" && v.Name == "af_heart"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Voices_UpdateKokoroThreads_RejectsOutOfRange(int threads)
    {
        var (controller, tts) = CreateVoices();

        var low = await controller.UpdateKokoroThreads(new UpdateKokoroThreadsRequest(threads));
        var high = await controller.UpdateKokoroThreads(new UpdateKokoroThreadsRequest(Environment.ProcessorCount + 1));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(low));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(high));
        await tts.DidNotReceiveWithAnyArgs().SetKokoroThreads(default);
    }

    [Fact]
    public async Task Voices_Preview_ReturnsBadGatewayWhenNoFileIsGenerated()
    {
        var (controller, tts) = CreateVoices();
        tts.PreviewVoice(Arg.Any<BaseVoice>(), Arg.Any<string?>()).Returns(string.Empty);

        var result = await controller.Preview(Preview());

        Assert.Equal(StatusCodes.Status502BadGateway, StatusOf(result));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/media/secret.wav")]
    [InlineData("../appsettings.json")]
    public void Voices_DeletePreview_OnlyRemovesGeneratedTtsFiles(string? url)
    {
        var (controller, tts) = CreateVoices();

        var result = controller.DeletePreview(url);

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        tts.DidNotReceiveWithAnyArgs().DeleteTTSFile(default!);
    }

    [Fact]
    public void Voices_DeletePreview_DelegatesForTtsPaths()
    {
        var (controller, tts) = CreateVoices();

        var result = controller.DeletePreview("/tts/abc.wav");

        Assert.IsType<NoContentResult>(result);
        tts.Received(1).DeleteTTSFile("/tts/abc.wav");
    }

    [Fact]
    public async Task Voices_GetState_ReportsGoogleStatusAndPiperCache()
    {
        var fixture = CreateVoicesFixture(googleConfigured: false);
        fixture.Tts.GetRegisteredVoices().Returns([]);
        fixture.Tts.GetUserRegisteredVoices().Returns([]);
        var refreshed = new DateTime(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc);
        fixture.Google.GetAsync().Returns(new GoogleVoiceCatalog(refreshed, [new RegisteredVoice { Name = "en-US-Neural2-A", Type = BaseVoice.VoiceType.Google }]));
        fixture.Piper.GetCachedModels().Returns([new PiperCachedModel("en_US-lessac-medium", 1024)]);

        var result = await fixture.Controller.GetState();

        var dto = Assert.IsType<VoicesStateDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(new GoogleEngineStatusDto(false, 1, refreshed), dto.Google);
        Assert.Equal(new PiperCachedModelDto("en_US-lessac-medium", 1024), Assert.Single(dto.PiperCachedModels));
    }

    [Fact]
    public async Task Voices_RefreshGoogle_ConflictsWhenNotConfigured()
    {
        var fixture = CreateVoicesFixture(googleConfigured: false);

        var result = await fixture.Controller.RefreshGoogleVoices();

        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(result));
        await fixture.Google.DidNotReceive().RefreshAsync();
    }

    [Fact]
    public async Task Voices_RefreshGoogle_MapsFailuresToBadGateway()
    {
        var fixture = CreateVoicesFixture();
        fixture.Google.RefreshAsync().ThrowsAsync(new HttpRequestException("timeout"));
        var network = await fixture.Controller.RefreshGoogleVoices();

        fixture.Google.RefreshAsync().ThrowsAsync(new InvalidOperationException("bad key"));
        var credentials = await fixture.Controller.RefreshGoogleVoices();

        Assert.Equal(StatusCodes.Status502BadGateway, StatusOf(network));
        Assert.Contains("timeout", Assert.IsType<ProblemDetails>(Assert.IsType<ObjectResult>(network.Result).Value).Detail);
        Assert.Equal(StatusCodes.Status502BadGateway, StatusOf(credentials));
    }

    [Fact]
    public async Task Voices_RefreshGoogle_ReturnsMappedCatalog()
    {
        var fixture = CreateVoicesFixture();
        var refreshed = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        fixture.Google.RefreshAsync().Returns(new GoogleVoiceCatalog(refreshed, [
            new RegisteredVoice { Name = "en-US-Neural2-A", Type = BaseVoice.VoiceType.Google, LanguageCode = "en-US", Sex = BaseVoice.SexType.Male },
        ]));

        var result = await fixture.Controller.RefreshGoogleVoices();

        var dto = Assert.IsType<GoogleVoiceCatalogDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.True(dto.Configured);
        Assert.Equal(refreshed, dto.RefreshedUtc);
        Assert.Equal(new VoiceDto("Google", "en-US-Neural2-A", "en-US", "Male"), Assert.Single(dto.Voices));
    }

    [Fact]
    public async Task Voices_RegisterGoogleVoice_ConflictsWhenNotConfigured()
    {
        var fixture = CreateVoicesFixture(googleConfigured: false);
        fixture.Tts.GetRegisteredVoices().Returns([]);

        var result = await fixture.Controller.RegisterVoice(new VoiceDto("Google", "en-US-Neural2-A", "en-US", "Male"));

        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(result));
        await fixture.Tts.DidNotReceiveWithAnyArgs().RegisterVoice(default!);
    }

    [Theory]
    [InlineData(PiperModelDeleteResult.NotFound, StatusCodes.Status404NotFound)]
    [InlineData(PiperModelDeleteResult.InUse, StatusCodes.Status409Conflict)]
    [InlineData(PiperModelDeleteResult.InvalidKey, StatusCodes.Status400BadRequest)]
    public void Voices_DeletePiperModel_MapsFailures(PiperModelDeleteResult outcome, int expected)
    {
        var fixture = CreateVoicesFixture();
        fixture.Piper.DeleteModel("model").Returns(outcome);

        Assert.Equal(expected, StatusOf(fixture.Controller.DeletePiperModel("model")));
    }

    [Fact]
    public void Voices_DeletePiperModel_ReturnsNoContentWhenDeleted()
    {
        var fixture = CreateVoicesFixture();
        fixture.Piper.DeleteModel("en_US-lessac-medium").Returns(PiperModelDeleteResult.Deleted);

        Assert.IsType<NoContentResult>(fixture.Controller.DeletePiperModel("en_US-lessac-medium"));
    }

    [Fact]
    public async Task Voices_Preview_RejectsLongTextAndPassesCustomText()
    {
        var fixture = CreateVoicesFixture();
        fixture.Tts.PreviewVoice(Arg.Any<BaseVoice>(), Arg.Any<string?>()).Returns("/tts/preview.wav");

        var tooLong = await fixture.Controller.Preview(Preview(text: new string('a', VoicesController.MaxPreviewTextLength + 1)));
        var ok = await fixture.Controller.Preview(Preview(text: "Hello chat"));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(tooLong));
        Assert.Equal("/tts/preview.wav", Assert.IsType<VoicePreviewResponse>(Assert.IsType<OkObjectResult>(ok.Result).Value).Url);
        await fixture.Tts.Received(1).PreviewVoice(Arg.Is<BaseVoice>(v => v.Name == "af_heart"), "Hello chat");
    }

    [Fact]
    public async Task Voices_PreviewGoogle_ConflictsWhenNotConfigured()
    {
        var fixture = CreateVoicesFixture(googleConfigured: false);

        var result = await fixture.Controller.Preview(Preview("Google", "en-US-Neural2-A"));

        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(result));
    }
}
