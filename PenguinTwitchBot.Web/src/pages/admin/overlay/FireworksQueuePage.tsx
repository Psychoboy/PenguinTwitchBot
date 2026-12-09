import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Group,
  NumberInput,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Text,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, ExternalLink, RefreshCw, Sparkles, Trash2 } from 'lucide-react';
import { useState } from 'react';
import {
  cancelFireworksJob,
  clearAllFireworksPending,
  clearWidgetFireworksPending,
  fetchFireworksQueueState,
  updateFireworksGlobalCap,
} from '../../../api/liveToolsApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';

export function FireworksQueuePage() {
  return (
    <AdminAccessGuard>
      <FireworksQueueContent />
    </AdminAccessGuard>
  );
}

function FireworksQueueContent() {
  const queryClient = useQueryClient();
  const [capDraft, setCapDraft] = useState<number | null>(null);

  const query = useQuery({
    queryKey: ['fireworks-queue'],
    queryFn: ({ signal }) => fetchFireworksQueueState(signal),
    refetchInterval: 2000,
  });

  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['fireworks-queue'] });

  const capMutation = useMutation({
    mutationFn: (cap: number) => updateFireworksGlobalCap(cap),
    onSuccess: (res) => {
      setCapDraft(null);
      notifications.show({
        title: 'Global Cap Saved',
        message: `Global Fireworks queue cap set to ${res.globalMaxQueuedBursts}.`,
        color: 'ptbSuccess',
      });
      invalidate();
    },
    onError: (err) => {
      notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
    },
  });

  const clearAllMutation = useMutation({
    mutationFn: clearAllFireworksPending,
    onSuccess: () => {
      notifications.show({ title: 'Cleared', message: 'Clear request sent to connected Fireworks widgets.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => {
      notifications.show({ title: 'Clear Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
    },
  });

  const clearWidgetMutation = useMutation({
    mutationFn: (widgetId: string) => clearWidgetFireworksPending(widgetId),
    onSuccess: () => {
      notifications.show({ title: 'Cleared', message: 'Clear request sent to the selected Fireworks widget.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => {
      notifications.show({ title: 'Clear Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
    },
  });

  const cancelJobMutation = useMutation({
    mutationFn: ({ widgetId, jobId }: { widgetId: string; jobId: string }) => cancelFireworksJob(widgetId, jobId),
    onSuccess: () => {
      notifications.show({ title: 'Cancelled', message: 'Cancellation request sent for the queued show.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => {
      notifications.show({ title: 'Cancel Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
    },
  });

  if (query.isLoading) {
    return (
      <Container size="lg" py="md">
        <Skeleton height={280} />
      </Container>
    );
  }

  if (query.isError || !query.data) {
    return (
      <Container size="lg" py="md">
        <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load Fireworks Queue">
          {query.error instanceof Error ? query.error.message : 'Unexpected error'}
        </Alert>
      </Container>
    );
  }

  const data = query.data;
  const queues = data.queues;
  const totalPending = queues.reduce((sum, q) => sum + q.pendingBursts, 0);
  const totalCap = queues.reduce((sum, q) => sum + q.maxQueuedBursts, 0);
  const connectedCount = queues.filter((q) => q.isConnected).length;
  const totalRejected = queues.reduce((sum, q) => sum + q.rejectedBurstCount, 0);
  const capValue = capDraft ?? data.globalMaxQueuedBursts;

  return (
    <Container size="lg" py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-start" wrap="wrap" gap="sm">
          <Stack gap={2}>
            <Group gap="xs">
              <Sparkles size={24} color="var(--ptb-primary)" />
              <Title order={2}>Fireworks Queue</Title>
            </Group>
            <Text size="xs" c="dimmed">
              New sub-actions use their requested delay; legacy name-triggered launches use the per-widget legacy gap.
            </Text>
          </Stack>
          <Group gap="xs" wrap="wrap">
            {data.standaloneUrl && (
              <Button
                component="a"
                href={data.standaloneUrl}
                target="_blank"
                rel="noreferrer"
                size="xs"
                variant="outline"
                leftSection={<ExternalLink size={14} />}
              >
                Open Standalone Fireworks
              </Button>
            )}
            <Button size="xs" variant="outline" leftSection={<RefreshCw size={14} />} onClick={() => void query.refetch()}>
              Refresh
            </Button>
            <Button
              size="xs"
              variant="outline"
              color="ptbError"
              leftSection={<Trash2 size={14} />}
              disabled={totalPending === 0}
              loading={clearAllMutation.isPending}
              onClick={() => clearAllMutation.mutate()}
            >
              Clear All Pending
            </Button>
          </Group>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          <Group align="flex-end" wrap="wrap" gap="sm">
            <NumberInput
              label="Default per-widget pending-burst cap"
              min={1}
              max={2000}
              allowDecimal={false}
              value={capValue}
              onChange={(v) => setCapDraft(typeof v === 'number' ? Math.trunc(v) : data.globalMaxQueuedBursts)}
              w={240}
            />
            <Button
              size="xs"
              loading={capMutation.isPending}
              disabled={capDraft === null || capDraft === data.globalMaxQueuedBursts}
              onClick={() => capDraft !== null && capMutation.mutate(capDraft)}
            >
              Save Cap
            </Button>
            <Text size="xs" c="dimmed">
              Each Fireworks source inherits this value unless that widget overrides it in Overlay Editor.
            </Text>
          </Group>
        </Card>

        <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="md">
          <Card withBorder className="ptb-surface" padding="md">
            <Text size="xs" c="dimmed">Pending bursts</Text>
            <Title order={3}>{totalPending} / {totalCap}</Title>
          </Card>
          <Card withBorder className="ptb-surface" padding="md">
            <Text size="xs" c="dimmed">Connected widgets</Text>
            <Title order={3}>{connectedCount} / {queues.length}</Title>
          </Card>
          <Card withBorder className="ptb-surface" padding="md">
            <Text size="xs" c="dimmed">Rejected bursts</Text>
            <Title order={3}>{totalRejected}</Title>
          </Card>
        </SimpleGrid>

        {queues.length === 0 ? (
          <Alert color="ptbInfo" variant="outline">
            No Fireworks widgets are configured in overlay layouts.
          </Alert>
        ) : (
          <Card withBorder className="ptb-surface" padding="md">
            <Table.ScrollContainer minWidth={680}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Overlay Widget</Table.Th>
                    <Table.Th>Status</Table.Th>
                    <Table.Th>Pending / Cap</Table.Th>
                    <Table.Th>Legacy Gap</Table.Th>
                    <Table.Th>Rejected</Table.Th>
                    <Table.Th>Queued Jobs</Table.Th>
                    <Table.Th ta="right">Controls</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {queues.map((row) => (
                    <Table.Tr key={row.widgetId}>
                      <Table.Td>
                        <Text size="xs" fw={600}>{row.layoutName}</Text>
                        <Text size="10px" c="dimmed">Widget {row.widgetId.replace(/-/g, '').slice(0, 8)}</Text>
                      </Table.Td>
                      <Table.Td>
                        <Badge size="xs" color={row.isConnected ? 'ptbSuccess' : 'gray'}>
                          {row.isConnected ? 'Connected' : 'Offline'}
                        </Badge>
                      </Table.Td>
                      <Table.Td><Text size="xs">{row.pendingBursts} / {row.maxQueuedBursts}</Text></Table.Td>
                      <Table.Td><Text size="xs">{row.minLaunchGapMs} ms</Text></Table.Td>
                      <Table.Td><Text size="xs">{row.rejectedBurstCount}</Text></Table.Td>
                      <Table.Td>
                        {row.jobs.length === 0 ? (
                          <Text size="xs" c="dimmed">None</Text>
                        ) : (
                          <Group gap={4} wrap="wrap">
                            {row.jobs.map((job) => (
                              <Tooltip key={job.jobId} label="Cancel this queued show">
                                <Button
                                  size="compact-xs"
                                  variant="outline"
                                  color="ptbWarning"
                                  onClick={() => cancelJobMutation.mutate({ widgetId: row.widgetId, jobId: job.jobId })}
                                >
                                  {job.pendingBursts} bursts - {job.jobId.slice(0, 8)}
                                </Button>
                              </Tooltip>
                            ))}
                          </Group>
                        )}
                      </Table.Td>
                      <Table.Td ta="right">
                        <Tooltip label="Clear pending bursts for this widget">
                          <ActionIcon
                            size="sm"
                            variant="subtle"
                            color="ptbError"
                            disabled={!row.isConnected || row.pendingBursts === 0}
                            onClick={() => clearWidgetMutation.mutate(row.widgetId)}
                            aria-label={`Clear widget ${row.layoutName}`}
                          >
                            <Trash2 size={14} />
                          </ActionIcon>
                        </Tooltip>
                      </Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
          </Card>
        )}
      </Stack>
    </Container>
  );
}
