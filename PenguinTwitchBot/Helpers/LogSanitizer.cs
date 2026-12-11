using System.Diagnostics.CodeAnalysis;

namespace PenguinTwitchBot.Helpers;

public static class LogSanitizer
{
    [return: NotNullIfNotNull(nameof(value))]
    public static string? Clean(string? value) =>
        value?.Replace("\r", string.Empty).Replace("\n", " ");
}
