import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { useEffect, useRef } from 'react';
import type { SongItemDto } from '../api/musicApi';
import { createInfiniteReconnectPolicy, INITIAL_RETRY_DELAYS_MS } from './reconnectPolicy';

export interface YtHubHandlers {
  onCurrentSong?: (song: SongItemDto | null) => void;
  onQueue?: (songs: SongItemDto[]) => void;
  onLastPlayed?: (songs: SongItemDto[]) => void;
  onCurrentPlaylistUpdated?: () => void;
  onReconnected?: () => void;
}

/**
 * Reusable SignalR hook for /ythub. Automatically connects with infinite backoff retry,
 * cleans up timers and socket on unmount, and keeps handler references fresh without reconnecting.
 */
export function useYtHub(handlers: YtHubHandlers) {
  const handlersRef = useRef(handlers);
  useEffect(() => {
    handlersRef.current = handlers;
  }, [handlers]);

  useEffect(() => {
    let active = true;
    let retryTimer: ReturnType<typeof setTimeout> | null = null;
    let retryAttempt = 0;

    const connection = new HubConnectionBuilder()
      .withUrl('/ythub')
      .withAutomaticReconnect(createInfiniteReconnectPolicy())
      .configureLogging(LogLevel.Warning)
      .build();

    const handleCurrentSong = (song: SongItemDto | null) => {
      if (active) handlersRef.current.onCurrentSong?.(song);
    };
    const handleQueue = (songs: SongItemDto[]) => {
      if (active) handlersRef.current.onQueue?.(songs);
    };
    const handleLastPlayed = (songs: SongItemDto[]) => {
      if (active) handlersRef.current.onLastPlayed?.(songs);
    };
    const handlePlaylist = () => {
      if (active) handlersRef.current.onCurrentPlaylistUpdated?.();
    };

    connection.on('CurrentSongUpdate', handleCurrentSong);
    connection.on('CurrentSongRequests', handleQueue);
    connection.on('LastPlayedSongs', handleLastPlayed);
    connection.on('UpdateCurrentPlaylist', handlePlaylist);
    connection.onreconnected(() => {
      if (active) handlersRef.current.onReconnected?.();
    });

    const startWithRetry = async () => {
      if (!active) return;
      try {
        await connection.start();
        if (!active) return;
        const hadRetried = retryAttempt > 0;
        retryAttempt = 0;
        if (hadRetried) {
          handlersRef.current.onReconnected?.();
        }
      } catch {
        if (!active) return;
        const delay = INITIAL_RETRY_DELAYS_MS[Math.min(retryAttempt, INITIAL_RETRY_DELAYS_MS.length - 1)];
        retryAttempt += 1;
        retryTimer = setTimeout(() => {
          retryTimer = null;
          void startWithRetry();
        }, delay);
      }
    };

    void startWithRetry();

    return () => {
      active = false;
      if (retryTimer !== null) {
        clearTimeout(retryTimer);
        retryTimer = null;
      }
      connection.off('CurrentSongUpdate', handleCurrentSong);
      connection.off('CurrentSongRequests', handleQueue);
      connection.off('LastPlayedSongs', handleLastPlayed);
      connection.off('UpdateCurrentPlaylist', handlePlaylist);
      void connection.stop();
    };
  }, []);
}
