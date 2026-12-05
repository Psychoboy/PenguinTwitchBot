// Packs variable-height tiles into a grid while keeping left-to-right order: each tile spans as many
// small rows as its content needs, so the next tile slides into the first free cell.
const ROW_UNIT = 8;
const GAP = 16;
const OSCILLATION_WINDOW_MS = 400;
const states = new WeakMap();
const itemHistory = new WeakMap();

function place(item) {
    if (!item || !item.isConnected) return;
    const content = item.firstElementChild;
    if (!content) return;

    // Round sub-pixel heights (e.g. 125%/150% DPI scaling) so tiny fractions do not jump rows.
    const height = Math.round(content.getBoundingClientRect().height);
    let nextSpan = Math.max(1, Math.ceil((height + GAP) / ROW_UNIT));

    const now = performance.now();
    const history = itemHistory.get(item);
    if (history) {
        if (nextSpan === history.span) return;

        // Break ResizeObserver + scrollbar/breakpoint ping-pong loops (A -> B -> A) by settling on the larger span.
        if (nextSpan === history.prevSpan && (now - history.lastChangeAt) < OSCILLATION_WINDOW_MS) {
            nextSpan = Math.max(history.span, nextSpan);
            if (nextSpan === history.span) return;
        }

        history.prevSpan = history.span;
        history.span = nextSpan;
        history.lastChangeAt = now;
    } else {
        itemHistory.set(item, { span: nextSpan, prevSpan: 0, lastChangeAt: now });
    }

    item.style.gridRowEnd = 'span ' + nextSpan;
}

export function init(container) {
    if (!container || states.has(container)) return;

    const observed = new Set();
    const pendingItems = new Set();
    let rafId = 0;

    const flush = () => {
        rafId = 0;
        if (pendingItems.size === 0) return;
        const batch = Array.from(pendingItems);
        pendingItems.clear();
        for (const item of batch) place(item);
    };

    const schedule = (item) => {
        if (!item) return;
        pendingItems.add(item);
        if (!rafId) {
            rafId = requestAnimationFrame(flush);
        }
    };

    const resizeObserver = new ResizeObserver(entries => {
        for (const entry of entries) schedule(entry.target.parentElement);
    });

    const sync = () => {
        container.querySelectorAll(':scope > .homepage-masonry-item').forEach(item => {
            const content = item.firstElementChild;
            if (content && !observed.has(content)) {
                observed.add(content);
                resizeObserver.observe(content);
            }
            place(item);
        });
    };

    const mutationObserver = new MutationObserver(sync);
    mutationObserver.observe(container, { childList: true });

    container.classList.add('is-masonry');
    sync();
    states.set(container, {
        resizeObserver,
        mutationObserver,
        cancelRaf: () => {
            if (rafId) {
                cancelAnimationFrame(rafId);
                rafId = 0;
            }
            pendingItems.clear();
        }
    });
}

export function dispose(container) {
    const state = states.get(container);
    if (!state) return;
    state.cancelRaf();
    state.resizeObserver.disconnect();
    state.mutationObserver.disconnect();
    container.classList.remove('is-masonry');
    container.querySelectorAll(':scope > .homepage-masonry-item').forEach(item => {
        item.style.gridRowEnd = '';
        itemHistory.delete(item);
    });
    states.delete(container);
}
