import { Alert, Card, Container, Group, Skeleton, Stack, Title } from '@mantine/core';
import * as signalR from '@microsoft/signalr';
import { Lock, Music } from 'lucide-react';
import { useEffect } from 'react';
import { fetchMusicManagerState, requestNextSongForPlayer } from '../../../api/musicApi';
import { useAppBootstrap } from '../../../hooks/useAppBootstrap';
import { MusicQueueWorkspace } from './MusicQueueWorkspace';
import { HelpButton } from '../../../components/help/HelpButton';

declare global {
  interface Window {
    signalR?: typeof signalR;
    initializeYouTubePlayer?: () => void;
    checkPlayer?: () => boolean;
    checkAPIReady?: () => boolean;
    createPlayer?: () => void;
    playVideo?: (songId: string) => void;
    disposeYouTubePlayer?: () => void;
  }
}

function ensureYtPlayerScript(): Promise<void> {
  if (typeof window.initializeYouTubePlayer === 'function') {
    return Promise.resolve();
  }
  return new Promise((resolve, reject) => {
    const existing = document.querySelector<HTMLScriptElement>('script[src="/js/ytplayer.js"]');
    if (existing) {
      existing.addEventListener('load', () => resolve(), { once: true });
      existing.addEventListener('error', () => reject(new Error('Failed to load ytplayer.js')), { once: true });
      return;
    }
    const script = document.createElement('script');
    script.src = '/js/ytplayer.js';
    script.async = true;
    script.onload = () => resolve();
    script.onerror = () => reject(new Error('Failed to load ytplayer.js'));
    document.body.appendChild(script);
  });
}

export function MusicPlayerPage() {
  const { isStreamer, isLoading } = useAppBootstrap();

  useEffect(() => {
    if (!isStreamer) return;

    let cancelled = false;
    let pollTimer: ReturnType<typeof setInterval> | null = null;
    let playerCreated = false;

    const boot = async () => {
      try {
        // ytplayer.js expects the browser global `signalR` to connect to /ythub
        if (!window.signalR) {
          window.signalR = signalR;
        }
        await ensureYtPlayerScript();
        if (cancelled) return;
        window.initializeYouTubePlayer?.();

        pollTimer = setInterval(async () => {
          if (cancelled) return;
          const apiReady = window.checkAPIReady?.() ?? false;
          if (apiReady && !playerCreated && document.getElementById('player')) {
            window.createPlayer?.();
            playerCreated = true;
          }
          const ready = window.checkPlayer?.() ?? false;
          if (ready) {
            if (pollTimer !== null) {
              clearInterval(pollTimer);
              pollTimer = null;
            }
            try {
              const state = await fetchMusicManagerState();
              if (cancelled) return;
              if (state.currentSong?.songId) {
                window.playVideo?.(state.currentSong.songId);
              } else {
                const next = await requestNextSongForPlayer();
                if (!cancelled) {
                  window.playVideo?.(next.songId ?? '');
                }
              }
            } catch {
              // Ignore startup playback lookup error
            }
          }
        }, 500);
      } catch {
        // Ignore script load error
      }
    };

    void boot();

    return () => {
      cancelled = true;
      if (pollTimer !== null) {
        clearInterval(pollTimer);
      }
      try {
        window.disposeYouTubePlayer?.();
      } catch {
        // Ignore teardown error
      }
    };
  }, [isStreamer]);

  if (isLoading) {
    return (
      <Container fluid py="md">
        <Skeleton height={320} />
      </Container>
    );
  }

  if (!isStreamer) {
    return (
      <Container size="sm" py="xl">
        <Alert color="ptbWarning" icon={<Lock size={16} />} title="Streamer Access Only">
          Only the Streamer can open the YouTube Music Player.
        </Alert>
      </Container>
    );
  }

  return (
    <Container fluid py="md">
      <Stack gap="md">
        <Group gap="xs">
          <Music size={26} color="var(--ptb-primary)" />
          <Title order={2}>Music Player</Title>
          <HelpButton topic="music-player" />
        </Group>

        <MusicQueueWorkspace
          allowPlaylistManagement={false}
          playerSlot={
            <Card withBorder className="ptb-surface" padding="md" h={450}>
              <div id="player" style={{ height: 410, width: '100%' }} />
            </Card>
          }
        />
      </Stack>
    </Container>
  );
}
