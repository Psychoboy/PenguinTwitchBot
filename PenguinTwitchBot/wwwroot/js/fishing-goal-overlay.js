(function () {
    const card = document.getElementById("card");
    const nameEl = document.getElementById("name");
    const countEl = document.getElementById("count");
    const fillEl = document.getElementById("fill");
    const CELEBRATION_MS = 4000;
    let latest = null;
    let celebrationTimer = null;

    function render(status, full = false) {
        card.style.display = status.enabled ? "flex" : "none";
        if (!status.enabled) return;
        const reached = full || status.reached;
        const shown = full ? status.target : status.current;
        nameEl.textContent = reached ? `🎉 ${status.name}` : `🎣 ${status.name}`;
        countEl.textContent = full ? "REACHED!" : `${shown.toLocaleString()} / ${status.target.toLocaleString()}`;
        fillEl.style.width = `${Math.min(100, (shown / Math.max(1, status.target)) * 100)}%`;
        card.classList.toggle("reached", reached);
    }

    function update(status, justReached) {
        latest = status;
        if (justReached && status.enabled) {
            // A repeating goal is already back at 0, so the full bar is held for a moment.
            render(status, true);
            card.classList.remove("celebrate");
            void card.offsetWidth;
            card.classList.add("celebrate");
            clearTimeout(celebrationTimer);
            celebrationTimer = setTimeout(() => {
                celebrationTimer = null;
                card.classList.remove("celebrate");
                render(latest);
            }, CELEBRATION_MS);
        } else if (!celebrationTimer) {
            render(status);
        }
    }

    async function load() {
        try {
            const response = await fetch("/api/overlay/fishing-goal", { cache: "no-store" });
            if (response.ok) update(await response.json(), false);
        } catch (_) {}
    }

    const ws = createWsSocket("FishingGoal", [WS_TOPICS.fishing]);
    ws.addEventListener("open", load);
    ws.addEventListener("message", (msg) => {
        if (msg.data === "ping") {
            ws.send("pong");
            return;
        }
        try {
            const data = JSON.parse(msg.data);
            if (data.channelGoal) update(data.channelGoal, data.justReached === true);
        } catch (_) {}
    });

    load();
    setInterval(load, 60000);
})();
