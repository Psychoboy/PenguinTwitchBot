import {
  Alert,
  Avatar,
  Badge,
  Button,
  Card,
  Container,
  Group,
  Progress,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Ban, BrushCleaning, RefreshCw, Save, Search, UserCheck } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { ApiError } from '../../../api/client';
import {
  cancelFollowerSync,
  fetchFollowerLookupSetting,
  fetchFollowerSchedule,
  fetchFollowerSyncStatus,
  fetchPersistedFollowers,
  saveFollowerLookupSetting,
  saveFollowerSchedule,
  startFollowerSync,
  type FollowerSortKey,
  type FollowerSyncStatusDto,
} from '../../../api/operationsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { RelativeTime } from '../../../components/RelativeTime';
import { SortableTh, type SortState } from '../../../components/SortableTh';
import { StatTile } from '../../../components/StatTile';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';

const LIST_KEY = 'admin-followers';
const SYNC_KEY = ['admin-followers-sync'];
const LOOKUP_KEY = ['admin-followers-lookup'];
const SCHEDULE_KEY = ['admin-followers-schedule'];
const SYNC_POLL_MS = 2000;
const SYNC_IDLE_POLL_MS = 30000;
const numberFormat = new Intl.NumberFormat();

const INTERVAL_OPTIONS = [
  { value: '7', label: 'Weekly (every 7 days)' },
  { value: '14', label: 'Every 2 weeks (14 days)' },
  { value: '30', label: 'Monthly (every 30 days)' },
  { value: '90', label: 'Quarterly (every 90 days)' },
];

const MODE_OPTIONS = [
  { value: 'additive', label: 'Additive Sync (keep unfollowed)' },
  { value: 'full', label: 'Full Resync (remove unfollowed)' },
];

function errorMessage(err: unknown) {
  return err instanceof Error ? err.message : 'Error';
}

export function FollowerSyncPage() {
  return (
    <AdminAccessGuard>
      <FollowerSyncContent />
    </AdminAccessGuard>
  );
}

