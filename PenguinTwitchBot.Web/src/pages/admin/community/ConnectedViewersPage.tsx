import {
  ActionIcon,
  Badge,
  Card,
  Code,
  Container,
  Group,
  SimpleGrid,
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
import { LogOut, MonitorSmartphone, Puzzle, Search, UserRound } from 'lucide-react';
import { useMemo, useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import {
  fetchConnectedViewers,
  revokeSession,
  type ExtensionSessionDto,
  type WebSessionDto,
} from '../../../api/communityAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { RelativeTime } from '../../../components/RelativeTime';
import { StatTile } from '../../../components/StatTile';
import { useAppBootstrap } from '../../../hooks/useAppBootstrap';
import { HelpButton } from '../../../components/help/HelpButton';

const QUERY_KEY = ['admin-connected-viewers'];
export const CONNECTED_VIEWERS_REFRESH_MS = 5000;

function profilePath(username: string): string {
  return `/community/viewers/edit?name=${encodeURIComponent(username)}`;
}

export function ConnectedViewersPage() {
  return (
    <AdminAccessGuard role="moderator">
      <ConnectedViewersContent />
    </AdminAccessGuard>
  );
}

function ConnectedViewersContent() {
  const queryClient = useQueryClient();
  const { user, canViewIpData } = useAppBootstrap();
  const [webSearch, setWebSearch] = useState('');
  const [extSearch, setExtSearch] = useState('');
  const [confirmRevoke, setConfirmRevoke] = useState<WebSessionDto | null>(null);

  const query = useQuery({
    queryKey: QUERY_KEY,
    queryFn: ({ signal }) => fetchConnectedViewers(signal),
    refetchInterval: CONNECTED_VIEWERS_REFRESH_MS,
  });

  const revokeMutation = useMutation({
    mutationFn: (session: WebSessionDto) => revokeSession(session.userId),
    onSuccess: (_, session) => {
      setConfirmRevoke(null);
      notifications.show({
        title: 'Session Revoked',
        message: `${session.username || 'User'} was signed out and must sign in again.`,
        color: 'ptbSuccess',
      });
      void queryClient.invalidateQueries({ queryKey: QUERY_KEY });
    },
    onError: (err) =>
      notifications.show({ title: 'Revoke Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const webSessions = useMemo(() => query.data?.webSessions ?? [], [query.data]);
  const extSessions = useMemo(() => query.data?.extensionSessions ?? [], [query.data]);

  const filteredWeb = useMemo(() => {
    const term = webSearch.trim().toLowerCase();
    if (!term) return webSessions;
    return webSessions.filter(
      (s) => s.username.toLowerCase().includes(term) || s.lastPage.toLowerCase().includes(term) || (s.ip ?? '').toLowerCase().includes(term)
    );
  }, [webSessions, webSearch]);

  const filteredExt = useMemo(() => {
    const term = extSearch.trim().toLowerCase();
    if (!term) return extSessions;
    return extSessions.filter((s) =>
      [s.username ?? '', s.shortOpaqueId, s.role, s.lastFeature, s.ip ?? ''].some((v) => v.toLowerCase().includes(term))
    );
  }, [extSessions, extSearch]);

  const signedInWeb = new Set(webSessions.filter((s) => s.userId).map((s) => s.userId)).size;
  const sharedExt = extSessions.filter((s) => s.isIdentityShared).length;
  const isSelf = (s: WebSessionDto) => !!user?.userId && s.userId === user.userId;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Stack gap={2}>
          <Group gap="xs">
            <MonitorSmartphone size={26} color="var(--ptb-primary)" />
            <Title order={2}>Connected Viewers</Title>
            <HelpButton topic="connected-viewers" />
          </Group>
          <Text size="xs" c="dimmed">
            People currently using the website and the Twitch extension. Refreshes every {CONNECTED_VIEWERS_REFRESH_MS / 1000} seconds.
          </Text>
        </Stack>

        {query.isLoading ? (
          <Skeleton height={320} />
        ) : query.isError && !query.data ? (
          <QueryErrorAlert title="Could not load connected viewers" error={query.error} onRetry={() => void query.refetch()} />
        ) : (
          <>
            <SimpleGrid cols={{ base: 2, md: 4 }} spacing="sm">
              <StatTile label="Web Sessions" value={webSessions.length} />
              <StatTile label="Signed-In Web Users" value={signedInWeb} />
              <StatTile label="Extension Users" value={extSessions.length} />
              <StatTile label="Identity Shared" value={sharedExt} hint="extension users sharing identity" />
            </SimpleGrid>

            <SessionCard
              icon={<MonitorSmartphone size={18} />}
              title="Web Sessions"
              count={webSessions.length}
              search={webSearch}
              onSearch={setWebSearch}
              searchLabel="Search web sessions"
            >
              {filteredWeb.length === 0 ? (
                <Text size="sm" c="dimmed" ta="center" py="lg">
                  {webSessions.length === 0 ? 'No one is connected to the website right now.' : 'No web sessions match your search.'}
                </Text>
              ) : (
                <Table.ScrollContainer minWidth={760}>
                  <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <Table.Th>User</Table.Th>
                        <Table.Th>Page</Table.Th>
                        <Table.Th>Last Active</Table.Th>
                        {canViewIpData && <Table.Th>IP</Table.Th>}
                        <Table.Th ta="right">Actions</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {filteredWeb.map((s) => (
                        <Table.Tr key={s.sessionId}>
                          <Table.Td>
                            <Group gap={6} wrap="nowrap">
                              {s.username ? (
                                <Text size="sm" fw={600}>{s.displayName || s.username}</Text>
                              ) : (
                                <Text size="sm" c="dimmed">Anonymous</Text>
                              )}
                              {isSelf(s) && <Badge size="xs" variant="light">You</Badge>}
                            </Group>
                          </Table.Td>
                          <Table.Td><Code>{s.lastPage}</Code></Table.Td>
                          <Table.Td><RelativeTime value={s.lastSeenUtc} /></Table.Td>
                          {canViewIpData && <Table.Td><Text size="sm" ff="monospace">{s.ip}</Text></Table.Td>}
                          <Table.Td ta="right">
                            <Group gap={4} justify="flex-end" wrap="nowrap">
                              {s.username && (
                                <Tooltip label="View profile">
                                  <ActionIcon size="sm" variant="subtle" component={Link} to={profilePath(s.username)} aria-label={`View profile of ${s.username}`}>
                                    <UserRound size={15} />
                                  </ActionIcon>
                                </Tooltip>
                              )}
                              {s.userId && (
                                <Tooltip label="Sign out and force re-login">
                                  <ActionIcon
                                    size="sm"
                                    variant="subtle"
                                    color="ptbError"
                                    onClick={() => setConfirmRevoke(s)}
                                    aria-label={`Sign out ${s.username || s.userId}`}
                                  >
                                    <LogOut size={15} />
                                  </ActionIcon>
                                </Tooltip>
                              )}
                            </Group>
                          </Table.Td>
                        </Table.Tr>
                      ))}
                    </Table.Tbody>
                  </Table>
                </Table.ScrollContainer>
              )}
            </SessionCard>

            <SessionCard
              icon={<Puzzle size={18} />}
              title="Extension Users"
              count={extSessions.length}
              search={extSearch}
              onSearch={setExtSearch}
              searchLabel="Search extension users"
            >
              {filteredExt.length === 0 ? (
                <Text size="sm" c="dimmed" ta="center" py="lg">
                  {extSessions.length === 0 ? 'No one is using the Twitch extension right now.' : 'No extension users match your search.'}
                </Text>
              ) : (
                <Table.ScrollContainer minWidth={960}>
                  <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <Table.Th>User</Table.Th>
                        <Table.Th>Identity</Table.Th>
                        <Table.Th>Last Feature</Table.Th>
                        <Table.Th>Connected</Table.Th>
                        <Table.Th>Last Active</Table.Th>
                        {canViewIpData && <Table.Th>IP</Table.Th>}
                        <Table.Th ta="right">Actions</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {filteredExt.map((s) => (
                        <ExtensionRow key={s.sessionKey} session={s} showIp={canViewIpData} />
                      ))}
                    </Table.Tbody>
                  </Table>
                </Table.ScrollContainer>
              )}
            </SessionCard>
          </>
        )}
      </Stack>

      <ConfirmDialog
        opened={confirmRevoke !== null}
        title="Sign Out User"
        message={
          confirmRevoke
            ? isSelf(confirmRevoke)
              ? 'This is your own session. You will be signed out immediately and must sign in again.'
              : `Sign out ${confirmRevoke.username || confirmRevoke.userId}? They will have to sign in again.`
            : ''
        }
        confirmLabel="Sign Out"
        pending={revokeMutation.isPending}
        onConfirm={() => confirmRevoke && revokeMutation.mutate(confirmRevoke)}
        onClose={() => setConfirmRevoke(null)}
      />
    </Container>
  );
}

interface SessionCardProps {
  icon: ReactNode;
  title: string;
  count: number;
  search: string;
  onSearch: (value: string) => void;
  searchLabel: string;
  children: ReactNode;
}

function SessionCard({ icon, title, count, search, onSearch, searchLabel, children }: SessionCardProps) {
  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group justify="space-between" wrap="wrap" gap="sm">
          <Group gap="xs">
            {icon}
            <Text fw={700}>{title}</Text>
            <Badge variant="light">{count}</Badge>
          </Group>
          <TextInput
            size="xs"
            w={240}
            placeholder="Search"
            leftSection={<Search size={14} />}
            value={search}
            onChange={(e) => onSearch(e.currentTarget.value)}
            aria-label={searchLabel}
          />
        </Group>
        {children}
      </Stack>
    </Card>
  );
}

function ExtensionRow({ session: s, showIp }: { session: ExtensionSessionDto; showIp: boolean }) {
  return (
    <Table.Tr>
      <Table.Td>
        <Group gap={6} wrap="nowrap">
          {s.username ? (
            <Text size="sm" fw={600}>{s.displayName || s.username}</Text>
          ) : (
            <Text size="sm" c="dimmed">Anonymous <Text span size="xs" ff="monospace">({s.shortOpaqueId})</Text></Text>
          )}
          {s.role.toLowerCase() !== 'viewer' && (
            <Badge size="xs" variant="outline" tt="capitalize">{s.role}</Badge>
          )}
        </Group>
      </Table.Td>
      <Table.Td>
        <Badge size="xs" variant="light" color={s.isIdentityShared ? 'ptbSuccess' : 'gray'}>
          {s.isIdentityShared ? 'Shared' : 'Anonymous'}
        </Badge>
      </Table.Td>
      <Table.Td><Text size="sm">{s.lastFeature}</Text></Table.Td>
      <Table.Td><RelativeTime value={s.firstSeenUtc} /></Table.Td>
      <Table.Td>
        <Stack gap={0}>
          <RelativeTime value={s.lastSeenUtc} />
          <Text size="xs" c="dimmed">{s.requestCount.toLocaleString()} requests</Text>
        </Stack>
      </Table.Td>
      {showIp && (
        <Table.Td>
          {s.ip ? <Text size="sm" ff="monospace">{s.ip}</Text> : <Text size="sm" c="dimmed">Unknown</Text>}
        </Table.Td>
      )}
      <Table.Td ta="right">
        {s.hasProfile && s.username && (
          <Tooltip label="View profile">
            <ActionIcon size="sm" variant="subtle" component={Link} to={profilePath(s.username)} aria-label={`View profile of ${s.username}`}>
              <UserRound size={15} />
            </ActionIcon>
          </Tooltip>
        )}
      </Table.Td>
    </Table.Tr>
  );
}
