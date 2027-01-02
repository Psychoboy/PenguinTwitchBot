namespace PenguinTwitchBot.Database.Bot.Models.Overlay
{
    /// <summary>
    /// Describes a single available overlay widget type.
    /// Add new entries here to make additional widgets available in the editor.
    /// </summary>
    public record WidgetDefinition(
        string Type,
        string DisplayName,
        string SourcePath,
        int DefaultWidth,
        int DefaultHeight
    );

    /// <summary>
    /// Central registry of all overlay widget types known to the system.
    /// To add a new widget (e.g. a Twitch chat widget), append a new WidgetDefinition here.
    /// </summary>
    public static class WidgetRegistry
    {
        public static readonly IReadOnlyList<WidgetDefinition> All =
        [
            new("alerts",    "Alerts",    "/alerts.html",    1920, 1080),
            new("clips",     "Clips",     "/clips.html",     1920, 1080),
            new("fireworks", "Fireworks", "/fireworks.html", 1920, 1080),
            new(EmoteEffectsWidget.Type, "Emote Effects", "/emotes.html", 1920, 1080),
            new("fishing",   "Fishing",   "/fishing.html",    500,  300),
            new("fishing_tournaments", "Fishing Tournaments", "/fishing-tournaments.html", 620, 380),
            new("fishing_goal", "Fishing Goal", "/fishing-goal.html", 480, 110),
            new("game_night", "Game Night Standings", "/game-night.html", 420, 360),
            new("wheel",     "Wheel",     "/wheel.html",      1920,  1080),
            new("ufoclaw",   "UFO Claw",  "/ufo.html",        1920,  1080),
            new("chat",      "Chat",      "/chat.html",       400,  600),
            new("timer",     "Timer",     "/timer.html",      420,  160),
            new("poll",      "Poll",      "/poll.html",       480,  460),
            new("prediction", "Prediction", "/prediction.html", 520, 740),
            new("counter",   "Counters",  "/counter.html",    400,  160),
            new("parachute", "Parachute Drop", "/parachute.html", 1920, 1080),
            new("plinko",    "Plinko Bounce",  "/plinko.html",    1920,  1080),
            new("balloon",   "Balloon Ascent", "/balloon.html",   1920, 1080),
            new("golf",      "Golf (Chip & Putt)",     "/golf.html",    1920, 1080),
            new("racing",    "Racing Minigame",        "/racing.html",  1920, 1080),
            new("platform",  "Platforms Roulette",     "/platform.html", 1920, 1080),
            new("starship-status", "Starship Expedition Status", "/starship-status.html", 520, 180),
            new("starship-event",  "Starship Expedition Event",  "/starship-event.html", 620, 360),
            new("credits", "Credits", "/credits.html", 1920, 1080),
        ];

        public static WidgetDefinition? Find(string type) =>
            All.FirstOrDefault(w => w.Type.Equals(type, StringComparison.OrdinalIgnoreCase));
    }
}
