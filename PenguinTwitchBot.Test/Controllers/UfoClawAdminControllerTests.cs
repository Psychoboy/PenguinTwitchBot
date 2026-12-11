using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PenguinTwitchBot.Bot.Commands.Games.UfoClaw;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Controllers.Api.V1;

namespace PenguinTwitchBot.Test.Controllers;

public class UfoClawAdminControllerTests
{
    private static (UfoClawAdminController Controller, IUfoClawService ClawService, IOverlaySecurityService Security, IFeatureRuntimeCoordinator Features) CreateController()
    {
        var clawService = Substitute.For<IUfoClawService>();
        var security = Substitute.For<IOverlaySecurityService>();
        var features = Substitute.For<IFeatureRuntimeCoordinator>();

        security.GetOverlayKeyAsync().Returns("secret-key");
        features.IsEnabled(FeatureKeys.DropGames).Returns(true);

        var controller = new UfoClawAdminController(
            clawService,
            security,
            features,
            NullLogger<UfoClawAdminController>.Instance);

        return (controller, clawService, security, features);
    }

    [Fact]
    public async Task GetState_MapsEligibilityBusyAndCompletedWinner()
    {
        var (controller, clawService, _, _) = CreateController();
        var prize = new UfoClawEntry { Id = "p1", Label = "Gold Coin", Weight = 2, Enabled = true };
        var doc = new UfoClawDocument
        {
            Mode = "prizes",
            PrizeSetId = "set1",
            Visible = true,
            EntriesOpen = true,
            Settings = new UfoClawSettings
            {
                PrizeSets = [new UfoClawPrizeSet { Id = "set1", Name = "Main Set", Entries = [prize] }]
            },
            Viewers =
            [
                new UfoClawEntry { Id = "v1", Label = "Alice", Weight = 1, Enabled = true },
                new UfoClawEntry { Id = "v2", Label = "Bob", Weight = 1, Enabled = true }
            ],
            Removed = new Dictionary<string, HashSet<string>> { ["viewers"] = ["v2"] },
            Grab = new UfoClawGrab
            {
                StartedAtUtc = DateTimeOffset.UtcNow.AddSeconds(-2),
                CompletedAtUtc = DateTimeOffset.UtcNow,
                Completed = true,
                Mode = "prizes",
                PrizeSetId = "set1",
                PrizeSetName = "Main Set",
                Entries = [prize],
                WinningIndex = 0,
                Rules = new UfoClawSettings { DurationSeconds = 10, RevealSeconds = 5 }
            }
        };
        clawService.GetAsync().Returns(doc);

        var actionResult = await controller.GetState();
        var ok = Assert.IsType<OkObjectResult>(actionResult.Result);
        var state = Assert.IsType<UfoClawStateDto>(ok.Value);

        Assert.True(state.DropGamesEnabled);
        Assert.Equal("secret-key", state.OverlayKey);
        Assert.True(state.Busy);
        Assert.Equal(1, state.EligibleCount);
        Assert.Equal(2, state.Viewers.Count);
        Assert.False(state.Viewers[0].AlreadySelected);
        Assert.True(state.Viewers[1].AlreadySelected);
        Assert.NotNull(state.CompletedGrab);
        Assert.Equal("Gold Coin", state.CompletedGrab!.WinnerLabel);
        Assert.Equal("Main Set", state.CompletedGrab.PrizeSetName);
    }

    [Fact]
    public async Task SaveSettings_ReturnsBadRequestWhenValidationFails()
    {
        var (controller, clawService, _, _) = CreateController();
        clawService.SaveSettingsAsync(Arg.Any<UfoClawSettings>())
            .ThrowsAsync(new ArgumentException("Invalid duration"));

        var result = await controller.SaveSettings(new UfoClawSettings());

        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task PatchWidgetSettings_PreservesPrizeSetsWhileUpdatingWidgetFields()
    {
        var (controller, clawService, _, _) = CreateController();
        var existingSet = new UfoClawPrizeSet { Id = "s1", Name = "Keep Me", Entries = [] };
        var doc = new UfoClawDocument
        {
            Settings = new UfoClawSettings
            {
                PrizeSets = [existingSet],
                SoundEnabled = true,
                Volume = 0.5,
                LeftSafeGapPixels = 0
            }
        };
        clawService.GetAsync().Returns(doc);

        UfoClawSettings? saved = null;
        clawService.UpdateSettingsAsync(Arg.Do<Action<UfoClawSettings>>(update =>
        {
            update(doc.Settings);
            saved = doc.Settings;
        })).Returns(Task.CompletedTask);

        var patch = new UfoClawWidgetSettingsPatchRequest(
            SoundEnabled: false,
            Volume: 0.75,
            Tease: false,
            SlipChancePercent: 35,
            MaxSuspenseDrops: 2,
            AutoHide: true,
            PitBackgroundEnabled: false,
            LeftSafeGapPixels: 120,
            RightSafeGapPixels: 80);

        var result = await controller.PatchWidgetSettings(patch);
        Assert.IsType<OkObjectResult>(result.Result);
        Assert.NotNull(saved);
        Assert.Single(saved!.PrizeSets);
        Assert.Equal("Keep Me", saved.PrizeSets[0].Name);
        Assert.False(saved.SoundEnabled);
        Assert.Equal(0.75, saved.Volume);
        Assert.Equal(120, saved.LeftSafeGapPixels);
        Assert.Equal(80, saved.RightSafeGapPixels);
    }

    [Fact]
    public async Task Control_ReturnsBadRequestOnBlankOperationOrServiceRejection()
    {
        var (controller, clawService, _, _) = CreateController();

        var blankResult = await controller.Control(new UfoClawControlRequest(" "));
        var blankObj = Assert.IsType<ObjectResult>(blankResult.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, blankObj.StatusCode);

        clawService.ControlAsync("grab", "prizes", "set1")
            .ThrowsAsync(new InvalidOperationException("The claw is busy."));

        var busyResult = await controller.Control(new UfoClawControlRequest("grab", "prizes", "set1"));
        var busyObj = Assert.IsType<ObjectResult>(busyResult.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, busyObj.StatusCode);
    }
}
