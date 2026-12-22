import {
  ActionIcon,
  Alert,
  Anchor,
  Avatar,
  Badge,
  Button,
  Card,
  Container,
  Group,
  NativeSelect,
  SegmentedControl,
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
import { Ban, CircleCheck, Network, RefreshCw, Search, ShieldCheck, StarOff, UserRound, Users } from 'lucide-react';
import { useMemo, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import {
  fetchSharedIps,
  fetchViewersWithRoles,
  removeViewerVip,
  searchViewers,
  updateViewerRoles,
  VIEWER_SEARCH_MAX,
  VIEWER_SEARCH_MIN,
  type SharedIpPairDto,
  type ViewerSummaryDto,
} from '../../../api/communityAdminApi';
import { addGiveawayExclusion } from '../../../api/liveToolsApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { RelativeTime } from '../../../components/RelativeTime';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';
import { useAppBootstrap } from '../../../hooks/useAppBootstrap';
import { HelpButton } from '../../../components/help/HelpButton';

const SHARED_IPS_KEY = ['admin-viewers-shared-ips'];
const ROLES_KEY = ['admin-viewers-roles'];

type RoleFilter = 'all' | 'mod' | 'vip' | 'sub';

const NOT_SEEN_OPTIONS = [
  { value: '0', label: 'Any time' },
  { value: '30', label: 'Not seen in 30 days' },
  { value: '90', label: 'Not seen in 90 days' },
  { value: '180', label: 'Not seen in 6 months' },
  { value: '365', label: 'Not seen in a year' },
];

export function viewerProfilePath(username: string): string {
  return `/community/viewers/edit?name=${encodeURIComponent(username)}`;
}

export function ViewersPage() {
  return (
    <AdminAccessGuard role="moderator">
      <ViewersContent />
    </AdminAccessGuard>
  );
}

function ViewersContent() {
  const { canViewIpData } = useAppBootstrap();

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Stack gap={2}>
          <Group gap="xs">
            <Users size={26} color="var(--ptb-primary)" />
            <Title order={2}>Viewers</Title>
            <HelpButton topic="viewers" />
          </Group>
          <Text size="xs" c="dimmed">
            Look up viewers to see their profile, chat history, and activity.
          </Text>
        </Stack>
        <ViewerSearchCard />
        <RolesCard />
        {canViewIpData && <SharedIpCard />}
      </Stack>
    </Container>
  );
}

function ViewerSearchCard() {
  const [input, setInput] = useState('');
  const [submitted, setSubmitted] = useState('');

  const query = useQuery({
    queryKey: ['admin-viewers-search', submitted],
    queryFn: ({ signal }) => searchViewers(submitted, signal),
    enabled: submitted.length >= VIEWER_SEARCH_MIN,
  });

  const trimmed = input.trim();
  const inputError =
    trimmed.length > 0 && trimmed.length < VIEWER_SEARCH_MIN ? `Enter at least ${VIEWER_SEARCH_MIN} characters.` : null;

  const submit = (e: FormEvent) => {
    e.preventDefault();
    if (trimmed.length < VIEWER_SEARCH_MIN) return;
    if (trimmed === submitted) void query.refetch();
    else setSubmitted(trimmed);
  };

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <form onSubmit={submit}>
          <Group align="flex-start" gap="sm">
            <TextInput
              flex={1}
              maw={420}
              placeholder="Search by username or display name"
              leftSection={<Search size={14} />}
              value={input}
              onChange={(e) => setInput(e.currentTarget.value)}
              maxLength={VIEWER_SEARCH_MAX}
              error={inputError}
              aria-label="Search viewers"
            />
            <Button type="submit" disabled={trimmed.length < VIEWER_SEARCH_MIN} loading={query.isFetching}>
              Search
            </Button>
          </Group>
        </form>

        {!submitted ? (
          <Text size="sm" c="dimmed" ta="center" py="lg">
            Enter {VIEWER_SEARCH_MIN} to {VIEWER_SEARCH_MAX} characters to search for a viewer.
          </Text>
        ) : query.isLoading ? (
          <Skeleton height={200} />
        ) : query.isError && !query.data ? (
          <QueryErrorAlert title="Could not search viewers" error={query.error} onRetry={() => void query.refetch()} />
        ) : query.data && query.data.items.length === 0 ? (
          <Text size="sm" c="dimmed" ta="center" py="lg">
            No viewers found matching '{submitted}'.
          </Text>
        ) : query.data ? (
          <>
            {query.data.truncated && (
              <Alert color="ptbInfo" variant="light">
                Showing the {query.data.items.length} most recently seen matches. Refine your search to narrow the results.
              </Alert>
            )}
            <ViewerResultsTable items={query.data.items} />
          </>
        ) : null}
      </Stack>
    </Card>
  );
}

