import { useCallback, useEffect, useRef } from 'react';
import { parseJsonSettings } from './OverlayWidgetTilePreview';
import { DEFAULT_VOTE_SETTINGS, sampleMoment, sampleOptionCount, type VoteKind, type VoteSample } from './voteWidgetSettings';

interface VoteWidgetPreviewProps {
  kind: VoteKind;
  customSettings?: string | null;
  sample: VoteSample;
  scale: number;
}

/** The real widget page with sample data, shrunk to the editor's zoom. */
export function VoteWidgetPreview({ kind, customSettings, sample, scale }: VoteWidgetPreviewProps) {
  const frameRef = useRef<HTMLIFrameElement | null>(null);

  const send = useCallback(() => {
    const settings = parseJsonSettings(customSettings, DEFAULT_VOTE_SETTINGS);
    frameRef.current?.contentWindow?.postMessage(
      { type: 'vote_preview', settings, sample: sampleMoment(kind, sample), options: sampleOptionCount(kind, sample) },
      window.location.origin
    );
  }, [kind, customSettings, sample]);

  useEffect(() => {
    const onMessage = (event: MessageEvent) => {
      if (event.origin !== window.location.origin || event.source !== frameRef.current?.contentWindow) return;
      if ((event.data as { type?: string } | null)?.type === 'vote_preview_ready') send();
    };
    window.addEventListener('message', onMessage);
    send();
    return () => window.removeEventListener('message', onMessage);
  }, [send]);

  return (
    <iframe
      ref={frameRef}
      title={`${kind} preview`}
      src={`/${kind}.html?preview=1`}
      tabIndex={-1}
      style={{
        position: 'absolute',
        top: 0,
        left: 0,
        width: `${100 / scale}%`,
        height: `${100 / scale}%`,
        transform: `scale(${scale})`,
        transformOrigin: 'top left',
        border: 0,
        pointerEvents: 'none',
        // A frame with a different color scheme than the page gets an opaque background.
        colorScheme: 'light',
      }}
    />
  );
}
