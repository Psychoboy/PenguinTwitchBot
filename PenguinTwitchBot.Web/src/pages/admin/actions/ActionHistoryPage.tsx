import {
  ActionIcon,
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
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  ArrowDownLeft,
  ArrowUpRight,
  Eye,
  History,
  Pause,
  Play,
  RefreshCw,
  Search,
  Trash2,
} from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { clearActionHistory, fetchActionHistory } from '../../../api/commandsAdminApi';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { PageHeader } from '../../../components/PageHeader';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';
import { useHubEvent } from '../../../realtime/SignalRProvider';
import { ActionExecutionDetailsModal } from './ActionExecutionDetailsModal';
import { formatMilliseconds } from '../../../utils/format';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';

function formatShortTimestamp(iso?: string | null): string {
  if (!iso) return '-';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '-';
  const mm = String(d.getMonth() + 1).padStart(2, '0');
  const dd = String(d.getDate()).padStart(2, '0');
  const hh = String(d.getHours()).padStart(2, '0');
  const min = String(d.getMinutes()).padStart(2, '0');
  const ss = String(d.getSeconds()).padStart(2, '0');
  return `${mm}/${dd} ${hh}:${min}:${ss}`;
}

function stateBadgeColor(state: string): string {
  switch (state) {
    case 'Pending':
      return 'ptbWarning';
    case 'Running':
      return 'ptbInfo';
    case 'Completed':
      return 'ptbSuccess';
    case 'Failed':
      return 'ptbError';
    default:
      return 'gray';
  }
}

export function ActionHistoryPage() {
  return (
    <AdminAccessGuard>
      <ActionHistoryContent />
    </AdminAccessGuard>
  );
}

