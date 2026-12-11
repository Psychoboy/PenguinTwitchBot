using PenguinTwitchBot.Models.Api.V1;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Games;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public class PointsAndRewardsSettingsControllersTests
{
    private static int StatusOf(IActionResult result) => Assert.IsAssignableFrom<IStatusCodeActionResult>(result).StatusCode ?? 0;

    private static int StatusOf<T>(ActionResult<T> result) =>
        result.Result is IStatusCodeActionResult status ? status.StatusCode ?? 0 : StatusCodes.Status200OK;

    private static T ValueOf<T>(ActionResult<T> result) => Assert.IsAssignableFrom<T>(Assert.IsType<OkObjectResult>(result.Result).Value);

    private static PointType MakePointType(string name, params (PointCommandType Type, string Command)[] commands)
    {
        var pointType = new PointType { Id = Guid.CreateVersion7(), Name = name };
        foreach (var (type, command) in commands)
        {
            pointType.PointCommands.Add(new PointCommand { Id = Guid.CreateVersion7(), CommandType = type, CommandName = command, PointTypeId = pointType.Id });
        }
        return pointType;
    }

    private static PointType StandardPointType(string name)
    {
        var lower = name.ToLowerInvariant();
        return MakePointType(
            name,
            (PointCommandType.Add, $"add{lower}"),
            (PointCommandType.Remove, $"remove{lower}"),
            (PointCommandType.Get, $"get{lower}"),
            (PointCommandType.Set, $"set{lower}"),
            (PointCommandType.AddActive, $"addactive{lower}"));
    }

    private static PointTypeCommandsDto Commands(string suffix) =>
        new($"add{suffix}", $"remove{suffix}", $"get{suffix}", $"set{suffix}", $"addactive{suffix}");

    #region Point settings

    private sealed class PointsFixture
    {
        public IPointsSystem Points { get; } = Substitute.For<IPointsSystem>();
        public IGameSettingsService Settings { get; } = Substitute.For<IGameSettingsService>();
        public ICommandHelper Commands { get; } = Substitute.For<ICommandHelper>();
        public List<PointType> Types { get; } = [];

        public PointsFixture(params PointType[] types)
        {
            Types.AddRange(types);
            Points.GetPointTypes().Returns(_ => Task.FromResult<IEnumerable<PointType>>(Types.ToList()));
            Points.GetPointTypeById(Arg.Any<Guid>()).Returns(call => Task.FromResult(Types.FirstOrDefault(t => t.Id == call.Arg<Guid>())));
        }

        public PointSettingsController Create() => new(Points, Settings, Commands);
    }

    [Fact]
    public async Task PointTypes_Create_NormalizesCommandsAndUsesSafeRanks()
    {
        var fx = new PointsFixture(StandardPointType("Points"));

        var result = await fx.Create().CreatePointType(new SavePointTypeRequest(
            "  Tickets ",
            " Raffle tickets ",
            new PointTypeCommandsDto("!AddTickets", "removetickets", " tickets ", "settickets", "addactivetickets")));

        Assert.Equal(StatusCodes.Status201Created, StatusOf(result));
        await fx.Points.Received(1).AddPointType(Arg.Is<PointType>(p =>
            p.Name == "Tickets"
            && p.Description == "Raffle tickets"
            && p.PointCommands.Count == 5
            && p.PointCommands.Single(c => c.CommandType == PointCommandType.Add).CommandName == "addtickets"
            && p.PointCommands.Single(c => c.CommandType == PointCommandType.Get).CommandName == "tickets"
            && p.PointCommands.Single(c => c.CommandType == PointCommandType.Get).MinimumRank == Rank.Viewer
            && p.PointCommands.Where(c => c.CommandType != PointCommandType.Get).All(c => c.MinimumRank == Rank.Streamer)));
    }

    [Theory]
    [InlineData("", "tickets", "A name is required.")]
    [InlineData("points", "tickets", "already exists")]
    [InlineData("Tickets", "points", "another point type")]
    public async Task PointTypes_Create_RejectsInvalidNamesAndClashes(string name, string suffix, string expected)
    {
        var fx = new PointsFixture(StandardPointType("Points"));

        var result = await fx.Create().CreatePointType(new SavePointTypeRequest(name, "", Commands(suffix)));

        var problem = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        Assert.Contains(expected, Assert.IsType<ProblemDetails>(problem.Value).Detail);
        await fx.Points.DidNotReceiveWithAnyArgs().AddPointType(default!);
    }

    [Fact]
    public async Task PointTypes_Create_RejectsDuplicateAndSpacedOrExistingCommands()
    {
        var fx = new PointsFixture(StandardPointType("Points"));
        fx.Commands.CommandExists("addtickets").Returns(true);
        var controller = fx.Create();

        var duplicate = await controller.CreatePointType(new SavePointTypeRequest("Tickets", "", Commands("tickets") with { Remove = "addtickets2", Set = "addtickets2" }));
        var spaced = await controller.CreatePointType(new SavePointTypeRequest("Tickets", "", Commands("tickets") with { Get = "my tickets" }));
        var existing = await controller.CreatePointType(new SavePointTypeRequest("Tickets", "", Commands("tickets")));
        var missingCommands = await controller.CreatePointType(new SavePointTypeRequest("Tickets", "", null));

        Assert.All(new[] { duplicate, spaced, existing, missingCommands }, r => Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(r)));
        await fx.Points.DidNotReceiveWithAnyArgs().AddPointType(default!);
    }

    [Fact]
    public async Task PointTypes_Update_KeepsUnchangedCommandsAndPassiveSettings()
    {
        var points = StandardPointType("Points");
        points.PassivePointsEnabled = true;
        points.PassivePointsAllViewers = 7;
        var fx = new PointsFixture(points);
        fx.Commands.CommandExists(Arg.Any<string>()).Returns(true);

        var result = await fx.Create().UpdatePointType(points.Id, new SavePointTypeRequest("Coins", "Renamed", Commands("points")));

        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(result));
        await fx.Points.Received(1).UpdatePointType(Arg.Is<PointType>(p =>
            p.Id == points.Id && p.Name == "Coins" && p.PassivePointsEnabled && p.PassivePointsAllViewers == 7 && p.PointCommands.Count == 5));
    }

    [Fact]
    public async Task PointTypes_Update_MissingReturns404()
    {
        var fx = new PointsFixture(StandardPointType("Points"));

        var result = await fx.Create().UpdatePointType(Guid.CreateVersion7(), new SavePointTypeRequest("X", "", Commands("x")));

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(result));
    }

    [Fact]
    public async Task PointTypes_Delete_ProtectsLastPointTypeAndReportsMissing()
    {
        var only = StandardPointType("Points");
        var single = new PointsFixture(only);

        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await single.Create().DeletePointType(only.Id)));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await single.Create().DeletePointType(Guid.CreateVersion7())));
        await single.Points.DidNotReceiveWithAnyArgs().DeletePointType(default);

        var extra = StandardPointType("Tickets");
        var two = new PointsFixture(only, extra);
        two.Settings.GetAllPointTypes().Returns([]);
        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(await two.Create().DeletePointType(only.Id)));
        await two.Points.Received(1).DeletePointType(only.Id);
    }

    [Fact]
    public async Task PointTypes_Delete_RejectsTypesStillAssignedToGames()
    {
        var points = StandardPointType("Points");
        var tickets = StandardPointType("Tickets");
        var fx = new PointsFixture(points, tickets);
        fx.Settings.GetAllPointTypes().Returns([
            new PointGamePair { Setting = new GameSetting { GameName = "addactive" }, PointType = points },
            new PointGamePair { Setting = new GameSetting { GameName = "roulette" }, PointType = tickets }]);

        var result = await fx.Create().DeletePointType(points.Id);

        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(result));
        Assert.Contains("addactive", Assert.IsType<ProblemDetails>(Assert.IsAssignableFrom<ObjectResult>(result).Value).Detail);
        Assert.DoesNotContain("roulette", Assert.IsType<ProblemDetails>(Assert.IsAssignableFrom<ObjectResult>(result).Value).Detail);
        await fx.Points.DidNotReceiveWithAnyArgs().DeletePointType(default);
    }

    [Theory]
    [InlineData(0, 1, 1, 1)]
    [InlineData(1441, 1, 1, 1)]
    [InlineData(5, -1, 1, 1)]
    [InlineData(5, 1, 1, -1)]
    [InlineData(5, PointSettingsController.MaxSafeAmount + 1, 1, 1)]
    [InlineData(5, 1, 1, PointSettingsController.MaxSafeAmount + 1)]
    public async Task Passive_RejectsOutOfRangeValues(int interval, long all, long active, long subs)
    {
        var points = StandardPointType("Points");
        var fx = new PointsFixture(points);

        var result = await fx.Create().SavePassive(points.Id, new PassivePointsDto(true, interval, all, active, subs));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await fx.Points.DidNotReceiveWithAnyArgs().UpdatePointType(default!);
    }

    [Fact]
    public async Task Passive_SavesOnlyPassiveFields()
    {
        var points = StandardPointType("Points");
        var fx = new PointsFixture(points);

        var result = await fx.Create().SavePassive(points.Id, new PassivePointsDto(true, 10, 1, 2, 3));
        var missing = await fx.Create().SavePassive(Guid.CreateVersion7(), new PassivePointsDto(true, 10, 1, 2, 3));

        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(result));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(missing));
        await fx.Points.Received(1).UpdatePointType(Arg.Is<PointType>(p =>
            p.Name == "Points" && p.PassivePointsEnabled && p.PassivePointsIntervalMinutes == 10
            && p.PassivePointsAllViewers == 1 && p.PassivePointsActiveViewers == 2 && p.PassivePointsSubscribers == 3));
    }

    [Fact]
    public async Task MiscAssignments_SaveValidatesGameAndPointType()
    {
        var points = StandardPointType("Points");
        var fx = new PointsFixture(points);
        fx.Points.GetPointTypesForGames().Returns([]);
        fx.Settings.GetDefaultPointType().Returns(points);
        var controller = fx.Create();

        var list = ValueOf(await controller.GetMiscAssignments());
        var gameName = Assert.IsType<MiscPointAssignmentDto>(list.First()).GameName;

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.SaveMiscAssignment("NotAGame", new PointTypeSelectionRequest(points.Id))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveMiscAssignment(gameName, new PointTypeSelectionRequest(Guid.CreateVersion7()))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveMiscAssignment(gameName, new PointTypeSelectionRequest(null))));
        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(await controller.SaveMiscAssignment(gameName.ToUpperInvariant(), new PointTypeSelectionRequest(points.Id))));
        await fx.Points.Received(1).SetPointTypeForGame(gameName, points.Id);
    }

    [Fact]
    public async Task MaxBet_ValidatesRangeAndPointType()
    {
        var points = StandardPointType("Points");
        var fx = new PointsFixture(points);
        var controller = fx.Create();

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveMaxBet(points.Id, new SaveMaxBetRequest(0))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveMaxBet(points.Id, new SaveMaxBetRequest((long)int.MaxValue + 1))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveMaxBet(points.Id, new SaveMaxBetRequest(null))));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.SaveMaxBet(Guid.CreateVersion7(), new SaveMaxBetRequest(10))));
        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(await controller.SaveMaxBet(points.Id, new SaveMaxBetRequest(500))));
        await fx.Settings.Received(1).SetLongSetting(Arg.Any<string>(), Arg.Any<string>(), 500);
    }

    [Theory]
    [InlineData(0, 0, 1, 0)]
    [InlineData(3651, 0, 1, 0)]
    [InlineData(1, -1, 1, 0)]
    [InlineData(1, 0, 100.5, 0)]
    [InlineData(1, 0, -0.1, 0)]
    [InlineData(1, 0, 1, -1)]
    [InlineData(1, PointSettingsController.MaxSafeAmount + 1, 1, 0)]
    [InlineData(1, 0, 1, PointSettingsController.MaxSafeAmount + 1)]
    public async Task Tax_RejectsOutOfRangeValues(int days, long minimum, double percentage, long maximum)
    {
        var points = StandardPointType("Points");
        var fx = new PointsFixture(points);

        var result = await fx.Create().SaveTax(points.Id, new SaveTaxPolicyRequest(true, days, minimum, (decimal)percentage, maximum));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await fx.Settings.DidNotReceiveWithAnyArgs().SetStringSetting(default!, default!, default!);
    }

    [Fact]
    public async Task Tax_SavesPolicyForExistingPointType()
    {
        var points = StandardPointType("Points");
        var fx = new PointsFixture(points);

        var result = await fx.Create().SaveTax(points.Id, new SaveTaxPolicyRequest(true, 7, 100, 2.5m, 1000));
        var missing = await fx.Create().SaveTax(Guid.CreateVersion7(), new SaveTaxPolicyRequest(true, 7, 100, 2.5m, 1000));

        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(result));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(missing));
        await fx.Settings.Received(1).SetStringSetting("TaxPointPolicies", $"PointType{points.Id:N}", Arg.Is<string>(json =>
            JsonDocument.Parse(json, default).RootElement.GetProperty("InactiveDays").GetInt32() == 7));
    }

    [Fact]
    public async Task Top_RequiresExistingPointType()
    {
        var points = StandardPointType("Points");
        var fx = new PointsFixture(points);
        var controller = fx.Create();

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveTop(new PointTypeSelectionRequest(null))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveTop(new PointTypeSelectionRequest(Guid.CreateVersion7()))));
        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(await controller.SaveTop(new PointTypeSelectionRequest(points.Id))));
        await fx.Settings.Received(1).SetStringSetting("Top", "DefaultPointTypeId", points.Id.ToString());
    }

    #endregion

    #region Raid rewards

    private sealed class RaidFixture
    {
        public IRaidRewardSettingsService Settings { get; } = Substitute.For<IRaidRewardSettingsService>();
        public IPointsSystem Points { get; } = Substitute.For<IPointsSystem>();
        public IEmoteService Emotes { get; } = Substitute.For<IEmoteService>();
        public PointType PointType { get; } = StandardPointType("Points");

        public RaidFixture()
        {
            Points.GetPointTypes().Returns(new[] { PointType });
        }

        public RaidRewardsController Create() => new(Settings, Points, Emotes);
    }

    private static RaidRewardSettingsDto ValidRaidSettings(Guid pointTypeId) =>
        new(true, pointTypeId, 100, 10, "  raid msg ", "  ", "Go {target}", "Subs: {submessage}", false, true);

    [Fact]
    public async Task RaidRewards_SaveNormalizesMessagesAndDisablesRemindersWithoutAnnouncement()
    {
        var fx = new RaidFixture();

        var result = await fx.Create().Save(ValidRaidSettings(fx.PointType.Id));

        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(result));
        await fx.Settings.Received(1).SaveConfigAsync(Arg.Is<RaidRewardConfig>(c =>
            c.Message == "raid msg" && c.SubscriberMessage == null && !c.PostAnnouncement && !c.PostReminders && c.PointTypeId == fx.PointType.Id));
    }

    [Fact]
    public async Task RaidRewards_SaveRejectsInvalidSettings()
    {
        var fx = new RaidFixture();
        var valid = ValidRaidSettings(fx.PointType.Id);
        var controller = fx.Create();

        var cases = new RaidRewardSettingsDto?[]
        {
            null,
            valid with { PointTypeId = null },
            valid with { PointTypeId = Guid.CreateVersion7() },
            valid with { PointsToAward = 0 },
            valid with { PointsToAward = PointSettingsController.MaxSafeAmount + 1 },
            valid with { TimeWindowMinutes = 0 },
            valid with { TimeWindowMinutes = 121 },
            valid with { Message = "   " },
            valid with { AnnouncementTemplate = new string('x', RaidRewardsController.MaxTemplateLength + 1) },
        };

        foreach (var request in cases)
        {
            Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.Save(request)));
        }
        await fx.Settings.DidNotReceiveWithAnyArgs().SaveConfigAsync(default!);
    }

    [Fact]
    public async Task RaidRewards_GetClearsMissingPointType()
    {
        var fx = new RaidFixture();
        fx.Settings.GetConfigAsync().Returns(new RaidRewardConfig(true, Guid.CreateVersion7(), 5, 5, "m", null, "t", "s", true, true));

        var state = ValueOf(await fx.Create().Get());

        Assert.Null(state.Settings.PointTypeId);
        Assert.Equal(string.Empty, state.Settings.SubscriberMessage);
        Assert.Single(state.PointTypes);
    }

    [Fact]
    public void RaidRewards_TokenizeMatchesWholeWordsOnly()
    {
        var emotes = new Dictionary<string, string> { ["Kappa"] = "https://example.test/kappa.png" };

        var segments = RaidRewardsController.Tokenize("Hi  Kappa KappaHD Kappa", emotes);

        Assert.Equal(
            new[] { ("Hi  ", (string?)null), ("Kappa", "https://example.test/kappa.png"), (" KappaHD ", null), ("Kappa", "https://example.test/kappa.png") },
            segments.Select(s => (s.Text, s.EmoteUrl)).ToArray());
    }

    [Fact]
    public async Task RaidRewards_PreviewRejectsOversizedText()
    {
        var fx = new RaidFixture();

        var result = await fx.Create().Preview(new RaidRewardPreviewRequest(new string('x', RaidRewardsController.MaxPreviewLength + 1)));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await fx.Emotes.DidNotReceive().GetEmotesAsync();
    }

    #endregion

    #region Announcements

    private static AnnouncementsAdminController CreateAnnouncements(IAnnouncementAdminService service)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Streamer")], "test"));
        return new AnnouncementsAdminController(service)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = principal } }
        };
    }

    [Theory]
    [InlineData("", "Info", null, null)]
    [InlineData("hi", "Critical", null, null)]
    [InlineData("hi", "Info", "2026-13-01", null)]
    [InlineData("hi", "Info", "2026-11-08", "2026-11-07")]
    public async Task Announcements_CreateRejectsInvalidInput(string message, string severity, string? start, string? end)
    {
        var service = Substitute.For<IAnnouncementAdminService>();

        var result = await CreateAnnouncements(service).Create(new SaveAnnouncementRequest(message, severity, start, end, null));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await service.DidNotReceiveWithAnyArgs().SaveAsync(default!, default!, default);
    }

    [Fact]
    public async Task Announcements_UpdateRequiresRevisionAndMapsConflicts()
    {
        var service = Substitute.For<IAnnouncementAdminService>();
        var id = Guid.CreateVersion7();
        var conflict = Guid.CreateVersion7();
        var missing = Guid.CreateVersion7();
        service.SaveAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<Announcement>(), conflict)
            .Returns(Task.FromException(new AnnouncementConflictException("changed")));
        service.SaveAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<Announcement>(), missing)
            .Returns(Task.FromException(new KeyNotFoundException()));
        var controller = CreateAnnouncements(service);

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.Update(id, new SaveAnnouncementRequest("hi", "Info", null, null, null))));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.Update(id, new SaveAnnouncementRequest("hi", "Info", null, null, conflict))));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.Update(id, new SaveAnnouncementRequest("hi", "Info", null, null, missing))));
        Assert.Equal(StatusCodes.Status200OK, StatusOf(await controller.Update(id, new SaveAnnouncementRequest("hi", "warning", "2026-11-07", null, Guid.CreateVersion7()))));
    }

    [Fact]
    public async Task Announcements_DeleteMissingReturns404()
    {
        var service = Substitute.For<IAnnouncementAdminService>();
        service.DeleteAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<Guid>()).Returns(false);

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await CreateAnnouncements(service).Delete(Guid.CreateVersion7())));
    }

    [Fact]
    public void Announcements_StatusReflectsDateWindow()
    {
        var today = new DateTime(2026, 11, 7);

        Assert.Equal("Scheduled", AnnouncementsAdminController.StatusOf(new Announcement { StartDate = today.AddDays(1) }, today));
        Assert.Equal("Expired", AnnouncementsAdminController.StatusOf(new Announcement { EndDate = today.AddDays(-1) }, today));
        Assert.Equal("Active", AnnouncementsAdminController.StatusOf(new Announcement { StartDate = today, EndDate = today }, today));
        Assert.Equal("Active", AnnouncementsAdminController.StatusOf(new Announcement(), today));
    }

    #endregion

    #region Settings providers

    private static SettingsProvidersController CreateProviders(IFeatureRuntimeCoordinator? features = null) =>
        new(features ?? Substitute.For<IFeatureRuntimeCoordinator>(), Substitute.For<IPointsSystem>(), Substitute.For<IServiceProvider>());

    [Fact]
    public void SettingsProviders_ListFiltersByGroupAndReportsFeatureState()
    {
        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        features.IsEnabled(FeatureKeys.TwitchEventsBonus).Returns(true);
        var controller = CreateProviders(features);

        var loyalty = ValueOf(controller.GetAll("loyalty"));
        var activities = ValueOf(controller.GetAll("activities"));

        Assert.Equal(["twitch-events", "bonus-tickets"], loyalty.Select(p => p.Id));
        Assert.Equal(["add-active", "mod-spam"], activities.Select(p => p.Id));
        Assert.True(loyalty.Single(p => p.Id == "twitch-events").FeatureEnabled);
        Assert.False(loyalty.Single(p => p.Id == "bonus-tickets").FeatureEnabled);
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(controller.GetAll("games")));
    }

    [Fact]
    public async Task SettingsProviders_RejectUnknownIdsAndMissingValues()
    {
        var controller = CreateProviders();

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.Get("nope")));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.Save("nope", new SaveSettingsProviderRequest([], null))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.Save("add-active", new SaveSettingsProviderRequest(null, null))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.Save("add-active", null)));
    }

    [Theory]
    [InlineData(0, "Must Beat must be at least 1.")]
    [InlineData(100, "Must Beat must be at most 99.")]
    [InlineData(50, null)]
    public void SettingsProviders_ValidateRangesUsesFieldBounds(int value, string? expected)
    {
        var provider = Substitute.For<PenguinTwitchBot.Pages.PointGameSettings.IGameSettingsFormProvider>();
        provider.GetSections().Returns([
            new PenguinTwitchBot.Pages.PointGameSettings.GameSettingSection
            {
                Fields =
                [
                    new() { Key = "beat", Label = "Must Beat", FieldType = PenguinTwitchBot.Pages.PointGameSettings.GameSettingFieldType.Int, Min = 1, Max = 99 },
                    new() { Key = "rate", Label = "Rate", FieldType = PenguinTwitchBot.Pages.PointGameSettings.GameSettingFieldType.Double, Min = 0.5 },
                ]
            }
        ]);
        var values = new Dictionary<string, object?> { ["beat"] = value, ["rate"] = 1.0 };

        Assert.Equal(expected, GamesHubController.ValidateProviderRanges(provider, values));
        Assert.Equal("Rate must be at least 0.5.", GamesHubController.ValidateProviderRanges(provider, new Dictionary<string, object?> { ["beat"] = 50, ["rate"] = 0.1 }));
    }

    #endregion
}
