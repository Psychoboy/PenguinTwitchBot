using System.Security.Claims;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.Test.Helpers;

namespace PenguinTwitchBot.Test.Services;

public sealed class AnnouncementServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _services;
    private readonly AnnouncementService _service;
    private static readonly ClaimsPrincipal Streamer = User("streamer", "Streamer");
    private static readonly ClaimsPrincipal Viewer = User("viewer", "Viewer");

    public AnnouncementServiceTests()
    {
        _connection = SqliteTestDatabase.CreateConnection();
        _services = new ServiceCollection()
            .AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection))
            .AddScoped<IUnitOfWork, UnitOfWork>()
            .BuildServiceProvider();
        _service = new AnnouncementService(_services.GetRequiredService<IServiceScopeFactory>());
    }

    [Fact]
    public void DateWindowUsesInclusiveLocalCalendarDays()
    {
        var item = new Announcement { StartDate = new DateTime(2026, 11, 7), EndDate = new DateTime(2026, 11, 8) };
        Assert.False(item.IsVisible(new DateTime(2026, 11, 6, 23, 59, 59)));
        Assert.True(item.IsVisible(new DateTime(2026, 11, 7, 0, 0, 0)));
        Assert.True(item.IsVisible(new DateTime(2026, 11, 8, 23, 59, 59)));
        Assert.False(item.IsVisible(new DateTime(2026, 11, 9, 0, 0, 0)));
        Assert.True(new Announcement().IsVisible(DateTime.Now));
    }

    [Fact]
    public async Task OnlyStreamerCanChangeAnnouncements()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.SaveAsync(Viewer, new Announcement { Message = "Hello" }));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.DeleteAsync(Viewer, Guid.NewGuid()));
        await Assert.ThrowsAsync<ArgumentException>(() => _service.SaveAsync(Streamer, new Announcement { Message = " " }));
        await Assert.ThrowsAsync<ArgumentException>(() => _service.SaveAsync(Streamer, new Announcement { Message = "Hello", StartDate = new DateTime(2026, 11, 8), EndDate = new DateTime(2026, 11, 7) }));
        Assert.Empty(await _service.GetAnnouncementsAsync());
    }

    [Fact]
    public async Task DismissalsPersistPerAccountAndEditsCreateNewRevision()
    {
        var item = new Announcement { Message = "First" };
        await _service.SaveAsync(Streamer, item);
        var firstRevision = item.Revision;
        await _service.DismissAsync(Viewer, firstRevision);
        var anotherService = new AnnouncementService(_services.GetRequiredService<IServiceScopeFactory>());
        Assert.Contains(firstRevision, await anotherService.GetDismissalsAsync(Viewer));
        Assert.Empty(await anotherService.GetDismissalsAsync(User("other", "Viewer")));
        Assert.Empty(await anotherService.GetDismissalsAsync(new ClaimsPrincipal()));

        item.Message = "Updated";
        await _service.SaveAsync(Streamer, item);
        Assert.NotEqual(firstRevision, item.Revision);
        Assert.DoesNotContain(item.Revision, await anotherService.GetDismissalsAsync(Viewer));
        Assert.Equal("Updated", Assert.Single(await anotherService.GetAnnouncementsAsync()).Message);
        await _service.DeleteAsync(Streamer, item.Id);
        Assert.Empty(await anotherService.GetAnnouncementsAsync());
    }

    [Fact]
    public async Task ExpectedRevisionGuardsEditsAndDeleteReportsMissing()
    {
        var item = new Announcement { Message = "First" };
        await _service.SaveAsync(Streamer, item);
        var staleRevision = Guid.CreateVersion7();

        await Assert.ThrowsAsync<AnnouncementConflictException>(() =>
            _service.SaveAsync(Streamer, new Announcement { Id = item.Id, Message = "Stale" }, staleRevision));
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            _service.SaveAsync(Streamer, new Announcement { Id = Guid.CreateVersion7(), Message = "Missing" }, item.Revision));
        Assert.Equal("First", Assert.Single(await _service.GetAnnouncementsAsync()).Message);

        var edit = new Announcement { Id = item.Id, Message = "Second" };
        await _service.SaveAsync(Streamer, edit, item.Revision);
        Assert.NotEqual(item.Revision, edit.Revision);
        Assert.Equal("Second", Assert.Single(await _service.GetAnnouncementsAsync()).Message);

        Assert.True(await _service.DeleteAsync(Streamer, item.Id));
        Assert.False(await _service.DeleteAsync(Streamer, item.Id));
    }

    private static ClaimsPrincipal User(string id, string role) => new(new ClaimsIdentity(
        [new Claim("UserId", id), new Claim(ClaimTypes.Role, role)], "test"));

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
    }
}