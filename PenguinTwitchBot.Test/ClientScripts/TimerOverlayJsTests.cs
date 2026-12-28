using System.Globalization;
using Jint;

namespace PenguinTwitchBot.Test.ClientScripts;

public class TimerOverlayJsTests
{
    [Theory]
    [InlineData("days", 273906, "3d 04:05:06")]
    [InlineData("days", 86400, "1d 00:00:00")]
    [InlineData("days", 86399, "23:59:59")]
    [InlineData("hh:mm:ss", 273906, "76:05:06")]
    [InlineData("auto", 273906, "76:05:06")]
    [InlineData("auto", 65, "01:05")]
    public void Timer_ShowsTimeInChosenFormat(string format, double seconds, string expected)
    {
        Assert.Equal(expected, RenderedText($"format: '{format}'", isRunning: false, "down", seconds));
    }

    [Theory]
    [InlineData(true, "down", 0, "Happy New Year!")]
    [InlineData(true, "down", 5, "Only 00:05")]
    [InlineData(false, "down", 0, "Only 00:00")]
    [InlineData(true, "up", 0, "Only 00:00")]
    public void Timer_ShowsZeroTextOnlyWhenACountdownEnds(bool isRunning, string direction, double seconds, string expected)
    {
        Assert.Equal(expected, RenderedText("zeroText: 'Happy New Year!', prefix: 'Only '", isRunning, direction, seconds));
    }

    private static string RenderedText(string settings, bool isRunning, string direction, double seconds)
    {
        var engine = new Engine();
        engine.Execute($$"""
            var elements = {};
            var window = { __isSharedWebSocketWidget: true, location: { search: '' } };
            var document = { getElementById: id => elements[id] ??= {
                style: { setProperty() {} }, classList: { toggle() {}, add() {}, remove() {} }, textContent: '' } };
            var URLSearchParams = function() { const settings = { {{settings}} }; this.get = name => settings[name] ?? null; };
            var performance = { now: () => 0 };
            var console = { error() {} };
            var requestAnimationFrame = () => {};
            var fetch = async () => ({ ok: true, json: async () => ({
                name: 'Default', isRunning: {{(isRunning ? "true" : "false")}}, direction: '{{direction}}', seconds: {{seconds.ToString(CultureInfo.InvariantCulture)}} }) });
            """);

        engine.Execute(File.ReadAllText(ScriptPath()));

        return engine.Evaluate("elements['timer-text'].textContent").AsString();
    }

    private static string ScriptPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "PenguinTwitchBot.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory.FullName, "PenguinTwitchBot", "wwwroot", "js", "timer-overlay.js");
    }
}
