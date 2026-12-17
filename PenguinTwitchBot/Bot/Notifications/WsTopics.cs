using System.Collections.Frozen;

namespace PenguinTwitchBot.Bot.Notifications
{
    /// <summary>Topic names widgets subscribe to on the single /ws endpoint.</summary>
    public static class WsTopics
    {
        public const string Chat = "chat";
        public const string Alerts = "alerts";
        public const string Clips = "clips";
        public const string Fishing = "fishing";
        public const string Wheel = "wheel";
        public const string Overlay = "overlay";
        public const string Events = "events";
        public const string Parachute = "parachute";
        public const string Plinko = "plinko";
        public const string Balloon = "balloon";
        public const string Curling = "curling";
        public const string Golf = "golf";
        public const string Racing = "racing";
        public const string Platform = "platform";
        public const string Starship = "starship";
        public const string UfoClaw = "ufoclaw";
        public const string Credits = "credits";

        public static readonly IReadOnlyList<string> All = [Chat, Alerts, Clips, Fishing, Wheel, Overlay, Events, Parachute, Plinko, Balloon, Curling, Golf, Racing, Platform, Starship, UfoClaw, Credits];

        private static readonly FrozenSet<string> Known = All.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

        /// <summary>Filters client-supplied topics down to the known set; unknown values are discarded.</summary>
        public static HashSet<string> Parse(IEnumerable<string?>? topics)
        {
            var parsed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (topics == null) return parsed;

            foreach (var topic in topics)
            {
                if (string.IsNullOrWhiteSpace(topic)) continue;
                foreach (var part in topic.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (Known.Contains(part))
                        parsed.Add(part.ToLowerInvariant());
                }
            }
            return parsed;
        }
    }
}
