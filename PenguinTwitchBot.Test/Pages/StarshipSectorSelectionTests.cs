using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MudBlazor;
using MudBlazor.Services;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands.Games.Starship;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Pages.Games;
using PenguinTwitchBot.Services.Games;
using PenguinTwitchBot.Pages.Components;
using PenguinTwitchBot.Shared.Help;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Pages;

public class StarshipSectorSelectionTests
{
    [Fact]
    public async Task SettingsLoadFailure_ShowsErrorInsteadOfBlankTabsArea()
    {
        var store = new Mock<IStarshipExpeditionSettingsStore>();
        await using var context = CreatePageContext(new StarshipExpeditionSettings(), store);
        store.Setup(instance => instance.LoadAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidDataException("Persisted Starship catalog rows are missing."));

        var page = context.Render<StarshipExpeditionGame>();

        await page.WaitForAssertionAsync(() =>
        {
            Assert.Contains("Persisted Starship catalog rows are missing.", page.Markup);
            Assert.Contains("Reset All", page.Markup);
        });
    }

    [Fact]
    public async Task SectorCheckboxes_UpdatePoolAndPreventSavingFewerThanTwoSectors()
    {
        var settings = new StarshipExpeditionSettings();
        var store = new Mock<IStarshipExpeditionSettingsStore>();
        await using var context = CreatePageContext(settings, store);
        var page = context.Render<StarshipExpeditionGame>();

        await page.InvokeAsync(() => page.FindComponent<MudTabs>().Instance.ActivatePanelAsync(1));
        await page.WaitForAssertionAsync(() => Assert.Contains("5 available (minimum 2)", page.Markup));
        Assert.DoesNotContain(page.FindComponents<MudColorPicker>(), component => component.Instance.Label == "Panel colour");
        foreach (var sector in StarshipExpeditionSettings.BuiltInSectors.Skip(1))
        {
            await page.FindComponents<MudCheckBox<bool>>().Single(component => component.Instance.Label == sector)
                .Find("input").ChangeAsync(new ChangeEventArgs { Value = false });
            Assert.Contains(sector, settings.DisabledBuiltInSectors);
        }
        await page.WaitForAssertionAsync(() => Assert.Contains("1 available (minimum 2)", page.Markup));
        await page.FindAll("button").Single(button => button.TextContent.Trim() == "Save Sectors").ClickAsync(new MouseEventArgs());
        await page.WaitForAssertionAsync(() => Assert.Contains("Enable or add at least two expedition sectors.", page.Markup));
        store.Verify(instance => instance.SaveAsync(It.IsAny<StarshipExpeditionSettings>(), It.IsAny<CancellationToken>()), Times.Never);

        await page.FindComponents<MudCheckBox<bool>>().Single(component => component.Instance.Label == "Ternion Belt")
            .Find("input").ChangeAsync(new ChangeEventArgs { Value = true });
        Assert.DoesNotContain("Ternion Belt", settings.DisabledBuiltInSectors);
        await page.FindAll("button").Single(button => button.TextContent.Trim() == "Save Sectors").ClickAsync(new MouseEventArgs());
        await page.WaitForAssertionAsync(() => store.Verify(instance => instance.SaveAsync(
            It.Is<StarshipExpeditionSettings>(value => value.GetEffectiveSectors().Count == 2), It.IsAny<CancellationToken>()), Times.Once));

        settings.LegCount = 12;
        await page.InvokeAsync(() => page.FindComponent<MudTabs>().Instance.ActivatePanelAsync(1));
        var editor = page.FindComponent<StarshipEventCatalogEditor>();
        await editor.FindAll("button").Single(button => button.TextContent.Trim() == "Add Event").ClickAsync(new MouseEventArgs());
        await editor.FindComponents<MudTextField<string>>().Single(component => component.Instance.Label == "Title")
            .Find("input").ChangeAsync(new ChangeEventArgs { Value = "Page Save Draft" });
        await editor.FindAll("button").Single(button => button.TextContent.Trim() == "Save Event").ClickAsync(new MouseEventArgs());
        await page.WaitForAssertionAsync(() => store.Verify(instance => instance.SaveAsync(
            It.Is<StarshipExpeditionSettings>(value => value.EventCatalog.Any(definition => definition.Title == "Page Save Draft") &&
                value.LegCount != 12), It.IsAny<CancellationToken>()), Times.Once));
        await page.InvokeAsync(() => page.FindComponent<MudTabs>().Instance.ActivatePanelAsync(0));
        Assert.Empty(page.FindComponents<StarshipEventCatalogEditor>());
        await page.InvokeAsync(() => page.FindComponent<MudTabs>().Instance.ActivatePanelAsync(4));
        await page.WaitForAssertionAsync(() =>
        {
            Assert.Contains(page.FindComponents<MudColorPicker>(), component => component.Instance.Label == "Panel colour");
            Assert.Contains(page.FindAll("button"), button => button.TextContent.Trim() == "Save Appearance");
        });
        await page.InvokeAsync(() => page.FindComponent<MudTabs>().Instance.ActivatePanelAsync(0));
        await page.WaitForAssertionAsync(() => Assert.DoesNotContain(page.FindComponents<MudColorPicker>(), component => component.Instance.Label == "Panel colour"));
        Assert.Empty(page.FindComponents<StarshipEventCatalogEditor>());
    }

