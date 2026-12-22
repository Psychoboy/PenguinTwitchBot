using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Models.Themes;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public class AppAndThemeAdminControllersTests
{
    private static int StatusOf<T>(ActionResult<T> result) =>
        result.Result is IStatusCodeActionResult status ? status.StatusCode ?? 0 : StatusCodes.Status200OK;

    private static int StatusOf(IActionResult result) =>
        result is IStatusCodeActionResult status ? status.StatusCode ?? 0 : StatusCodes.Status200OK;

    private static T ValueOf<T>(ActionResult<T> result) =>
        Assert.IsAssignableFrom<T>(Assert.IsAssignableFrom<ObjectResult>(result.Result).Value);

    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
            .Build();

    #region App settings

    private readonly ISettingsFileManager _files = Substitute.For<ISettingsFileManager>();
    private readonly IChatHistoryRetentionSettingsService _chatRetention = Substitute.For<IChatHistoryRetentionSettingsService>();
    private readonly IIpLogRetentionSettingsService _ipRetention = Substitute.For<IIpLogRetentionSettingsService>();
    private readonly IScheduledJobSettingsService _jobs = Substitute.For<IScheduledJobSettingsService>();
    private readonly IFeatureRuntimeCoordinator _features = Substitute.For<IFeatureRuntimeCoordinator>();
    private readonly IEmoteService _emotes = Substitute.For<IEmoteService>();

    private readonly PenguinTwitchBot.Bot.Analytics.IUsageAnalyticsSettingsService _usageSettings = UsageSettings();

    private static PenguinTwitchBot.Bot.Analytics.IUsageAnalyticsSettingsService UsageSettings()
    {
        var settings = Substitute.For<PenguinTwitchBot.Bot.Analytics.IUsageAnalyticsSettingsService>();
        settings.Current.Returns(new PenguinTwitchBot.Bot.Analytics.UsageAnalyticsSettings());
        return settings;
    }

    private AppSettingsController App(IConfiguration? config = null) =>
        new(config ?? Config(), _files, _chatRetention, _ipRetention, _jobs, _features, _emotes, NullLogger<AppSettingsController>.Instance, _usageSettings);

    private static RuntimeFeatureState Feature(string key, bool isCore = false, bool enabled = true, bool running = true) =>
        new(key, $"{key} Service", $"{key}Module", isCore, enabled, running, $"{key} description");

    [Fact]
    public void General_FallsBackToDefaultsWhenUnset()
    {
        var general = ValueOf(App().GetGeneral());

        Assert.Equal(AppBootstrapController.DefaultApplicationTitle, general.ApplicationTitle);
        Assert.Equal(AppBootstrapController.DefaultStarCitizenReferralUrl, general.StarCitizenReferralUrl);
        Assert.Equal(string.Empty, general.WeatherDefaultLocation);
    }

    [Fact]
    public void General_ReturnsConfiguredValues()
    {
        var config = Config(("ApplicationTitle", "My Bot"), ("Weather:DefaultLocation", "Seattle"), ("SupportLinks:StarCitizenReferral", "https://example.com/ref"));

        var general = ValueOf(App(config).GetGeneral());

        Assert.Equal("My Bot", general.ApplicationTitle);
        Assert.Equal("Seattle", general.WeatherDefaultLocation);
        Assert.Equal("https://example.com/ref", general.StarCitizenReferralUrl);
    }

    [Fact]
    public async Task SaveTitle_TrimsAndUsesDefaultWhenBlank()
    {
        var saved = ValueOf(await App().SaveTitle(new SaveApplicationTitleRequest("  ")));

        Assert.Equal(AppBootstrapController.DefaultApplicationTitle, saved.ApplicationTitle);
        await _files.Received(1).AddOrUpdateMainAppSetting("ApplicationTitle", AppBootstrapController.DefaultApplicationTitle);

        await App().SaveTitle(new SaveApplicationTitleRequest(" Penguin Live "));
        await _files.Received(1).AddOrUpdateMainAppSetting("ApplicationTitle", "Penguin Live");
    }

    [Fact]
    public async Task SaveTitle_RejectsNullBodyAndLongTitle()
    {
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await App().SaveTitle(null)));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await App().SaveTitle(new SaveApplicationTitleRequest(new string('a', AppSettingsController.MaxTitleLength + 1)))));
        await _files.DidNotReceiveWithAnyArgs().AddOrUpdateMainAppSetting<string>(default!, default!);
    }

    [Fact]
    public async Task SaveWeatherLocation_WritesBothSettingsFiles()
    {
        var saved = ValueOf(await App().SaveWeatherLocation(new SaveWeatherLocationRequest(" 85234 ")));

        Assert.Equal("85234", saved.WeatherDefaultLocation);
        await _files.Received(1).AddOrUpdateAppSetting("Weather:DefaultLocation", "85234");
        await _files.Received(1).AddOrUpdateMainAppSetting("Weather:DefaultLocation", "85234");
    }

    [Theory]
    [InlineData("ftp://example.com/ref")]
    [InlineData("not a url")]
    [InlineData("javascript:alert(1)")]
    public async Task SaveSupportLinks_RejectsNonHttpUrls(string url)
    {
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await App().SaveSupportLinks(new SaveSupportLinksRequest(url))));
    }

    [Fact]
    public async Task SaveSupportLinks_BlankRestoresDefault()
    {
        var saved = ValueOf(await App().SaveSupportLinks(new SaveSupportLinksRequest("")));

        Assert.Equal(AppBootstrapController.DefaultStarCitizenReferralUrl, saved.StarCitizenReferralUrl);
        await _files.Received(1).AddOrUpdateMainAppSetting("SupportLinks:StarCitizenReferral", AppBootstrapController.DefaultStarCitizenReferralUrl);
    }

    [Fact]
    public async Task Retention_ReadsWithDefaults()
    {
        _chatRetention.GetChatHistoryMonthsToKeepAsync(12).Returns(24);
        _ipRetention.GetIpLogMonthsToKeepAsync(6).Returns(3);
        _jobs.GetTtsCleanupMaxAgeHoursAsync(1).Returns(2);
        _jobs.GetClipsCleanupMaxAgeDaysAsync(30).Returns(60);
        _usageSettings.Current.Returns(new PenguinTwitchBot.Bot.Analytics.UsageAnalyticsSettings(RetentionDays: 90));

        Assert.Equal(new AppRetentionDto(24, 3, 2, 60, 90), ValueOf(await App().GetRetention()));
    }

    [Theory]
    [InlineData(null, 6, 1, 30)]
    [InlineData(-1, 6, 1, 30)]
    [InlineData(12, 121, 1, 30)]
    [InlineData(12, 6, 721, 30)]
    [InlineData(12, 6, 1, 3651)]
    public async Task SaveRetention_RejectsMissingOrOutOfRange(int? chat, int? ip, int? tts, int? clips)
    {
        var result = await App().SaveRetention(new SaveAppRetentionRequest(chat, ip, tts, clips));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await _chatRetention.DidNotReceiveWithAnyArgs().SetChatHistoryMonthsToKeepAsync(default);
    }

    [Fact]
    public async Task SaveRetention_PersistsAllValues()
    {
        await App().SaveRetention(new SaveAppRetentionRequest(0, 120, 720, 3650));

        await _chatRetention.Received(1).SetChatHistoryMonthsToKeepAsync(0);
        await _ipRetention.Received(1).SetIpLogMonthsToKeepAsync(120);
        await _jobs.Received(1).SetTtsCleanupMaxAgeHoursAsync(720);
        await _jobs.Received(1).SetClipsCleanupMaxAgeDaysAsync(3650);
        await _usageSettings.DidNotReceiveWithAnyArgs().SaveAsync(default!);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3651)]
    public async Task SaveRetention_RejectsOutOfRangeUsageAnalyticsDays(int days)
    {
        var result = await App().SaveRetention(new SaveAppRetentionRequest(12, 6, 1, 30, days));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await _usageSettings.DidNotReceiveWithAnyArgs().SaveAsync(default!);
    }

    [Fact]
    public async Task SaveRetention_PersistsUsageAnalyticsDays()
    {
        _usageSettings.Current.Returns(new PenguinTwitchBot.Bot.Analytics.UsageAnalyticsSettings(Emotes: false));

        await App().SaveRetention(new SaveAppRetentionRequest(12, 6, 1, 30, 180));

        await _usageSettings.Received(1).SaveAsync(new PenguinTwitchBot.Bot.Analytics.UsageAnalyticsSettings(Emotes: false, RetentionDays: 180));
    }

    [Fact]
    public async Task SetFeatureEnabled_ValidatesStateBeforeCallingCoordinator()
    {
        _features.GetFeatures().Returns([Feature("Core", isCore: true), Feature("Tts", enabled: true)]);
        var controller = App();

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SetFeatureEnabled("Tts", new SetFeatureEnabledRequest(null))));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.SetFeatureEnabled("Missing", new SetFeatureEnabledRequest(false))));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.SetFeatureEnabled("Core", new SetFeatureEnabledRequest(false))));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.SetFeatureEnabled("Tts", new SetFeatureEnabledRequest(true))));
        await _features.DidNotReceiveWithAnyArgs().SetEnabledAsync(default!, default, default);
    }

    [Fact]
    public async Task SetFeatureEnabled_TogglesOptionalFeature()
    {
        _features.GetFeatures().Returns([Feature("Tts", enabled: true)]);

        var result = await App().SetFeatureEnabled("tts", new SetFeatureEnabledRequest(false));

        Assert.Equal(StatusCodes.Status200OK, StatusOf(result));
        await _features.Received(1).SetEnabledAsync("Tts", false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetFeatureEnabled_Returns500WhenStartFails()
    {
        _features.GetFeatures().Returns([Feature("Tts", enabled: false, running: false)]);
        _features.SetEnabledAsync("Tts", true, Arg.Any<CancellationToken>()).ThrowsAsync(new IOException("boom"));

        var result = await App().SetFeatureEnabled("Tts", new SetFeatureEnabledRequest(true));

        Assert.Equal(StatusCodes.Status500InternalServerError, StatusOf(result));
    }

    [Fact]
    public async Task RestartFeature_RequiresEnabledFeature()
    {
        _features.GetFeatures().Returns([Feature("Off", enabled: false, running: false), Feature("On")]);
        var controller = App();

        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.RestartFeature("Off")));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.RestartFeature("Missing")));
        Assert.Equal(StatusCodes.Status200OK, StatusOf(await controller.RestartFeature("On")));
        await _features.Received(1).RestartAsync("On", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetJobs_ReturnsCatalogWithStoredValues()
    {
        _jobs.GetJobEnabledAsync(Arg.Any<string>(), true).Returns(true);
        _jobs.GetJobCronAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(ci => ci.ArgAt<string>(1));
        _jobs.GetRunOnStartupAsync(Arg.Any<string>(), true).Returns(true);
        _jobs.GetJobCronAsync(IScheduledJobSettingsService.TriggerBackupJobName, Arg.Any<string>()).Returns("0 0 1 * * ?");

        var jobs = ValueOf(await App().GetJobs());

        Assert.Equal(ScheduledJobCatalog.Jobs.Count, jobs.Count);
        var backup = jobs.Single(j => j.Name == IScheduledJobSettingsService.TriggerBackupJobName);
        Assert.Equal("0 0 1 * * ?", backup.Cron);
        Assert.Equal("0 0 12 * * ?", backup.DefaultCron);
        Assert.False(backup.SupportsRunOnStartup);
        Assert.False(backup.RunOnStartup);
        Assert.NotNull(jobs.Single(j => j.Name == IScheduledJobSettingsService.SyncSubscribersJobName).Note);
        Assert.True(jobs.Single(j => j.Name == IScheduledJobSettingsService.UpdateRolesJobName).IsCore);
        Assert.False(backup.IsCore);
    }

    [Fact]
    public async Task SaveJobs_RejectsInvalidInput()
    {
        var controller = App();

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveJobs(new SaveScheduledJobsRequest(null))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveJobs(new SaveScheduledJobsRequest([new("Nope", true, "0 0 12 * * ?", false)]))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveJobs(new SaveScheduledJobsRequest([
            new(IScheduledJobSettingsService.TriggerBackupJobName, true, "0 0 12 * * ?", false),
            new(IScheduledJobSettingsService.TriggerBackupJobName, true, "0 0 12 * * ?", false)]))));
        var invalid = await controller.SaveJobs(new SaveScheduledJobsRequest([new(IScheduledJobSettingsService.TriggerBackupJobName, true, "every day", false)]));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(invalid));
        Assert.Contains("Trigger Backup", Assert.IsType<ProblemDetails>(Assert.IsAssignableFrom<ObjectResult>(invalid.Result).Value).Detail);
        await _jobs.DidNotReceiveWithAnyArgs().SetJobCronAsync(default!, default!);
    }

    [Fact]
    public async Task SaveJobs_PersistsAndOnlyWritesRunOnStartupWhenSupported()
    {
        _jobs.GetJobCronAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(ci => ci.ArgAt<string>(1));

        await App().SaveJobs(new SaveScheduledJobsRequest([
            new(IScheduledJobSettingsService.TriggerBackupJobName, false, " 0 0 6 * * ? ", true),
            new(IScheduledJobSettingsService.CleanupClipsJobName, true, "0 0/15 * * * ?", false)]));

        await _jobs.Received(1).SetJobEnabledAsync(IScheduledJobSettingsService.TriggerBackupJobName, false);
        await _jobs.Received(1).SetJobCronAsync(IScheduledJobSettingsService.TriggerBackupJobName, "0 0 6 * * ?");
        await _jobs.DidNotReceive().SetRunOnStartupAsync(IScheduledJobSettingsService.TriggerBackupJobName, Arg.Any<bool>());
        await _jobs.Received(1).SetRunOnStartupAsync(IScheduledJobSettingsService.CleanupClipsJobName, false);
    }

    [Fact]
    public void JobCatalog_DefaultsAreValidAndUnique()
    {
        Assert.Equal(ScheduledJobCatalog.Jobs.Count, ScheduledJobCatalog.Jobs.Select(j => j.Name).Distinct().Count());
        Assert.All(ScheduledJobCatalog.Jobs, j => Assert.True(AppSettingsController.IsValidCron(j.DefaultCron), j.Name));
    }

    [Fact]
    public async Task RefreshEmotes_ReturnsCountOr502()
    {
        _emotes.RefreshEmotesAsync().Returns(new Dictionary<string, string> { ["a"] = "1", ["b"] = "2" });
        Assert.Equal(2, ValueOf(await App().RefreshEmotes()).Count);

        _emotes.RefreshEmotesAsync().ThrowsAsync(new HttpRequestException("down"));
        Assert.Equal(StatusCodes.Status502BadGateway, StatusOf(await App().RefreshEmotes()));
    }

    #endregion

    #region Themes

    private readonly ICustomThemeService _themes = Substitute.For<ICustomThemeService>();

    private ThemesAdminController Themes() => new(_themes, NullLogger<ThemesAdminController>.Instance);

    private static CustomThemeModel Theme(string id, bool isDefault = false, bool enabled = true) => new()
    {
        Id = id,
        Name = $"Theme {id}",
        IsDefault = isDefault,
        IsEnabled = enabled,
        LightPalette = new ThemePaletteModel { Primary = "#112233" },
        DarkPalette = new ThemePaletteModel { Primary = "#445566" },
    };

    private static SaveThemeRequest Request(string name = "Custom", bool isDefault = false, bool enabled = true, string? primary = "#123456") =>
        new(name, "desc", isDefault, enabled, new ThemePaletteModel { Primary = primary }, new ThemePaletteModel { Primary = primary });

    [Fact]
    public async Task GetThemes_FlagsUndeletableThemes()
    {
        _themes.GetThemesAsync().Returns([Theme(PresetThemes.DefaultThemeId), Theme("custom-default", isDefault: true), Theme("custom")]);

        var themes = ValueOf(await Themes().GetThemes());

        Assert.Equal([false, false, true], themes.Select(t => t.CanDelete));
    }

    [Theory]
    [InlineData("", "#123456")]
    [InlineData("Name", "not-a-color")]
    public async Task Create_RejectsInvalidRequests(string name, string primary)
    {
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await Themes().Create(Request(name, primary: primary))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await Themes().Create(null)));
        await _themes.DidNotReceiveWithAnyArgs().SaveThemeAsync(default!);
    }

    [Fact]
    public async Task Create_SavesTrimmedThemeWithNewId()
    {
        CustomThemeModel? saved = null;
        await _themes.SaveThemeAsync(Arg.Do<CustomThemeModel>(t => saved = t));

        var result = await Themes().Create(Request("  Neon  ", primary: " #ABCDEF "));

        Assert.Equal(StatusCodes.Status201Created, StatusOf(result));
        Assert.NotNull(saved);
        Assert.Equal("Neon", saved.Name);
        Assert.Equal("#ABCDEF", saved.LightPalette.Primary);
        Assert.False(string.IsNullOrEmpty(saved.Id));
        Assert.False(saved.IsBuiltIn);
    }

    [Fact]
    public async Task Update_Returns404AndBlocksUnsettingDefault()
    {
        _themes.GetThemeByIdAsync("default-theme").Returns(Theme("default-theme", isDefault: true));
        var controller = Themes();

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.Update("missing", Request())));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.Update("default-theme", Request(isDefault: false))));
        await _themes.DidNotReceiveWithAnyArgs().SaveThemeAsync(default!);
    }

    [Fact]
    public async Task Update_KeepsIdAndBuiltInFlag()
    {
        var existing = Theme("preset");
        existing.IsBuiltIn = true;
        _themes.GetThemeByIdAsync("preset").Returns(existing);
        CustomThemeModel? saved = null;
        await _themes.SaveThemeAsync(Arg.Do<CustomThemeModel>(t => saved = t));

        Assert.Equal(StatusCodes.Status200OK, StatusOf(await Themes().Update("preset", Request("Renamed"))));
        Assert.Equal("preset", saved!.Id);
        Assert.True(saved.IsBuiltIn);
        Assert.Equal("Renamed", saved.Name);
    }

    [Fact]
    public async Task Delete_BlocksDefaultAndBuiltInDefault()
    {
        _themes.GetThemeByIdAsync("current-default").Returns(Theme("current-default", isDefault: true));
        _themes.GetThemeByIdAsync(PresetThemes.DefaultThemeId).Returns(Theme(PresetThemes.DefaultThemeId));
        _themes.GetThemeByIdAsync("custom").Returns(Theme("custom"));
        var controller = Themes();

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.Delete("missing")));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.Delete("current-default")));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.Delete(PresetThemes.DefaultThemeId)));
        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(await controller.Delete("custom")));
        await _themes.Received(1).DeleteThemeAsync("custom");
    }

    [Fact]
    public async Task SetEnabled_BlocksDisablingDefault()
    {
        _themes.GetThemeByIdAsync("d").Returns(Theme("d", isDefault: true));
        var controller = Themes();

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SetEnabled("d", new SetThemeEnabledRequest(null))));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.SetEnabled("d", new SetThemeEnabledRequest(false))));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.SetEnabled("x", new SetThemeEnabledRequest(true))));
        await _themes.DidNotReceiveWithAnyArgs().SetThemeEnabledAsync(default!, default);
    }

    [Fact]
    public async Task Duplicate_SavesCopyWithNewName()
    {
        _themes.GetThemeByIdAsync("a").Returns(Theme("a", isDefault: true));
        CustomThemeModel? saved = null;
        await _themes.SaveThemeAsync(Arg.Do<CustomThemeModel>(t => saved = t));

        var result = await Themes().Duplicate("a");

        Assert.Equal(StatusCodes.Status201Created, StatusOf(result));
        Assert.Equal("Theme a (Copy)", saved!.Name);
        Assert.NotEqual("a", saved.Id);
        Assert.False(saved.IsDefault);
    }

    [Fact]
    public void Preview_ResolvesDefaultsAndFlagsLowContrastOverrides()
    {
        var request = new SaveThemeRequest(
            "Preview",
            "",
            false,
            true,
            new ThemePaletteModel { Primary = "#FFFFFF", PrimaryContrastText = "#FEFEFE" },
            new ThemePaletteModel { Primary = "#000000", PrimaryContrastText = "#FFFFFF" });

        var preview = ValueOf(Themes().Preview(request));

        Assert.True(preview.LightLowContrast);
        Assert.False(preview.DarkLowContrast);
        Assert.False(string.IsNullOrEmpty(preview.Theme.DarkPalette.Background));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(Themes().Preview(request with { DarkPalette = null })));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(Themes().Preview(Request(primary: "nope"))));
    }

    [Fact]
    public void ParseImport_ClearsIdentityAndRejectsBadJson()
    {
        _themes.ParseThemesFromJson("good").Returns([Theme("imported", isDefault: true)]);
        _themes.ParseThemesFromJson("bad").Throws(new System.Text.Json.JsonException("broken"));
        var controller = Themes();

        var parsed = Assert.Single(ValueOf(controller.ParseImport(new ParseThemesRequest("good"))));
        Assert.Equal(string.Empty, parsed.Id);
        Assert.False(parsed.IsDefault);
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(controller.ParseImport(new ParseThemesRequest("bad"))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(controller.ParseImport(new ParseThemesRequest(" "))));
    }

    [Fact]
    public async Task Import_ValidatesThenImportsWithNewIdsAndNoDefault()
    {
        _themes.ExportThemesToJson(Arg.Any<IEnumerable<CustomThemeModel>>()).Returns("payload");
        _themes.ImportThemesFromJsonAsync("payload", true).Returns([Theme("new-id")]);
        var controller = Themes();

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.Import(new ImportThemesRequest([]))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.Import(new ImportThemesRequest([Request(" ")]))));

        var result = ValueOf(await controller.Import(new ImportThemesRequest([Request("Imported", isDefault: true)])));

        Assert.Equal("new-id", Assert.Single(result).Id);
        _themes.Received(1).ExportThemesToJson(Arg.Is<IEnumerable<CustomThemeModel>>(list => list.All(t => !t.IsDefault)));
    }

    [Fact]
    public async Task ExportTheme_ReturnsJsonFileOr404()
    {
        _themes.GetThemeByIdAsync("a").Returns(Theme("a"));
        _themes.ExportThemeToJson(Arg.Any<CustomThemeModel>()).Returns("{}");

        var file = Assert.IsType<FileContentResult>(await Themes().ExportTheme("a"));
        Assert.Equal("application/json", file.ContentType);
        Assert.StartsWith("Theme_Theme_a_", file.FileDownloadName);
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await Themes().ExportTheme("missing")));
    }

    [Theory]
    [InlineData("My Theme!", "My_Theme")]
    [InlineData("../../etc", "etc")]
    [InlineData("", "custom_theme")]
    public void SafeFileName_StripsUnsafeCharacters(string input, string expected)
    {
        Assert.Equal(expected, ThemesAdminController.SafeFileName(input));
    }

    #endregion
}
