import { ActionIcon, Alert, Badge, Card, Divider, Group, Paper, Skeleton, Stack, Text, Tooltip } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Hash, Minus, Plus, RotateCcw, Settings } from 'lucide-react';
import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import {
  adjustHomepageCounter,
  fetchHomepageCounters,
  homepageCountersKey,
  type CounterOperation,
  type HomepageCounterValueDto,
  type HomepageCountersDto,
} from '../../../api/homepageApi';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { useHubEvent } from '../../../realtime/SignalRProvider';

interface CounterUpdatedPayload {
  counterName?: string;
  amount?: number;
}

interface DeathCounterUpdatedPayload {
  game?: string;
  amount?: number;
}

const OPERATIONS: { op: CounterOperation; label: string; color: string; icon: ReactNode }[] = [
  { op: 'decrement', label: 'Decrement', color: 'ptbWarning', icon: <Minus size={16} /> },
  { op: 'increment', label: 'Increment', color: 'ptbSuccess', icon: <Plus size={16} /> },
  { op: 'reset', label: 'Reset', color: 'gray', icon: <RotateCcw size={16} /> },
];

export function CountersWidget({ widgetId, title, isStreamer }: { widgetId: string; title: string | null; isStreamer: boolean }) {
  const queryClient = useQueryClient();
  const key = homepageCountersKey(widgetId);

  const query = useQuery({
    queryKey: key,
    queryFn: ({ signal }) => fetchHomepageCounters(widgetId, signal),
  });

  const updateItems = (
    match: (item: HomepageCounterValueDto) => boolean,
    value: number,
    currentGame?: string
  ) =>
    queryClient.setQueryData<HomepageCountersDto>(key, (prev) =>
      prev
        ? {
            currentGame: currentGame ?? prev.currentGame,
            items: prev.items.map((item) => (match(item) ? { ...item, value } : item)),
          }
        : prev
    );

  useHubEvent('CounterUpdated', (payload) => {
    const counter = payload as CounterUpdatedPayload | undefined;
    if (!counter?.counterName || typeof counter.amount !== 'number') return;
    const name = counter.counterName.toLowerCase();
    updateItems((i) => i.counterType === 'generic' && i.counterName.toLowerCase() === name, counter.amount);
  });

  useHubEvent('DeathCounterUpdated', (payload) => {
    const death = payload as DeathCounterUpdatedPayload | undefined;
    if (!death || typeof death.amount !== 'number') return;
    updateItems((i) => i.counterType === 'death', death.amount, death.game ?? '');
  });

  const adjustMutation = useMutation({
    mutationFn: ({ item, op }: { item: HomepageCounterValueDto; op: CounterOperation }) =>
      adjustHomepageCounter(item.counterType, item.counterName, op),
    onSuccess: (res, { item }) =>
      updateItems(
        (i) => i.counterType === item.counterType && i.counterName === item.counterName,
        res.value,
        item.counterType === 'death' ? res.currentGame : undefined
      ),
    onError: (err) =>
      notifications.show({
        title: 'Counter not updated',
        message: err instanceof Error ? err.message : 'Unexpected error',
        color: 'ptbWarning',
      }),
  });

  const data = query.data;

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group justify="space-between" wrap="nowrap">
          <Group gap="xs">
            <Hash size={20} color="var(--ptb-primary)" />
            <Text fw={600} size="lg">
              {title?.trim() || 'Counters'}
            </Text>
          </Group>
          {isStreamer && (
            <Tooltip label="Manage Counters">
              <ActionIcon component={Link} to="/actions/counters" variant="subtle" aria-label="Manage Counters">
                <Settings size={16} />
              </ActionIcon>
            </Tooltip>
          )}
        </Group>
        <Divider color="var(--ptb-divider)" />
        {query.isError && !query.data ? (
          <QueryErrorAlert title="Could not load counters" error={query.error} onRetry={() => void query.refetch()} />
        ) : query.isLoading || !data ? (
          <Skeleton height={90} />
        ) : data.items.length === 0 ? (
          <Alert color="ptbInfo">No counters configured for this widget. Edit the homepage layout to select counters.</Alert>
        ) : (
          <Stack gap="xs">
            {data.items.map((item) => (
              <Paper key={`${item.counterType}-${item.counterName}`} withBorder px="sm" py="xs">
                <Group justify="space-between" wrap="nowrap">
                  <Stack gap={0}>
                    <Text fw={600} size="sm">
                      {item.label}
                    </Text>
                    {item.counterType === 'death' && data.currentGame && (
                      <Text size="xs" c="dimmed">
                        {data.currentGame}
                      </Text>
                    )}
                  </Stack>
                  <Group gap="xs" wrap="nowrap">
                    {isStreamer && (
                      <Tooltip label="Decrement">
                        <ActionIcon
                          variant="subtle"
                          color="ptbWarning"
                          aria-label={`Decrement ${item.label}`}
                          disabled={adjustMutation.isPending}
                          onClick={() => adjustMutation.mutate({ item, op: 'decrement' })}
                        >
                          {OPERATIONS[0].icon}
                        </ActionIcon>
                      </Tooltip>
                    )}
                    <Badge size="lg" miw={48} variant="filled" color="ptbPrimary">
                      {item.value}
                    </Badge>
                    {isStreamer &&
                      OPERATIONS.slice(1).map(({ op, label, color, icon }) => (
                        <Tooltip key={op} label={label}>
                          <ActionIcon
                            variant="subtle"
                            color={color}
                            aria-label={`${label} ${item.label}`}
                            disabled={adjustMutation.isPending}
                            onClick={() => adjustMutation.mutate({ item, op })}
                          >
                            {icon}
                          </ActionIcon>
                        </Tooltip>
                      ))}
                  </Group>
                </Group>
              </Paper>
            ))}
          </Stack>
        )}
      </Stack>
    </Card>
  );
}
