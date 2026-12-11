import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Group,
  NumberInput,
  SegmentedControl,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { BadgeCheck, Gift, Pencil, RefreshCw, Search, UserRound, X } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { ApiError } from '../../../api/client';
import {
  cancelSubscriberSync,
  fetchSubscribers,
  fetchSubscriberSyncStatus,
  startSubscriberSync,
  SUBSCRIBER_MONTHS_MAX,
  updateSubscriberMonths,
  type SubscriberDto,
  type SubscriberFilter,
  type SubscriberSortKey,
  type SubscriberSyncStatusDto,
} from '../../../api/communityAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { EditorModal } from '../../../components/EditorModal';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { RelativeTime } from '../../../components/RelativeTime';
import { SortableTh, type SortState } from '../../../components/SortableTh';
import { StatTile } from '../../../components/StatTile';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';
import { formatSubTier, subTierColor } from './subscriberFormat';

const LIST_KEY = 'admin-subscribers';
const SYNC_KEY = ['admin-subscribers-sync'];
export const SUBSCRIBER_SYNC_POLL_MS = 2000;

export function clampMonths(value: number | string): number {
  const n = typeof value === 'number' ? value : Number.parseInt(value, 10);
  if (!Number.isFinite(n)) return 0;
  return Math.min(SUBSCRIBER_MONTHS_MAX, Math.max(0, Math.trunc(n)));
}

function emptyMessage(filter: SubscriberFilter, search: string): string {
  if (search) return `No subscribers found matching '${search}'.`;
  if (filter === 'current') return 'No current subscribers tracked yet. Click "Sync from Twitch" above to fetch active subscribers.';
  if (filter === 'past') return 'No past subscribers recorded yet.';
  return 'No subscriber records found yet. Click "Sync from Twitch" above to populate current subscribers.';
}

export function SubscribersPage() {
  return (
    <AdminAccessGuard>
      <SubscribersContent />
    </AdminAccessGuard>
  );
}

