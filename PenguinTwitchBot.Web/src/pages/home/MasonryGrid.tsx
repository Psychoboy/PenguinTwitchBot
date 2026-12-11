import { useLayoutEffect, useRef, type ReactNode } from 'react';

const ROW_UNIT = 8;
const GAP = 16;
const OSCILLATION_WINDOW_MS = 400;

interface SpanHistory {
  span: number;
  prevSpan: number;
  changedAt: number;
}

export interface MasonryItem {
  key: string;
  node: ReactNode;
}

// Packs variable-height tiles left to right: each tile spans as many small grid rows as its content needs.
export function MasonryGrid({ items }: { items: MasonryItem[] }) {
  const containerRef = useRef<HTMLDivElement>(null);

  useLayoutEffect(() => {
    const container = containerRef.current;
    if (!container || typeof ResizeObserver === 'undefined') return;

    const history = new WeakMap<HTMLElement, SpanHistory>();
    const place = (item: HTMLElement) => {
      const content = item.firstElementChild;
      if (!item.isConnected || !content) return;

      const height = Math.round(content.getBoundingClientRect().height);
      let span = Math.max(1, Math.ceil((height + GAP) / ROW_UNIT));
      const now = performance.now();
      const previous = history.get(item);
      if (previous) {
        if (span === previous.span) return;
        // Settle on the larger span when a resize ping-pongs between two values (scrollbar or breakpoint flicker).
        if (span === previous.prevSpan && now - previous.changedAt < OSCILLATION_WINDOW_MS) {
          span = Math.max(previous.span, span);
          if (span === previous.span) return;
        }
        history.set(item, { span, prevSpan: previous.span, changedAt: now });
      } else {
        history.set(item, { span, prevSpan: 0, changedAt: now });
      }
      item.style.gridRowEnd = `span ${span}`;
    };

    const resizeObserver = new ResizeObserver((entries) => {
      for (const entry of entries) {
        const item = entry.target.parentElement;
        if (item) place(item);
      }
    });

    const sync = () => {
      container.querySelectorAll<HTMLElement>(':scope > .ptb-masonry-item').forEach((item) => {
        const content = item.firstElementChild;
        if (content) resizeObserver.observe(content);
        place(item);
      });
    };

    const mutationObserver = new MutationObserver(sync);
    mutationObserver.observe(container, { childList: true });
    sync();
    container.classList.add('is-masonry');

    return () => {
      resizeObserver.disconnect();
      mutationObserver.disconnect();
      container.classList.remove('is-masonry');
    };
  }, []);

  return (
    <div ref={containerRef} className="ptb-masonry" data-testid="homepage-grid">
      {items.map((item) => (
        <div key={item.key} className="ptb-masonry-item">
          <div className="ptb-masonry-content">{item.node}</div>
        </div>
      ))}
    </div>
  );
}
