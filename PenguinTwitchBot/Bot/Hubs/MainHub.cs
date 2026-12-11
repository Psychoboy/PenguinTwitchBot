using Microsoft.AspNetCore.SignalR;
using PenguinTwitchBot.Services.WebSessions;
using PenguinTwitchBot.Helpers;

namespace PenguinTwitchBot.Bot.Hubs
{
    /// <summary>
    /// Main SignalR Hub for real-time updates to connected clients.
    /// Supports staff-only action log and queue refresh signals, fishing catch notifications,
    /// stream status updates, session revocation, announcements, and active web presence tracking.
    /// </summary>
    public class MainHub(ICircuitUserService circuitUserService) : Hub
    {
        public const string StaffGroupName = "staff";

        public static string GetUserGroupName(string userId) => $"user:{userId}";

        public override async Task OnConnectedAsync()
        {
            var userId = Context.User.GetTwitchUserId();
            var username = Context.User?.Identity?.Name;
            if (!string.IsNullOrWhiteSpace(userId))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, GetUserGroupName(userId));
                var httpContext = Context.GetHttpContext();
                var ip = httpContext?.Connection.RemoteIpAddress?.ToString();
                await circuitUserService.Connect(
                    Context.ConnectionId,
                    string.IsNullOrWhiteSpace(username) ? userId : username,
                    userId,
                    ip);
            }

            if (Context.User?.IsInRole("Streamer") == true || Context.User?.IsInRole("Editor") == true)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, StaffGroupName);
            }

            await base.OnConnectedAsync();
        }

        public override Task OnDisconnectedAsync(Exception? exception)
        {
            circuitUserService.Disconnect(Context.ConnectionId);
            return base.OnDisconnectedAsync(exception);
        }

        public Task ReportLocation(string path)
        {
            if (!string.IsNullOrWhiteSpace(path))
            {
                circuitUserService.UpdateUserLastSeen(Context.ConnectionId, path);
            }

            return Task.CompletedTask;
        }
    }
}