function FollowerSyncContent() {
  const queryClient = useQueryClient();
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [search, setSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(search, 300);
  const [sort, setSort] = useState<SortState<FollowerSortKey>>({ key: 'followdate', direction: 'desc' });
  const [confirmFull, setConfirmFull] = useState(false);

  const listQuery = useQuery({
    queryKey: [LIST_KEY, page, pageSize, debouncedSearch, sort.key, sort.direction],
    queryFn: ({ signal }) =>
      fetchPersistedFollowers(
        { page, pageSize, search: debouncedSearch, sortBy: sort.key, descending: sort.direction === 'desc' },
        signal
      ),
    placeholderData: keepPreviousData,
  });

  const syncQuery = useQuery({
    queryKey: SYNC_KEY,
    queryFn: ({ signal }) => fetchFollowerSyncStatus(signal),
    refetchInterval: (q) => (q.state.data?.isRunning ? SYNC_POLL_MS : SYNC_IDLE_POLL_MS),
  });
  const sync: FollowerSyncStatusDto | undefined = syncQuery.data;
  const syncing = sync?.isRunning ?? false;

  const wasRunning = useRef(false);
  const lastCompletedAt = useRef<string | null | undefined>(undefined);
  useEffect(() => {
    if (!sync) return;
    const completedAt = sync.lastResult?.completedAtUtc ?? null;
    const finishedElsewhere = lastCompletedAt.current !== undefined && completedAt !== lastCompletedAt.current;
    lastCompletedAt.current = completedAt;
    if (finishedElsewhere && !wasRunning.current) {
      void queryClient.invalidateQueries({ queryKey: [LIST_KEY] });
      void queryClient.invalidateQueries({ queryKey: SCHEDULE_KEY });
    }
    if (wasRunning.current && !sync.isRunning) {
      if (sync.lastError) {
        notifications.show({
          title: 'Sync Stopped',
          message: sync.lastError,
          color: sync.lastError.includes('cancelled') ? 'ptbWarning' : 'ptbError',
        });
      } else if (sync.lastResult) {
        const r = sync.lastResult;
        notifications.show({
          title: r.removedUnfollowed ? 'Full Resync Complete' : 'Sync Complete',
          message: r.removedUnfollowed
            ? `${numberFormat.format(r.addedCount)} added, ${numberFormat.format(r.removedCount)} removed.`
            : `Synced ${numberFormat.format(r.totalTwitchFollowers)} followers (${numberFormat.format(r.addedCount)} added).`,
          color: 'ptbSuccess',
        });
      }
      void queryClient.invalidateQueries({ queryKey: [LIST_KEY] });
      void queryClient.invalidateQueries({ queryKey: SCHEDULE_KEY });
    }
    wasRunning.current = sync.isRunning;
  }, [sync, queryClient]);

  const startMutation = useMutation({
    mutationFn: (removeUnfollowed: boolean) => startFollowerSync(removeUnfollowed),
    onSuccess: (status) => {
      setConfirmFull(false);
      wasRunning.current = true;
      queryClient.setQueryData(SYNC_KEY, status);
      void queryClient.invalidateQueries({ queryKey: SYNC_KEY });
    },
    onError: (err) => {
      setConfirmFull(false);
      notifications.show({ title: 'Sync Failed', message: errorMessage(err), color: 'ptbError' });
      if (err instanceof ApiError && err.status === 409) {
        wasRunning.current = true;
        void queryClient.invalidateQueries({ queryKey: SYNC_KEY });
      }
    },
  });

  const cancelMutation = useMutation({
    mutationFn: cancelFollowerSync,
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: SYNC_KEY }),
    onError: (err) => notifications.show({ title: 'Cancel Failed', message: errorMessage(err), color: 'ptbError' }),
  });

  const toggleSort = (key: FollowerSortKey) => {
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

  const last = sync?.lastResult ?? null;
  const progress = sync?.progress ?? null;
  const busy = syncing || startMutation.isPending;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <Stack gap={2}>
            <Group gap="xs">
              <UserCheck size={26} color="var(--ptb-primary)" />
              <Title order={2}>Follower Sync</Title>
            </Group>
            <Text size="xs" c="dimmed">
              Persists channel followers so viewers who unfollow and re-follow do not re-trigger follow events or actions.
            </Text>
          </Stack>
          <Group gap="xs">
            {sync?.canCancel && (
              <Button
                variant="outline"
                color="ptbError"
                leftSection={<Ban size={14} />}
                loading={cancelMutation.isPending}
                onClick={() => cancelMutation.mutate()}
                aria-label="Cancel follower sync"
              >
                Cancel
              </Button>
            )}
            <Button
              variant="outline"
              color="ptbWarning"
              leftSection={<BrushCleaning size={14} />}
              disabled={busy}
              onClick={() => setConfirmFull(true)}
            >
              Full Resync
            </Button>
            <Button leftSection={<RefreshCw size={14} />} loading={busy} onClick={() => startMutation.mutate(false)}>
              Sync New Followers
            </Button>
          </Group>
        </Group>

        <Alert color="ptbInfo" variant="light">
          <Text size="sm">
            <strong>Sync New Followers</strong> adds missing followers and updates changed names without removing unfollowed viewers
            (preserving re-follow suppression). <strong>Full Resync</strong> also removes viewers who have unfollowed on Twitch to
            clean up the table (those viewers will be able to trigger follow events again if they re-follow).
          </Text>
        </Alert>

        <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="md">
          <StatTile label="Persisted Followers" value={data ? numberFormat.format(data.persistedCount) : '...'} />
          <StatTile
            label="Last Sync"
            value={last ? <RelativeTime value={last.completedAtUtc} /> : 'Never (this session)'}
            hint={
              last
                ? `${numberFormat.format(last.addedCount)} added, ${numberFormat.format(last.updatedCount)} updated${
                    last.removedUnfollowed ? `, ${numberFormat.format(last.removedCount)} removed` : ''
                  }`
                : undefined
            }
          />
          <StatTile label="Last Twitch Count" value={last ? numberFormat.format(last.totalTwitchFollowers) : '-'} />
        </SimpleGrid>

        {syncing && (
          <Card withBorder className="ptb-surface" padding="md">
            <Stack gap="xs">
              <Group justify="space-between">
                <Text fw={600}>
                  {sync?.startedHere ? 'Fetching followers from Twitch...' : 'A follower sync is currently in progress...'}
                </Text>
                {progress && (
                  <Text size="sm" c="dimmed">
                    {progress.totalExpected > 0
                      ? `${numberFormat.format(progress.fetchedCount)} / ${numberFormat.format(progress.totalExpected)}`
                      : `${numberFormat.format(progress.fetchedCount)} fetched`}
                  </Text>
                )}
              </Group>
              <Progress
                value={progress && progress.totalExpected > 0 ? Math.min(100, (progress.fetchedCount * 100) / progress.totalExpected) : 100}
                animated
                striped={!progress || progress.totalExpected === 0}
                aria-label="Follower sync progress"
              />
            </Stack>
          </Card>
        )}

        {!syncing && sync?.lastError && (
          <Alert color="ptbError" variant="light">
            {sync.lastError}
          </Alert>
        )}

        <SimpleGrid cols={{ base: 1, lg: 2 }} spacing="md">
          <LookupSettingCard />
          <ScheduleCard />
        </SimpleGrid>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="md">
            <Group justify="space-between" wrap="wrap">
              <Text fw={700}>Persisted Followers</Text>
              <TextInput
                size="xs"
                w={280}
                placeholder="Search by username..."
                aria-label="Search followers"
                leftSection={<Search size={14} />}
                value={search}
                onChange={(e) => {
                  setSearch(e.currentTarget.value);
                  setPage(1);
                }}
              />
            </Group>

            {listQuery.isLoading ? (
              <Stack gap="xs">{[0, 1, 2, 3].map((i) => <Skeleton key={i} height={36} />)}</Stack>
            ) : listQuery.isError && !listQuery.data ? (
              <QueryErrorAlert title="Could not load followers" error={listQuery.error} onRetry={() => void listQuery.refetch()} />
            ) : !data || data.items.length === 0 ? (
              <Text size="sm" c="dimmed" ta="center" py="lg">
                {debouncedSearch.trim()
                  ? `No followers found matching '${debouncedSearch.trim()}'.`
                  : 'No persisted followers yet. Click "Sync New Followers" above to backfill existing followers.'}
              </Text>
            ) : (
              <>
                <Table.ScrollContainer minWidth={760}>
                  <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <SortableTh sortKey="username" sort={sort} onSort={toggleSort}>Follower</SortableTh>
                        <SortableTh sortKey="followdate" sort={sort} onSort={toggleSort}>Followed</SortableTh>
                        <Table.Th>Last Seen</Table.Th>
                        <Table.Th>Status</Table.Th>
                        <Table.Th ta="right">Profile</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {data.items.map((f) => (
                        <Table.Tr key={f.id}>
                          <Table.Td>
                            <Group gap="sm" wrap="nowrap">
                              <Avatar size="sm" color="ptbPrimary" radius="xl">
                                {(f.displayName || f.username).charAt(0).toUpperCase()}
                              </Avatar>
                              <div>
                                <Text size="sm" fw={600}>{f.displayName}</Text>
                                <Text size="xs" c="dimmed">@{f.username}</Text>
                              </div>
                            </Group>
                          </Table.Td>
                          <Table.Td><RelativeTime size="sm" value={f.followDateUtc} emptyLabel="-" /></Table.Td>
                          <Table.Td><RelativeTime size="sm" value={f.lastSeenUtc} emptyLabel="-" /></Table.Td>
                          <Table.Td>
                            <Group gap={4}>
                              {f.isBroadcaster && <Badge size="xs" color="ptbSecondary">Broadcaster</Badge>}
                              {f.isMod && <Badge size="xs" color="ptbPrimary">Mod</Badge>}
                              {f.isVip && <Badge size="xs" color="ptbWarning">VIP</Badge>}
                              {f.isSub && <Badge size="xs" color="ptbSuccess">Sub</Badge>}
                              {!f.isBroadcaster && !f.isMod && !f.isVip && !f.isSub && <Text size="sm" c="dimmed">-</Text>}
                            </Group>
                          </Table.Td>
                          <Table.Td>
                            <Group justify="flex-end">
                              {f.viewerId ? (
                                <Button
                                  size="xs"
                                  variant="outline"
                                  component={Link}
                                  to={`/community/viewers/edit?id=${encodeURIComponent(f.viewerId)}`}
                                >
                                  View Profile
                                </Button>
                              ) : (
                                <Text size="xs" c="dimmed">No viewer profile</Text>
                              )}
                            </Group>
                          </Table.Td>
                        </Table.Tr>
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
                />
              </>
            )}
          </Stack>
        </Card>
      </Stack>

      <ConfirmDialog
        opened={confirmFull}
        title="Confirm Full Resync"
        message="Full Resync will add new followers and REMOVE anyone in the persisted Followers table who is no longer following on Twitch. Removed viewers will be able to trigger follow events again if they re-follow. Continue?"
        confirmLabel="Full Resync"
        confirmColor="ptbWarning"
        pending={startMutation.isPending}
        onConfirm={() => startMutation.mutate(true)}
        onClose={() => setConfirmFull(false)}
      />
    </Container>
  );
}

function LookupSettingCard() {
  const queryClient = useQueryClient();
  const query = useQuery({ queryKey: LOOKUP_KEY, queryFn: ({ signal }) => fetchFollowerLookupSetting(signal) });
  const mutation = useMutation({
    mutationFn: saveFollowerLookupSetting,
    onSuccess: (_, value) => {
      queryClient.setQueryData(LOOKUP_KEY, { checkLocalTableFirst: value });
      notifications.show({
        title: 'Setting Saved',
        message: value ? 'Follower checks will check the persisted Followers table first.' : 'Follower checks will always query Twitch live.',
        color: 'ptbInfo',
      });
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: errorMessage(err), color: 'ptbError' }),
    onSettled: () => void queryClient.invalidateQueries({ queryKey: LOOKUP_KEY }),
  });

  const checked = mutation.isPending ? Boolean(mutation.variables) : query.data?.checkLocalTableFirst ?? false;

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Text fw={700}>Follower Lookup Setting</Text>
        <Text size="xs" c="dimmed">
          When enabled, follower checks (follower-only commands, giveaways, follow age, viewer profiles) check the persisted Followers
          table first before calling Twitch. Disable to always query Twitch live (reflects unfollows).
        </Text>
        {query.isLoading ? (
          <Skeleton height={24} w={260} />
        ) : query.isError && !query.data ? (
          <QueryErrorAlert title="Could not load the lookup setting" error={query.error} onRetry={() => void query.refetch()} />
        ) : (
          <Switch
            label="Check persisted followers first"
            checked={checked}
            disabled={mutation.isPending}
            onChange={(e) => mutation.mutate(e.currentTarget.checked)}
          />
        )}
      </Stack>
    </Card>
  );
}

