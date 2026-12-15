using PenguinTwitchBot.TwitchApi.Models.Clips;
using PenguinTwitchBot.TwitchApi.Models.Users;

namespace PenguinTwitchBot.Application.Clips
{
    public class ClipNotification(Clip clip, User user, string gameUrl, string gameName = "") : Notifications.INotification
    {
        public Clip Clip { get; private set; } = clip;
        public User User { get; private set; } = user;
        public string GameUrl { get; private set; } = gameUrl;
        public string GameName { get; private set; } = gameName;
    }
}
