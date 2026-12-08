import { createContext, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { notifications } from '@mantine/notifications';

export type SignalRStatus = 'connecting' | 'connected' | 'reconnecting' | 'disconnected';

interface SignalRContextValue {
  status: SignalRStatus;
  streamOnlineOverride: boolean | null;
}

const SignalRContext = createContext<SignalRContextValue>({
  status: 'disconnected',
  streamOnlineOverride: null,
});

export function SignalRProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<SignalRStatus>('connecting');
  const [streamOnlineOverride, setStreamOnlineOverride] = useState<boolean | null>(null);
  const connectionRef = useRef<HubConnection | null>(null);

  useEffect(() => {
    let active = true;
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

    connection.on('StreamChanged', handleStreamChanged);
    connection.onreconnecting(() => active && setStatus('reconnecting'));
    connection.onreconnected(() => active && setStatus('connected'));
    connection.onclose(() => active && setStatus('disconnected'));

    connection
      .start()
      .then(() => {
        if (active && connection.state === HubConnectionState.Connected) {
          setStatus('connected');
        }
      })
      .catch(() => {
        if (active) setStatus('disconnected');
      });

    return () => {
      active = false;
      connection.off('StreamChanged', handleStreamChanged);
      void connection.stop();
    };
  }, []);

  const value = useMemo(
    () => ({ status, streamOnlineOverride }),
    [status, streamOnlineOverride]
  );

  return <SignalRContext.Provider value={value}>{children}</SignalRContext.Provider>;
}

export function useSignalR(): SignalRContextValue {
  return useContext(SignalRContext);
}
