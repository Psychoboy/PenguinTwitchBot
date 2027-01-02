// The Poll and Prediction widgets. The page's data-kind says which one this is.
(function () {
    const kind = document.body.dataset.kind;
    const isPoll = kind === "poll";
    const params = new URLSearchParams(window.location.search);
    const isPreview = params.get("preview") === "1";

    // Keep in step with voteWidgetSettings.ts; a test compares them.
    const DEFAULTS = {
        "duel": true,
        "align": "top",
        "fontFamily": "Inter, system-ui, sans-serif",
        "titleSize": 24,
        "textSize": 18,
        "fontWeight": 700,
        "textColor": "#ffffff",
        "mutedColor": "#c9c3d6",
        "accentColor": "#bf94ff",
        "winnerColor": "#ffd740",
        "cardColor": "rgba(24, 24, 27, 0.9)",
        "trackColor": "rgba(255, 255, 255, 0.14)",
        "barColors": ["#9147ff", "#00b5ad", "#f5009b", "#ff9f1c", "#387aff"],
        "useTwitchColors": true,
        "borderColor": "rgba(145, 71, 255, 0.6)",
        "borderWidth": 1,
        "borderRadius": 14,
        "padding": 18,
        "gap": 12,
        "barHeight": 16,
        "textShadow": "none",
        "cardShadow": "none",
        "showTitle": true,
        "showCounts": true,
        "showPercent": true,
        "showCountdown": true,
        "showTimeBar": true,
        "showTotal": true,
        "showUsers": true,
        "showRatio": true,
        "barAnimationMs": 800,
        "barAnimation": "smooth",
        "entrance": "slide",
        "celebrate": true,
        "resultSeconds": 15,
        "lockedHideSeconds": 15,
        "votingText": "",
        "lockedText": "",
        "resultText": "",
        "tieText": "",
        "endedEarlyText": "",
        "cancelledText": ""
    };

    const TEXTS = {
        votingText: isPoll ? "Vote now" : "Predict now",
        lockedText: "Predictions locked",
        resultText: isPoll ? "Poll results" : "Prediction result",
        tieText: "It's a tie",
        endedEarlyText: "Poll ended early",
        cancelledText: "Cancelled, points refunded"
    };

    const TWITCH_COLORS = { blue: "#387aff", pink: "#f5009b" };
    const EASINGS = { smooth: "cubic-bezier(0.22, 1, 0.36, 1)", springy: "cubic-bezier(0.34, 1.56, 0.64, 1)" };
    const ALIGNMENTS = { top: "flex-start", center: "center", bottom: "flex-end" };

    const byId = (id) => document.getElementById(id);
    const root = byId("vote");
    const card = byId("card");
    const labelEl = byId("label");
    const countdownEl = byId("countdown");
    const titleEl = byId("title");
    const optionsEl = byId("options");
    const timeTrack = byId("time-track");
    const timeFill = byId("time-fill");
    const totalEl = byId("total");

    let settings = readSettings((name) => params.get(name));
    let vote = null;
    let rows = [];
    let duelFill = null;
    let builtFor = null;
    let clockOffset = 0;
    let lastServerTime = Number.NEGATIVE_INFINITY;
    let timeBarFor = null;
    let resultTimer = null;
    let tickTimer = null;
    let frame = null;
    let shownTotal = 0;

    function readSettings(read) {
        const result = {};
        Object.keys(DEFAULTS).forEach((name) => {
            const fallback = DEFAULTS[name];
            const raw = read(name);
            result[name] = fallback;
            if (raw === null || raw === undefined || raw === "") return;
            if (typeof fallback === "number") {
                const number = Number(raw);
                if (Number.isFinite(number)) result[name] = number;
            } else if (typeof fallback === "boolean") {
                result[name] = String(raw) === "true";
            } else if (Array.isArray(fallback)) {
                try {
                    const list = Array.isArray(raw) ? raw : JSON.parse(raw);
                    if (Array.isArray(list) && list.length > 0) result[name] = list;
                } catch (_) {}
            } else {
                result[name] = String(raw);
            }
        });
        return result;
    }

    const now = () => Date.now() + clockOffset;
    const text = (name) => settings[name].trim() || TEXTS[name];

    function applyStyles() {
        const px = (value) => `${value}px`;
        const values = {
            "--align": ALIGNMENTS[settings.align] || ALIGNMENTS.top,
            "--font": settings.fontFamily,
            "--title-size": px(settings.titleSize),
            "--text-size": px(settings.textSize),
            "--weight": settings.fontWeight,
            "--text": settings.textColor,
            "--muted": settings.mutedColor,
            "--accent": settings.accentColor,
            "--winner": settings.winnerColor,
            "--card": settings.cardColor,
            "--track": settings.trackColor,
            "--border-color": settings.borderColor,
            "--border-width": px(settings.borderWidth),
            "--radius": px(settings.borderRadius),
            "--padding": px(settings.padding),
            "--gap": px(settings.gap),
            "--bar-height": px(settings.barHeight),
            "--text-shadow": settings.textShadow,
            "--card-shadow": settings.cardShadow,
            "--bar-ms": `${settings.barAnimationMs}ms`,
            "--bar-ease": EASINGS[settings.barAnimation] || EASINGS.smooth
        };
        Object.keys(values).forEach((name) => root.style.setProperty(name, String(values[name])));
        ["fade", "slide", "pop", "none"].forEach((name) => root.classList.toggle(`entrance-${name}`, settings.entrance === name));
        show(titleEl, settings.showTitle);
        show(countdownEl, settings.showCountdown);
        show(timeTrack, settings.showTimeBar);
        show(totalEl, settings.showTotal);
    }

    function show(element, visible) {
        element.style.display = visible ? "" : "none";
    }

    function element(className, parent) {
        const created = document.createElement("div");
        created.className = className;
        parent.appendChild(created);
        return created;
    }

    function colorOf(option, index) {
        if (!isPoll && settings.useTwitchColors && TWITCH_COLORS[option.color]) return TWITCH_COLORS[option.color];
        return settings.barColors[index % settings.barColors.length];
    }

    function build() {
        const isDuel = settings.duel && vote.options.length === 2;
        optionsEl.textContent = "";
        root.classList.remove("animate", "result", "celebrate");
        root.classList.toggle("duel", isDuel);
        titleEl.textContent = vote.title;
        duelFill = null;
        rows = isDuel ? buildDuel() : vote.options.map(buildRow);

        rows.forEach((row, index) => {
            row.name.textContent = vote.options[index].title;
            row.shown = { count: 0, share: 0, users: 0, ratio: 0 };
            show(row.users, !isPoll && settings.showUsers);
            show(row.ratio, !isPoll && settings.showRatio);
            show(row.count, settings.showCounts);
            show(row.percent, settings.showPercent);
        });

        timeBarFor = null;
        builtFor = vote.id;
    }

    function buildRow(option, index) {
        const el = element("option", optionsEl);
        const names = element("names", el);
        const name = element("name", names);
        const stats = element("stats", names);
        const row = {
            parts: [el],
            name,
            users: element("users", stats),
            ratio: element("ratio", stats),
            count: element("count", stats),
            percent: element("percent", stats),
            fill: element("fill", element("track", el))
        };
        row.fill.style.setProperty("--color", colorOf(option, index));
        return row;
    }

    // Two options share one bar and push against each other, with the names above and the numbers below.
    function buildDuel() {
        const names = element("duel-row", optionsEl);
        const track = element("track", optionsEl);
        const numbers = element("duel-row", optionsEl);
        duelFill = element("fill", track);
        duelFill.style.setProperty("--color", colorOf(vote.options[0], 0));
        track.style.setProperty("--opponent", colorOf(vote.options[1], 1));

        return vote.options.map((option, index) => {
            const name = element("option side-name", names);
            const side = element("option side", numbers);
            const percent = element("percent", side);
            const details = element("details", side);
            const count = element("count", details);
            const extra = element("extra", details);
            name.style.setProperty("--color", colorOf(option, index));
            return { parts: [name, side], name, percent, count, users: element("users", extra), ratio: element("ratio", extra), fill: null };
        });
    }

    function totalOf(options) {
        return options.reduce((sum, option) => sum + option.count, 0);
    }

    function targets() {
        const total = totalOf(vote.options);
        return vote.options.map((option) => ({
            count: option.count,
            share: total > 0 ? option.count / total : 0,
            users: option.users || 0,
            ratio: option.count > 0 ? total / option.count : 0
        }));
    }

    function formatCount(value) {
        const rounded = Math.round(value);
        if (rounded >= 999950) return `${trimmed(rounded / 1000000)}M`;
        if (rounded >= 10000) return `${trimmed(rounded / 1000)}K`;
        return withCommas(rounded);
    }

    function withCommas(value) {
        return String(Math.round(value)).replace(/\B(?=(\d{3})+$)/g, ",");
    }

    function countWithUnit(value) {
        return `${formatCount(value)} ${isPoll ? (Math.round(value) === 1 ? "vote" : "votes") : "points"}`;
    }

    function trimmed(value) {
        return value.toFixed(1).replace(/\.0$/, "");
    }

    function writeNumbers() {
        rows.forEach((row) => {
            const shown = row.shown;
            row.count.textContent = duelFill ? countWithUnit(shown.count) : formatCount(shown.count);
            row.percent.textContent = `${duelFill ? (shown.share * 100).toFixed(1) : Math.round(shown.share * 100)}%`;
            row.users.textContent = formatCount(shown.users);
            row.ratio.textContent = shown.ratio > 0 ? `1:${shown.ratio.toFixed(2)}` : "-";
        });
        totalEl.textContent = countWithUnit(shownTotal);
    }

    function setBars(goals) {
        const total = totalOf(vote.options);
        rows.forEach((row, index) => { if (row.fill) row.fill.style.transform = `scaleX(${goals[index].share})`; });
        if (duelFill) duelFill.style.transform = `scaleX(${total > 0 ? goals[0].share : 0.5})`;
    }

    // The bars move by CSS transition and the numbers follow with the same length. Both continue from what is on screen.
    function update(animate) {
        const goals = targets();
        const goalTotal = totalOf(vote.options);
        const duration = animate ? settings.barAnimationMs : 0;
        if (frame !== null) cancelAnimationFrame(frame);
        frame = null;

        if (animate) void card.offsetWidth;
        root.classList.toggle("animate", animate);
        setBars(goals);

        if (duration <= 0) {
            rows.forEach((row, index) => { row.shown = goals[index]; });
            shownTotal = goalTotal;
            writeNumbers();
            return;
        }

        const from = rows.map((row) => row.shown);
        const fromTotal = shownTotal;
        const startedAt = performance.now();
        const mix = (a, b, eased) => a + (b - a) * eased;
        const step = () => {
            const progress = Math.min(1, (performance.now() - startedAt) / duration);
            const eased = 1 - Math.pow(1 - progress, 3);
            rows.forEach((row, index) => {
                const a = from[index];
                const b = goals[index];
                row.shown = {
                    count: mix(a.count, b.count, eased),
                    share: mix(a.share, b.share, eased),
                    users: mix(a.users, b.users, eased),
                    ratio: a.ratio > 0 && b.ratio > 0 ? mix(a.ratio, b.ratio, eased) : b.ratio
                };
            });
            shownTotal = mix(fromTotal, goalTotal, eased);
            writeNumbers();
            frame = progress < 1 ? requestAnimationFrame(step) : null;
        };
        frame = requestAnimationFrame(step);
    }

    function isCancelled() {
        return vote.state === "ended" && vote.status === "canceled";
    }

    function labelText() {
        if (vote.state === "active") return text("votingText");
        if (vote.state === "locked") return text("lockedText");
        if (isCancelled()) return text("cancelledText");
        if (vote.status === "terminated") return text("endedEarlyText");
        return text(vote.winnerIds.length > 1 ? "tieText" : "resultText");
    }

    function renderState(animate) {
        const top = Math.max(0, ...vote.options.map((option) => option.count));
        const isActive = vote.state === "active";
        rows.forEach((row, index) => {
            const option = vote.options[index];
            row.parts.forEach((part) => {
                part.classList.toggle("leading", vote.state !== "ended" && top > 0 && option.count === top);
                part.classList.toggle("winner", vote.winnerIds.includes(option.id));
            });
        });
        labelEl.textContent = labelText();
        countdownEl.classList.toggle("faded", !isActive);
        timeTrack.classList.toggle("faded", !isActive);
        root.classList.toggle("cancelled", isCancelled());

        clearTimeout(resultTimer);
        const hasResult = vote.state === "ended" && vote.winnerIds.length > 0;
        if (!hasResult) {
            root.classList.remove("result", "celebrate");
        } else if (!root.classList.contains("result")) {
            const reveal = () => {
                root.classList.add("result");
                root.classList.toggle("celebrate", settings.celebrate);
            };
            if (animate) resultTimer = setTimeout(reveal, settings.barAnimationMs);
            else reveal();
        }
    }

    function renderTimeBar() {
        const key = `${vote.id}|${vote.closesAtUtc}`;
        if (vote.state !== "active" || !vote.closesAtUtc || timeBarFor === key) return;
        timeBarFor = key;
        const closes = Date.parse(vote.closesAtUtc);
        const length = Math.max(1, closes - Date.parse(vote.startedAtUtc));
        const left = Math.max(0, closes - now());
        timeFill.style.transition = "none";
        timeFill.style.transform = `scaleX(${Math.min(1, left / length)})`;
        if (isPreview) return;
        void timeFill.offsetWidth;
        timeFill.style.transition = `transform ${left}ms linear`;
        timeFill.style.transform = "scaleX(0)";
    }

    function renderCountdown() {
        if (vote.state !== "active" || !vote.closesAtUtc) return;
        const left = Math.max(0, Math.ceil((Date.parse(vote.closesAtUtc) - now()) / 1000));
        countdownEl.textContent = `${Math.floor(left / 60)}:${String(left % 60).padStart(2, "0")}`;
    }

    function shouldShow() {
        if (!vote) return false;
        if (isPreview) return true;
        if (vote.state === "ended") return now() < Date.parse(vote.endedAtUtc) + settings.resultSeconds * 1000;
        if (vote.state === "locked" && settings.lockedHideSeconds > 0) {
            return now() < Date.parse(vote.closesAtUtc) + settings.lockedHideSeconds * 1000;
        }
        return true;
    }

    // Shrinks the card when everything together is taller than the widget.
    function fit() {
        card.style.transform = "none";
        card.style.width = "100%";
        const scale = Math.min(1, root.clientHeight / Math.max(1, card.offsetHeight));
        if (!(scale < 1)) return;
        card.style.width = `${100 / scale}%`;
        card.style.transformOrigin = `left ${settings.align}`;
        card.style.transform = `scale(${scale})`;
    }

    function tick() {
        const visible = shouldShow();
        root.classList.toggle("shown", visible);
        if (visible) renderCountdown();
        if (!visible && tickTimer !== null) {
            clearInterval(tickTimer);
            tickTimer = null;
        } else if (visible && tickTimer === null && !isPreview) {
            tickTimer = setInterval(tick, 250);
        }
    }

    function render() {
        if (!vote) {
            tick();
            return;
        }

        const isNew = builtFor !== vote.id;
        const animate = !isNew && shouldShow() && root.classList.contains("shown");
        if (isNew) build();
        update(animate);
        renderState(animate);
        renderTimeBar();
        fit();
        tick();
    }

    function receive(snapshot) {
        if (!snapshot || snapshot.type !== "vote_state" || snapshot.kind !== kind) return;
        const serverTime = Date.parse(snapshot.serverNowUtc);
        // A slow first request must not replace a newer live update.
        if (serverTime < lastServerTime) return;
        lastServerTime = serverTime;
        clockOffset = serverTime - Date.now();
        vote = snapshot.vote;
        render();
    }

    async function load() {
        try {
            const url = `/api/overlay/vote-state?kind=${kind}&key=${encodeURIComponent(params.get("key") || "")}`;
            const response = await fetch(url, { cache: "no-store" });
            if (response.ok) receive(await response.json());
        } catch (error) {
            console.error(`Failed loading the ${kind}`, error);
        }
    }

    function startLive() {
        const ws = createWsSocket(isPoll ? "Poll" : "Prediction", [WS_TOPICS.votes]);
        ws.addEventListener("open", load);
        ws.addEventListener("message", (message) => {
            if (message.data === "ping") {
                ws.send("pong");
                return;
            }
            try {
                receive(JSON.parse(message.data));
            } catch (_) {}
        });
        load();
    }

    function startPreview() {
        const SAMPLES = isPoll ? [[42, 31, 17, 12, 9], [44, 52, 21, 13, 11]] : [[18400, 12500], [21000, 34800]];
        const titles = isPoll
            ? ["Ice fishing", "Sledding", "Snowball fight", "Build an igloo", "Nap time"]
            : ["Yes", "No", "First try", "Second try", "Third try", "Fourth try", "Fifth try", "Sixth try", "Seventh try", "Never"];
        let optionCount = isPoll ? 3 : 2;
        let sample = "active";
        let round = 0;

        function renderSample() {
            const at = (seconds) => new Date(Date.now() + seconds * 1000).toISOString();
            const base = SAMPLES[round % SAMPLES.length];
            const counts = titles.slice(0, optionCount).map((_, index) => base[index] ?? Math.round(base[0] / (index + 1)));
            const ended = sample === "ended" || sample === "cancelled";
            vote = {
                id: "preview",
                title: isPoll ? "What should the penguins do next?" : "Will we beat this level?",
                state: ended ? "ended" : sample,
                status: sample === "cancelled" ? (isPoll ? "terminated" : "canceled") : ended ? "completed" : "",
                startedAtUtc: at(-45),
                closesAtUtc: at(75),
                endedAtUtc: at(0),
                winnerIds: ended && (isPoll || sample === "ended") ? [String(counts.indexOf(Math.max(...counts)))] : [],
                options: counts.map((count, index) => ({
                    id: String(index), title: titles[index], color: optionCount === 2 && index === 1 ? "pink" : "blue", count, users: Math.round(count / 450)
                }))
            };
            render();
        }

        window.addEventListener("message", (event) => {
            if (event.origin !== window.location.origin || event.source !== window.parent) return;
            const data = event.data;
            if (!data || data.type !== "vote_preview") return;
            const received = data.settings || {};
            settings = readSettings((name) => received[name]);
            sample = ["active", "locked", "ended", "cancelled"].includes(data.sample) ? data.sample : "active";
            optionCount = Math.min(titles.length, Math.max(2, Number(data.options) || optionCount));
            builtFor = null;
            applyStyles();
            renderSample();
        });

        renderSample();
        setInterval(() => {
            if (sample !== "active") return;
            round++;
            renderSample();
        }, 2500);
        if (window.parent !== window) window.parent.postMessage({ type: "vote_preview_ready" }, window.location.origin);
    }

    applyStyles();
    window.addEventListener("resize", () => { if (vote) fit(); });
    if (isPreview) startPreview();
    else startLive();
})();
