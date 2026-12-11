import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { notifications } from '@mantine/notifications';
import { useQueryClient } from '@tanstack/react-query';
import { fetchAppBootstrap } from '../api/client';
import type { AppBootstrapDto } from '../api/types';
import { APP_BOOTSTRAP_STALE_TIME_MS } from '../hooks/useAppBootstrap';
import { createInfiniteReconnectPolicy, INITIAL_RETRY_DELAYS_MS } from './reconnectPolicy';

export type SignalRStatus = 'connecting' | 'connected' | 'reconnecting' | 'disconnected';

interface SignalRContextValue {
  status: SignalRStatus;
  streamOnlineOverride: boolean | null;
  twitchServiceStatusOverride: string | null;
  reportLocation: (path: string) => void;
  subscribe: (eventName: string, handler: (...args: unknown[]) => void) => () => void;
}

const SignalRContext = createContext<SignalRContextValue>({
  status: 'disconnected',
  streamOnlineOverride: null,
  twitchServiceStatusOverride: null,
  reportLocation: () => {},
  subscribe: () => () => {},
});

export function SignalRProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient();
  const [status, setStatus] = useState<SignalRStatus>('connecting');
  const [streamOnlineOverride, setStreamOnlineOverride] = useState<boolean | null>(null);
  const [twitchServiceStatusOverride, setTwitchServiceStatusOverride] = useState<string | null>(null);
  const connectionRef = useRef<HubConnection | null>(null);
  const customListenersRef = useRef<Map<string, Set<(...args: unknown[]) => void>>>(new Map());

  useEffect(() => {
    let active = true;
    let retryTimer: ReturnType<typeof setTimeout> | null = null;
    let retryAttempt = 0;
    let twitchStatusGen = 0;
    let lastBootstrapSyncAt = queryClient.getQueryData<AppBootstrapDto>(['app-bootstrap']) ? Date.now() : 0;

    const connection = new HubConnectionBuilder()
      .withUrl('/mainhub')
      .withAutomaticReconnect(createInfiniteReconnectPolicy())
      .configureLogging(LogLevel.Warning)
      .build();

    connectionRef.current = connection;

    const handleStreamChanged = (isOnline: boolean) => {
      if (!active) return;
      setStreamOnlineOverride(isOnline);
      notifications.show({
        title: isOnline ? 'Stream Online' : 'Stream Offline',
        message: isOnline ? 'Stream is now online.' : 'Stream is now offline.',
        color: isOnline ? 'ptbSuccess' : 'ptbError',
      });
    };

    const handleTwitchServiceStatusChanged = (nextStatus: string) => {
      if (!active) return;
      twitchStatusGen += 1;
      setTwitchServiceStatusOverride(nextStatus);
    };

    const handleSessionRevoked = () => {
      if (!active) return;
      window.location.assign('/session-ended');
    };

    const handleAnnouncementsChanged = () => {
      if (!active) return;
      void queryClient.invalidateQueries({ queryKey: ['announcements'] });
    };

    const handleLiveGamesChanged = () => {
      if (!active) return;
      void queryClient.invalidateQueries({ queryKey: ['live-games'] });
    };

    const handleGiveawayChanged = () => {
      if (!active) return;
      void queryClient.invalidateQueries({ queryKey: ['giveaway'] });
    };

    const handleFishCaught = () => {
      if (!active) return;
      void queryClient.invalidateQueries({ queryKey: ['fishing-leaderboard'] });
      void queryClient.invalidateQueries({ queryKey: ['fishing-fish-top'] });
      void queryClient.invalidateQueries({ queryKey: ['fishing-status'] });
    };

    const refreshBootstrapState = async () => {
      const previous = queryClient.getQueryData<AppBootstrapDto>(['app-bootstrap']);
      const statusGenAtStart = twitchStatusGen;
      try {
        const fresh = await queryClient.fetchQuery({
          queryKey: ['app-bootstrap'],
          queryFn: ({ signal }) => fetchAppBootstrap(signal),
          staleTime: 0,
        });
        if (!active) return;
        lastBootstrapSyncAt = Date.now();
        setStreamOnlineOverride(fresh.streamOnline);
        if (twitchStatusGen === statusGenAtStart) {
          setTwitchServiceStatusOverride(fresh.twitchServiceStatus);
        }
        if (fresh.sessionRevoked || (previous?.user.isAuthenticated && !fresh.user.isAuthenticated)) {
          window.location.assign('/session-ended');
        }
      } catch {
        // Ignore transient bootstrap refresh error; next event or query will reconcile
      }
    };

    const handleWindowFocus = () => {
      if (!active) return;
      const isConnected = connection.state === HubConnectionState.Connected;
      const hasBootstrap = Boolean(queryClient.getQueryData<AppBootstrapDto>(['app-bootstrap']));
      const isStale = lastBootstrapSyncAt === 0 || Date.now() - lastBootstrapSyncAt >= APP_BOOTSTRAP_STALE_TIME_MS;
      if (!isConnected || !hasBootstrap || isStale) {
        void refreshBootstrapState();
      }
    };

    connection.on('StreamChanged', handleStreamChanged);
    connection.on('TwitchServiceStatusChanged', handleTwitchServiceStatusChanged);
    connection.on('SessionRevoked', handleSessionRevoked);
    connection.on('AnnouncementsChanged', handleAnnouncementsChanged);
    connection.on('LiveGamesChanged', handleLiveGamesChanged);
    connection.on('GiveawayIsClosed', handleGiveawayChanged);
    connection.on('Prize', handleGiveawayChanged);
    connection.on('UpdateTickets', handleGiveawayChanged);
    connection.on('ReceiveFishCatch', handleFishCaught);

    for (const [eventName, handlers] of customListenersRef.current.entries()) {
      for (const handler of handlers) {
        connection.on(eventName, handler);
      }
    }
    connection.onreconnecting(() => active && setStatus('reconnecting'));
    connection.onreconnected(() => {
      if (!active) return;
      setStatus('connected');
      void refreshBootstrapState();
      void queryClient.invalidateQueries({ queryKey: ['homepage-counters'] });
    });
    connection.onclose(() => active && setStatus('disconnected'));

    window.addEventListener('focus', handleWindowFocus);

    const startWithRetry = async () => {
      if (!active) return;
      setStatus(retryAttempt === 0 ? 'connecting' : 'reconnecting');
      try {
        await connection.start();
        if (active && connection.state === HubConnectionState.Connected) {
          const wasRetrying = retryAttempt > 0;
          retryAttempt = 0;
          setStatus('connected');
          if (wasRetrying) {
            void refreshBootstrapState();
            void queryClient.invalidateQueries({ queryKey: ['homepage-counters'] });
          }
        }
      } catch {
        if (!active) return;
        setStatus('disconnected');
        const delay =
          INITIAL_RETRY_DELAYS_MS[Math.min(retryAttempt, INITIAL_RETRY_DELAYS_MS.length - 1)];
        retryAttempt += 1;
        retryTimer = setTimeout(() => {
          void startWithRetry();
        }, delay);
      }
    };

    void startWithRetry();

    return () => {
      active = false;
      if (retryTimer !== null) {
        clearTimeout(retryTimer);
      }
      window.removeEventListener('focus', handleWindowFocus);
      connection.off('StreamChanged', handleStreamChanged);
      connection.off('TwitchServiceStatusChanged', handleTwitchServiceStatusChanged);
      connection.off('SessionRevoked', handleSessionRevoked);
      connection.off('AnnouncementsChanged', handleAnnouncementsChanged);
      connection.off('LiveGamesChanged', handleLiveGamesChanged);
      connection.off('GiveawayIsClosed', handleGiveawayChanged);
      connection.off('Prize', handleGiveawayChanged);
      connection.off('UpdateTickets', handleGiveawayChanged);
      void connection.stop();
    };
  }, [queryClient]);

  const reportLocation = useCallback((path: string) => {
    const conn = connectionRef.current;
    if (conn && conn.state === HubConnectionState.Connected && path) {
      void conn.invoke('ReportLocation', path).catch(() => {
        // Ignore transient presence update errors
      });
    }
  }, []);

  const subscribe = useCallback((eventName: string, handler: (...args: unknown[]) => void) => {
    const map = customListenersRef.current;
    let set = map.get(eventName);
    if (!set) {
      set = new Set();
      map.set(eventName, set);
    }
    set.add(handler);
    connectionRef.current?.on(eventName, handler);
    return () => {
      set?.delete(handler);
      if (set && set.size === 0) {
        map.delete(eventName);
      }
      connectionRef.current?.off(eventName, handler);
    };
  }, []);

  const value = useMemo(
    () => ({ status, streamOnlineOverride, twitchServiceStatusOverride, reportLocation, subscribe }),
    [status, streamOnlineOverride, twitchServiceStatusOverride, reportLocation, subscribe]
  );

  return <SignalRContext.Provider value={value}>{children}</SignalRContext.Provider>;
}

export function useSignalR(): SignalRContextValue {
  return useContext(SignalRContext);
}

export function useHubEvent(eventName: string, handler: (...args: unknown[]) => void): void {
  const { subscribe } = useSignalR();
  const handlerRef = useRef(handler);
  useEffect(() => {
    handlerRef.current = handler;
  }, [handler]);
  useEffect(() => {
    return subscribe(eventName, (...args) => handlerRef.current(...args));
  }, [eventName, subscribe]);
}
