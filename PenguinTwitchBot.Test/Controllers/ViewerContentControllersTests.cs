using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands.Games.Starship;
using PenguinTwitchBot.Bot.Commands.Music;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models.Games;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.Test.Helpers;

namespace PenguinTwitchBot.Test.Controllers;

public sealed class ViewerContentControllersTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _services;
    private readonly string _mediaRoot = Path.Combine(Path.GetTempPath(), "media-ctrl-" + Guid.NewGuid().ToString("N"));

    public ViewerContentControllersTests()
    {
        _connection = SqliteTestDatabase.CreateConnection();
        _services = new ServiceCollection()
            .AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection))
            .AddScoped<IUnitOfWork, UnitOfWork>()
            .BuildServiceProvider();
        Directory.CreateDirectory(_mediaRoot);
    }

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
        try { Directory.Delete(_mediaRoot, recursive: true); } catch (IOException) { }
    }

    private static ClaimsPrincipal User(string id, string role) => new(new ClaimsIdentity(
        [new Claim("UserId", id), new Claim(ClaimTypes.Role, role)], "test"));

    private static T WithUser<T>(T controller, ClaimsPrincipal user) where T : ControllerBase
    {
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } };
        return controller;
    }

    private static int StatusOf(IActionResult result) => Assert.IsType<ObjectResult>(result).StatusCode ?? 0;

    private static int StatusOf<T>(ActionResult<T> result) => Assert.IsType<ObjectResult>(result.Result).StatusCode ?? 0;

    [Fact]
    public async Task Announcements_ListsVisibleItemsAndHidesDismissedOnes()
    {
        var service = new AnnouncementService(_services.GetRequiredService<IServiceScopeFactory>());
        var item = new Announcement { Message = "Stream at **7pm**", Severity = AnnouncementSeverity.Info };
        await service.SaveAsync(User("streamer", "Streamer"), item);
        await service.SaveAsync(User("streamer", "Streamer"), new Announcement { Message = "Old", EndDate = DateTime.Now.AddDays(-2) });
        var viewer = User("viewer-1", "Viewer");
        var controller = WithUser(new AnnouncementsController(service), viewer);

        var first = Assert.IsType<AnnouncementsResponseDto>(Assert.IsType<OkObjectResult>((await controller.GetActiveAnnouncements()).Result).Value);
        var shown = Assert.Single(first.Items);
        Assert.Contains("<strong>7pm</strong>", shown.MessageHtml);
        Assert.Equal("viewer-1", first.BrowserScope);

        Assert.IsType<NoContentResult>(await controller.DismissAnnouncement(shown.Revision));
        var after = Assert.IsType<AnnouncementsResponseDto>(Assert.IsType<OkObjectResult>((await controller.GetActiveAnnouncements()).Result).Value);
        Assert.Empty(after.Items);
    }

    [Fact]
    public async Task Announcements_UsesAnonymousScopeForSignedOutViewers()
    {
        var service = new AnnouncementService(_services.GetRequiredService<IServiceScopeFactory>());
        var controller = WithUser(new AnnouncementsController(service), new ClaimsPrincipal(new ClaimsIdentity()));

        var result = Assert.IsType<AnnouncementsResponseDto>(Assert.IsType<OkObjectResult>((await controller.GetActiveAnnouncements()).Result).Value);

        Assert.Equal("anonymous", result.BrowserScope);
    }

    [Fact]
    public async Task StarshipHistory_ClampsLimitAndReturns404ForUnknownExpedition()
    {
        var expeditions = Substitute.For<IStarshipExpeditionService>();
        var id = Guid.NewGuid();
        expeditions.GetExpeditionHistoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns([new StarshipExpeditionHistoryRow { ExpeditionId = id, ShipName = "Icebreaker", TotalLegs = 5 }]);
        var controller = new StarshipHistoryAdminController(expeditions);

        var rows = Assert.IsType<List<StarshipHistoryRowDto>>(Assert.IsType<OkObjectResult>((await controller.GetHistory(5000)).Result).Value);
        Assert.Equal("Icebreaker", Assert.Single(rows).ShipName);
        await expeditions.Received(1).GetExpeditionHistoryAsync(200, Arg.Any<CancellationToken>());

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.GetHistoryDetail(Guid.NewGuid(), CancellationToken.None)));
    }

    [Fact]
    public async Task Media_FiltersByKindAndHandlesUploadAndDeleteErrors()
    {
        var media = new MediaUploadService(_mediaRoot, NullLogger<MediaUploadService>.Instance);
        var png = new byte[64];
        png[0] = 0x89; png[1] = 0x50; png[2] = 0x4E; png[3] = 0x47; png[4] = 0x0D; png[5] = 0x0A; png[6] = 0x1A; png[7] = 0x0A;
        using (var stream = new MemoryStream(png))
        {
            Assert.True((await media.UploadMediaAsync(stream, "badge.png")).Success);
        }
        var limits = Substitute.For<IUploadLimitSettingsService>();
        limits.GetMaxUploadSizeMbAsync().Returns(1);
        var controller = new MediaController(media, limits);

        var images = Assert.IsAssignableFrom<IReadOnlyList<MediaFileDto>>(Assert.IsType<OkObjectResult>(controller.GetFiles("image").Result).Value);
        Assert.Equal("badge.png", Assert.Single(images).FileName);
        var audio = Assert.IsAssignableFrom<IReadOnlyList<MediaFileDto>>(Assert.IsType<OkObjectResult>(controller.GetFiles("audio").Result).Value);
        Assert.Empty(audio);

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.Upload(null)));
        var bogus = new FormFile(new MemoryStream(Encoding.ASCII.GetBytes("not an image")), 0, 12, "file", "evil.png");
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.Upload(bogus)));

        var tooBig = new byte[1024 * 1024 + 1];
        png.CopyTo(tooBig, 0);
        var oversized = new FormFile(new MemoryStream(tooBig), 0, tooBig.Length, "file", "big.png");
        var oversizedResult = Assert.IsType<ObjectResult>((await controller.Upload(oversized)).Result);
        Assert.Contains("1 MB", Assert.IsType<ProblemDetails>(oversizedResult.Value).Detail);

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(controller.Delete("missing.png")));
        Assert.IsType<NoContentResult>(controller.Delete("badge.png"));
    }

    [Fact]
    public async Task Media_SavesMaxUploadSize()
    {
        var limits = Substitute.For<IUploadLimitSettingsService>();
        limits.GetMaxUploadSizeMbAsync().Returns(75);
        var controller = new MediaController(new MediaUploadService(_mediaRoot, NullLogger<MediaUploadService>.Instance), limits);

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveSettings(null)));
        var saved = Assert.IsType<MediaSettingsDto>(Assert.IsType<OkObjectResult>((await controller.SaveSettings(new SaveMediaSettingsRequest(75))).Result).Value);

        await limits.Received(1).SetMaxUploadSizeMbAsync(75);
        Assert.Equal(new MediaSettingsDto(75, UploadLimits.MaxMb), saved);
    }

    [Fact]
    public async Task SongRequests_AddToCooldownValidatesAndUsesConfiguredMinutes()
    {
        var cooldowns = Substitute.For<ISongCooldownService>();
        cooldowns.GetSettingsAsync().Returns(new SongCooldownSettings { Enabled = true, CooldownMinutes = 45 });
        var controller = new SongRequestsController(null!, null!, null!, cooldowns);

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.AddToCooldown(new AddSongCooldownRequest("", "Title"))));

        var ok = Assert.IsType<AddSongCooldownResponseDto>(Assert.IsType<OkObjectResult>(
            (await controller.AddToCooldown(new AddSongCooldownRequest("abc", "Song"))).Result).Value);
        Assert.Equal(45, ok.CooldownMinutes);
        await cooldowns.Received(1).AddCooldownAsync("abc", "Song", TimeSpan.FromMinutes(45), "Song Requests UI");
    }
}
