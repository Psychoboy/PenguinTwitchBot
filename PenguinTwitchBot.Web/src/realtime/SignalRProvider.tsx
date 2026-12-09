import { createContext, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { notifications } from '@mantine/notifications';
import { useQueryClient } from '@tanstack/react-query';
import { fetchAppBootstrap } from '../api/client';

export type SignalRStatus = 'connecting' | 'connected' | 'reconnecting' | 'disconnected';

interface SignalRContextValue {
  status: SignalRStatus;
  streamOnlineOverride: boolean | null;
}

const SignalRContext = createContext<SignalRContextValue>({
  status: 'disconnected',
  streamOnlineOverride: null,
});

const INITIAL_RETRY_DELAYS_MS = [2000, 4000, 8000, 15000, 30000];

export function SignalRProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient();
  const [status, setStatus] = useState<SignalRStatus>('connecting');
  const [streamOnlineOverride, setStreamOnlineOverride] = useState<boolean | null>(null);
  const connectionRef = useRef<HubConnection | null>(null);

  useEffect(() => {
    let active = true;
    let retryTimer: ReturnType<typeof setTimeout> | null = null;
    let retryAttempt = 0;

    const connection = new HubConnectionBuilder()
      .withUrl('/mainhub')
      .withAutomaticReconnect()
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

    const refreshBootstrapState = async () => {
      try {
        const fresh = await queryClient.fetchQuery({
          queryKey: ['app-bootstrap'],
          queryFn: ({ signal }) => fetchAppBootstrap(signal),
          staleTime: 0,
        });
        if (active) {
          setStreamOnlineOverride(fresh.streamOnline);
        }
      } catch {
        // Ignore transient bootstrap refresh error; next event or query will reconcile
      }
    };

    connection.on('StreamChanged', handleStreamChanged);
    connection.onreconnecting(() => active && setStatus('reconnecting'));
    connection.onreconnected(() => {
      if (!active) return;
      setStatus('connected');
      void refreshBootstrapState();
    });
    connection.onclose(() => active && setStatus('disconnected'));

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
      connection.off('StreamChanged', handleStreamChanged);
      void connection.stop();
    };
  }, [queryClient]);

  const value = useMemo(
    () => ({ status, streamOnlineOverride }),
    [status, streamOnlineOverride]
  );

  return <SignalRContext.Provider value={value}>{children}</SignalRContext.Provider>;
}

export function useSignalR(): SignalRContextValue {
  return useContext(SignalRContext);
}
