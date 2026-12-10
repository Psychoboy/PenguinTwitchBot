import {
  ActionIcon,
  Anchor,
  Badge,
  Box,
  Button,
  Card,
  Chip,
  Container,
  Group,
  Menu,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
  UnstyledButton,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowDown, ArrowUp, ArrowUpDown, Brush, History, Megaphone, Search, Trash2, Users } from 'lucide-react';
import { useMemo, useState, type ReactNode } from 'react';
import {
  createAutoShoutout,
  fetchAutoShoutouts,
  fetchRaidHistory,
  pruneRaidHistory,
  removeRaidHistoryEntry,
  startRaid,
  updateRaidHistorySettings,
  type RaidHistoryRowDto,
  type RaidHistoryStateDto,
} from '../../../api/communityAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { RelativeTime } from '../../../components/RelativeTime';
import { StatTile } from '../../../components/StatTile';

const QUERY_KEY = ['admin-raid-history'];
const SHOUTOUTS_KEY = ['admin-auto-shoutouts'];

const PRUNE_OPTIONS = [
  { days: 30, label: 'Inactive > 30 days' },
  { days: 90, label: 'Inactive > 90 days' },
  { days: 180, label: 'Inactive > 180 days' },
  { days: 365, label: 'Inactive > 1 year' },
];

type SortKey = 'name' | 'game' | 'incoming' | 'avgIn' | 'lastIn' | 'outgoing' | 'avgOut' | 'lastOut';
type FilterKey = 'online' | 'owed' | 'team';

interface SortState {
  key: SortKey;
  direction: 'asc' | 'desc';
}

const numberFormat = new Intl.NumberFormat();

function average(total: number, count: number): number {
  return count > 0 ? Math.floor(total / count) : 0;
}

function timeOf(value: string | null): number {
  return value ? Date.parse(value) : 0;
}

function isOwedRaid(row: RaidHistoryRowDto): boolean {
  return row.lastIncomingRaidUtc !== null && timeOf(row.lastOutgoingRaidUtc) < timeOf(row.lastIncomingRaidUtc);
}

function sortValue(row: RaidHistoryRowDto, key: SortKey): string | number {
  switch (key) {
    case 'name':
      return (row.displayName || row.name).toLowerCase();
    case 'game':
      return (row.lastGame || '').toLowerCase();
    case 'incoming':
      return row.totalIncomingRaids;
    case 'avgIn':
      return average(row.totalIncomingRaidViewers, row.totalIncomingRaids);
    case 'lastIn':
      return timeOf(row.lastIncomingRaidUtc);
    case 'outgoing':
      return row.totalOutgoingRaids;
    case 'avgOut':
      return average(row.totalOutgoingRaidViewers, row.totalOutgoingRaids);
    case 'lastOut':
      return timeOf(row.lastOutgoingRaidUtc);
  }
}

function displayName(row: RaidHistoryRowDto): string {
  return row.displayName || row.name;
}

export function RaidHistoryPage() {
  return (
    <AdminAccessGuard>
      <RaidHistoryContent />
    </AdminAccessGuard>
  );
}

