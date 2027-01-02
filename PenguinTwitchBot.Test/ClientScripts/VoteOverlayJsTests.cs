using Jint;

namespace PenguinTwitchBot.Test.ClientScripts;

public class VoteOverlayJsTests
{
    // A small DOM, and a clock that only moves when the test says so.
    private const string Browser = """
        var clock = 1000000, timers = [], frames = [], nextId = 1, listeners = {}, socket = {};
        class El {
            constructor() { this.children = []; this.names = new Set(); this._text = ''; this.dataset = {}; this.offsetWidth = 1; this.offsetHeight = 100; this.clientHeight = 340;
                this.style = { vars: {}, setProperty(n, v) { this.vars[n] = v; } };
                const names = this.names;
                this.classList = { add: (...n) => n.forEach(x => names.add(x)), remove: (...n) => n.forEach(x => names.delete(x)), contains: n => names.has(n),
                    toggle: (n, on) => { if (on) names.add(n); else names.delete(n); } }; }
            set className(v) { v.split(' ').forEach(n => this.names.add(n)); }
            set textContent(v) { this._text = v; this.children = []; }
            get textContent() { return this._text; }
            appendChild(c) { this.children.push(c); return c; }
            find(name) { for (const c of this.children) { if (c.names.has(name)) return c; const f = c.find(name); if (f) return f; } return null; }
        }
        var elements = {};
        var document = { body: { dataset: { kind: KIND } }, getElementById: id => elements[id] ??= new El(), createElement: () => new El() };
        var window = { location: { search: '', origin: 'http://bot' }, addEventListener: (n, f) => listeners[n] = f };
        window.parent = window;
        var URLSearchParams = function() { this.get = name => QUERY[name] ?? null; };
        Date.now = () => clock;
        var performance = { now: () => clock };
        var console = { error() {} };
        var setTimeout = (f, ms) => { timers.push({ id: nextId, f, at: clock + ms }); return nextId++; };
        var setInterval = (f, ms) => { timers.push({ id: nextId, f, at: clock + ms, every: ms }); return nextId++; };
        var clearTimeout = id => { timers = timers.filter(t => t.id !== id); }, clearInterval = clearTimeout;
        var requestAnimationFrame = f => { frames.push({ id: nextId, f }); return nextId++; };
        var cancelAnimationFrame = id => { frames = frames.filter(x => x.id !== id); };
        var WS_TOPICS = { votes: 'votes' };
        var createWsSocket = () => ({ addEventListener: (n, f) => socket[n] = f, send() {} });
        var fetch = async () => ({ ok: false });
        function advance(ms) {
            const end = clock + ms;
            while (clock < end) {
                clock = Math.min(end, clock + 50);
                timers.filter(t => t.at <= clock).forEach(t => { if (!timers.includes(t)) return; if (t.every) t.at += t.every; else clearTimeout(t.id); t.f(); });
                const due = frames; frames = []; due.forEach(x => x.f());
            }
        }
        function send(vote, serverTime) {
            socket.message({ data: JSON.stringify({ type: 'vote_state', kind: KIND, serverNowUtc: new Date(serverTime ?? clock).toISOString(), vote }) });
        }
        var at = seconds => new Date(1000000 + seconds * 1000).toISOString();
        function vote(counts, extra) {
            return { id: 'v1', title: '<b>Next?</b>', state: 'active', status: '', startedAtUtc: at(0), closesAtUtc: at(60), endedAtUtc: null, winnerIds: [],
                options: counts.map((count, i) => ({ id: String(i), title: 'Option ' + i, color: i ? 'pink' : 'blue', count, users: i + 1 })), ...extra };
        }
        var row = i => elements.options.children[i];
        var shown = () => elements.vote.names.has('shown');
        """;

    private static Engine Start(string kind = "poll", string settings = "{}")
    {
        var engine = new Engine();
        engine.Execute($"var KIND = '{kind}'; var QUERY = {{ duel: 'false', ...{settings} }};");
        engine.Execute(Browser);
        engine.Execute(File.ReadAllText(ScriptPath()));
        return engine;
    }

    private static string Text(Engine engine, string script) => engine.Evaluate(script).AsString();
    private static bool Is(Engine engine, string script) => engine.Evaluate(script).AsBoolean();

