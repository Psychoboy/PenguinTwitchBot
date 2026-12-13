using System.Text.RegularExpressions;

namespace PenguinTwitchBot.Services;

public sealed record TtsPronunciation(string Word, string SpokenAs);

public static class TtsPronunciationApplier
{
    // A leading @ is consumed so "@bu11etman" is spoken as the replacement rather than "at bulletman".
    public static string Apply(string message, IReadOnlyList<TtsPronunciation> pronunciations)
    {
        if (string.IsNullOrEmpty(message) || pronunciations.Count == 0)
        {
            return message;
        }

        var lookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in pronunciations)
        {
            if (!string.IsNullOrWhiteSpace(p.Word))
            {
                lookup.TryAdd(p.Word.Trim(), p.SpokenAs);
            }
        }

        if (lookup.Count == 0)
        {
            return message;
        }

        var alternation = string.Join("|", lookup.Keys.OrderByDescending(k => k.Length).Select(Regex.Escape));
        var pattern = $@"(?<![\w@])@?({alternation})(?!\w)";
        return Regex.Replace(
            message,
            pattern,
            m => lookup[m.Groups[1].Value],
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromMilliseconds(250));
    }
}
