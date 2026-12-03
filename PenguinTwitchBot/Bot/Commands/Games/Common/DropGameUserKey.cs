using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Helpers;

namespace PenguinTwitchBot.Bot.Commands.Games.Common
{
    /// <summary>Resolves the stable per-viewer key used by all minigames for per-user limits and round state.</summary>
    public static class DropGameUserKey
    {
        /// <summary>Prefers the Twitch user id; falls back to the chat name, then to "viewer".</summary>
        public static string Resolve(string? userId, string? name)
            => !string.IsNullOrWhiteSpace(userId) ? userId : (name ?? "viewer");

        /// <summary>
        /// When a drop-game sub-action runs with a username override (or without chat EventArgs),
        /// resolves UserId, normalized Name, and DisplayName from the Viewers database so entry limits,
        /// chat colors, and stats stay consistent with Twitch chat and the /play web UI.
        /// </summary>
        public static async Task ResolveViewerIdentityAsync(IViewerFeature? viewerFeature, CommandEventArgs eventArgs)
        {
            if (viewerFeature == null || !string.IsNullOrWhiteSpace(eventArgs.UserId) || string.IsNullOrWhiteSpace(eventArgs.Name))
            {
                return;
            }

            try
            {
                var viewer = await viewerFeature.GetViewerByUserName(UsernameNormalizer.Normalize(eventArgs.Name));
                if (viewer == null)
                {
                    return;
                }

                if (!string.IsNullOrWhiteSpace(viewer.UserId))
                {
                    eventArgs.UserId = viewer.UserId;
                }

                if (!string.IsNullOrWhiteSpace(viewer.Username))
                {
                    eventArgs.Name = UsernameNormalizer.Normalize(viewer.Username);
                }

                if (!string.IsNullOrWhiteSpace(viewer.DisplayName))
                {
                    eventArgs.DisplayName = viewer.DisplayName;
                }
            }
            catch
            {
                // Fall back to username-only entry if viewer DB lookup fails
            }
        }
    }
}
