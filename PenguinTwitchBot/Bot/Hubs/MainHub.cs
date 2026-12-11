using Microsoft.AspNetCore.SignalR;
using PenguinTwitchBot.Services.WebSessions;
using PenguinTwitchBot.Helpers;

namespace PenguinTwitchBot.Bot.Hubs
{
    /// <summary>
    /// Main SignalR Hub for real-time updates to connected clients.
    /// Supports action execution logs, queue statistics updates, fishing catch notifications,
    /// stream status updates, session revocation, announcements, and active web presence tracking.
    /// </summary>
    public class MainHub(ICircuitUserService circuitUserService) : Hub
    {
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

        /// <summary>
        /// Notify all clients about a new fish catch
        /// </summary>
        public async Task BroadcastFishCatch(object fishCatchData)
        {
            await Clients.All.SendAsync("ReceiveFishCatch", fishCatchData);
        }
    }
}
