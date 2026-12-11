using Microsoft.AspNetCore.SignalR;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Services.WebSessions;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Bot.Hubs;

/// <summary>
/// Forwards server-side lifecycle events (session revocation, Twitch service status changes,
/// and announcement updates) to connected MainHub SignalR clients.
/// </summary>
public sealed class MainHubEventBridge(
    IHubContext<MainHub> hubContext,
    ISessionRevocationService sessionRevocationService,
    ITwitchService twitchService,
    AnnouncementService announcementService,
    ILiveGamesNotifier liveGamesNotifier,
    ILogger<MainHubEventBridge> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        sessionRevocationService.SessionRevoked += HandleSessionRevoked;
        twitchService.ServiceStatusChanged += HandleTwitchServiceStatusChanged;
        announcementService.Changed += HandleAnnouncementsChanged;
        liveGamesNotifier.StateChanged += HandleLiveGamesChanged;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        sessionRevocationService.SessionRevoked -= HandleSessionRevoked;
        twitchService.ServiceStatusChanged -= HandleTwitchServiceStatusChanged;
        announcementService.Changed -= HandleAnnouncementsChanged;
        liveGamesNotifier.StateChanged -= HandleLiveGamesChanged;
        return Task.CompletedTask;
    }

    private void HandleSessionRevoked(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId)) return;
        _ = SendSafeAsync(
            () => hubContext.Clients.Group(MainHub.GetUserGroupName(userId)).SendAsync("SessionRevoked", userId),
            "SessionRevoked");
    }

    private void HandleTwitchServiceStatusChanged(object? sender, TwitchServiceStatus status)
    {
        _ = SendSafeAsync(
            () => hubContext.Clients.All.SendAsync("TwitchServiceStatusChanged", status.ToString()),
            "TwitchServiceStatusChanged");
    }

    private void HandleAnnouncementsChanged()
    {
        _ = SendSafeAsync(
            () => hubContext.Clients.All.SendAsync("AnnouncementsChanged"),
            "AnnouncementsChanged");
    }

    private void HandleLiveGamesChanged()
    {
        _ = SendSafeAsync(
            () => hubContext.Clients.All.SendAsync("LiveGamesChanged"),
            "LiveGamesChanged");
    }

    private async Task SendSafeAsync(Func<Task> send, string eventName)
    {
        try
        {
            await send();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to broadcast {EventName} over MainHub", eventName);
        }
    }
}
