(function () {
    const card = document.getElementById("card");
    const titleEl = document.getElementById("title");
    const roundsEl = document.getElementById("rounds");
    const listEl = document.getElementById("list");
    const MEDALS = ["🥇", "🥈", "🥉"];
    let requestSeq = 0;

    function cell(className, text) {
        const el = document.createElement("span");
        el.className = className;
        el.textContent = text;
        return el;
    }

    function render(night) {
        card.style.display = night.active ? "flex" : "none";
        if (!night.active) return;
        titleEl.textContent = `🏆 ${night.name}`;
        roundsEl.textContent = `${night.rounds} ${night.rounds === 1 ? "round" : "rounds"}`;
        const rows = night.standings.map((x) => {
            const row = document.createElement("li");
            row.append(cell("place", MEDALS[x.place - 1] || `#${x.place}`), cell("player", x.name), cell("points", x.points.toLocaleString()));
            return row;
        });
        if (rows.length === 0) {
            const row = document.createElement("li");
            row.append(cell("empty", "Play a round to get on the board!"));
            rows.push(row);
        }
        listEl.replaceChildren(...rows);
    }

    async function load() {
        const seq = ++requestSeq;
        try {
            const response = await fetch("/api/overlay/game-night", { cache: "no-store" });
            if (!response.ok) return;
            const night = await response.json();
            if (seq === requestSeq) render(night);
        } catch (_) {}
    }

    const ws = createWsSocket("GameNight", [WS_TOPICS.overlay]);
    ws.addEventListener("open", load);
    ws.addEventListener("message", (msg) => {
        if (msg.data === "ping") {
            ws.send("pong");
            return;
        }
        try {
            if (JSON.parse(msg.data).type === "game_night_update") load();
        } catch (_) {}
    });

    load();
    setInterval(load, 60000);
})();
