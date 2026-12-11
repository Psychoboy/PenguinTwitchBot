import { Alert, Badge, Button, Card, Container, Group, NumberInput, SimpleGrid, Skeleton, Stack, Table, Text, Title } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, ListX, Network, RefreshCw, Save } from 'lucide-react';
import { useState } from 'react';
import { ApiError } from '../../../api/client';
import {
  clearWebSocketQueue,
  fetchWebSocketStatus,
  reconnectWebSocketClient,
  saveWebSocketSettings,
  type WebSocketClientDto,
  type WebSocketStatusDto,
} from '../../../api/operationsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { StatTile } from '../../../components/StatTile';
import { HelpButton } from '../../../components/help/HelpButton';

const QUERY_KEY = ['admin-websockets'];
const POLL_MS = 5000;
const numberFormat = new Intl.NumberFormat();

interface Draft {
  rev: number;
  global: number;
  perSocket: number;
}

type Confirm = { kind: 'apply' } | { kind: 'clear' } | { kind: 'reconnect'; client: WebSocketClientDto };

function clamp(value: number, max: number) {
  return Math.min(max, Math.max(1, Math.round(Number.isFinite(value) ? value : 1)));
}

function errorMessage(err: unknown) {
  return err instanceof Error ? err.message : 'Error';
}

export function WebSocketSettingsPage() {
  return (
    <AdminAccessGuard role="streamer">
      <WebSocketSettingsContent />
    </AdminAccessGuard>
  );
}

