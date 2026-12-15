using System.Text.Json;
using PenguinTwitchBot.Bot.Commands.Shoutout;

namespace PenguinTwitchBot.Bot.Alerts
{
    public class ClipAlert : IBaseAlert
    {
        public float Duration { get; set; }
        public string ClipFile { get; set; } = "";
        public string GameImageUrl { get; set; } = "";
        public string StreamerName { get; set; } = "";
        public string StreamerAvatarUrl { get; set; } = "";
        public ClipDisplay Display { get; set; } = new(new ClipTheme(), "", 80);

        public string Generate()
        {
            return JsonSerializer.Serialize(new
            {
                clip = FormattableString.Invariant($"{ClipFile},{Duration},{StreamerName},{StreamerAvatarUrl},{GameImageUrl}"),
                display = Display
            }, JsonSerializerOptions.Web);
        }

        public string Generate(string fullConfig)
        {
            throw new NotImplementedException();
        }
    }

    public sealed record ClipDisplay(ClipTheme Theme, string Caption, int Volume);
}
