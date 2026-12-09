import {
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Group,
  Select,
  Skeleton,
  Stack,
  Table,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, History, Pause, Play, RefreshCw, Search, Trash2 } from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import { clearActionHistory, fetchActionHistory } from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';
import { useHubEvent } from '../../../realtime/SignalRProvider';

export function ActionHistoryPage() {
  return (
    <AdminAccessGuard>
      <ActionHistoryContent />
    </AdminAccessGuard>
  );
}

function ActionHistoryContent() {
  const queryClient = useQueryClient();
  const [paused, setPaused] = useState(false);
  const [search, setSearch] = useState('');
  const [stateFilter, setStateFilter] = useState<string | null>(null);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);

  const query = useQuery({
    queryKey: ['admin-action-history'],
    queryFn: ({ signal }) => fetchActionHistory(250, signal),
  });

  const throttleTimerRef = useRef<ReturnType<typeof setTimeout> | null>(null);
  const pendingInvalidationRef = useRef(false);
  const lastInvalidatedAtRef = useRef(0);

  useEffect(() => {
    return () => {
      if (throttleTimerRef.current !== null) {
        clearTimeout(throttleTimerRef.current);
      }
    };
  }, []);

  useHubEvent('ActionLogUpdated', () => {
    if (paused) return;
    const now = Date.now();
    const elapsed = now - lastInvalidatedAtRef.current;
    if (elapsed >= 750) {
      lastInvalidatedAtRef.current = now;
      pendingInvalidationRef.current = false;
      void queryClient.invalidateQueries({ queryKey: ['admin-action-history'] });
      return;
    }

    pendingInvalidationRef.current = true;
    if (throttleTimerRef.current === null) {
      throttleTimerRef.current = setTimeout(() => {
        throttleTimerRef.current = null;
        if (pendingInvalidationRef.current) {
          pendingInvalidationRef.current = false;
          lastInvalidatedAtRef.current = Date.now();
          void queryClient.invalidateQueries({ queryKey: ['admin-action-history'] });
        }
      }, 750 - elapsed);
    }
  });

  const clearMutation = useMutation({
    mutationFn: clearActionHistory,
    onSuccess: () => {
      notifications.show({ title: 'Cleared', message: 'Action history cleared.', color: 'ptbInfo' });
      void queryClient.invalidateQueries({ queryKey: ['admin-action-history'] });
    },
  });

  const rawItems = query.data?.items;
  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return (rawItems ?? []).filter((item) => {
      if (stateFilter && item.state !== stateFilter) return false;
      if (!term) return true;
      return (
        item.actionName.toLowerCase().includes(term) ||
        item.queueName.toLowerCase().includes(term) ||
        (item.errorMessage ?? '').toLowerCase().includes(term)
      );
    });
  }, [rawItems, search, stateFilter]);

  const safePage = Math.min(page, Math.max(1, Math.ceil(filtered.length / pageSize)));
  const paged = filtered.slice((safePage - 1) * pageSize, safePage * pageSize);

  if (query.isLoading) return <Container size="xl" py="md"><Skeleton height={280} /></Container>;
  if (query.isError || !query.data) return <Container size="xl" py="md"><Alert color="ptbError" icon={<AlertCircle size={16} />}>{query.error instanceof Error ? query.error.message : 'Error'}</Alert></Container>;

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="center" wrap="wrap" gap="sm">
          <Group gap="xs">
            <History size={24} color="var(--ptb-primary)" />
            <Title order={2}>Action History</Title>
            <Badge color="ptbInfo" variant="light">{query.data.totalCount} / {query.data.maxLogs}</Badge>
          </Group>
          <Group gap="xs" wrap="wrap">
            <Button
              size="xs"
              variant="outline"
              color={paused ? 'ptbWarning' : 'ptbPrimary'}
              leftSection={paused ? <Play size={14} /> : <Pause size={14} />}
              onClick={() => {
                setPaused((p) => !p);
                if (paused) void query.refetch();
              }}
            >
              {paused ? 'Resume Live' : 'Pause Live'}
            </Button>
            <Button size="xs" variant="outline" leftSection={<RefreshCw size={14} />} onClick={() => void query.refetch()}>
              Refresh
            </Button>
            <Button size="xs" variant="outline" color="ptbError" leftSection={<Trash2 size={14} />} loading={clearMutation.isPending} onClick={() => clearMutation.mutate()}>
              Clear History
            </Button>
          </Group>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Group gap="xs" wrap="wrap">
              <TextInput
                size="xs"
                placeholder="Search action, queue, or error..."
                leftSection={<Search size={14} />}
                value={search}
                onChange={(e) => { setSearch(e.currentTarget.value); setPage(1); }}
                w={{ base: '100%', sm: 260 }}
              />
              <Select
                size="xs"
                clearable
                placeholder="All states"
                data={['Queued', 'Running', 'Completed', 'Failed', 'Cancelled']}
                value={stateFilter}
                onChange={(v) => { setStateFilter(v); setPage(1); }}
                w={160}
              />
            </Group>

            {paged.length === 0 ? (
              <Text size="sm" c="dimmed">No execution logs found.</Text>
            ) : (
              <>
                <Table.ScrollContainer minWidth={620}>
                  <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <Table.Th>Action</Table.Th>
                        <Table.Th>Queue</Table.Th>
                        <Table.Th>State</Table.Th>
                        <Table.Th>Enqueued</Table.Th>
                        <Table.Th>Error</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {paged.map((log) => (
                        <Table.Tr key={log.id}>
                          <Table.Td><Text size="xs" fw={600}>{log.actionName}</Text></Table.Td>
                          <Table.Td><Badge size="xs" variant="outline">{log.queueName}</Badge></Table.Td>
                          <Table.Td>
                            <Badge
                              size="xs"
                              color={
                                log.state === 'Completed'
                                  ? 'ptbSuccess'
                                  : log.state === 'Failed'
                                    ? 'ptbError'
                                    : log.state === 'Running'
                                      ? 'ptbInfo'
                                      : 'gray'
                              }
                            >
                              {log.state}
                            </Badge>
                          </Table.Td>
                          <Table.Td><Text size="xs" c="dimmed">{new Date(log.enqueuedAtUtc).toLocaleTimeString()}</Text></Table.Td>
                          <Table.Td><Text size="xs" c="ptbError" lineClamp={1}>{log.errorMessage || '-'}</Text></Table.Td>
                        </Table.Tr>
                      ))}
                    </Table.Tbody>
                  </Table>
                </Table.ScrollContainer>
                <TablePaginationFooter
                  page={safePage}
                  pageSize={pageSize}
                  totalCount={filtered.length}
                  onPageChange={setPage}
                  onPageSizeChange={(n) => { setPageSize(n); setPage(1); }}
                  compact
                />
              </>
            )}
          </Stack>
        </Card>
      </Stack>
    </Container>
  );
}
