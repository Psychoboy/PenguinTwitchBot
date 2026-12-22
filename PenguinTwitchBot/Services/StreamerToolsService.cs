using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Moderation;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.StreamSchedule;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Services.WebSessions;

namespace PenguinTwitchBot.Services;

public enum StreamerQuickTool
{
    PauseAlerts,
    ResumeAlerts,
    Reconnect,
    ForceOnline,
    ForceOffline,
    UpdateEvents,
    UpdateSchedule,
    UpdateEditors,
    CleanupLogs
}

public interface IStreamerToolsService
{
    Task RunAsync(StreamerQuickTool tool);
    Task SendAsStreamerAsync(string message);
    Task SendAsBotAsync(string message, bool sourceOnly);
}

public sealed class StreamerToolsService(
    Admin admin,
    IViewerFeature viewerFeature,
    ISchedule schedule,
    ITwitchWebsocketHostedService twitchWebsocketHostedService,
    IChatHistory chatHistory,
    IIpLog ipLog,
    ITwitchService twitchService,
    ITwitchChatBot twitchChatBot) : IStreamerToolsService
{
    public Task RunAsync(StreamerQuickTool tool) => tool switch
    {
        StreamerQuickTool.PauseAlerts => admin.PauseAlerts(),
        StreamerQuickTool.ResumeAlerts => admin.ResumeAlerts(),
        StreamerQuickTool.Reconnect => twitchWebsocketHostedService.Reconnect(),
        StreamerQuickTool.ForceOnline => twitchWebsocketHostedService.StreamOnline(),
        StreamerQuickTool.ForceOffline => twitchWebsocketHostedService.StreamOffline(),
        StreamerQuickTool.UpdateEvents => schedule.UpdateEvents(),
        StreamerQuickTool.UpdateSchedule => schedule.PostSchedule(),
        StreamerQuickTool.UpdateEditors => UpdateRolesAsync(),
        StreamerQuickTool.CleanupLogs => Task.WhenAll(chatHistory.CleanOldLogs(), ipLog.CleanupOldIpLogs()),
        _ => throw new ArgumentOutOfRangeException(nameof(tool), tool, null)
    };

    private async Task UpdateRolesAsync()
    {
        var failed = await viewerFeature.UpdateRoles();
        if (failed.Count > 0)
            throw new InvalidOperationException($"Couldn't get {string.Join(", ", failed)} from Twitch. The other roles were updated.");
    }

    public Task SendAsStreamerAsync(string message) => twitchService.SendMesssageAsStreamer(message);

    public Task SendAsBotAsync(string message, bool sourceOnly) => twitchChatBot.SendMessage(message, sourceOnly);
}
