using System.Globalization;

namespace PenguinTwitchBot.Models.Themes;

public readonly record struct ThemeColor(byte R, byte G, byte B, byte A = 255)
{
    public static ThemeColor Parse(string? value) =>
        TryParse(value, out var color) ? color : throw new FormatException($"'{value}' is not a valid color.");

    public static bool TryParse(string? value, out ThemeColor color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(value)) return false;

        var text = value.Trim();
        if (text.StartsWith("rgba", StringComparison.OrdinalIgnoreCase))
        {
            return TryParseFunction(text[4..], 4, out color);
        }
        if (text.StartsWith("rgb", StringComparison.OrdinalIgnoreCase))
        {
            return TryParseFunction(text[3..], 3, out color);
        }
        return TryParseHex(text.StartsWith('#') ? text[1..] : text, out color);
    }

    public string ToHex() => $"#{R:x2}{G:x2}{B:x2}";

    public string ToHexA() => $"#{R:x2}{G:x2}{B:x2}{A:x2}";

    private static bool TryParseFunction(string arguments, int expectedParts, out ThemeColor color)
    {
        color = default;
        var trimmed = arguments.Trim();
        if (!trimmed.StartsWith('(') || !trimmed.EndsWith(')')) return false;

        var parts = trimmed[1..^1].Split(',');
        if (parts.Length != expectedParts) return false;

        if (!byte.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var r) ||
            !byte.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var g) ||
            !byte.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var b))
        {
            return false;
        }

        byte a = 255;
        if (expectedParts == 4)
        {
            if (!double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var alpha)) return false;
            a = (byte)Math.Clamp(alpha * 255, 0, 255);
        }

        color = new ThemeColor(r, g, b, a);
        return true;
    }

    private static bool TryParseHex(string hex, out ThemeColor color)
    {
        color = default;
        hex = hex.Length switch
        {
            3 => $"{hex[0]}{hex[0]}{hex[1]}{hex[1]}{hex[2]}{hex[2]}ff",
            4 => $"{hex[0]}{hex[0]}{hex[1]}{hex[1]}{hex[2]}{hex[2]}{hex[3]}{hex[3]}",
            6 => hex + "ff",
            8 => hex,
            _ => string.Empty
        };
        if (hex.Length != 8 || !uint.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
        {
            return false;
        }

        color = new ThemeColor((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value);
        return true;
    }
}
