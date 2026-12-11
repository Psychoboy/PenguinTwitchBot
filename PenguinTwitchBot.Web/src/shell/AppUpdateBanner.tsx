import { Alert, Button, Group, Text } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { RefreshCw } from 'lucide-react';
import { useState } from 'react';
import { fetchAppBootstrap } from '../api/appApi';
import { APP_BOOTSTRAP_STALE_TIME_MS } from '../hooks/useAppBootstrap';

const UPDATE_CHECK_INTERVAL_MS = 10 * 60 * 1000;

function readLoadedBuildId(): string {
  return document.querySelector<HTMLMetaElement>('meta[name="ptb-build-id"]')?.content ?? '';
}

export function AppUpdateBanner() {
  const [loadedBuildId] = useState(readLoadedBuildId);
  const { data } = useQuery({
    queryKey: ['app-bootstrap'],
    queryFn: ({ signal }) => fetchAppBootstrap(signal),
    staleTime: APP_BOOTSTRAP_STALE_TIME_MS,
    refetchInterval: loadedBuildId ? UPDATE_CHECK_INTERVAL_MS : false,
  });

  const serverBuildId = data?.frontendBuildId ?? '';
  if (!loadedBuildId || !serverBuildId || serverBuildId === loadedBuildId) return null;

  return (
    <Alert color="ptbInfo" icon={<RefreshCw size={16} />} mb="sm" title="App updated">
      <Group justify="space-between" align="center" wrap="wrap" gap="sm">
        <Text size="sm">A newer version of the app is available. Reload to use it.</Text>
        <Button size="xs" leftSection={<RefreshCw size={14} />} onClick={() => window.location.reload()}>
          Reload
        </Button>
      </Group>
    </Alert>
  );
}
