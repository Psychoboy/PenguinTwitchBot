using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Commands.Moderation;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Bot.TwitchServices.TwitchModels;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public class CommunityModerationControllersTests
{
    private static int StatusOf(IActionResult result) => Assert.IsType<ObjectResult>(result).StatusCode ?? 0;

    private static int StatusOf<T>(ActionResult<T> result) => Assert.IsType<ObjectResult>(result.Result).StatusCode ?? 0;

    [Fact]
    public async Task RaidHistory_Get_UsesSavedSettingAndMapsMissingDatesToNull()
    {
        var tracker = Substitute.For<IRaidTracker>();
        var settings = Substitute.For<IRaidHistorySettingsService>();
        settings.GetShowLiveTeamMembersAsync().Returns(true);
        var entry = new RaidHistoryEntry { Id = Guid.NewGuid(), UserId = "1", Name = "alpha", DisplayName = "Alpha" };
        tracker.GetDisplayHistoryAsync(true).Returns([
            new RaidHistoryItem
            {
                HistoryEntry = entry,
                UserId = "1",
                Name = "alpha",
                DisplayName = "Alpha",
                LastIncomingRaid = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified),
                StreamTeamNames = ["Penguins"],
            },
        ]);

        var result = await new RaidHistoryController(tracker, settings).Get();

        var dto = Assert.IsType<RaidHistoryStateDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.True(dto.ShowLiveTeamMembers);
        var row = Assert.Single(dto.Items);
        Assert.Equal(entry.Id, row.Id);
        Assert.Null(row.LastOutgoingRaidUtc);
        Assert.Equal(DateTimeKind.Utc, row.LastIncomingRaidUtc!.Value.Kind);
        Assert.True(row.IsHistoryEntry);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(RaidHistoryController.MaxPruneDays + 1)]
    public async Task RaidHistory_Prune_RejectsOutOfRangeDays(int days)
    {
        var tracker = Substitute.For<IRaidTracker>();
        var controller = new RaidHistoryController(tracker, Substitute.For<IRaidHistorySettingsService>());

        var result = await controller.Prune(new PruneRaidHistoryRequest(days));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await tracker.DidNotReceiveWithAnyArgs().PruneRaidHistory(default);
    }

    [Fact]
    public async Task RaidHistory_Prune_ReturnsRemovedCount()
    {
        var tracker = Substitute.For<IRaidTracker>();
        tracker.PruneRaidHistory(Arg.Any<DateTime>()).Returns(4);
        var controller = new RaidHistoryController(tracker, Substitute.For<IRaidHistorySettingsService>());

        var result = await controller.Prune(new PruneRaidHistoryRequest(90));

        var dto = Assert.IsType<PruneRaidHistoryResponse>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(4, dto.Removed);
        await tracker.Received(1).PruneRaidHistory(Arg.Is<DateTime>(d => d < DateTime.UtcNow.AddDays(-89) && d > DateTime.UtcNow.AddDays(-91)));
    }

    [Fact]
    public async Task RaidHistory_Remove_ReturnsNotFoundForUnknownEntry()
    {
        var tracker = Substitute.For<IRaidTracker>();
        tracker.GetDisplayHistoryAsync(false).Returns([new RaidHistoryItem { UserId = "1", Name = "live-team-member" }]);
        var controller = new RaidHistoryController(tracker, Substitute.For<IRaidHistorySettingsService>());

        var result = await controller.Remove(Guid.NewGuid());

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(result));
        await tracker.DidNotReceiveWithAnyArgs().RemoveRaidHistory(default!);
    }

    [Fact]
    public async Task RaidHistory_Raid_MapsFailureToConflictWithMessage()
    {
        var tracker = Substitute.For<IRaidTracker>();
        tracker.Raid("alpha").Returns(CommandResult.SkipCooldown("Target stream is offline"));
        var controller = new RaidHistoryController(tracker, Substitute.For<IRaidHistorySettingsService>());

        var result = await controller.Raid(new StartRaidRequest(" alpha "));

        var obj = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status409Conflict, obj.StatusCode);
        Assert.Equal("Target stream is offline", Assert.IsType<ProblemDetails>(obj.Value).Detail);
    }

    [Fact]
    public async Task RaidHistory_Raid_RejectsBlankName()
    {
        var tracker = Substitute.For<IRaidTracker>();
        var controller = new RaidHistoryController(tracker, Substitute.For<IRaidHistorySettingsService>());

        var result = await controller.Raid(new StartRaidRequest("  "));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await tracker.DidNotReceiveWithAnyArgs().Raid(default!);
    }

    [Fact]
    public async Task RaidHistory_UpdateSettings_RejectsNullPayload()
    {
        var settings = Substitute.For<IRaidHistorySettingsService>();
        var controller = new RaidHistoryController(Substitute.For<IRaidTracker>(), settings);

        var result = await controller.UpdateSettings(null);

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await settings.DidNotReceiveWithAnyArgs().SetShowLiveTeamMembersAsync(default);
    }

    [Fact]
    public async Task AutoShoutouts_Create_NormalizesNameAndRejectsDuplicates()
    {
        var service = Substitute.For<IAutoShoutoutService>();
        service.GetAutoShoutoutsAsync().Returns([new AutoShoutout { Id = Guid.NewGuid(), Name = "buddy" }]);
        var controller = new AutoShoutoutsController(service, Substitute.For<ITwitchService>());

        var duplicate = await controller.Create(new SaveAutoShoutoutRequest("@Buddy", null, false, true, null));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(duplicate));

        var created = await controller.Create(new SaveAutoShoutoutRequest(" @NewFriend ", "  Go follow!  ", true, false, " be nice "));
        var dto = Assert.IsType<AutoShoutoutDto>(Assert.IsType<CreatedResult>(created.Result).Value);
        Assert.Equal("newfriend", dto.Name);
        Assert.Equal("Go follow!", dto.CustomMessage);
        Assert.Equal("be nice", dto.AdditionalPrompt);
        Assert.Null(dto.LastShoutoutUtc);
        await service.Received(1).AddAutoShoutout(Arg.Is<AutoShoutout>(a => a.Name == "newfriend" && a.AutoPlayClip && !a.UseAi));
    }

    [Fact]
    public async Task AutoShoutouts_Create_RejectsBlankName()
    {
        var controller = new AutoShoutoutsController(Substitute.For<IAutoShoutoutService>(), Substitute.For<ITwitchService>());

        var result = await controller.Create(new SaveAutoShoutoutRequest(" @ ", null, false, true, null));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
    }

    [Fact]
    public async Task AutoShoutouts_Update_HandlesMissingAndDuplicateNames()
    {
        var service = Substitute.For<IAutoShoutoutService>();
        var existingId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var lastShoutout = new DateTime(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);
        var entity = new AutoShoutout { Id = existingId, Name = "buddy", LastShoutout = lastShoutout };
        service.GetAutoShoutoutAsync(existingId).Returns(entity);
        service.GetAutoShoutoutsAsync().Returns([entity, new AutoShoutout { Id = otherId, Name = "taken" }]);
        var controller = new AutoShoutoutsController(service, Substitute.For<ITwitchService>());

        var missing = await controller.Update(Guid.NewGuid(), new SaveAutoShoutoutRequest("someone", null, false, true, null));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(missing));

        var duplicate = await controller.Update(existingId, new SaveAutoShoutoutRequest("Taken", null, false, true, null));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(duplicate));

        var renamed = await controller.Update(existingId, new SaveAutoShoutoutRequest("BuddyTwo", "", false, true, null));
        var dto = Assert.IsType<AutoShoutoutDto>(Assert.IsType<OkObjectResult>(renamed.Result).Value);
        Assert.Equal("buddytwo", dto.Name);
        Assert.Null(dto.CustomMessage);
        Assert.Equal(lastShoutout, dto.LastShoutoutUtc);
        await service.Received(1).UpdateAutoShoutoutAsync(entity);
    }

    [Fact]
    public async Task AutoShoutouts_Delete_ReturnsNotFoundForUnknownId()
    {
        var service = Substitute.For<IAutoShoutoutService>();
        var controller = new AutoShoutoutsController(service, Substitute.For<ITwitchService>());

        var result = await controller.Delete(Guid.NewGuid());

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(result));
        await service.DidNotReceiveWithAnyArgs().DeleteAutoShoutout(default!);
    }

    [Fact]
    public async Task AutoShoutouts_GetTeamMembers_DedupesAndFlagsConfigured()
    {
        var service = Substitute.For<IAutoShoutoutService>();
        service.GetAutoShoutoutsAsync().Returns([new AutoShoutout { Id = Guid.NewGuid(), Name = "buddy" }]);
        var twitch = Substitute.For<ITwitchService>();
        twitch.GetStreamTeamMembersAsync().Returns([
            new StreamTeamMember { UserId = "1", UserLogin = "Buddy", DisplayName = "Buddy", TeamNames = ["crew"] },
            new StreamTeamMember { UserId = "1", UserLogin = "buddy", DisplayName = "Buddy", TeamNames = ["crew"] },
            new StreamTeamMember { UserId = "2", UserLogin = "alpha", DisplayName = "", TeamNames = ["crew", "pals"] },
            new StreamTeamMember { UserId = "3", UserLogin = " ", DisplayName = "Ghost" },
        ]);

        var result = await new AutoShoutoutsController(service, twitch).GetTeamMembers();

        var members = Assert.IsAssignableFrom<IReadOnlyList<StreamTeamMemberDto>>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(["alpha", "buddy"], members.Select(m => m.Login));
        Assert.Equal("alpha", members[0].DisplayName);
        Assert.False(members[0].IsConfigured);
        Assert.True(members[1].IsConfigured);
        Assert.Equal(["crew", "pals"], members[0].TeamNames);
    }

    [Fact]
    public async Task AutoShoutouts_BulkAdd_SkipsExistingAndRepeatedNames()
    {
        var service = Substitute.For<IAutoShoutoutService>();
        service.GetAutoShoutoutsAsync().Returns([new AutoShoutout { Id = Guid.NewGuid(), Name = "buddy" }]);
        var controller = new AutoShoutoutsController(service, Substitute.For<ITwitchService>());

        var result = await controller.BulkAdd(new BulkAddAutoShoutoutsRequest(["@Buddy", "NewOne", "newone", " ", "Other"], true, true));

        var response = Assert.IsType<BulkAddAutoShoutoutsResponse>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(["newone", "other"], response.Added);
        Assert.Equal(["buddy", "newone"], response.Skipped);
        await service.Received(2).AddAutoShoutout(Arg.Is<AutoShoutout>(a => a.AutoPlayClip && a.UseAi));
    }

    [Fact]
    public async Task AutoShoutouts_BulkAdd_RejectsEmptyAndOversizedRequests()
    {
        var service = Substitute.For<IAutoShoutoutService>();
        var controller = new AutoShoutoutsController(service, Substitute.For<ITwitchService>());
        var tooMany = Enumerable.Range(0, AutoShoutoutsController.MaxBulkAdd + 1).Select(i => $"user{i}").ToList();

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.BulkAdd(null)));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.BulkAdd(new BulkAddAutoShoutoutsRequest([], false, false))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.BulkAdd(new BulkAddAutoShoutoutsRequest(tooMany, false, false))));
        await service.DidNotReceiveWithAnyArgs().AddAutoShoutout(default!);
    }

    private static SaveWordFilterRequest FilterRequest(
        string phrase = "badword",
        bool isRegex = false,
        int timeout = 300,
        bool isSilent = false,
        string? message = "Bad phrase used",
        string banReason = "Using a blacklisted phrase") =>
        new(phrase, isRegex, false, timeout, banReason, isSilent, message, false, false, false);

    [Theory]
    [InlineData("[unclosed", true, 300, false, "msg", "reason")]
    [InlineData("  ", false, 300, false, "msg", "reason")]
    [InlineData("word", false, 0, false, "msg", "reason")]
    [InlineData("word", false, BlacklistController.MaxTimeoutSeconds + 1, false, "msg", "reason")]
    [InlineData("word", false, 300, false, " ", "reason")]
    [InlineData("word", false, 300, false, "msg", " ")]
    public async Task Blacklist_Create_RejectsInvalidFilters(string phrase, bool isRegex, int timeout, bool silent, string message, string reason)
    {
        var blacklist = Substitute.For<IBlacklistService>();
        var controller = new BlacklistController(blacklist);

        var result = await controller.Create(FilterRequest(phrase, isRegex, timeout, silent, message, reason));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await blacklist.DidNotReceiveWithAnyArgs().AddBlacklist(default!);
    }

    [Fact]
    public async Task Blacklist_Create_ClearsMessageForSilentFilters()
    {
        var blacklist = Substitute.For<IBlacklistService>();
        var controller = new BlacklistController(blacklist);

        var result = await controller.Create(FilterRequest(phrase: "  spam  ", isSilent: true, message: null));

        var dto = Assert.IsType<WordFilterDto>(Assert.IsType<CreatedResult>(result.Result).Value);
        Assert.Equal("spam", dto.Phrase);
        Assert.Equal(string.Empty, dto.Message);
        await blacklist.Received(1).AddBlacklist(Arg.Is<WordFilter>(f => f.IsSilent && f.Message == string.Empty));
    }

    [Fact]
    public async Task Blacklist_Update_ReturnsNotFoundForUnknownFilter()
    {
        var blacklist = Substitute.For<IBlacklistService>();
        var controller = new BlacklistController(blacklist);

        var result = await controller.Update(Guid.NewGuid(), FilterRequest());

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(result));
        await blacklist.DidNotReceiveWithAnyArgs().UpdateBlacklist(default!);
    }

    [Fact]
    public void Blacklist_Test_EvaluatesSinglePatternWithRegexSemantics()
    {
        var controller = new BlacklistController(Substitute.For<IBlacklistService>());

        var match = controller.Test(new TestWordFilterRequest("buy cheap followers now", new WordFilterTestPattern(@"cheap\s+follow", true)));
        var invalid = controller.Test(new TestWordFilterRequest("anything", new WordFilterTestPattern("[bad", true)));

        var matchDto = Assert.IsType<TestWordFilterResponse>(Assert.IsType<OkObjectResult>(match.Result).Value);
        Assert.True(matchDto.Matched);
        Assert.Empty(matchDto.Matches);
        var invalidDto = Assert.IsType<TestWordFilterResponse>(Assert.IsType<OkObjectResult>(invalid.Result).Value);
        Assert.False(invalidDto.Matched);
        Assert.NotNull(invalidDto.Error);
    }

    [Fact]
    public void Blacklist_Test_ReturnsEveryMatchingSavedFilter()
    {
        var blacklist = Substitute.For<IBlacklistService>();
        blacklist.GetBlackList().Returns([
            new WordFilter { Id = Guid.NewGuid(), Phrase = "BADWORD" },
            new WordFilter { Id = Guid.NewGuid(), Phrase = "^this", IsRegex = true },
            new WordFilter { Id = Guid.NewGuid(), Phrase = "unrelated" },
        ]);
        var controller = new BlacklistController(blacklist);

        var result = controller.Test(new TestWordFilterRequest("this has badword in it", null));

        var dto = Assert.IsType<TestWordFilterResponse>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.True(dto.Matched);
        Assert.Equal(2, dto.Matches.Count);
    }

    [Fact]
    public void Blacklist_Test_RejectsOversizedMessages()
    {
        var controller = new BlacklistController(Substitute.For<IBlacklistService>());

        var result = controller.Test(new TestWordFilterRequest(new string('a', BlacklistController.MaxTestMessageLength + 1), null));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
    }
}