    [Fact]
    public async Task GameEnableSwitch_IsVisibleDefaultOffAndSavedWithPageSettings()
    {
        var settings = new StarshipExpeditionSettings();
        var store = new Mock<IStarshipExpeditionSettingsStore>();
        await using var context = CreatePageContext(settings, store);
        var page = context.Render<StarshipExpeditionGame>();
        var enable = page.FindComponents<MudSwitch<bool>>().Single(component => component.Instance.Label == "Enable Starship Expedition");

        Assert.False(enable.Find("input").HasAttribute("checked"));
        await enable.Find("input").ChangeAsync(new ChangeEventArgs { Value = true });
        Assert.True(settings.GameEnabled);
        await page.FindAll("button").Single(button => button.TextContent.Trim() == "Save Expedition Configuration").ClickAsync(new MouseEventArgs());

        await page.WaitForAssertionAsync(() => store.Verify(instance => instance.SaveAsync(
            It.Is<StarshipExpeditionSettings>(value => value.GameEnabled), It.IsAny<CancellationToken>()), Times.Once));
    }

    [Fact]
    public async Task AudioTab_ExposesBoardingEventTypeAndEmergencySoundSettings()
    {
        var settings = new StarshipExpeditionSettings();
        var store = new Mock<IStarshipExpeditionSettingsStore>();
        await using var context = CreatePageContext(settings, store);
        var page = context.Render<StarshipExpeditionGame>();
        await page.InvokeAsync(() => page.FindComponent<MudTabs>().Instance.ActivatePanelAsync(6));
        await page.WaitForAssertionAsync(() =>
        {
            var titles = page.FindComponents<DropGameSoundEditor>().Select(component => component.Instance.Title).ToList();
            Assert.Contains("Crew Boarding Open Cue", titles);
            Assert.Contains("Choose a Route Default Cue", titles);
            Assert.Contains("Emergency Return Cue", titles);
        });
        Assert.Equal("/media/starship_boarding_open.wav", settings.BoardingOpenSound.AudioFile);
        Assert.Equal("/media/starship_emergency_return.wav", settings.EmergencyReturnSound.AudioFile);
    }