interface ScheduleDraft {
  rev: number;
  enabled: boolean;
  intervalDays: number;
  removeUnfollowed: boolean;
}

function ScheduleCard() {
  const queryClient = useQueryClient();
  const query = useQuery({ queryKey: SCHEDULE_KEY, queryFn: ({ signal }) => fetchFollowerSchedule(signal) });
  const [draft, setDraft] = useState<ScheduleDraft | null>(null);

  const server = query.data;
  const value = draft ?? (server ? { rev: 0, enabled: server.enabled, intervalDays: server.intervalDays, removeUnfollowed: server.removeUnfollowed } : null);
  const edit = (patch: Partial<Omit<ScheduleDraft, 'rev'>>) =>
    setDraft((current) => {
      const base = current ?? value!;
      return { ...base, ...patch, rev: base.rev + 1 };
    });

  const mutation = useMutation({
    mutationFn: (vars: ScheduleDraft) =>
      saveFollowerSchedule({ enabled: vars.enabled, intervalDays: vars.intervalDays, removeUnfollowed: vars.removeUnfollowed }),
    onSuccess: (saved, vars) => {
      queryClient.setQueryData(SCHEDULE_KEY, saved);
      setDraft((current) => (current && current.rev === vars.rev ? null : current));
      notifications.show({
        title: 'Schedule Saved',
        message: saved.enabled ? `Scheduled follower sync saved (every ${saved.intervalDays} days).` : 'Scheduled follower sync disabled.',
        color: 'ptbSuccess',
      });
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: errorMessage(err), color: 'ptbError' }),
  });

  const intervalOptions =
    value && !INTERVAL_OPTIONS.some((o) => o.value === String(value.intervalDays))
      ? [...INTERVAL_OPTIONS, { value: String(value.intervalDays), label: `Every ${value.intervalDays} days` }]
      : INTERVAL_OPTIONS;

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Text fw={700}>Scheduled Follower Sync</Text>
        <Text size="xs" c="dimmed">
          Optionally run a periodic follower sync automatically in the background (disabled by default).
        </Text>
        {query.isLoading || !value ? (
          query.isError && !query.data ? (
            <QueryErrorAlert title="Could not load the schedule" error={query.error} onRetry={() => void query.refetch()} />
          ) : (
            <Skeleton height={90} />
          )
        ) : (
          <>
            <Switch label="Enable scheduled sync" checked={value.enabled} onChange={(e) => edit({ enabled: e.currentTarget.checked })} />
            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
              <Select
                label="Frequency"
                data={intervalOptions}
                value={String(value.intervalDays)}
                allowDeselect={false}
                disabled={!value.enabled}
                onChange={(v) => v && edit({ intervalDays: Number(v) })}
              />
              <Select
                label="Sync Mode"
                data={MODE_OPTIONS}
                value={value.removeUnfollowed ? 'full' : 'additive'}
                allowDeselect={false}
                disabled={!value.enabled}
                onChange={(v) => v && edit({ removeUnfollowed: v === 'full' })}
              />
            </SimpleGrid>
            {server?.enabled && (
              <Group gap="lg">
                <Text size="xs" c="dimmed">
                  <strong>Last scheduled run:</strong>{' '}
                  {server.lastScheduledRunUtc ? <RelativeTime span size="xs" value={server.lastScheduledRunUtc} /> : 'Pending'}
                </Text>
                {server.nextScheduledRunUtc && (
                  <Text size="xs" c="dimmed">
                    <strong>Next scheduled run:</strong> <RelativeTime span size="xs" value={server.nextScheduledRunUtc} />
                  </Text>
                )}
              </Group>
            )}
            <Group>
              <Button
                leftSection={<Save size={15} />}
                disabled={!draft}
                loading={mutation.isPending}
                onClick={() => draft && mutation.mutate(draft)}
              >
                Save Schedule
              </Button>
            </Group>
          </>
        )}
      </Stack>
    </Card>
  );
}