function RolesCard() {
  const queryClient = useQueryClient();
  const { isEditorOrStreamer } = useAppBootstrap();
  const [role, setRole] = useState<RoleFilter>('all');
  const [notSeenDays, setNotSeenDays] = useState('0');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [confirmRemove, setConfirmRemove] = useState<ViewerSummaryDto | null>(null);

  const query = useQuery({ queryKey: ROLES_KEY, queryFn: ({ signal }) => fetchViewersWithRoles(signal) });

  const removeMutation = useMutation({
    mutationFn: (viewer: ViewerSummaryDto) => removeViewerVip(viewer.id),
    onSuccess: (_, viewer) => {
      setConfirmRemove(null);
      notifications.show({ title: 'VIP removed', message: `${viewer.displayName || viewer.username} is no longer a VIP.`, color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ROLES_KEY });
      void queryClient.invalidateQueries({ queryKey: ['admin-viewers-search'] });
    },
    onError: (err) =>
      notifications.show({ title: 'Remove VIP failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const updateMutation = useMutation({
    mutationFn: updateViewerRoles,
    onSuccess: () => {
      notifications.show({ title: 'Roles updated', message: 'Roles are up to date with Twitch.', color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ROLES_KEY });
      void queryClient.invalidateQueries({ queryKey: ['admin-viewers-search'] });
    },
    onError: (err) =>
      notifications.show({ title: 'Update Roles failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const filtered = useMemo(() => {
    const days = Number(notSeenDays);
    const cutoff = query.dataUpdatedAt - days * 24 * 3600 * 1000;
    return (query.data ?? []).filter(
      (v) =>
        (role === 'all' ||
          (role === 'mod' && v.isModerator) ||
          (role === 'vip' && v.isVip) ||
          (role === 'sub' && v.isSubscriber)) &&
        (days === 0 || !v.lastSeenUtc || Date.parse(v.lastSeenUtc) < cutoff),
    );
  }, [query.data, query.dataUpdatedAt, role, notSeenDays]);
  const totalPages = Math.max(1, Math.ceil(filtered.length / pageSize));
  const safePage = Math.min(page, totalPages);
  const pageRows = filtered.slice((safePage - 1) * pageSize, safePage * pageSize);
  const count = (pick: (v: ViewerSummaryDto) => boolean) => (query.data ?? []).filter(pick).length;

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group justify="space-between" wrap="wrap" gap="sm">
          <Stack gap={2}>
            <Group gap="xs">
              <ShieldCheck size={18} color="var(--ptb-primary)" />
              <Text fw={700}>Moderators, VIPs &amp; Subscribers</Text>
              {query.data && <Badge variant="light">{query.data.length}</Badge>}
            </Group>
            <Text size="xs" c="dimmed">
              Everyone with a role, most recently seen first. Roles are checked with Twitch every hour, or when you click Update Roles.
            </Text>
          </Stack>
          <Group gap="xs">
            <SegmentedControl
              size="xs"
              value={role}
              onChange={(v) => {
                setRole(v as RoleFilter);
                setPage(1);
              }}
              data={[
                { value: 'all', label: 'All' },
                { value: 'mod', label: `Mods (${count((v) => v.isModerator)})` },
                { value: 'vip', label: `VIPs (${count((v) => v.isVip)})` },
                { value: 'sub', label: `Subs (${count((v) => v.isSubscriber)})` },
              ]}
            />
            <NativeSelect
              size="xs"
              w={190}
              data={NOT_SEEN_OPTIONS}
              value={notSeenDays}
              onChange={(e) => {
                setNotSeenDays(e.currentTarget.value);
                setPage(1);
              }}
              aria-label="Last seen filter"
            />
            {isEditorOrStreamer && (
              <Button
                size="xs"
                variant="light"
                leftSection={<RefreshCw size={14} />}
                loading={updateMutation.isPending}
                onClick={() => updateMutation.mutate()}
              >
                Update Roles
              </Button>
            )}
          </Group>
        </Group>

        {query.isLoading ? (
          <Skeleton height={200} />
        ) : query.isError && !query.data ? (
          <QueryErrorAlert title="Could not load viewers with roles" error={query.error} onRetry={() => void query.refetch()} />
        ) : filtered.length === 0 ? (
          <Text size="sm" c="dimmed" ta="center" py="lg">
            No one matches these filters.
          </Text>
        ) : (
          <>
            <ViewerResultsTable items={pageRows} onRemoveVip={isEditorOrStreamer ? setConfirmRemove : undefined} />
            <TablePaginationFooter
              page={safePage}
              pageSize={pageSize}
              totalCount={filtered.length}
              onPageChange={setPage}
              onPageSizeChange={(size) => {
                setPageSize(size);
                setPage(1);
              }}
              compact
              labelPrefix="viewers"
            />
          </>
        )}
      </Stack>

      <ConfirmDialog
        opened={confirmRemove !== null}
        title="Remove VIP"
        message={
          confirmRemove
            ? `Remove VIP from ${confirmRemove.displayName || confirmRemove.username} on Twitch? This changes your channel right away; you can give VIP back on Twitch.`
            : ''
        }
        confirmLabel="Remove VIP"
        pending={removeMutation.isPending}
        onConfirm={() => confirmRemove && removeMutation.mutate(confirmRemove)}
        onClose={() => setConfirmRemove(null)}
      />
    </Card>
  );
}

function ViewerResultsTable({
  items,
  onRemoveVip,
}: {
  items: ViewerSummaryDto[];
  onRemoveVip?: (viewer: ViewerSummaryDto) => void;
}) {
  return (
    <Table.ScrollContainer minWidth={680}>
      <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
        <Table.Thead>
          <Table.Tr>
            <Table.Th>Viewer</Table.Th>
            <Table.Th>Title</Table.Th>
            <Table.Th>Status</Table.Th>
            <Table.Th>Last Seen</Table.Th>
            <Table.Th ta="right">Actions</Table.Th>
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {items.map((v) => (
            <Table.Tr key={v.id}>
              <Table.Td>
                <Group gap="sm" wrap="nowrap">
                  <Avatar size="sm" radius="xl" color="ptbPrimary">
                    {(v.displayName || v.username).charAt(0).toUpperCase()}
                  </Avatar>
                  <Stack gap={0}>
                    <Anchor component={Link} to={viewerProfilePath(v.username)} size="sm" fw={600}>
                      {v.displayName || v.username}
                    </Anchor>
                    {v.displayName && v.displayName.toLowerCase() !== v.username.toLowerCase() && (
                      <Text size="xs" c="dimmed">{v.username}</Text>
                    )}
                  </Stack>
                </Group>
              </Table.Td>
              <Table.Td>
                {v.title ? <Badge variant="light" color="ptbSecondary">{v.title}</Badge> : <Text size="sm" c="dimmed">None</Text>}
              </Table.Td>
              <Table.Td>
                <Group gap={4}>
                  <Badge size="sm" variant="light" color={v.isSubscriber ? 'ptbPrimary' : 'gray'}>
                    {v.isSubscriber ? 'Subscriber' : 'Viewer'}
                  </Badge>
                  {v.isModerator && <Badge size="sm" variant="outline" color="ptbSuccess">Mod</Badge>}
                  {v.isVip && <Badge size="sm" variant="outline" color="ptbSecondary">VIP</Badge>}
                </Group>
              </Table.Td>
              <Table.Td><RelativeTime value={v.lastSeenUtc} /></Table.Td>
              <Table.Td ta="right">
                <Group gap="xs" justify="flex-end" wrap="nowrap">
                  {onRemoveVip && v.isVip && (
                    <Button size="xs" variant="subtle" color="ptbError" leftSection={<StarOff size={14} />} onClick={() => onRemoveVip(v)}>
                      Remove VIP
                    </Button>
                  )}
                  <Button size="xs" variant="light" leftSection={<UserRound size={14} />} component={Link} to={viewerProfilePath(v.username)}>
                    View Profile
                  </Button>
                </Group>
              </Table.Td>
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
    </Table.ScrollContainer>
  );
}

function SharedIpCard() {
  const queryClient = useQueryClient();
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [confirmExclude, setConfirmExclude] = useState<string | null>(null);

  const query = useQuery({ queryKey: SHARED_IPS_KEY, queryFn: ({ signal }) => fetchSharedIps(signal) });
  const pairs = useMemo(() => query.data ?? [], [query.data]);

  const excludeMutation = useMutation({
    mutationFn: (username: string) => addGiveawayExclusion({ username, reason: 'Shared IP account' }),
    onSuccess: (_, username) => {
      setConfirmExclude(null);
      notifications.show({ title: 'Excluded', message: `'${username}' excluded from giveaways.`, color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: SHARED_IPS_KEY });
    },
    onError: (err) =>
      notifications.show({ title: 'Exclude Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return term ? pairs.filter((p) => p.user1.toLowerCase().includes(term) || p.user2.toLowerCase().includes(term)) : pairs;
  }, [pairs, search]);
  const totalPages = Math.max(1, Math.ceil(filtered.length / pageSize));
  const safePage = Math.min(page, totalPages);
  const pageRows = filtered.slice((safePage - 1) * pageSize, safePage * pageSize);

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group justify="space-between" wrap="wrap" gap="sm">
          <Stack gap={2}>
            <Group gap="xs">
              <Network size={18} color="var(--mantine-color-ptbWarning-6)" />
              <Text fw={700}>Shared IP Accounts</Text>
              {query.data && <Badge variant="light">{pairs.length}</Badge>}
            </Group>
            <Text size="xs" c="dimmed">
              Pairs of accounts seen communicating from the same IP address. Useful for identifying alternate accounts and managing giveaway eligibility.
            </Text>
          </Stack>
          <TextInput
            size="xs"
            w={240}
            placeholder="Filter accounts"
            leftSection={<Search size={14} />}
            value={search}
            onChange={(e) => {
              setSearch(e.currentTarget.value);
              setPage(1);
            }}
            aria-label="Filter shared IP accounts"
          />
        </Group>

        {query.isLoading ? (
          <Skeleton height={200} />
        ) : query.isError && !query.data ? (
          <QueryErrorAlert title="Could not load shared IP accounts" error={query.error} onRetry={() => void query.refetch()} />
        ) : filtered.length === 0 ? (
          <Text size="sm" c="dimmed" ta="center" py="lg">
            {pairs.length === 0 ? 'No duplicate IP records found.' : 'No shared IP accounts match your filter.'}
          </Text>
        ) : (
          <>
            <Table.ScrollContainer minWidth={620}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Account 1</Table.Th>
                    <Table.Th>Giveaway Status</Table.Th>
                    <Table.Th>Account 2</Table.Th>
                    <Table.Th>Giveaway Status</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {pageRows.map((p) => (
                    <SharedIpRow key={`${p.user1}|${p.user2}`} pair={p} onExclude={setConfirmExclude} />
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
            <TablePaginationFooter
              page={safePage}
              pageSize={pageSize}
              totalCount={filtered.length}
              onPageChange={setPage}
              onPageSizeChange={(size) => {
                setPageSize(size);
                setPage(1);
              }}
              compact
              labelPrefix="shared IP accounts"
            />
          </>
        )}
      </Stack>

      <ConfirmDialog
        opened={confirmExclude !== null}
        title="Exclude From Giveaways"
        message={confirmExclude ? `Exclude '${confirmExclude}' from giveaways? You can remove the exclusion from Giveaway Exclusions.` : ''}
        confirmLabel="Exclude"
        pending={excludeMutation.isPending}
        onConfirm={() => confirmExclude && excludeMutation.mutate(confirmExclude)}
        onClose={() => setConfirmExclude(null)}
      />
    </Card>
  );
}

function SharedIpRow({ pair, onExclude }: { pair: SharedIpPairDto; onExclude: (username: string) => void }) {
  return (
    <Table.Tr>
      <Table.Td><AccountLink username={pair.user1} /></Table.Td>
      <Table.Td><GiveawayStatus username={pair.user1} excluded={pair.user1Excluded} onExclude={onExclude} /></Table.Td>
      <Table.Td><AccountLink username={pair.user2} /></Table.Td>
      <Table.Td><GiveawayStatus username={pair.user2} excluded={pair.user2Excluded} onExclude={onExclude} /></Table.Td>
    </Table.Tr>
  );
}

function AccountLink({ username }: { username: string }) {
  return (
    <Anchor component={Link} to={viewerProfilePath(username)} size="sm" fw={600}>
      <Group gap={4} wrap="nowrap">
        <UserRound size={14} />
        {username}
      </Group>
    </Anchor>
  );
}

function GiveawayStatus({ username, excluded, onExclude }: { username: string; excluded: boolean; onExclude: (username: string) => void }) {
  if (excluded) {
    return (
      <Badge size="sm" variant="light" color="ptbError" leftSection={<Ban size={11} />}>
        Excluded
      </Badge>
    );
  }
  return (
    <Group gap={4} wrap="nowrap">
      <Badge size="sm" variant="light" color="ptbSuccess" leftSection={<CircleCheck size={11} />}>
        Eligible
      </Badge>
      <Tooltip label="Exclude from giveaways">
        <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => onExclude(username)} aria-label={`Exclude ${username} from giveaways`}>
          <Ban size={14} />
        </ActionIcon>
      </Tooltip>
    </Group>
  );
}
