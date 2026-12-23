using Jint;

namespace PenguinTwitchBot.Test.ClientScripts;

public class EmoteEffectsJsTests
{
    [Theory]
    [InlineData("https://static-cdn.jtvnw.net/emoticons/v2/25/default/dark/1.0", 30, "https://static-cdn.jtvnw.net/emoticons/v2/25/default/dark/1.0")]
    [InlineData("https://static-cdn.jtvnw.net/emoticons/v2/25/default/dark/1.0", 120, "https://static-cdn.jtvnw.net/emoticons/v2/25/default/dark/3.0")]
    [InlineData("https://cdn.betterttv.net/emote/abc/1x", 50, "https://cdn.betterttv.net/emote/abc/2x")]
    [InlineData("https://cdn.frankerfacez.com/emote/1/1", 100, "https://cdn.frankerfacez.com/emote/1/4")]
    [InlineData("https://cdn.7tv.app/emote/x/1x.webp", 100, "https://cdn.7tv.app/emote/x/4x.webp")]
    [InlineData("/media/custom.png", 100, "/media/custom.png")]
    [InlineData("https://evil.example/cdn.frankerfacez.com/emote/1/1", 100, "https://evil.example/cdn.frankerfacez.com/emote/1/1")]
    [InlineData("https://cdn.betterttv.net.evil.example/emote/abc/1x", 100, "https://cdn.betterttv.net.evil.example/emote/abc/1x")]
    public void HiResUrl_PicksTheSizeForTheRenderSize(string url, int px, string expected)
    {
        var engine = CreateEngine();
        Assert.Equal(expected, engine.Evaluate($"window.EmoteEffectsCore.hiResUrl('{url}', {px})").AsString());
    }

    [Fact]
    public void Freshness_DropsBacklogEvenWithSkewedClocks()
    {
        var engine = CreateEngine();
        engine.Execute("var f = window.EmoteEffectsCore.createFreshness();");

        // The bot's clock runs an hour behind this page; the offset is learned from the first event.
        Assert.True(engine.Evaluate("f.isFresh(1000, 5000, 1000 + 3600000)").AsBoolean());
        Assert.True(engine.Evaluate("f.isFresh(2000, 5000, 2300 + 3600000)").AsBoolean());
        Assert.False(engine.Evaluate("f.isFresh(3000, 5000, 9000 + 3600000)").AsBoolean());
        Assert.True(engine.Evaluate("f.isFresh(undefined, 5000, 1)").AsBoolean());
    }

    [Theory]
    [InlineData(50, 120, 150, 30)]
    [InlineData(50, 150, 150, 0)]
    [InlineData(5, 0, 150, 5)]
    public void SpriteBudget_NeverGoesOverTheCap(int requested, int active, int max, int expected)
    {
        var engine = CreateEngine();
        Assert.Equal(expected, engine.Evaluate($"window.EmoteEffectsCore.spriteBudget({requested}, {active}, {max})").AsNumber());
    }

    [Theory]
    [InlineData("auto", 11, 22, "christmas")]
    [InlineData("auto", 11, 30, "newyear")]
    [InlineData("auto", 6, 1, "off")]
    [InlineData("birthday", 6, 1, "birthday")]
    public void SeasonFor_MatchesTheServer(string mode, int month, int day, string expected)
    {
        var engine = CreateEngine();
        Assert.Equal(expected, engine.Evaluate($"window.EmoteEffectsCore.seasonFor('{mode}', new Date(2026, {month}, {day}))").AsString());
    }

    [Fact]
    public void EveryBuiltInSeasonHasArtwork()
    {
        var engine = CreateEngine();
        foreach (var season in new[] { "christmas", "newyear", "valentines", "stpatricks", "halloween", "birthday" })
            Assert.StartsWith("data:image/svg+xml", engine.Evaluate($"window.EmoteEffectsCore.decorationUri('{season}')").AsString());
        Assert.True(engine.Evaluate("window.EmoteEffectsCore.decorationUri('off') === null").AsBoolean());
    }

    [Fact]
    public void Ballistic_StartsAtOriginAndFallsWithGravity()
    {
        var engine = CreateEngine();
        engine.Execute("var frames = window.EmoteEffectsCore.ballistic(10, 100, 0, -100, 200, 1, 4);");
        Assert.Equal(5, engine.Evaluate("frames.length").AsNumber());
        Assert.Equal(100, engine.Evaluate("frames[0].y").AsNumber());
        Assert.Equal(75, engine.Evaluate("frames[2].y").AsNumber());
        Assert.Equal(100, engine.Evaluate("frames[4].y").AsNumber());
        Assert.Equal(1, engine.Evaluate("frames[4].offset").AsNumber());
    }

    [Fact]
    public void CubePoints_FillsSixFacesWithoutGoingOverTheCount()
    {
        var engine = CreateEngine();
        engine.Execute("var cube = window.EmoteEffectsCore.cubePoints(150);");
        Assert.Equal(5, engine.Evaluate("cube.grid").AsNumber());
        Assert.Equal(150, engine.Evaluate("cube.points.length").AsNumber());
        Assert.True(engine.Evaluate("cube.points.every(function (p) { return p.some(function (v) { return Math.abs(v) === 1; }); })").AsBoolean());
        Assert.Equal(6, engine.Evaluate("window.EmoteEffectsCore.cubePoints(3).points.length").AsNumber());
    }

    [Fact]
    public void StepBall_BouncesOffTheFloorLosingEnergyThenRests()
    {
        var engine = CreateEngine();
        engine.Execute("var b = { x: 0, y: 90, vx: 100, vy: 500, size: 10, rot: 0, bounce: 0.5 }; window.EmoteEffectsCore.stepBall(b, 0.05, 100);");
        Assert.Equal(90, engine.Evaluate("b.y").AsNumber());
        Assert.True(engine.Evaluate("b.vy").AsNumber() < 0);
        Assert.True(engine.Evaluate("b.rot").AsNumber() > 0);
        engine.Execute("b.y = 90; b.vy = 20; window.EmoteEffectsCore.stepBall(b, 0.01, 100);");
        Assert.Equal(0, engine.Evaluate("b.vy").AsNumber());
    }

    [Fact]
    public void Freshness_ServerTimeBaselineRejectsAStaleFirstEvent()
    {
        var engine = CreateEngine();
        engine.Execute("var f = window.EmoteEffectsCore.createFreshness(); f.calibrate(100000, 100000 + 3600000);");

        Assert.False(engine.Evaluate("f.isFresh(80000, 5000, 100000 + 3600000)").AsBoolean());
        Assert.True(engine.Evaluate("f.isFresh(99000, 5000, 100000 + 3600000)").AsBoolean());
    }

    private static Engine CreateEngine()
    {
        var engine = new Engine();
        engine.Execute("var window = {};");
        engine.Execute(File.ReadAllText(Path.Combine(FindWwwRootPath(), "js", "emote-effects.js")));
        return engine;
    }

    private static string FindWwwRootPath()
    {
        var directory = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(directory))
        {
            var candidate = Path.Combine(directory, "PenguinTwitchBot", "wwwroot");
            if (Directory.Exists(candidate)) return candidate;
            directory = Path.GetDirectoryName(directory);
        }
        throw new DirectoryNotFoundException("wwwroot not found");
    }
}
