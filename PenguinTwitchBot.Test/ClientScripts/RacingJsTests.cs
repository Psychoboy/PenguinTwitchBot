using Jint;

namespace PenguinTwitchBot.Test.ClientScripts
{
    public class RacingJsTests : DropGamesJsTestBase
    {
        private static Engine CreateRacingEngine()
        {
            var jsDir = FindWwwRootPath();
            var engine = CreateMockBrowserEngine(out _);
            ExecuteScriptFile(engine, Path.Combine(jsDir, "racing-core.js"));
            return engine;
        }

        private static string Track(string type, string strip = "Bottom", int racers = 12) =>
            $"RacingCore.createTrack({{ type: '{type}', strip: '{strip}', width: 1920, height: 1080, thickness: 68, racerCount: {racers} }})";

        [Theory]
        [InlineData("Perimeter")]
        [InlineData("Figure8")]
        [InlineData("EdgeOval")]
        [InlineData("DerbyBowl")]
        public void ClosedTracks_CoverEqualGroundForEqualProgress(string type)
        {
            var engine = CreateRacingEngine();
            var ratio = engine.Evaluate($@"(function () {{
                var track = {Track(type)}, min = Infinity, max = 0;
                for (var i = 0; i < 200; i++) {{
                    var a = track.point(i / 200), b = track.point((i + 0.2) / 200);
                    var step = Math.hypot(b.x - a.x, b.y - a.y);
                    min = Math.min(min, step);
                    max = Math.max(max, step);
                }}
                return max / min;
            }})()").AsNumber();