    [Fact]
    public async Task BalanceTest_UsesSandboxOverridesWithoutSavingPageSettings()
    {
        var settings = new StarshipExpeditionSettings();
        var store = new Mock<IStarshipExpeditionSettingsStore>();
        var expeditionService = new Mock<IStarshipExpeditionService>();
        expeditionService.Setup(service => service.BuildPreview(It.IsAny<StarshipExpeditionSettings>(), It.IsAny<int>(), It.IsAny<StarshipPreviewVoterPolicy>()))
            .Returns(Array.Empty<StarshipExpeditionEventSnapshot>());
        await using var context = CreatePageContext(settings, store, expeditionService);
        var page = context.Render<StarshipExpeditionGame>();
        await page.InvokeAsync(() => page.FindComponent<MudTabs>().Instance.ActivatePanelAsync(3));
        var testTab = page.FindComponents<MudTabPanel>().Single(panel => panel.Instance.Text == "Test");

        await testTab.FindComponents<MudNumericField<int>>().Single(field => field.Instance.Label == "Maximum Hull")
            .Find("input").ChangeAsync(new ChangeEventArgs { Value = "70" });
        await testTab.FindComponents<MudNumericField<int>>().Single(field => field.Instance.Label == "Starting Hull")
            .Find("input").ChangeAsync(new ChangeEventArgs { Value = "65" });
        await testTab.FindComponents<MudNumericField<int>>().Single(field => field.Instance.Label == "Travel Supplies per Leg")
            .Find("input").ChangeAsync(new ChangeEventArgs { Value = "8" });
        await testTab.FindComponents<MudNumericField<int>>().Single(field => field.Instance.Label == "Runs")
            .Find("input").ChangeAsync(new ChangeEventArgs { Value = "20" });
        await testTab.FindAll("button").Single(button => button.TextContent.Contains("Run Balance Test", StringComparison.Ordinal)).ClickAsync(new MouseEventArgs());

        await page.WaitForAssertionAsync(() => expeditionService.Verify(service => service.BuildPreview(
            It.Is<StarshipExpeditionSettings>(value => value.ShipSystems.MaximumHull == 70 &&
                value.ShipSystems.StartingHull == 65 && value.ShipSystems.TravelSuppliesCost == 8), It.IsAny<int>(),
            StarshipPreviewVoterPolicy.Default), Times.Exactly(20)));
        Assert.Equal(80, settings.ShipSystems.MaximumHull);
        Assert.Equal(80, settings.ShipSystems.StartingHull);
        store.Verify(service => service.SaveAsync(It.IsAny<StarshipExpeditionSettings>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AutomationActions_LoadOnlyWhenAutomationTabIsOpened()
    {
        var settings = new StarshipExpeditionSettings();
        var store = new Mock<IStarshipExpeditionSettingsStore>();
        var actionService = new Mock<IActionManagementService>();
        actionService.Setup(service => service.GetAllActionsAsync()).ReturnsAsync(new List<ActionType>());
        await using var context = CreatePageContext(settings, store, actionManagementService: actionService);
        var page = context.Render<StarshipExpeditionGame>();

        await page.WaitForAssertionAsync(() => Assert.Contains("Save Expedition Configuration", page.Markup));
        actionService.Verify(service => service.GetAllActionsAsync(), Times.Never);

        await page.InvokeAsync(() => page.FindComponent<MudTabs>().Instance.ActivatePanelAsync(5));

        await page.WaitForAssertionAsync(() => actionService.Verify(service => service.GetAllActionsAsync(), Times.Once));
    }

    [Fact]
    public async Task SeededPreview_ShowsEveryResolvedGraphStepAndOutcome()
    {
        var settings = StarshipExpeditionSettings.NormalizeAndValidate(new());
        var expeditionService = new Mock<IStarshipExpeditionService>();
        var steps = new List<StarshipEventStepDefinition>
        {
            new()
            {
                StepId = "approach", Type = StarshipEventStepType.Vote,
                Choices = [new() { ChoiceId = "scan", Label = "Scan the debris", NextStepId = "scan-report" }]
            },
            new() { StepId = "scan-report", Type = StarshipEventStepType.Automatic, NextStepId = "plan" },
            new()
            {
                StepId = "plan", Type = StarshipEventStepType.Vote,
                Choices = [new() { ChoiceId = "proceed", Label = "Proceed to the wreck", NextStepId = "recovery" }]
            },
            new()
            {
                StepId = "recovery", Type = StarshipEventStepType.Vote,
                Choices = [new() { ChoiceId = "secure", Label = "Secure the cache", NextStepId = "ending" }]
            },
            new() { StepId = "ending", Type = StarshipEventStepType.End }
        };
        var previewEvent = new StarshipExpeditionEventSnapshot
        {
            EventId = Guid.NewGuid(), Sequence = 1, EventType = "Hazard", Title = "Five Step Preview",
            Sector = "Kepler Reach", StepDefinitions = steps,
            Path =
            [
                new() { StepNumber = 1, StepId = "approach", StepType = "Vote", ChoiceId = "scan", Label = "Scan the debris" },
                new() { StepNumber = 2, StepId = "scan-report", StepType = "Automatic", Label = "The scan returns a signal." },
                new() { StepNumber = 3, StepId = "plan", StepType = "Vote", ChoiceId = "proceed", Label = "Proceed to the wreck" },
                new() { StepNumber = 4, StepId = "recovery", StepType = "Vote", ChoiceId = "secure", Label = "Secure the cache" },
                new() { StepNumber = 5, StepId = "ending", StepType = "End", Label = "The crew recovers the cache." }
            ],
            OutcomeResult = StarshipExpeditionNarrative.OutcomeSuccess,
            OutcomeRarity = "Rare",
            OutcomeStory = "The crew returns with a rare cache."
        };
        expeditionService.Setup(service => service.BuildPreview(settings, 12345, StarshipPreviewVoterPolicy.Default))
            .Returns([previewEvent]);
        await using var context = CreatePageContext(settings, new Mock<IStarshipExpeditionSettingsStore>(), expeditionService);
        var page = context.Render<StarshipExpeditionGame>();
        await page.InvokeAsync(() => page.FindComponent<MudTabs>().Instance.ActivatePanelAsync(3));

        await page.FindAll("button").Single(button => button.TextContent.Trim() == "Generate Preview")
            .ClickAsync(new MouseEventArgs());

        Assert.Contains("Resolved path", page.Markup);
        Assert.Contains("Scan the debris", page.Markup);
        Assert.Contains("Automatic step", page.Markup);
        Assert.Contains("Seeded outcome: Success (Rare)", page.Markup);
        Assert.Equal(5, page.Find("table tbody").Children.Length);
    }

    [Fact]
    public async Task BulkRarityPreview_ShowsValuesAndIsInvalidatedWhenInputsChange()
    {
        var settings = StarshipExpeditionSettings.NormalizeAndValidate(new());
        var profile = new StarshipRewardProfile
        {
            Id = "bulk-test", Name = "Bulk Test", Tiers = [new() { Name = "Common", Weight = 1, Rewards = [new() { PointTypeId = Guid.CreateVersion7(), Minimum = 5, Maximum = 10 }] }]
        };
        settings.RewardProfiles.Add(profile);
        var store = new Mock<IStarshipExpeditionSettingsStore>();
        await using var context = CreatePageContext(settings, store);
        var page = context.Render<StarshipExpeditionGame>();
        await page.InvokeAsync(() => page.FindComponent<MudTabs>().Instance.ActivatePanelAsync(2));
        Assert.Empty(page.FindComponents<StarshipRewardProfileEditor>());

        await page.FindComponents<MudCheckBox<bool>>().Single(item => item.Instance.Label == profile.Name)
            .Find("input").ChangeAsync(new ChangeEventArgs { Value = true });
        var rarity = page.FindComponents<MudSelect<string>>().Single(item => item.Instance.Label == "Rarity");
        await page.InvokeAsync(() => rarity.Instance.ValueChanged.InvokeAsync("Common"));
        await page.FindComponents<MudNumericField<long?>>().Single(item => item.Instance.Label == "Minimum")
            .Find("input").ChangeAsync(new ChangeEventArgs { Value = "20" });
        await page.FindComponents<MudNumericField<long?>>().Single(item => item.Instance.Label == "Maximum")
            .Find("input").ChangeAsync(new ChangeEventArgs { Value = "30" });

        await page.FindAll("button").Single(button => button.TextContent.Trim() == "Preview Changes").ClickAsync(new MouseEventArgs());
        Assert.Contains("minimum 20, maximum 30", page.Markup);
        Assert.Contains("1 reward entries", page.Markup);

        await page.FindComponents<MudNumericField<long?>>().Single(item => item.Instance.Label == "Minimum")
            .Find("input").ChangeAsync(new ChangeEventArgs { Value = "25" });
        Assert.DoesNotContain("Set minimum 20", page.Markup);
        Assert.DoesNotContain("Apply to Unsaved Settings", page.Markup);
    }

    [Fact]
    public async Task BulkRarityEditor_UpdatesOneCurrencyAndAddsANewCurrencyReward()
    {
        var settings = StarshipExpeditionSettings.NormalizeAndValidate(new());
        var pointTypeId1 = Guid.CreateVersion7();
        var pointTypeId2 = Guid.CreateVersion7();
        var profile = new StarshipRewardProfile
        {
            Id = "bulk-two-types", Name = "Two Types", Tiers =
            [
                new() { Name = "Common", Weight = 1, Rewards = [new() { PointTypeId = pointTypeId1, Minimum = 5, Maximum = 10 }] },
                new() { Name = "Uncommon", Weight = 1, Rewards = [] }
            ]
        };
        settings.RewardProfiles.Add(profile);
        var store = new Mock<IStarshipExpeditionSettingsStore>();
        var dialog = new Mock<IDialogService>();
        dialog.Setup(service => service.ShowMessageBoxAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<DialogOptions?>()))
            .Returns(Task.FromResult<bool?>(true));
        await using var context = CreatePageContext(settings, store,
            pointTypes: [new() { Id = pointTypeId1, Name = "Credits" }, new() { Id = pointTypeId2, Name = "Tokens" }],
            dialogService: dialog.Object);
        var page = context.Render<StarshipExpeditionGame>();
        await page.InvokeAsync(() => page.FindComponent<MudTabs>().Instance.ActivatePanelAsync(2));

        await page.FindComponents<MudCheckBox<bool>>().Single(item => item.Instance.Label == profile.Name)
            .Find("input").ChangeAsync(new ChangeEventArgs { Value = true });
        var rarity = page.FindComponents<MudSelect<string>>().Single(item => item.Instance.Label == "Rarity");
        await page.InvokeAsync(() => rarity.Instance.ValueChanged.InvokeAsync("Common"));
        var pointType = page.FindComponents<MudSelect<Guid?>>().Single(item => item.Instance.Label == "Point Type");
        await page.InvokeAsync(() => pointType.Instance.ValueChanged.InvokeAsync(pointTypeId1));
        await page.FindComponents<MudNumericField<long?>>().Single(item => item.Instance.Label == "Minimum")
            .Find("input").ChangeAsync(new ChangeEventArgs { Value = "20" });
        await page.FindComponents<MudNumericField<long?>>().Single(item => item.Instance.Label == "Maximum")
            .Find("input").ChangeAsync(new ChangeEventArgs { Value = "30" });
        await page.FindAll("button").Single(button => button.TextContent.Trim() == "Preview Changes").ClickAsync(new MouseEventArgs());
        await page.FindAll("button").Single(button => button.TextContent.Trim() == "Apply to Unsaved Settings").ClickAsync(new MouseEventArgs());

        var updatedProfile = settings.RewardProfiles.Single(item => item.Id == profile.Id);
        Assert.Equal((20L, 30L), (updatedProfile.Tiers[0].Rewards[0].Minimum, updatedProfile.Tiers[0].Rewards[0].Maximum));
        Assert.DoesNotContain(updatedProfile.Tiers[0].Rewards, reward => reward.PointTypeId == pointTypeId2);

        await page.FindComponents<MudCheckBox<bool>>().Single(item => item.Instance.Label == profile.Name)
            .Find("input").ChangeAsync(new ChangeEventArgs { Value = true });
        var addMode = page.FindComponents<MudSwitch<bool>>().Single(item => item.Instance.Label == "Add reward to tiers instead of updating existing rewards");
        await page.InvokeAsync(() => addMode.Instance.ValueChanged.InvokeAsync(true));
        var addRarity = page.FindComponents<MudSelect<string>>().Single(item => item.Instance.Label == "Rarity");
        var addPointType = page.FindComponents<MudSelect<Guid?>>().Single(item => item.Instance.Label == "Point Type");
        await page.InvokeAsync(() => addRarity.Instance.ValueChanged.InvokeAsync("Common"));
        await page.InvokeAsync(() => addPointType.Instance.ValueChanged.InvokeAsync(pointTypeId2));
        await page.FindComponents<MudNumericField<long?>>().Single(item => item.Instance.Label == "Minimum")
            .Find("input").ChangeAsync(new ChangeEventArgs { Value = "40" });
        await page.FindComponents<MudNumericField<long?>>().Single(item => item.Instance.Label == "Maximum")
            .Find("input").ChangeAsync(new ChangeEventArgs { Value = "60" });
        await page.FindAll("button").Single(button => button.TextContent.Trim() == "Preview Changes").ClickAsync(new MouseEventArgs());
        Assert.DoesNotContain("mud-alert-error", page.Markup);
        await page.FindAll("button").Single(button => button.TextContent.Trim() == "Apply to Unsaved Settings").ClickAsync(new MouseEventArgs());

        var addedReward = Assert.Single(settings.RewardProfiles.Single(item => item.Id == profile.Id).Tiers[0].Rewards,
            reward => reward.PointTypeId == pointTypeId2);
        Assert.Equal((40L, 60L), (addedReward.Minimum, addedReward.Maximum));
    }

    [Fact]
    public async Task RemoveRewardProfile_ClearsCatalogReferencesCaseInsensitivelyWithImmutableUpdates()
    {
        var settings = new StarshipExpeditionSettings();
        var profile = new StarshipRewardProfile { Id = "review-profile", Name = "Review Profile", Tiers = [new() { Name = "Common" }] };
        settings.RewardProfiles.Add(profile);
        settings.EventRewardProfileIds["SignalDetected"] = profile.Id;
        var index = settings.EventCatalog.FindIndex(definition => definition.EventType == "SignalDetected");
        settings.EventCatalog[index] = settings.EventCatalog[index] with { RewardProfileId = profile.Id };
        var store = new Mock<IStarshipExpeditionSettingsStore>();
        await using var context = CreatePageContext(settings, store);
        var page = context.Render<StarshipExpeditionGame>();
        await page.InvokeAsync(() => page.FindComponent<MudTabs>().Instance.ActivatePanelAsync(2));
        await page.WaitForAssertionAsync(() => Assert.Contains(page.FindComponents<MudExpansionPanel>(),
            component => component.Instance.Text?.StartsWith("Review Profile", StringComparison.Ordinal) == true), TimeSpan.FromSeconds(10));
        var original = settings.EventCatalog[index] with { RewardProfileId = "REVIEW-PROFILE" };
        settings.EventCatalog[index] = original;
        var panel = page.FindComponents<MudExpansionPanel>().Single(component => component.Instance.Text?.StartsWith("Review Profile", StringComparison.Ordinal) == true);

        await panel.FindAll("button").Single(button => button.TextContent.Trim() == "Delete Profile").ClickAsync(new MouseEventArgs());

        Assert.DoesNotContain(profile, settings.RewardProfiles);
        Assert.Equal(string.Empty, settings.EventRewardProfileIds["SignalDetected"]);
        Assert.Equal(original with { RewardProfileId = string.Empty }, settings.EventCatalog[index]);
        Assert.Equal("REVIEW-PROFILE", original.RewardProfileId);

        await page.FindAll("button").Single(button => button.TextContent.Trim() == "Save Reward Profiles")
            .ClickAsync(new MouseEventArgs());
        await page.WaitForAssertionAsync(() => store.Verify(service => service.SaveAsync(
            It.Is<StarshipExpeditionSettings>(saved => saved.RewardProfiles.All(item => item.Id != profile.Id) &&
                saved.EventCatalog[index].RewardProfileId == string.Empty), It.IsAny<CancellationToken>()), Times.Once));
    }

    [Fact]
    public async Task CloneRewardProfile_CreatesIndependentCustomCopyWithUniqueNameAndId()
    {
        var pointTypeId = Guid.CreateVersion7();
        var actionId = Guid.CreateVersion7();
        var source = new StarshipRewardProfile
        {
            Id = "clone-source",
            Name = "Clone Source",
            EventType = "SignalDetected",
            Enabled = true,
            Tiers =
            [
                new()
                {
                    Id = "common", Name = "Common", Weight = 2,
                    Rewards = [new() { PointTypeId = pointTypeId, PointTypeName = "Credits", Minimum = 10, Maximum = 20 }],
                    Actions = [new() { ActionId = actionId, ActionName = "Celebrate", Timing = StarshipActionTimings.AfterBank }]
                }
            ],
            Caps = [new() { PointTypeId = pointTypeId, MaximumPerEvent = 50 }],
            LossRules = [new() { PointTypeId = pointTypeId, PointTypeName = "Credits", Percent = 20 }]
        };
        var settings = new StarshipExpeditionSettings { RewardProfiles = [.. new StarshipExpeditionSettings().RewardProfiles, source] };
        var store = new Mock<IStarshipExpeditionSettingsStore>();
        await using var context = CreatePageContext(settings, store);
        var page = context.Render<StarshipExpeditionGame>();
        await page.InvokeAsync(() => page.FindComponent<MudTabs>().Instance.ActivatePanelAsync(2));
        await page.WaitForAssertionAsync(() => Assert.Contains(page.FindComponents<MudExpansionPanel>(),
            component => component.Instance.Text?.StartsWith(source.Name, StringComparison.Ordinal) == true), TimeSpan.FromSeconds(10));
        var sourcePanel = page.FindComponents<MudExpansionPanel>().Single(component => component.Instance.Text?.StartsWith(source.Name, StringComparison.Ordinal) == true);

        await sourcePanel.FindAll("button").Single(button => button.TextContent.Trim() == "Clone Profile").ClickAsync(new MouseEventArgs());

        var clone = settings.RewardProfiles.Single(profile => profile.Name == "Clone Source Copy");
        Assert.NotEqual(source.Id, clone.Id);
        Assert.Equal(string.Empty, clone.EventType);
        Assert.True(clone.Enabled);
        Assert.Equal(source.Tiers[0].Weight, clone.Tiers[0].Weight);
        Assert.Equal(source.Tiers[0].Rewards[0].Minimum, clone.Tiers[0].Rewards[0].Minimum);
        Assert.Equal(source.Tiers[0].Actions[0].Timing, clone.Tiers[0].Actions[0].Timing);
        Assert.Equal(source.Caps[0].MaximumPerEvent, clone.Caps[0].MaximumPerEvent);
        Assert.Equal(source.LossRules[0].Percent, clone.LossRules[0].Percent);
        Assert.NotSame(source.Tiers[0], clone.Tiers[0]);
        Assert.NotSame(source.Tiers[0].Rewards[0], clone.Tiers[0].Rewards[0]);

        clone.Tiers[0].Rewards[0].Minimum = 99;
        Assert.Equal(10, source.Tiers[0].Rewards[0].Minimum);
    }

    private static BunitContext CreatePageContext(StarshipExpeditionSettings settings, Mock<IStarshipExpeditionSettingsStore> store,
        Mock<IStarshipExpeditionService>? expeditionService = null, IReadOnlyList<PointType>? pointTypes = null,
        IDialogService? dialogService = null, Mock<IActionManagementService>? actionManagementService = null)
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.JSInterop.SetupModule("./js/starshipEditor.js");
        context.Services.AddMudServices();
        context.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        context.Services.AddSingleton(new MediaUploadService(Path.GetTempPath(), NullLogger<MediaUploadService>.Instance));
        context.ComponentFactories.AddStub<HelpButton>();
        context.ComponentFactories.AddStub<PenguinTwitchBot.Shared.MediaUrlPicker>();
        context.ComponentFactories.AddStub<StarshipRewardProfileEditor>();
        store.Setup(instance => instance.LoadAsync(It.IsAny<CancellationToken>())).ReturnsAsync(settings);
        store.Setup(instance => instance.SaveAsync(It.IsAny<StarshipExpeditionSettings>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var points = new Mock<IPointsSystem>();
        points.Setup(instance => instance.GetPointTypes()).ReturnsAsync(pointTypes ?? []);
        var actions = actionManagementService ?? new Mock<IActionManagementService>();
        actions.Setup(instance => instance.GetAllActionsAsync()).ReturnsAsync(new List<ActionType>());
        var features = new Mock<IFeatureRuntimeCoordinator>();
        features.Setup(instance => instance.IsEnabled(It.IsAny<string>())).Returns(true);
        context.Services.AddSingleton(store.Object);
        context.Services.AddSingleton(points.Object);
        context.Services.AddSingleton(actions.Object);
        if (dialogService != null) context.Services.AddSingleton(dialogService);
        context.Services.AddSingleton(features.Object);
        context.Services.AddSingleton(expeditionService?.Object ?? Mock.Of<IStarshipExpeditionService>());
        context.Render<MudPopoverProvider>();
        return context;
    }
}