    [Fact]
    public void StaysHiddenUntilAPollRuns()
    {
        var engine = Start();
        Assert.False(Is(engine, "shown()"));
        engine.Execute("send(null)");
        Assert.False(Is(engine, "shown()"));
        engine.Execute("send(vote([3, 1]))");
        Assert.True(Is(engine, "shown()"));
        Assert.Equal("<b>Next?</b>", Text(engine, "elements.title.textContent"));
        Assert.Equal("75%", Text(engine, "row(0).find('percent').textContent"));
        Assert.Equal("scaleX(0.75)", Text(engine, "row(0).find('fill').style.transform"));
    }

    [Fact]
    public void Countdown_UsesTheServersClock()
    {
        var engine = Start();
        engine.Execute("send(vote([0, 0]), 1000000 + 15000)");
        Assert.Equal("0:45", Text(engine, "elements.countdown.textContent"));
        engine.Execute("advance(5000)");
        Assert.Equal("0:40", Text(engine, "elements.countdown.textContent"));
    }

    [Fact]
    public void Updates_KeepTheSameBars_AndNumbersContinueFromWhatIsShown()
    {
        var engine = Start();
        engine.Execute("send(vote([0, 100])); var first = row(0), fill = row(0).find('fill'); send(vote([1000, 100])); advance(400);");
        Assert.True(Is(engine, "row(0) === first && row(0).find('fill') === fill && elements.vote.names.has('animate')"));
        var middle = Number(engine, "Number(row(0).find('count').textContent)");
        Assert.InRange(middle, 1, 999);

        engine.Execute("send(vote([2000, 100])); advance(50);");
        var next = Number(engine, "Number(row(0).find('count').textContent.replace(',', ''))");
        Assert.InRange(next, middle, middle + 500);
        engine.Execute("advance(800)");
        Assert.Equal("2,000", Text(engine, "row(0).find('count').textContent"));
        Assert.Equal(0, Number(engine, "frames.length"));
    }

    [Fact]
    public void Result_HighlightsTheWinnerAfterTheBarsSettle_ThenHides()
    {
        var engine = Start(settings: "{ resultSeconds: '10' }");
        engine.Execute("send(vote([3, 1])); send(vote([3, 9], { state: 'ended', status: 'completed', endedAtUtc: at(0), winnerIds: ['1'] }))");
        Assert.False(Is(engine, "elements.vote.names.has('result')"));
        engine.Execute("advance(900)");
        Assert.True(Is(engine, "elements.vote.names.has('result') && row(1).names.has('winner') && !row(0).names.has('winner')"));
        Assert.Equal("Poll results", Text(engine, "elements.label.textContent"));
        engine.Execute("advance(8500)");
        Assert.True(Is(engine, "shown()"));
        engine.Execute("advance(1000)");
        Assert.False(Is(engine, "shown()"));
        Assert.Equal(0, Number(engine, "timers.length + frames.length"));
    }

    [Fact]
    public void OldResult_IsNotShownAfterAReload()
    {
        var engine = Start();
        engine.Execute("send(vote([3, 1], { state: 'ended', status: 'completed', endedAtUtc: at(-60), winnerIds: ['0'] }))");
        Assert.False(Is(engine, "shown()"));
    }

    [Theory]
    [InlineData("prediction", "state: 'ended', status: 'canceled'", "Cancelled, points refunded")]
    [InlineData("prediction", "state: 'locked'", "Predictions locked")]
    [InlineData("poll", "state: 'ended', status: 'terminated', winnerIds: ['0']", "Poll ended early")]
    [InlineData("poll", "state: 'ended', status: 'completed', winnerIds: ['0', '1']", "It's a tie")]
    public void Label_SaysWhatHappened(string kind, string state, string expected)
    {
        var engine = Start(kind);
        engine.Execute($"send(vote([2, 2], {{ endedAtUtc: at(0), {state} }}))");
        Assert.Equal(expected, Text(engine, "elements.label.textContent"));
        Assert.True(Is(engine, "shown()"));
    }

    [Fact]
    public void Label_CanBeChanged()
    {
        var engine = Start(settings: "{ votingText: 'Pick one!' }");
        engine.Execute("send(vote([0, 0]))");
        Assert.Equal("Pick one!", Text(engine, "elements.label.textContent"));
    }