function SubscribersContent() {
  const queryClient = useQueryClient();
  const [filter, setFilter] = useState<SubscriberFilter>('current');
  const [search, setSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(search.trim(), 300);
  const [sort, setSort] = useState<SortState<SubscriberSortKey>>({ key: 'totalmonths', direction: 'desc' });
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [editing, setEditing] = useState<SubscriberDto | null>(null);

  const listQuery = useQuery({
    queryKey: [LIST_KEY, filter, debouncedSearch, sort.key, sort.direction, page, pageSize],
    queryFn: ({ signal }) =>
      fetchSubscribers(
        { page, pageSize, filter, search: debouncedSearch, sortBy: sort.key, descending: sort.direction === 'desc' },
        signal
      ),
    placeholderData: keepPreviousData,
  });

  const syncQuery = useQuery({
    queryKey: SYNC_KEY,
    queryFn: ({ signal }) => fetchSubscriberSyncStatus(signal),
    refetchInterval: (q) => (q.state.data?.isRunning ? SUBSCRIBER_SYNC_POLL_MS : false),
  });
  const sync: SubscriberSyncStatusDto | undefined = syncQuery.data ?? listQuery.data?.sync;
  const syncing = sync?.isRunning ?? false;

  const listReportsRunning = listQuery.data?.sync.isRunning ?? false;
  useEffect(() => {
    if (listReportsRunning && syncQuery.data && !syncQuery.data.isRunning) {
      void queryClient.invalidateQueries({ queryKey: SYNC_KEY });
    }
  }, [listReportsRunning, syncQuery.data, queryClient]);

  const wasRunning = useRef(false);
  useEffect(() => {
    const status = syncQuery.data;
    if (!status) return;
    if (wasRunning.current && !status.isRunning) {
      if (status.lastError) {
        notifications.show({ title: 'Sync Stopped', message: status.lastError, color: status.lastError.includes('cancelled') ? 'ptbWarning' : 'ptbError' });
      } else if (status.lastResult) {
        const r = status.lastResult;
        notifications.show({
          title: 'Sync Complete',
          message: `Synced ${r.totalTwitchSubscribers.toLocaleString()} subscribers (${r.addedCount.toLocaleString()} added, ${r.markedPastCount.toLocaleString()} ended).`,
          color: 'ptbSuccess',
        });
      }
      void queryClient.invalidateQueries({ queryKey: [LIST_KEY] });
    }
    wasRunning.current = status.isRunning;
  }, [syncQuery.data, queryClient]);

  const startMutation = useMutation({
    mutationFn: startSubscriberSync,
    onSuccess: (status) => {
      wasRunning.current = true;
      queryClient.setQueryData(SYNC_KEY, status);
      void queryClient.invalidateQueries({ queryKey: SYNC_KEY });
    },
    onError: (err) => {
      notifications.show({ title: 'Sync Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
      if (err instanceof ApiError && err.status === 409) {
        wasRunning.current = true;
        void queryClient.invalidateQueries({ queryKey: SYNC_KEY });
      }
    },
  });

  const cancelMutation = useMutation({
    mutationFn: cancelSubscriberSync,
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: SYNC_KEY }),
    onError: (err) =>
      notifications.show({ title: 'Cancel Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const toggleSort = (key: SubscriberSortKey) => {
    setSort((prev) =>
      prev.key === key ? { key, direction: prev.direction === 'asc' ? 'desc' : 'asc' } : { key, direction: key === 'username' ? 'asc' : 'desc' }
    );
    setPage(1);
  };

  const data = listQuery.data;
  const lastPage = data ? Math.max(1, Math.ceil(data.totalCount / pageSize)) : 1;
  if (data && !listQuery.isPlaceholderData && data.items.length === 0 && data.totalCount > 0 && page > lastPage) {
    setPage(lastPage);
  }
  const lastResult = sync?.lastResult ?? null;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <Stack gap={2}>
            <Group gap="xs">
              <BadgeCheck size={26} color="var(--ptb-primary)" />
              <Title order={2}>Subscribers</Title>
            </Group>
            <Text size="xs" c="dimmed">
              View all current channel subscribers, known past subscribers, and tracked subscription months.
            </Text>
          </Stack>
          <Group gap="xs">
            {syncing && sync?.canCancel && (
              <Button variant="default" leftSection={<X size={14} />} onClick={() => cancelMutation.mutate()} loading={cancelMutation.isPending}>
                Cancel
              </Button>
            )}
            <Button
              leftSection={<RefreshCw size={14} />}
              onClick={() => startMutation.mutate()}
              loading={syncing || startMutation.isPending}
              disabled={syncing}
            >
              Sync from Twitch
            </Button>
          </Group>
        </Group>

        <Alert color="ptbInfo" variant="light">
          <Text size="sm">
            <b>Sync from Twitch</b> fetches every current subscriber (with tier and gift status) and marks ended subscriptions as Past Subscribers.{' '}
            <b>Total Months</b> and <b>Consecutive Months</b> populate automatically from resub events and subscriber chat badges, and can also be
            edited manually.
          </Text>
        </Alert>

        <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
          <StatTile label="Current Subscribers" value={data ? data.currentCount.toLocaleString() : '-'} color="ptbSuccess" />
          <StatTile label="Past Subscribers (Known)" value={data ? data.pastCount.toLocaleString() : '-'} />
          <StatTile
            label="Last Sync"
            value={lastResult ? <RelativeTime value={lastResult.completedAtUtc} size="xl" fw={700} /> : 'Never'}
            hint={
              lastResult
                ? `${lastResult.subPoints.toLocaleString()} sub pts, ${lastResult.addedCount.toLocaleString()} added, ${lastResult.updatedCount.toLocaleString()} updated${
                    lastResult.markedPastCount > 0 ? `, ${lastResult.markedPastCount.toLocaleString()} ended` : ''
                  }`
                : 'No sync since the bot started'
            }
          />
        </SimpleGrid>

        {sync?.lastError && !syncing && (
          <Alert color="ptbError" variant="light">
            {sync.lastError}
          </Alert>
        )}

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Group justify="space-between" wrap="wrap" gap="sm">
              <SegmentedControl
                size="xs"
                value={filter}
                onChange={(v) => {
                  setFilter(v as SubscriberFilter);
                  setPage(1);
                }}
                data={[
                  { value: 'current', label: `Current${data ? ` (${data.currentCount})` : ''}` },
                  { value: 'past', label: `Past${data ? ` (${data.pastCount})` : ''}` },
                  { value: 'all', label: `All${data ? ` (${data.currentCount + data.pastCount})` : ''}` },
                ]}
                aria-label="Subscriber filter"
              />
              <TextInput
                size="xs"
                w={240}
                placeholder="Search subscribers"
                leftSection={<Search size={14} />}
                value={search}
                onChange={(e) => {
                  setSearch(e.currentTarget.value);
                  setPage(1);
                }}
                aria-label="Search subscribers"
              />
            </Group>

            {listQuery.isLoading ? (
              <Skeleton height={300} />
            ) : listQuery.isError && !listQuery.data ? (
              <QueryErrorAlert title="Could not load subscribers" error={listQuery.error} onRetry={() => void listQuery.refetch()} />
            ) : !data || data.items.length === 0 ? (
              <Text size="sm" c="dimmed" ta="center" py="lg">
                {emptyMessage(filter, debouncedSearch)}
              </Text>
            ) : (
              <>
                <Table.ScrollContainer minWidth={860}>
                  <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <SortableTh sortKey="username" sort={sort} onSort={toggleSort}>Subscriber</SortableTh>
                        <Table.Th>Status</Table.Th>
                        <SortableTh sortKey="tier" sort={sort} onSort={toggleSort}>Tier</SortableTh>
                        <SortableTh sortKey="totalmonths" sort={sort} onSort={toggleSort}>Total</SortableTh>
                        <SortableTh sortKey="consecutivemonths" sort={sort} onSort={toggleSort}>Streak</SortableTh>
                        <SortableTh sortKey="lastsub" sort={sort} onSort={toggleSort}>Last Sub</SortableTh>
                        <Table.Th ta="right">Actions</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {data.items.map((s) => (
                        <SubscriberRow key={s.id} sub={s} onEdit={setEditing} />
                      ))}
                    </Table.Tbody>
                  </Table>
                </Table.ScrollContainer>
                <TablePaginationFooter
                  page={page}
                  pageSize={pageSize}
                  totalCount={data.totalCount}
                  onPageChange={setPage}
                  onPageSizeChange={(size) => {
                    setPageSize(size);
                    setPage(1);
                  }}
                  compact
                  labelPrefix="subscribers"
                />
              </>
            )}
          </Stack>
        </Card>
      </Stack>

      {editing && <EditMonthsModal key={editing.id} sub={editing} onClose={() => setEditing(null)} />}
    </Container>
  );
}

function MonthsCell({ value }: { value: number }) {
  return value > 0 ? (
    <Text size="sm"><b>{value}</b> mo</Text>
  ) : (
    <Text size="sm" c="dimmed">-</Text>
  );
}

function SubscriberRow({ sub: s, onEdit }: { sub: SubscriberDto; onEdit: (s: SubscriberDto) => void }) {
  const name = s.displayName || s.username;
  return (
    <Table.Tr>
      <Table.Td>
        <Stack gap={0}>
          <Text size="sm" fw={600}>{name}</Text>
          <Text size="xs" c="dimmed">@{s.username}</Text>
        </Stack>
      </Table.Td>
      <Table.Td>
        <Group gap={4} wrap="nowrap">
          <Badge size="sm" variant="light" color={s.isActive ? 'ptbSuccess' : 'gray'}>
            {s.isActive ? 'Current' : 'Past'}
          </Badge>
          {s.isGift && (
            <Tooltip label={s.gifterName ? `Gifted by ${s.gifterName}` : 'Gifted subscription'}>
              <Badge size="sm" variant="outline" color="ptbInfo" leftSection={<Gift size={10} />}>
                Gifted
              </Badge>
            </Tooltip>
          )}
        </Group>
      </Table.Td>
      <Table.Td>
        {s.tier ? (
          <Badge size="sm" variant="outline" color={subTierColor(s.tier)}>{formatSubTier(s.tier)}</Badge>
        ) : (
          <Text size="sm" c="dimmed">-</Text>
        )}
      </Table.Td>
      <Table.Td><MonthsCell value={s.totalMonths} /></Table.Td>
      <Table.Td><MonthsCell value={s.consecutiveMonths} /></Table.Td>
      <Table.Td>
        <RelativeTime value={s.lastSubUtc} emptyLabel="-" dateOnly />
        {!s.isActive && s.endedAtUtc && (
          <Text size="xs" c="dimmed">Ended {new Date(s.endedAtUtc).toLocaleDateString()}</Text>
        )}
      </Table.Td>
      <Table.Td ta="right">
        <Group gap={4} justify="flex-end" wrap="nowrap">
          <Tooltip label="Edit months">
            <ActionIcon size="sm" variant="subtle" onClick={() => onEdit(s)} aria-label={`Edit months for ${name}`}>
              <Pencil size={15} />
            </ActionIcon>
          </Tooltip>
          {s.viewerId && (
            <Tooltip label="View profile">
              <ActionIcon
                size="sm"
                variant="subtle"
                component={Link}
                to={`/community/viewers/edit?id=${encodeURIComponent(s.viewerId)}`}
                aria-label={`View profile of ${name}`}
              >
                <UserRound size={15} />
              </ActionIcon>
            </Tooltip>
          )}
        </Group>
      </Table.Td>
    </Table.Tr>
  );
}

function EditMonthsModal({ sub, onClose }: { sub: SubscriberDto; onClose: () => void }) {
  const queryClient = useQueryClient();
  const [total, setTotal] = useState<number>(clampMonths(sub.totalMonths));
  const [consecutive, setConsecutive] = useState<number>(clampMonths(sub.consecutiveMonths));
  const safeConsecutive = clampMonths(consecutive);
  const effectiveTotal = Math.max(clampMonths(total), safeConsecutive);

  const mutation = useMutation({
    mutationFn: () => updateSubscriberMonths(sub.id, effectiveTotal, safeConsecutive),
    onSuccess: () => {
      notifications.show({ title: 'Saved', message: `Updated months for ${sub.displayName || sub.username}.`, color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: [LIST_KEY] });
      onClose();
    },
    onError: (err) =>
      notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  return (
    <EditorModal
      opened
      title={`Edit Months: ${sub.displayName || sub.username}`}
      pending={mutation.isPending}
      submitLabel="Save"
      size="sm"
      onClose={onClose}
      onSubmit={() => mutation.mutate()}
    >
      <Stack gap="sm">
        <NumberInput
          label="Total Cumulative Months"
          min={0}
          max={SUBSCRIBER_MONTHS_MAX}
          allowDecimal={false}
          allowNegative={false}
          value={total}
          onChange={(v) => typeof v === 'number' && setTotal(v)}
          onBlur={() => setTotal((v) => clampMonths(v))}
          disabled={mutation.isPending}
        />
        <NumberInput
          label="Consecutive Months (Streak)"
          min={0}
          max={SUBSCRIBER_MONTHS_MAX}
          allowDecimal={false}
          allowNegative={false}
          value={consecutive}
          onChange={(v) => typeof v === 'number' && setConsecutive(v)}
          onBlur={() => setConsecutive((v) => clampMonths(v))}
          disabled={mutation.isPending}
        />
        {safeConsecutive > clampMonths(total) && (
          <Text size="xs" c="dimmed">
            Total months will be saved as {effectiveTotal} so it is not lower than the streak.
          </Text>
        )}
      </Stack>
    </EditorModal>
  );
}