function ActionHistoryContent() {
  const queryClient = useQueryClient();
  const [searchParams] = useSearchParams();
  const actionIdFilter = searchParams.get('actionId');
  const [paused, setPaused] = useState(false);
  const [confirmClear, setConfirmClear] = useState(false);
  const [pendingWhilePaused, setPendingWhilePaused] = useState(0);
  const [search, setSearch] = useState('');
  const [stateFilter, setStateFilter] = useState<string | null>(null);
  const [selectedLogId, setSelectedLogId] = useState<string | null>(null);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);

  const query = useQuery({
    queryKey: ['admin-action-history'],
    queryFn: ({ signal }) => fetchActionHistory(1000, signal),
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
    if (paused) {
      setPendingWhilePaused((c) => c + 1);
      return;
    }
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
      setConfirmClear(false);
      notifications.show({ title: 'Cleared', message: 'Action history cleared.', color: 'ptbInfo' });
      void queryClient.invalidateQueries({ queryKey: ['admin-action-history'] });
    },
    onError: (err) => notifications.show({ title: 'Clear Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const rawItems = query.data?.items;
  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return (rawItems ?? []).filter((item) => {
      if (actionIdFilter && item.actionId?.toLowerCase() !== actionIdFilter.toLowerCase()) return false;
      if (stateFilter && item.state !== stateFilter) return false;
      if (!term) return true;
      return (
        item.actionName.toLowerCase().includes(term) ||
        item.queueName.toLowerCase().includes(term) ||
        (item.errorMessage ?? '').toLowerCase().includes(term)
      );
    });
  }, [rawItems, search, stateFilter, actionIdFilter]);

  const safePage = Math.min(page, Math.max(1, Math.ceil(filtered.length / pageSize)));
  const paged = filtered.slice((safePage - 1) * pageSize, safePage * pageSize);

  if (query.isLoading) return <Container fluid py="sm"><Skeleton height={280} /></Container>;
  if (!query.data) return <Container fluid py="sm"><QueryErrorAlert title="Failed to load action history" error={query.error} onRetry={() => void query.refetch()} /></Container>;

  const totalCount = query.data.totalCount;
  const maxLogs = query.data.maxLogs;
  const displayedLogs = Math.min(totalCount, maxLogs);

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <PageHeader
          icon={History}
          title="Action History"
          description="View history of executed actions and their results."
          helpTopic="action-history"
          actions={
            <Button
              size="sm"
              variant="outline"
              color="ptbError"
              leftSection={<Trash2 size={14} />}
              onClick={() => setConfirmClear(true)}
            >
              Clear History
            </Button>
          }
        />

        {paused && pendingWhilePaused > 0 ? (
          <Alert color="ptbInfo" variant="light" py="xs">
            Real-time updates paused. {pendingWhilePaused} new {pendingWhilePaused === 1 ? 'log' : 'logs'} waiting.
          </Alert>
        ) : paused ? (
          <Alert color="ptbInfo" variant="light" py="xs">
            Real-time updates paused. Click Resume in the toolbar to see new logs.
          </Alert>
        ) : totalCount > 800 ? (
          <Alert color="ptbWarning" variant="light" py="xs">
            Memory contains {totalCount} action logs (limit: {maxLogs}). Older logs may be automatically removed. Consider increasing the retention limit if you need to view very deep action chains.
          </Alert>
        ) : totalCount > 0 ? (
          <Alert color="ptbInfo" variant="light" py="xs">
            Showing recent {displayedLogs} of {totalCount} total action logs in memory.
          </Alert>
        ) : null}

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Group justify="space-between" align="center" wrap="wrap" gap="xs">
              <Title order={5}>Execution Logs</Title>
              <Group gap="xs" wrap="wrap">
                <Tooltip label={paused ? 'Resume real-time updates' : 'Pause real-time updates'}>
                  <ActionIcon
                    variant="subtle"
                    color={paused ? 'ptbSuccess' : 'gray'}
                    onClick={() => {
                      const nextPaused = !paused;
                      setPaused(nextPaused);
                      if (!nextPaused) {
                        setPendingWhilePaused(0);
                        setPage(1);
                        void query.refetch();
                      }
                    }}
                    aria-label={paused ? 'Resume real-time updates' : 'Pause real-time updates'}
                  >
                    {paused ? <Play size={16} /> : <Pause size={16} />}
                  </ActionIcon>
                </Tooltip>
                <TextInput
                  size="xs"
                  placeholder="Search by action name"
                  leftSection={<Search size={14} />}
                  value={search}
                  onChange={(e) => { setSearch(e.currentTarget.value); setPage(1); }}
                  w={{ base: '100%', sm: 240 }}
                />
                <Select
                  size="xs"
                  clearable
                  placeholder="All States"
                  data={['Pending', 'Running', 'Completed', 'Failed', 'Cancelled']}
                  value={stateFilter}
                  onChange={(v) => { setStateFilter(v); setPage(1); }}
                  w={150}
                />
                <Tooltip label="Refresh logs">
                  <ActionIcon variant="subtle" onClick={() => void query.refetch()} aria-label="Refresh logs">
                    <RefreshCw size={15} />
                  </ActionIcon>
                </Tooltip>
              </Group>
            </Group>

            {paged.length === 0 ? (
              <Text size="sm" c="dimmed">No execution logs found.</Text>
            ) : (
              <>
                <Table.ScrollContainer minWidth={900}>
                  <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <Table.Th>Name</Table.Th>
                        <Table.Th>State</Table.Th>
                        <Table.Th ta="right">Variables</Table.Th>
                        <Table.Th ta="right">Duration</Table.Th>
                        <Table.Th>Queue</Table.Th>
                        <Table.Th>Queued At</Table.Th>
                        <Table.Th>Started At</Table.Th>
                        <Table.Th>Ended At</Table.Th>
                        <Table.Th ta="right">Actions</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {paged.map((log) => {
                        const isDefaultQueue = log.queueName.toLowerCase() === 'default';
                        const childCount = log.childActionCount ?? 0;
                        const subCount = log.subActionCount ?? 0;
                        return (
                          <Table.Tr
                            key={log.id}
                            style={{ cursor: 'pointer' }}
                            onClick={() => setSelectedLogId(log.id)}
                          >
                            <Table.Td>
                              <Group gap={6} wrap="wrap">
                                {log.parentActionLogId && (
                                  <Tooltip label="Child Action">
                                    <span style={{ display: 'inline-flex', alignItems: 'center' }}>
                                      <ArrowDownLeft size={14} color="var(--ptb-secondary)" />
                                    </span>
                                  </Tooltip>
                                )}
                                {childCount > 0 && (
                                  <Tooltip label="Has Child Actions">
                                    <span style={{ display: 'inline-flex', alignItems: 'center' }}>
                                      <ArrowUpRight size={14} color="var(--ptb-info)" />
                                    </span>
                                  </Tooltip>
                                )}
                                <Text size="sm" fw={500}>{log.actionName}</Text>
                                {subCount > 0 && (
                                  <Badge size="xs" color="ptbSecondary" variant="outline">
                                    {subCount} SubActions
                                  </Badge>
                                )}
                                {childCount > 0 && (
                                  <Badge size="xs" color="ptbInfo" variant="outline">
                                    {childCount} {childCount === 1 ? 'Child' : 'Children'}
                                  </Badge>
                                )}
                              </Group>
                            </Table.Td>
                            <Table.Td>
                              <Badge size="sm" color={stateBadgeColor(log.state)}>
                                {log.state}
                              </Badge>
                            </Table.Td>
                            <Table.Td ta="right">
                              <Badge size="sm" color="ptbInfo">
                                {log.variablesBeforeCount ?? 0}/{log.variablesAfterCount ?? 0}
                              </Badge>
                            </Table.Td>
                            <Table.Td ta="right">
                              <Text size="xs">{formatMilliseconds(log.durationMs)}</Text>
                            </Table.Td>
                            <Table.Td>
                              <Badge size="sm" color={isDefaultQueue ? 'ptbPrimary' : 'gray'} variant={isDefaultQueue ? 'filled' : 'light'}>
                                {log.queueName}
                              </Badge>
                            </Table.Td>
                            <Table.Td><Text size="xs">{formatShortTimestamp(log.enqueuedAtUtc)}</Text></Table.Td>
                            <Table.Td><Text size="xs" c={log.startedAtUtc ? undefined : 'dimmed'}>{formatShortTimestamp(log.startedAtUtc)}</Text></Table.Td>
                            <Table.Td><Text size="xs" c={log.completedAtUtc ? undefined : 'dimmed'}>{formatShortTimestamp(log.completedAtUtc)}</Text></Table.Td>
                            <Table.Td ta="right" onClick={(e) => e.stopPropagation()}>
                              <Button
                                size="xs"
                                leftSection={<Eye size={13} />}
                                onClick={() => setSelectedLogId(log.id)}
                              >
                                View Details
                              </Button>
                            </Table.Td>
                          </Table.Tr>
                        );
                      })}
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

      <ActionExecutionDetailsModal
        logId={selectedLogId}
        onClose={() => setSelectedLogId(null)}
        onSelectLog={(id) => setSelectedLogId(id)}
      />

      <ConfirmDialog
        opened={confirmClear}
        title="Clear Action History?"
        message="This removes every entry, including errors you may still want to look at."
        confirmLabel="Clear All"
        pending={clearMutation.isPending}
        onConfirm={() => clearMutation.mutate()}
        onClose={() => setConfirmClear(false)}
      />
    </Container>
  );
}
