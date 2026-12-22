using PenguinTwitchBot.Bot.Models.Chat;

namespace PenguinTwitchBot.Services;

public sealed record ChatEmote(string Name, string Url, string Provider);

public static class ChatEmoteExtractor
{
    public const string Twitch = "twitch";
    public const string Bttv = "bttv";
    public const string Ffz = "ffz";
    public const string SevenTv = "7tv";

    public static async Task<List<ChatEmote>> ExtractAsync(IEnumerable<ChatOverlayFragment> fragments, IEmoteService emoteService)
    {
        var result = new List<ChatEmote>();
        Dictionary<string, string>? knownEmotes = null;
        HashSet<string>? exactNames = null;

        foreach (var fragment in fragments)
        {
            if (fragment.Type == "emote")
            {
                if (!string.IsNullOrWhiteSpace(fragment.Text) && !string.IsNullOrWhiteSpace(fragment.EmoteUrl))
                    result.Add(new ChatEmote(fragment.Text, fragment.EmoteUrl, fragment.EmoteProvider ?? Twitch));
                continue;
            }
            if (fragment.Type != "text" || string.IsNullOrWhiteSpace(fragment.Text)) continue;

            knownEmotes ??= await emoteService.GetEmotesAsync();
            foreach (var word in fragment.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!knownEmotes.TryGetValue(word, out var url)) continue;
                exactNames ??= new HashSet<string>(knownEmotes.Keys, StringComparer.Ordinal);
                if (exactNames.Contains(word)) result.Add(new ChatEmote(word, url, ProviderFromUrl(url)));
            }
        }
        return result;
    }

    public static string ProviderFromUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return Twitch;
        if (IsHost(uri, "betterttv.net")) return Bttv;
        if (IsHost(uri, "frankerfacez.com")) return Ffz;
        if (IsHost(uri, "7tv.app")) return SevenTv;
        return Twitch;
    }

    private static bool IsHost(Uri uri, string domain) =>
        uri.Host.Equals(domain, StringComparison.OrdinalIgnoreCase)
        || uri.Host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
}
