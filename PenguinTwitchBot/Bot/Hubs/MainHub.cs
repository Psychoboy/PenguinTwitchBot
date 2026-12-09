using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;

namespace PenguinTwitchBot.Bot.Hubs
{
    /// <summary>
    /// Main SignalR Hub for real-time updates to connected clients.
    /// Supports action execution logs, queue statistics updates, fishing catch notifications,
    /// stream status updates, session revocation, and announcements.
    /// </summary>
    public class MainHub : Hub
    {
        public static string GetUserGroupName(string userId) => $"user:{userId}";

        public override async Task OnConnectedAsync()
        {
            var user = Context.User;
            if (user?.Identity?.IsAuthenticated == true)
            {
                var userId = user.FindFirst("UserId")?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (!string.IsNullOrWhiteSpace(userId))
                {
                    await Groups.AddToGroupAsync(Context.ConnectionId, GetUserGroupName(userId));
                }
            }

            await base.OnConnectedAsync();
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