            Assert.InRange(ratio, 1.0, 1.1);
        }

        [Theory]
        [InlineData("Perimeter")]
        [InlineData("Figure8")]
        [InlineData("EdgeOval")]
        [InlineData("DragStrip")]
        public void Grid_KeepsCarsOutOfContact(string type)
        {
            var engine = CreateRacingEngine();
            var closest = engine.Evaluate($@"(function () {{
                var track = {Track(type)}, cars = [];
                for (var i = 0; i < 12; i++) {{
                    var p = track.point(track.startAt - track.gridGap(12) * i / track.length);
                    var lane = (i % 2 === 0 ? -1 : 1) * 68 * 0.35 * 0.8;
                    cars.push({{ x: p.x + p.normalX * lane, y: p.y + p.normalY * lane }});
                }}
                var min = Infinity;
                cars.forEach(function (a, i) {{ cars.forEach(function (b, j) {{
                    if (i < j) min = Math.min(min, Math.hypot(a.x - b.x, a.y - b.y));
                }}); }});
                return min;
            }})()").AsNumber();

            Assert.True(closest > 27 * 1.5, $"Closest cars are {closest:F1}px apart");
        }

        [Fact]
        public void DragStrip_RunsLeftToRightWithTheWholeGridOnScreen()
        {
            var engine = CreateRacingEngine();
            engine.Execute($"var track = {Track("DragStrip")};");

            Assert.True(engine.Evaluate("track.point(track.startAt - track.gridGap(12) * 11 / track.length).x > 0").AsBoolean());
            Assert.True(engine.Evaluate("track.point(0).x < track.point(0.5).x && track.point(0.5).x < track.point(1).x").AsBoolean());
            Assert.True(engine.Evaluate("track.point(track.drawTo).x <= 1920").AsBoolean());
            Assert.Equal(1, engine.Evaluate("track.finishAt").AsNumber());
            Assert.True(engine.Evaluate("track.length > 1700").AsBoolean());
        }

        [Fact]
        public void SmallOverlays_KeepTheDragGridBeforeTheFinishAndTheLeaderboardOnScreen()
        {
            var engine = CreateRacingEngine();
            engine.Execute(@"
                var drag = RacingCore.createTrack({ type: 'DragStrip', width: 500, height: 720, thickness: 45, racerCount: 12 });
                var oval = RacingCore.createTrack({ type: 'EdgeOval', strip: 'Bottom', width: 1280, height: 720, thickness: 108, racerCount: 12 });
                var panel = RacingCore.placePanel(oval, 'BottomLeft', { rows: 12, columnWidth: 264, headerHeight: 46, rowHeight: 27 });");

            Assert.Equal(0.5, engine.Evaluate("drag.startAt").AsNumber());
            Assert.True(engine.Evaluate("drag.startAt - drag.gridGap(12) * 11 / drag.length").AsNumber() > -0.001);
            Assert.True(engine.Evaluate("panel.y").AsNumber() >= 0);
        }

        [Theory]
        [InlineData("Perimeter")]
        [InlineData("Figure8")]
        [InlineData("EdgeOval")]
        [InlineData("DragStrip")]
        [InlineData("DerbyBowl")]
        public void Leaderboard_StaysOnScreenAndOffTheTrackInEveryPosition(string type)
        {
            var engine = CreateRacingEngine();
            var problems = engine.Evaluate($@"(function () {{
                var track = {Track(type)}, problems = [];
                ['TopCenter', 'TopLeft', 'TopRight', 'MiddleLeft', 'MiddleRight', 'BottomLeft', 'BottomCenter', 'BottomRight'].forEach(function (position) {{
                    var p = RacingCore.placePanel(track, position, {{ rows: 6, columnWidth: 264, headerHeight: 46, rowHeight: 27 }});
                    if (p.x < 0 || p.y < 0 || p.x + p.width > 1920 || p.y + p.height > 1080) problems.push(position + ' off screen');
                    for (var i = 0; i < 720; i++) {{
                        var c = track.point(i / 720);
                        var dx = Math.max(p.x - c.x, 0, c.x - p.x - p.width), dy = Math.max(p.y - c.y, 0, c.y - p.y - p.height);
                        if (Math.hypot(dx, dy) < 34) {{ problems.push(position + ' covers track'); break; }}
                    }}
                }});
                return problems.join(', ');
            }})()").AsString();

            Assert.Equal("", problems);
        }

        [Fact]
        public void Standings_FollowFinishingPlaceNotDistancePastTheLine()
        {
            var engine = CreateRacingEngine();
            var order = engine.Evaluate(@"RacingCore.sortStandings([
                { n: 'second', finished: true, placement: 2, progress: 3.02 },
                { n: 'running', progress: 2.5 },
                { n: 'out', finished: true, isTotaled: true, placement: 4, progress: 2.9 },
                { n: 'first', finished: true, placement: 1, progress: 3.01 }
            ], 'GrandPrix').map(function (r) { return r.n; }).join()").AsString();

            Assert.Equal("first,second,running,out", order);
        }

        [Fact]
        public void CarColors_KeepDistinctChatColorsAndChangeDuplicates()
        {
            var engine = CreateRacingEngine();
            engine.Execute(@"var racers = ['#FF0000', '#FF0000', '#0000FF', null, '#1E90FF'].map(function (c) { return { userColor: c }; });
                RacingCore.assignCarColors(racers);");

            Assert.Equal("#FF0000", engine.Evaluate("racers[0].carColor").AsString());
            Assert.Equal(5, engine.Evaluate("new Set(racers.map(function (r) { return r.carColor; })).size").AsNumber());
            Assert.NotEqual("#0000FF", engine.Evaluate("racers[2].carColor").AsString());
        }

        [Fact]
        public void Names_NeverOverlap_AndOnlyOptionalOnesAreHidden()
        {
            var engine = CreateRacingEngine();
            engine.Execute(@"var labels = [];
                for (var i = 0; i < 10; i++) {
                    labels.push({ x: 500 + i, y: 500, width: 100, slot: 0, required: i < 3, direction: { x: 0, y: -1 } });
                }
                RacingCore.placeLabels(labels, 1920, 1080);
                var shown = labels.filter(function (l) { return l.slot >= 0; });");

            Assert.Equal(5, engine.Evaluate("shown.length").AsNumber());
            Assert.True(engine.Evaluate("labels.slice(0, 3).every(function (l) { return l.slot >= 0; })").AsBoolean());
            Assert.Equal(5, engine.Evaluate("new Set(shown.map(function (l) { return l.y; })).size").AsNumber());
        }

        [Theory]
        [InlineData("GrandPrix", "Perimeter", 2)]
        [InlineData("GrandPrix", "DragStrip", 2)]
        [InlineData("Elimination", "EdgeOval", 3)]
        [InlineData("DestructionDerby", "DerbyBowl", 2)]
        public void Race_ReportsEveryRacerOnceWithUniquePlaces_ThenClearsItself(string mode, string track, int laps)
        {
            var engine = CreateRacingEngine();
            engine.Execute(@"window.__sent = [];
                DropGamesCommon.createCompletionChannel = function () {
                    return { attach: function (handler) { window.__wsMessageHandler = function (e) { handler(typeof e.data === 'string' ? JSON.parse(e.data) : e); }; }, send: function (p) { window.__sent.push(p); } };
                };");
            ExecuteScriptFile(engine, Path.Combine(FindWwwRootPath(), "racing.js"));
            DispatchWsMessage(engine, new
            {
                type = "race_start",
                theme = new { seasonPreset = "winter" },
                gameMode = mode,
                trackType = track,
                stripPosition = "Bottom",
                totalLaps = laps,
                baseSpeed = 2.0,
                trackThicknessPercent = 4.2,
                debrisDensity = 4,
                enableVehicleDamage = mode == "DestructionDerby",
                startingHealth = 30,
                racers = Enumerable.Range(1, 4).Select(i => new { dropToken = $"t{i}", displayName = $"Racer{i}", userColor = "#FF0000" })
            });

            var reported = 0.0;
            for (var i = 0; i < 60 && reported < 4; i++)
            {
                StepEngineFrames(engine, 60);
                reported = engine.Evaluate("window.__sent.length").AsNumber();
            }

            Assert.Equal(4, reported);
            Assert.Equal("1,2,3,4", engine.Evaluate("window.__sent.map(function (p) { return p.racePlacement; }).sort().join()").AsString());
            Assert.Equal(0, engine.Evaluate("console._errors.length").AsNumber());

            StepEngineFrames(engine, 900);
            Assert.True(engine.Evaluate("window.__nextRaf === null").AsBoolean(), "The overlay should stop drawing once it has faded out");
        }
    }
}
