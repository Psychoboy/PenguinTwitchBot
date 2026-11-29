using Jint;

namespace PenguinTwitchBot.Test.ClientScripts;

public class YtPlayerScriptTests
{
    private static Engine CreateEngine()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "PenguinTwitchBot.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        var engine = new Engine();
        var scriptPath = Path.Combine(directory.FullName, "PenguinTwitchBot", "wwwroot", "js", "ytplayer.js");
        return engine.Execute(File.ReadAllText(scriptPath));
    }

    [Fact]
    public void EvaluateTick_DetectsNativeShortLoop_WhenTimeWrapsFromNearEndToStart()
    {
        var engine = CreateEngine();
        engine.Execute("""
            var tracker = YtPlayerPlaybackTracker.create();
            tracker.onVideoLoaded('shortVid001');
            var r1 = tracker.evaluateTick({ playerState: 1, currentTime: 0.5, duration: 15, videoId: 'shortVid001' }, 1000);
            var r2 = tracker.evaluateTick({ playerState: 1, currentTime: 14.6, duration: 15, videoId: 'shortVid001' }, 2000);
            var r3 = tracker.evaluateTick({ playerState: 1, currentTime: 0.2, duration: 15, videoId: 'shortVid001' }, 2250);
            """);

        Assert.True(engine.Evaluate("r1 === null").AsBoolean());
        Assert.True(engine.Evaluate("r2 === null").AsBoolean());
        Assert.Equal("loop", engine.Evaluate("r3").AsString());
    }

    [Fact]
    public void EvaluateTick_DoesNotFalseTrigger_WhenUserScrubsBackMidSong()
    {
        var engine = CreateEngine();
        engine.Execute("""
            var tracker = YtPlayerPlaybackTracker.create();
            tracker.onVideoLoaded('normalSong1');
            var r1 = tracker.evaluateTick({ playerState: 1, currentTime: 1.0, duration: 180, videoId: 'normalSong1' }, 1000);
            var r2 = tracker.evaluateTick({ playerState: 1, currentTime: 90.0, duration: 180, videoId: 'normalSong1' }, 2000);
            var r3 = tracker.evaluateTick({ playerState: 1, currentTime: 0.5, duration: 180, videoId: 'normalSong1' }, 2250);
            """);

        Assert.True(engine.Evaluate("r1 === null").AsBoolean());
        Assert.True(engine.Evaluate("r2 === null").AsBoolean());
        Assert.True(engine.Evaluate("r3 === null").AsBoolean());
    }

    [Fact]
    public void EvaluateTick_DetectsStallAtEnd_WhenEndedEventNeverFires()
    {
        var engine = CreateEngine();
        engine.Execute("""
            var tracker = YtPlayerPlaybackTracker.create();
            tracker.onVideoLoaded('stalledVid1');
            tracker.evaluateTick({ playerState: 1, currentTime: 1.0, duration: 30, videoId: 'stalledVid1' }, 1000);
            tracker.evaluateTick({ playerState: 1, currentTime: 29.85, duration: 30, videoId: 'stalledVid1' }, 2000);
            var results = [];
            for (var i = 0; i < YtPlayerPlaybackTracker.NEAR_END_STALL_THRESHOLD_TICKS; i++) {
                results.push(tracker.evaluateTick({ playerState: 1, currentTime: 29.85, duration: 30, videoId: 'stalledVid1' }, 2250 + i * 250));
            }
            """);

        Assert.True(engine.Evaluate("results.slice(0, -1).every(r => r === null)").AsBoolean());
        Assert.Equal("stalled", engine.Evaluate("results[results.length - 1]").AsString());
    }

    [Fact]
    public void EvaluateTick_DoesNotTriggerStall_WhenPausedNearEnd()
    {
        var engine = CreateEngine();
        engine.Execute("""
            var tracker = YtPlayerPlaybackTracker.create();
            tracker.onVideoLoaded('pausedVid01');
            tracker.evaluateTick({ playerState: 1, currentTime: 1.0, duration: 30, videoId: 'pausedVid01' }, 1000);
            tracker.evaluateTick({ playerState: 1, currentTime: 29.85, duration: 30, videoId: 'pausedVid01' }, 2000);
            var results = [];
            for (var i = 0; i < 12; i++) {
                results.push(tracker.evaluateTick({ playerState: 2, currentTime: 29.85, duration: 30, videoId: 'pausedVid01' }, 2250 + i * 250));
            }
            """);

        Assert.True(engine.Evaluate("results.every(r => r === null)").AsBoolean());
    }

    [Fact]
    public void EvaluateTick_IgnoresPreviousVideoSnapshot_UntilNewVideoLoads()
    {
        var engine = CreateEngine();
        engine.Execute("""
            var tracker = YtPlayerPlaybackTracker.create();
            tracker.onVideoLoaded('nextSong002');
            var staleEnded = tracker.evaluateTick({ playerState: 0, currentTime: 180, duration: 180, videoId: 'prevSong001' }, 1000);
            """);

        Assert.True(engine.Evaluate("staleEnded === null").AsBoolean());
    }

    [Fact]
    public void ShouldReportEnded_DeduplicatesPerGeneration_AndRetriesAfterFailure()
    {
        var engine = CreateEngine();
        engine.Execute("""
            var tracker = YtPlayerPlaybackTracker.create();
            var gen = tracker.onVideoLoaded('songVid0001');
            var first = tracker.shouldReportEnded(1000);
            var duplicate = tracker.shouldReportEnded(1100);
            tracker.onAdvanceFailed(gen);
            var tooSoon = tracker.evaluateTick({ playerState: 0, currentTime: 15, duration: 15, videoId: 'songVid0001' }, 1500);
            var retryReady = tracker.evaluateTick({ playerState: 0, currentTime: 15, duration: 15, videoId: 'songVid0001' }, 3100);
            var retryReport = tracker.shouldReportEnded(3100);
            tracker.onAdvanceSucceeded(gen);
            var afterSuccess = tracker.hasPendingAdvance();
            """);

        Assert.True(engine.Evaluate("first").AsBoolean());
        Assert.False(engine.Evaluate("duplicate").AsBoolean());
        Assert.True(engine.Evaluate("tooSoon === null").AsBoolean());
        Assert.Equal("retry", engine.Evaluate("retryReady").AsString());
        Assert.True(engine.Evaluate("retryReport").AsBoolean());
        Assert.False(engine.Evaluate("afterSuccess").AsBoolean());
    }
}