    [Fact]
    public void Prediction_ShowsPeoplePayoutAndTwitchColors()
    {
        var engine = Start("prediction");
        engine.Execute("send(vote([12500, 37500]))");
        Assert.Equal("1:4.00", Text(engine, "row(0).find('ratio').textContent"));
        Assert.Equal("12.5K", Text(engine, "row(0).find('count').textContent"));
        Assert.Equal("50K points", Text(engine, "elements.total.textContent"));
        Assert.Equal("#f5009b", Text(engine, "row(1).find('fill').style.vars['--color']"));
    }

    [Fact]
    public void LockedPrediction_CanHideUntilTheResult()
    {
        var engine = Start("prediction", "{ lockedHideSeconds: '5' }");
        engine.Execute("send(vote([1, 2], { state: 'locked', closesAtUtc: at(0) })); advance(4000)");
        Assert.True(Is(engine, "shown()"));
        engine.Execute("advance(2000)");
        Assert.False(Is(engine, "shown()"));
        engine.Execute("send(vote([1, 2], { state: 'ended', status: 'resolved', endedAtUtc: new Date(clock).toISOString(), winnerIds: ['1'] }))");
        Assert.True(Is(engine, "shown()"));
    }

    [Fact]
    public void LockedPrediction_HidesByDefault_AndReturnsForAResultHoursLater()
    {
        var engine = Start("prediction");
        engine.Execute("send(vote([1, 2])); send(vote([1, 2], { state: 'locked', closesAtUtc: at(0) })); advance(14000)");
        Assert.True(Is(engine, "shown()"));
        engine.Execute("advance(2000)");
        Assert.False(Is(engine, "shown()"));

        engine.Execute("clock += 3 * 3600000; send(vote([1, 2], { state: 'locked', closesAtUtc: at(0) }))");
        Assert.False(Is(engine, "shown()"));
        engine.Execute("send(vote([1, 2], { state: 'ended', status: 'resolved', endedAtUtc: new Date(clock).toISOString(), winnerIds: ['1'] })); advance(14000)");
        Assert.True(Is(engine, "shown() && row(1).names.has('winner')"));
        engine.Execute("advance(2000)");
        Assert.False(Is(engine, "shown()"));
    }

    [Theory]
    [InlineData("[1, 3]", "{ duel: 'true' }", true)]
    [InlineData("[1, 3, 4]", "{ duel: 'true' }", false)]
    [InlineData("[1, 3]", "{}", false)]
    public void TwoOptions_Duel(string counts, string settings, bool expected)
    {
        var engine = Start(settings: settings);
        engine.Execute($"send(vote({counts}))");
        Assert.Equal(expected, Is(engine, "elements.vote.names.has('duel')"));
    }

    [Theory]
    [InlineData("poll")]
    [InlineData("prediction")]
    public void Duel_IsTheDefault_AndBothSidesShareOneBar(string kind)
    {
        var engine = Start(kind, "{ duel: '' }");
        engine.Execute("send(vote([0, 0]))");
        Assert.Equal("scaleX(0.5)", Text(engine, "row(1).find('fill').style.transform"));
        engine.Execute("var bar = row(1).find('fill'); send(vote([1, 3])); advance(900)");
        Assert.True(Is(engine, "row(1).find('fill') === bar"));
        Assert.Equal("scaleX(0.25)", Text(engine, "bar.style.transform"));
        Assert.Equal("25.0%", Text(engine, "row(2).children[0].find('percent').textContent"));
        Assert.Equal("Option 1", Text(engine, "row(0).children[1].textContent"));

        engine.Execute("send(vote([1, 3], { state: 'ended', status: 'completed', endedAtUtc: new Date(clock).toISOString(), winnerIds: ['1'] }))");
        Assert.True(Is(engine, "row(0).children[1].names.has('winner') && row(2).children[1].names.has('winner') && !row(0).children[0].names.has('winner')"));
    }

    [Fact]
    public void OlderState_DoesNotReplaceANewerUpdate()
    {
        var engine = Start();
        engine.Execute("send(vote([5, 1]), clock); send(vote([1, 1]), clock - 2000); advance(1000)");
        Assert.Equal("5", Text(engine, "row(0).find('count').textContent"));
    }

    private static double Number(Engine engine, string script) => engine.Evaluate(script).AsNumber();

    private static string ScriptPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "PenguinTwitchBot.sln"))) directory = directory.Parent;
        Assert.NotNull(directory);
        return Path.Combine(directory.FullName, "PenguinTwitchBot", "wwwroot", "js", "vote-overlay.js");
    }
}