function WebSocketSettingsContent() {
  const queryClient = useQueryClient();
  const [draft, setDraft] = useState<Draft | null>(null);
  const [confirm, setConfirm] = useState<Confirm | null>(null);

  const query = useQuery({
    queryKey: QUERY_KEY,
    queryFn: ({ signal }) => fetchWebSocketStatus(signal),
    refetchInterval: POLL_MS,
  });
  const status = query.data;

  const values = draft ?? (status ? { rev: 0, global: status.globalQueueCapacity, perSocket: status.perSocketQueueCapacity } : null);
  const edit = (patch: Partial<Omit<Draft, 'rev'>>) =>
    setDraft((current) => {
      const base = current ?? values!;
      return { ...base, ...patch, rev: base.rev + 1 };
    });

  const applyMutation = useMutation({
    mutationFn: (vars: Draft) => saveWebSocketSettings(vars.global, vars.perSocket),
    onSuccess: (next, vars) => {
      setConfirm(null);
      queryClient.setQueryData<WebSocketStatusDto>(QUERY_KEY, next);
      setDraft((current) => (current && current.rev === vars.rev ? null : current));
      notifications.show({
        title: 'Settings Applied',
        message: 'Websocket settings applied and clients were disconnected for reconnect.',
        color: 'ptbSuccess',
      });
    },
    onError: (err) => {
      setConfirm(null);
      notifications.show({ title: 'Websocket operation failed', message: errorMessage(err), color: 'ptbError' });
    },
  });

  const clearMutation = useMutation({
    mutationFn: clearWebSocketQueue,
    onSuccess: () => {
      setConfirm(null);
      notifications.show({ title: 'Queue Cleared', message: 'Global websocket queue cleared.', color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: QUERY_KEY });
    },
    onError: (err) => notifications.show({ title: 'Websocket operation failed', message: errorMessage(err), color: 'ptbError' }),
  });

  const reconnectMutation = useMutation({
    mutationFn: (client: WebSocketClientDto) => reconnectWebSocketClient(client.id),
    onSuccess: () => {
      setConfirm(null);
      notifications.show({ title: 'Client Disconnected', message: 'Websocket client disconnected.', color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: QUERY_KEY });
    },
    onError: (err) => {
      if (err instanceof ApiError && err.status === 404) {
        setConfirm(null);
        notifications.show({ title: 'Already Disconnected', message: 'That websocket client is no longer connected.', color: 'ptbInfo' });
        void queryClient.invalidateQueries({ queryKey: QUERY_KEY });
        return;
      }
      notifications.show({ title: 'Websocket operation failed', message: errorMessage(err), color: 'ptbError' });
    },
  });

  const busy = applyMutation.isPending || clearMutation.isPending || reconnectMutation.isPending;
  const maxGlobal = status?.maxGlobalQueueCapacity ?? 100_000;
  const maxPerSocket = status?.maxPerSocketQueueCapacity ?? 10_000;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Stack gap={2}>
          <Group gap="xs">
            <Network size={26} color="var(--ptb-primary)" />
            <Title order={2}>Websocket Queue Management</Title>
            <HelpButton topic="websocket-settings" />
          </Group>
          <Text size="xs" c="dimmed">
            Monitor connected overlays and control the event queues used by websocket clients.
          </Text>
        </Stack>

        <Alert color="ptbWarning" variant="light" icon={<AlertTriangle size={16} />}>
          Changing queue capacities disconnects all websocket clients. Clients with automatic reconnect enabled should reconnect
          automatically, but events during the restart window may be dropped.
        </Alert>

        {query.isLoading ? (
          <Skeleton height={320} />
        ) : query.isError || !status || !values ? (
          <QueryErrorAlert title="Could not load websocket status" error={query.error} onRetry={() => void query.refetch()} />
        ) : (
          <>
            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="md">
                <Text fw={700}>Queue Capacities</Text>
                <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="md">
                  <NumberInput
                    label="Global queue capacity"
                    min={1}
                    max={maxGlobal}
                    allowDecimal={false}
                    allowNegative={false}
                    thousandSeparator=","
                    value={values.global}
                    onChange={(v) => typeof v === 'number' && edit({ global: v })}
                    onBlur={() => {
                      const c = clamp(values.global, maxGlobal);
                      if (c !== values.global) edit({ global: c });
                    }}
                  />
                  <NumberInput
                    label="Per-websocket queue capacity"
                    min={1}
                    max={maxPerSocket}
                    allowDecimal={false}
                    allowNegative={false}
                    thousandSeparator=","
                    value={values.perSocket}
                    onChange={(v) => typeof v === 'number' && edit({ perSocket: v })}
                    onBlur={() => {
                      const c = clamp(values.perSocket, maxPerSocket);
                      if (c !== values.perSocket) edit({ perSocket: c });
                    }}
                  />
                </SimpleGrid>
                <Group gap="sm">
                  <Button leftSection={<Save size={15} />} disabled={!draft || busy} onClick={() => setConfirm({ kind: 'apply' })}>
                    Apply and reconnect clients
                  </Button>
                  <Button variant="outline" color="ptbWarning" leftSection={<ListX size={15} />} disabled={busy} onClick={() => setConfirm({ kind: 'clear' })}>
                    Clear global queue
                  </Button>
                  {draft && (
                    <Button variant="subtle" color="gray" disabled={busy} onClick={() => setDraft(null)}>
                      Discard Changes
                    </Button>
                  )}
                </Group>
              </Stack>
            </Card>

            <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="md">
              <StatTile
                label="Global queue"
                value={`${numberFormat.format(status.globalQueueDepth)} / ${numberFormat.format(status.globalQueueCapacity)}`}
              />
              <StatTile label="Per-websocket capacity" value={numberFormat.format(status.perSocketQueueCapacity)} />
              <StatTile label="Connected clients" value={numberFormat.format(status.connections.length)} />
            </SimpleGrid>

            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Group justify="space-between">
                  <Text fw={700}>Current Status</Text>
                  <Button size="xs" variant="subtle" leftSection={<RefreshCw size={13} />} loading={query.isFetching} onClick={() => void query.refetch()}>
                    Refresh
                  </Button>
                </Group>
                {status.connections.length === 0 ? (
                  <Text size="sm" c="dimmed" ta="center" py="md">
                    No websocket clients are currently connected.
                  </Text>
                ) : (
                  <Table.ScrollContainer minWidth={900}>
                    <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                      <Table.Thead>
                        <Table.Tr>
                          <Table.Th>Display name</Table.Th>
                          <Table.Th>Connection</Table.Th>
                          <Table.Th>Topics</Table.Th>
                          <Table.Th>State</Table.Th>
                          <Table.Th>Sent</Table.Th>
                          <Table.Th>Dropped</Table.Th>
                          <Table.Th>Peak pending</Table.Th>
                          <Table.Th ta="right">Action</Table.Th>
                        </Table.Tr>
                      </Table.Thead>
                      <Table.Tbody>
                        {status.connections.map((c) => (
                          <Table.Tr key={c.id}>
                            <Table.Td><Text size="sm" fw={600}>{c.displayName}</Text></Table.Td>
                            <Table.Td><Text size="xs" c="dimmed" ff="monospace">{c.id}</Text></Table.Td>
                            <Table.Td><Text size="sm">{c.topics.length === 0 ? 'all' : c.topics.join(', ')}</Text></Table.Td>
                            <Table.Td>
                              <Badge size="sm" variant="light" color={c.state === 'Open' ? 'ptbSuccess' : 'gray'}>{c.state}</Badge>
                            </Table.Td>
                            <Table.Td>{numberFormat.format(c.sentMessages)}</Table.Td>
                            <Table.Td>
                              <Text size="sm" c={c.droppedMessages > 0 ? 'ptbWarning' : undefined}>{numberFormat.format(c.droppedMessages)}</Text>
                            </Table.Td>
                            <Table.Td>
                              {numberFormat.format(c.peakPendingMessages)} / {numberFormat.format(status.perSocketQueueCapacity)}
                            </Table.Td>
                            <Table.Td>
                              <Group justify="flex-end">
                                <Button
                                  size="xs"
                                  variant="outline"
                                  color="ptbWarning"
                                  disabled={busy}
                                  onClick={() => setConfirm({ kind: 'reconnect', client: c })}
                                  aria-label={`Reconnect ${c.displayName}`}
                                >
                                  Disconnect and reconnect
                                </Button>
                              </Group>
                            </Table.Td>
                          </Table.Tr>
                        ))}
                      </Table.Tbody>
                    </Table>
                  </Table.ScrollContainer>
                )}
              </Stack>
            </Card>
          </>
        )}
      </Stack>

      <ConfirmDialog
        opened={confirm?.kind === 'apply'}
        title="Reconnect websocket clients?"
        message="Changing these capacities will disconnect every websocket client. Clients with automatic reconnect enabled should reconnect, but events during the restart window may be dropped."
        confirmLabel="Apply and reconnect"
        confirmColor="ptbWarning"
        pending={applyMutation.isPending}
        onConfirm={() =>
          draft && applyMutation.mutate({ rev: draft.rev, global: clamp(draft.global, maxGlobal), perSocket: clamp(draft.perSocket, maxPerSocket) })
        }
        onClose={() => setConfirm(null)}
      />
      <ConfirmDialog
        opened={confirm?.kind === 'clear'}
        title="Clear global websocket queue?"
        message="Pending events waiting for broadcast will be discarded. Connected clients will not be disconnected."
        confirmLabel="Clear queue"
        confirmColor="ptbWarning"
        pending={clearMutation.isPending}
        onConfirm={() => clearMutation.mutate()}
        onClose={() => setConfirm(null)}
      />
      <ConfirmDialog
        opened={confirm?.kind === 'reconnect'}
        title="Reconnect websocket client?"
        message="This disconnects the selected client and clears its pending messages. Its automatic reconnect behavior will determine whether it reconnects."
        confirmLabel="Disconnect and reconnect"
        confirmColor="ptbWarning"
        pending={reconnectMutation.isPending}
        onConfirm={() => confirm?.kind === 'reconnect' && reconnectMutation.mutate(confirm.client)}
        onClose={() => setConfirm(null)}
      />
    </Container>
  );
}