function RaidHistoryContent() {
  const queryClient = useQueryClient();
  const [search, setSearch] = useState('');
  const [filters, setFilters] = useState<FilterKey[]>(['online']);
  const [sort, setSort] = useState<SortState>({ key: 'lastIn', direction: 'desc' });
  const [confirmPrune, setConfirmPrune] = useState<number | null>(null);
  const [confirmRemove, setConfirmRemove] = useState<RaidHistoryRowDto | null>(null);
  const [confirmRaid, setConfirmRaid] = useState<RaidHistoryRowDto | null>(null);

  const query = useQuery({ queryKey: QUERY_KEY, queryFn: ({ signal }) => fetchRaidHistory(signal) });
  const shoutoutsQuery = useQuery({ queryKey: SHOUTOUTS_KEY, queryFn: ({ signal }) => fetchAutoShoutouts(signal) });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: QUERY_KEY });

  const configuredShoutouts = useMemo(
    () => new Set((shoutoutsQuery.data ?? []).map((s) => s.name.toLowerCase())),
    [shoutoutsQuery.data]
  );

  const settingsMutation = useMutation({
    mutationFn: (enabled: boolean) => updateRaidHistorySettings(enabled),
    onMutate: (enabled) => {
      queryClient.setQueryData<RaidHistoryStateDto>(QUERY_KEY, (prev) => (prev ? { ...prev, showLiveTeamMembers: enabled } : prev));
    },
    onError: (err) =>
      notifications.show({
        title: 'Save Failed',
        message: err instanceof Error ? err.message : 'Could not save the live team member preference.',
        color: 'ptbError',
      }),
    onSettled: invalidate,
  });

  const pruneMutation = useMutation({
    mutationFn: (days: number) => pruneRaidHistory(days),
    onSuccess: (result) => {
      setConfirmPrune(null);
      notifications.show({ title: 'Clean Up Complete', message: `Removed ${result.removed} inactive creator(s).`, color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) =>
      notifications.show({ title: 'Clean Up Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const removeMutation = useMutation({
    mutationFn: (id: string) => removeRaidHistoryEntry(id),
    onSuccess: () => {
      setConfirmRemove(null);
      notifications.show({ title: 'Removed', message: 'Raid history entry removed.', color: 'ptbInfo' });
      invalidate();
    },
    onError: (err) =>
      notifications.show({ title: 'Remove Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const raidMutation = useMutation({
    mutationFn: (row: RaidHistoryRowDto) => startRaid(row.name),
    onSuccess: (_, row) => {
      setConfirmRaid(null);
      notifications.show({ title: 'Raid Started', message: `Raid to ${displayName(row)} requested.`, color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) =>
      notifications.show({ title: 'Raid Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const shoutoutMutation = useMutation({
    mutationFn: (row: RaidHistoryRowDto) =>
      createAutoShoutout({ name: row.name, customMessage: null, autoPlayClip: false, useAi: true, additionalPrompt: '' }),
    onSuccess: (created) => {
      notifications.show({ title: 'Auto Shoutout Added', message: `Auto shoutout added for '${created.name}'.`, color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: SHOUTOUTS_KEY });
    },
    onError: (err) =>
      notifications.show({ title: 'Add Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const allRows = useMemo(() => query.data?.items ?? [], [query.data]);

  const rows = useMemo(() => {
    const term = search.trim().toLowerCase();
    const filtered = allRows.filter((row) => {
      if (filters.includes('online') && !row.isOnline) return false;
      if (filters.includes('owed') && !isOwedRaid(row)) return false;
      if (filters.includes('team') && !row.isStreamTeamMember) return false;
      if (!term) return true;
      return (
        row.displayName.toLowerCase().includes(term) ||
        row.name.toLowerCase().includes(term) ||
        (row.lastGame || '').toLowerCase().includes(term) ||
        row.streamTeamNames.some((team) => team.toLowerCase().includes(term))
      );
    });
    const factor = sort.direction === 'asc' ? 1 : -1;
    return filtered.sort((a, b) => {
      const av = sortValue(a, sort.key);
      const bv = sortValue(b, sort.key);
      return av < bv ? -factor : av > bv ? factor : 0;
    });
  }, [allRows, search, filters, sort]);

  const stats = useMemo(() => {
    let latest: { row: RaidHistoryRowDto; at: string; direction: string } | null = null;
    for (const row of allRows) {
      for (const [at, direction] of [
        [row.lastIncomingRaidUtc, 'from'],
        [row.lastOutgoingRaidUtc, 'to'],
      ] as const) {
        if (at && (!latest || Date.parse(at) > Date.parse(latest.at))) latest = { row, at, direction };
      }
    }
    return {
      online: allRows.filter((r) => r.isOnline).length,
      incoming: allRows.reduce((sum, r) => sum + r.totalIncomingRaids, 0),
      outgoing: allRows.reduce((sum, r) => sum + r.totalOutgoingRaids, 0),
      owed: allRows.filter(isOwedRaid).length,
      latest,
    };
  }, [allRows]);

  const toggleSort = (key: SortKey) =>
    setSort((prev) => (prev.key === key ? { key, direction: prev.direction === 'asc' ? 'desc' : 'asc' } : { key, direction: 'desc' }));

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Stack gap={2}>
          <Group gap="xs">
            <History size={26} color="var(--ptb-primary)" />
            <Title order={2}>Raid History</Title>
          </Group>
          <Text size="xs" c="dimmed">
            Incoming and outgoing raid statistics for creators you have raided or been raided by.
          </Text>
        </Stack>

        {query.isLoading ? (
          <Skeleton height={360} />
        ) : query.isError ? (
          <QueryErrorAlert title="Could not load raid history" error={query.error} onRetry={() => void query.refetch()} />
        ) : (
          <>
            <SimpleGrid cols={{ base: 2, md: 5 }} spacing="sm">
              <StatTile label="Creators" value={allRows.length} />
              <StatTile label="Online Now" value={stats.online} color={stats.online > 0 ? 'ptbSuccess' : undefined} />
              <StatTile label="Raids Received" value={numberFormat.format(stats.incoming)} />
              <StatTile label="Raids Sent" value={numberFormat.format(stats.outgoing)} hint={`${stats.owed} not raided back yet`} />
              <StatTile
                label="Latest Raid"
                value={stats.latest ? <RelativeTime value={stats.latest.at} dateOnly fw={700} size="xl" /> : '-'}
                hint={stats.latest ? `${stats.latest.direction} ${displayName(stats.latest.row)}` : undefined}
              />
            </SimpleGrid>

            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Group justify="space-between" wrap="wrap" gap="sm">
                  <Group gap="sm" wrap="wrap">
                    <TextInput
                      size="xs"
                      w={240}
                      placeholder="Search creator, game, or team"
                      leftSection={<Search size={14} />}
                      value={search}
                      onChange={(e) => setSearch(e.currentTarget.value)}
                      aria-label="Search raid history"
                    />
                    <Chip.Group multiple value={filters} onChange={(v) => setFilters(v as FilterKey[])}>
                      <Group gap={6}>
                        <Chip size="xs" value="online">Online only</Chip>
                        <Chip size="xs" value="owed">Not raided back</Chip>
                        <Chip size="xs" value="team">Stream team</Chip>
                      </Group>
                    </Chip.Group>
                  </Group>
                  <Group gap="sm">
                    <Text size="sm" c="dimmed">{rows.length} creator(s)</Text>
                    <Switch
                      size="xs"
                      label="Show live team members"
                      checked={query.data?.showLiveTeamMembers ?? false}
                      disabled={settingsMutation.isPending}
                      onChange={(e) => settingsMutation.mutate(e.currentTarget.checked)}
                    />
                    <Menu position="bottom-end" withinPortal>
                      <Menu.Target>
                        <Button size="xs" variant="light" leftSection={<Brush size={14} />}>
                          Clean Up
                        </Button>
                      </Menu.Target>
                      <Menu.Dropdown>
                        {PRUNE_OPTIONS.map((option) => (
                          <Menu.Item key={option.days} onClick={() => setConfirmPrune(option.days)}>
                            {option.label}
                          </Menu.Item>
                        ))}
                      </Menu.Dropdown>
                    </Menu>
                  </Group>
                </Group>

                {rows.length === 0 ? (
                  <Text size="sm" c="dimmed" ta="center" py="lg">
                    {allRows.length === 0 ? 'No raid history available.' : 'No creators match the current filters.'}
                  </Text>
                ) : (
                  <Table.ScrollContainer minWidth={1050}>
                    <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                      <Table.Thead>
                        <Table.Tr>
                          <SortableTh sortKey="name" sort={sort} onSort={toggleSort}>Creator</SortableTh>
                          <SortableTh sortKey="game" sort={sort} onSort={toggleSort}>Game</SortableTh>
                          <SortableTh sortKey="incoming" sort={sort} onSort={toggleSort}>Incoming</SortableTh>
                          <SortableTh sortKey="avgIn" sort={sort} onSort={toggleSort}>Avg In.</SortableTh>
                          <SortableTh sortKey="lastIn" sort={sort} onSort={toggleSort}>Last In.</SortableTh>
                          <SortableTh sortKey="outgoing" sort={sort} onSort={toggleSort}>Outgoing</SortableTh>
                          <SortableTh sortKey="avgOut" sort={sort} onSort={toggleSort}>Avg Out.</SortableTh>
                          <SortableTh sortKey="lastOut" sort={sort} onSort={toggleSort}>Last Out.</SortableTh>
                          <Table.Th ta="right">Actions</Table.Th>
                        </Table.Tr>
                      </Table.Thead>
                      <Table.Tbody>
                        {rows.map((row) => {
                          const hasShoutout = configuredShoutouts.has(row.name.toLowerCase());
                          return (
                            <Table.Tr key={row.id ?? row.userId}>
                              <Table.Td>
                                <Group gap={8} wrap="nowrap">
                                  <Tooltip label={row.isOnline ? 'Live now' : 'Offline'}>
                                    <Box
                                      w={8}
                                      h={8}
                                      style={{
                                        borderRadius: '50%',
                                        flexShrink: 0,
                                        background: row.isOnline ? 'var(--mantine-color-ptbSuccess-filled)' : 'var(--mantine-color-dimmed)',
                                      }}
                                      aria-label={row.isOnline ? 'Live now' : 'Offline'}
                                    />
                                  </Tooltip>
                                  <Anchor href={`https://twitch.tv/${encodeURIComponent(row.name)}`} target="_blank" rel="noreferrer" size="sm" fw={600}>
                                    {displayName(row)}
                                  </Anchor>
                                  {row.isStreamTeamMember && (
                                    <Tooltip label={`Stream Team: ${row.streamTeamNames.join(', ')}`}>
                                      <Badge size="xs" variant="outline" color="ptbInfo" leftSection={<Users size={10} />}>Team</Badge>
                                    </Tooltip>
                                  )}
                                  {isOwedRaid(row) && (
                                    <Tooltip label="They raided you more recently than you raided them">
                                      <Badge size="xs" variant="light" color="ptbWarning">Owed</Badge>
                                    </Tooltip>
                                  )}
                                </Group>
                              </Table.Td>
                              <Table.Td><Text size="sm" c={row.lastGame ? undefined : 'dimmed'}>{row.lastGame || '-'}</Text></Table.Td>
                              <Table.Td><Text size="sm" fw={700}>{row.totalIncomingRaids}</Text></Table.Td>
                              <Table.Td><Text size="sm">{numberFormat.format(average(row.totalIncomingRaidViewers, row.totalIncomingRaids))}</Text></Table.Td>
                              <Table.Td><RelativeTime value={row.lastIncomingRaidUtc} emptyLabel="-" dateOnly /></Table.Td>
                              <Table.Td><Text size="sm" fw={700}>{row.totalOutgoingRaids}</Text></Table.Td>
                              <Table.Td><Text size="sm">{numberFormat.format(average(row.totalOutgoingRaidViewers, row.totalOutgoingRaids))}</Text></Table.Td>
                              <Table.Td><RelativeTime value={row.lastOutgoingRaidUtc} emptyLabel="-" dateOnly /></Table.Td>
                              <Table.Td ta="right">
                                <Group gap={4} justify="flex-end" wrap="nowrap">
                                  <Tooltip label={row.isOnline ? `Raid ${displayName(row)}` : 'Only live channels can be raided'}>
                                    <span>
                                      <Button size="compact-xs" variant="light" disabled={!row.isOnline} onClick={() => setConfirmRaid(row)}>
                                        Raid
                                      </Button>
                                    </span>
                                  </Tooltip>
                                  <Tooltip label={hasShoutout ? 'Already has an auto shoutout' : 'Add auto shoutout'}>
                                    <ActionIcon
                                      size="sm"
                                      variant="subtle"
                                      disabled={hasShoutout || !shoutoutsQuery.data}
                                      loading={shoutoutMutation.isPending && shoutoutMutation.variables?.name === row.name}
                                      onClick={() => shoutoutMutation.mutate(row)}
                                      aria-label={`Add auto shoutout for ${displayName(row)}`}
                                    >
                                      <Megaphone size={15} />
                                    </ActionIcon>
                                  </Tooltip>
                                  {row.isHistoryEntry && row.id && (
                                    <Tooltip label="Remove from history">
                                      <ActionIcon
                                        size="sm"
                                        variant="subtle"
                                        color="ptbError"
                                        onClick={() => setConfirmRemove(row)}
                                        aria-label={`Remove ${displayName(row)}`}
                                      >
                                        <Trash2 size={15} />
                                      </ActionIcon>
                                    </Tooltip>
                                  )}
                                </Group>
                              </Table.Td>
                            </Table.Tr>
                          );
                        })}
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
        opened={confirmPrune !== null}
        title="Clean Up Raid History"
        message={`This will remove creators whose latest raid activity (the most recent incoming or outgoing raid) occurred more than ${confirmPrune} days ago.`}
        confirmLabel="Remove"
        pending={pruneMutation.isPending}
        onConfirm={() => confirmPrune !== null && pruneMutation.mutate(confirmPrune)}
        onClose={() => setConfirmPrune(null)}
      />
      <ConfirmDialog
        opened={Boolean(confirmRemove)}
        title="Remove Raid History"
        message={<>Remove <strong>{confirmRemove && displayName(confirmRemove)}</strong> from raid history? This cannot be undone.</>}
        confirmLabel="Remove"
        pending={removeMutation.isPending}
        onConfirm={() => confirmRemove?.id && removeMutation.mutate(confirmRemove.id)}
        onClose={() => setConfirmRemove(null)}
      />
      <ConfirmDialog
        opened={Boolean(confirmRaid)}
        title="Start Raid"
        message={
          <>
            Raid <strong>{confirmRaid && displayName(confirmRaid)}</strong>
            {confirmRaid?.lastGame ? <> (playing {confirmRaid.lastGame})</> : null} now?
          </>
        }
        confirmLabel="Raid"
        confirmColor="ptbPrimary"
        pending={raidMutation.isPending}
        onConfirm={() => confirmRaid && raidMutation.mutate(confirmRaid)}
        onClose={() => setConfirmRaid(null)}
      />
    </Container>
  );
}

interface SortableThProps {
  sortKey: SortKey;
  sort: SortState;
  onSort: (key: SortKey) => void;
  children: ReactNode;
}

function SortableTh({ sortKey, sort, onSort, children }: SortableThProps) {
  const active = sort.key === sortKey;
  const Icon = !active ? ArrowUpDown : sort.direction === 'asc' ? ArrowUp : ArrowDown;
  return (
    <Table.Th aria-sort={active ? (sort.direction === 'asc' ? 'ascending' : 'descending') : 'none'}>
      <UnstyledButton onClick={() => onSort(sortKey)}>
        <Group gap={4} wrap="nowrap">
          <Text size="sm" fw={700}>{children}</Text>
          <Icon size={12} opacity={active ? 1 : 0.4} />
        </Group>
      </UnstyledButton>
    </Table.Th>
  );
}
