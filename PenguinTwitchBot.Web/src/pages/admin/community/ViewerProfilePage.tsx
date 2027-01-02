import {
  Alert,
  Anchor,
  Avatar,
  Badge,
  Button,
  Card,
  Code,
  Container,
  Group,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Tabs,
  Text,
  TextInput,
  Timeline,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  ArrowLeft,
  CalendarDays,
  Clock,
  ExternalLink,
  Fingerprint,
  Gem,
  Heart,
  IdCard,
  LogOut,
  MessageSquare,
  Radio,
  Save,
  Shield,
  ShieldAlert,
  Star,
  UserPlus,
  UserRound,
} from 'lucide-react';
import { useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { ApiError } from '../../../api/client';
import {
  fetchViewerById,
  fetchViewerByName,
  fetchViewerChat,
  fetchViewerIpLogs,
  revokeSession,
  updateViewerTitle,
  VIEWER_TITLE_MAX,
  type IpLogDto,
  type ViewerNameChangeDto,
  type ViewerProfileDto,
} from '../../../api/communityAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { HelpButton } from '../../../components/help/HelpButton';
import { RelativeTime } from '../../../components/RelativeTime';
import { StatTile } from '../../../components/StatTile';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';
import { useAppBootstrap } from '../../../hooks/useAppBootstrap';
import { formatSubTier } from './subscriberFormat';
import { viewerProfilePath } from './ViewersPage';

const PROFILE_KEY = 'admin-viewer-profile';

export function ViewerProfilePage() {
  return (
    <AdminAccessGuard role="moderator">
      <ViewerProfileContent />
    </AdminAccessGuard>
  );
}

function BackLink() {
  return (
    <Anchor component={Link} to="/community/viewers" size="sm">
      <Group gap={4}>
        <ArrowLeft size={14} />
        Back to Viewers
      </Group>
    </Anchor>
  );
}

function ViewerProfileContent() {
  const [params] = useSearchParams();
  const id = params.get('id')?.trim() ?? '';
  const name = params.get('name')?.trim() ?? '';
  const lookup = id || name;

  const query = useQuery({
    queryKey: [PROFILE_KEY, id ? 'id' : 'name', lookup.toLowerCase()],
    queryFn: ({ signal }) => (id ? fetchViewerById(id, signal) : fetchViewerByName(name, signal)),
    enabled: lookup.length > 0,
    retry: (count, err) => !(err instanceof ApiError && (err.status === 404 || err.status === 400)) && count < 2,
  });

  const notFound = query.error instanceof ApiError && (query.error.status === 404 || query.error.status === 400);

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between">
          <BackLink />
          <HelpButton topic="viewers" />
        </Group>
        {!lookup ? (
          <Alert color="ptbWarning" title="No viewer selected">
            Search for a viewer from the Viewers page to open their profile.
          </Alert>
        ) : query.isLoading ? (
          <Skeleton height={360} />
        ) : notFound ? (
          <Alert color="ptbWarning" title="Viewer not found">
            No viewer named '{lookup}' was found.
          </Alert>
        ) : query.isError && !query.data ? (
          <QueryErrorAlert title="Could not load viewer" error={query.error} onRetry={() => void query.refetch()} />
        ) : query.data ? (
          <ProfileView key={query.data.id} viewer={query.data} />
        ) : null}
      </Stack>
    </Container>
  );
}

function ProfileView({ viewer }: { viewer: ViewerProfileDto }) {
  const { canViewIpData, user, isStreamer } = useAppBootstrap();
  const display = viewer.displayName || viewer.username;
  const topPoints = viewer.points.slice(0, 2);
  const [confirmSignOut, setConfirmSignOut] = useState(false);
  const isSelf = !!user?.userId && viewer.userId === user.userId;
  const canSignOut = !!viewer.userId && (isStreamer || !viewer.isBroadcaster);

  const signOutMutation = useMutation({
    mutationFn: () => revokeSession(viewer.userId),
    onSuccess: () => {
      setConfirmSignOut(false);
      notifications.show({
        title: 'Signed Out',
        message: `${display} was signed out everywhere and must sign in again.`,
        color: 'ptbSuccess',
      });
    },
    onError: (err) =>
      notifications.show({ title: 'Sign Out Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  return (
    <>
      <Card withBorder className="ptb-surface" padding="lg">
        <Group gap="lg" wrap="wrap">
          <Avatar size={72} radius="xl" color="ptbPrimary">
            {display.charAt(0).toUpperCase() || 'U'}
          </Avatar>
          <Stack gap={6} flex={1}>
            <Group gap="sm" wrap="wrap">
              <Title order={2}>{display}</Title>
              <Text c="dimmed">@{viewer.username}</Text>
              {viewer.title && <Badge variant="outline" color="ptbInfo">{viewer.title}</Badge>}
            </Group>
            <Group gap={6} wrap="wrap">
              {viewer.isBroadcaster && <Badge leftSection={<Radio size={11} />} color="ptbSecondary">Broadcaster</Badge>}
              {viewer.isModerator && <Badge leftSection={<Shield size={11} />} color="ptbPrimary">Moderator</Badge>}
              {viewer.isVip && <Badge leftSection={<Gem size={11} />} color="ptbWarning">VIP</Badge>}
              {viewer.isSubscriber && <Badge leftSection={<Star size={11} />} color="ptbSuccess">Subscriber</Badge>}
            </Group>
          </Stack>
          <Button
            variant="light"
            component="a"
            href={`https://twitch.tv/${encodeURIComponent(viewer.username)}`}
            target="_blank"
            rel="noopener noreferrer"
            rightSection={<ExternalLink size={14} />}
          >
            Twitch
          </Button>
          {canSignOut && (
            <Button
              variant="light"
              color="ptbError"
              leftSection={<LogOut size={14} />}
              onClick={() => setConfirmSignOut(true)}
            >
              Sign Out Everywhere
            </Button>
          )}
        </Group>
      </Card>

      <ConfirmDialog
        opened={confirmSignOut}
        title="Sign Out Everywhere"
        message={
          isSelf
            ? 'This is your own account. You will be signed out immediately and must sign in again.'
            : `Sign out ${display} on every device? They will have to sign in again.`
        }
        confirmLabel="Sign Out"
        pending={signOutMutation.isPending}
        onConfirm={() => signOutMutation.mutate()}
        onClose={() => setConfirmSignOut(false)}
      />

      <SimpleGrid cols={{ base: 1, xs: 2, md: 3 + Math.max(1, topPoints.length) }} spacing="sm">
        <StatTile
          label="Chat Messages"
          value={(viewer.messages?.value ?? 0).toLocaleString()}
          hint={`Rank: ${viewer.messages ? `#${viewer.messages.rank}` : '-'}`}
        />
        <StatTile
          label="Watch Time"
          value={viewer.watchTime || '0s'}
          hint={`Rank: ${viewer.watchTimeSeconds ? `#${viewer.watchTimeSeconds.rank}` : '-'}`}
        />
        {topPoints.length === 0 ? (
          <StatTile label="Points" value="-" hint="No points records" />
        ) : (
          topPoints.map((p) => (
            <StatTile key={p.pointTypeId} label={p.pointTypeName} value={p.points.toLocaleString()} hint={`Rank: #${p.rank}`} />
          ))
        )}
        <StatTile
          label="Last Seen"
          value={<RelativeTime value={viewer.lastSeenUtc} size="xl" fw={700} />}
          hint={viewer.followedUtc ? `Followed ${new Date(viewer.followedUtc).toLocaleDateString()}` : 'Not following'}
        />
      </SimpleGrid>

      <Card withBorder className="ptb-surface" padding="md">
        <Tabs defaultValue="profile" keepMounted={false}>
          <Tabs.List mb="md">
            <Tabs.Tab value="profile" leftSection={<IdCard size={14} />}>Profile</Tabs.Tab>
            <Tabs.Tab value="chat" leftSection={<MessageSquare size={14} />}>Chat History</Tabs.Tab>
            {canViewIpData && (
              <Tabs.Tab value="ip" leftSection={<ShieldAlert size={14} />}>IP & Security</Tabs.Tab>
            )}
          </Tabs.List>
          <Tabs.Panel value="profile">
            <SimpleGrid cols={{ base: 1, md: 2 }} spacing="lg">
              <TitleEditor key={`${viewer.id}:${viewer.title}`} viewer={viewer} />
              <AccountTimeline viewer={viewer} />
            </SimpleGrid>
            <NameHistory changes={viewer.nameHistory} />
          </Tabs.Panel>
          <Tabs.Panel value="chat">
            <ChatHistory viewerId={viewer.id} />
          </Tabs.Panel>
          {canViewIpData && (
            <Tabs.Panel value="ip">
              <IpSecurity viewerId={viewer.id} />
            </Tabs.Panel>
          )}
        </Tabs>
      </Card>
    </>
  );
}

function TitleEditor({ viewer }: { viewer: ViewerProfileDto }) {
  const queryClient = useQueryClient();
  const [title, setTitle] = useState(viewer.title);
  const trimmed = title.trim();
  const dirty = trimmed !== viewer.title;
  const tooLong = trimmed.length > VIEWER_TITLE_MAX;

  const mutation = useMutation({
    mutationFn: () => updateViewerTitle(viewer.id, trimmed),
    onSuccess: () => {
      notifications.show({ title: 'Saved', message: `Title for ${viewer.username} updated.`, color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: [PROFILE_KEY] });
    },
    onError: (err) =>
      notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  return (
    <Stack gap="sm">
      <Text fw={700}>Custom Title</Text>
      <TextInput
        label="Title"
        description="Display title or nickname for this viewer in bot interactions."
        value={title}
        onChange={(e) => setTitle(e.currentTarget.value)}
        maxLength={VIEWER_TITLE_MAX}
        error={tooLong ? `Titles are limited to ${VIEWER_TITLE_MAX} characters.` : null}
        disabled={mutation.isPending}
        rightSection={<Text size="xs" c="dimmed">{trimmed.length}</Text>}
        rightSectionWidth={40}
      />
      <Group>
        <Button
          leftSection={<Save size={14} />}
          onClick={() => mutation.mutate()}
          loading={mutation.isPending}
          disabled={!dirty || tooLong}
        >
          Save Title
        </Button>
        {dirty && (
          <Button variant="subtle" onClick={() => setTitle(viewer.title)} disabled={mutation.isPending}>
            Reset
          </Button>
        )}
      </Group>
    </Stack>
  );
}

function AccountTimeline({ viewer }: { viewer: ViewerProfileDto }) {
  const sub = viewer.subscription;
  return (
    <Stack gap="sm">
      <Text fw={700}>Account Timeline</Text>
      <Timeline bulletSize={22} lineWidth={2}>
        <Timeline.Item bullet={<Fingerprint size={12} />} title="Twitch ID">
          <Code>{viewer.userId || 'Unknown'}</Code>
        </Timeline.Item>
        <Timeline.Item bullet={<UserPlus size={12} />} title="Account Created">
          <RelativeTime value={viewer.accountCreatedUtc} emptyLabel="Unknown" dateOnly />
        </Timeline.Item>
        <Timeline.Item bullet={<Heart size={12} />} title="Followed">
          <RelativeTime value={viewer.followedUtc} emptyLabel="Not following" dateOnly />
        </Timeline.Item>
        <Timeline.Item bullet={<Star size={12} />} title="Last Subscribed">
          <RelativeTime value={sub?.lastSubUtc ?? null} emptyLabel="Never subscribed" dateOnly />
          {sub && (
            <Text size="xs" c="dimmed">
              {sub.totalMonths} {sub.totalMonths === 1 ? 'month' : 'months'} total, {sub.consecutiveMonths} consecutive,{' '}
              {formatSubTier(sub.tier)}
              {sub.isGift ? `, gifted${sub.gifterName ? ` by ${sub.gifterName}` : ''}` : ''}
              {!sub.isActive ? ' (ended)' : ''}
            </Text>
          )}
        </Timeline.Item>
        <Timeline.Item bullet={<CalendarDays size={12} />} title="Last Seen">
          <RelativeTime value={viewer.lastSeenUtc} />
        </Timeline.Item>
      </Timeline>
    </Stack>
  );
}

function NameHistory({ changes }: { changes: ViewerNameChangeDto[] }) {
  return (
    <Stack gap="sm" mt="lg">
      <Text fw={700}>Name History</Text>
      {changes.length === 0 ? (
        <Text size="sm" c="dimmed">No name changes recorded.</Text>
      ) : (
        <Table.ScrollContainer minWidth={480}>
          <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>From</Table.Th>
                <Table.Th>To</Table.Th>
                <Table.Th>Changed</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {changes.map((c) => {
                const loginChanged = c.oldUsername !== c.newUsername;
                return (
                  <Table.Tr key={c.id}>
                    <Table.Td><NameCell displayName={c.oldDisplayName} username={loginChanged ? c.oldUsername : null} /></Table.Td>
                    <Table.Td><NameCell displayName={c.newDisplayName} username={loginChanged ? c.newUsername : null} /></Table.Td>
                    <Table.Td><RelativeTime value={c.changedUtc} /></Table.Td>
                  </Table.Tr>
                );
              })}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
      )}
    </Stack>
  );
}

function NameCell({ displayName, username }: { displayName: string; username: string | null }) {
  return (
    <Group gap={6}>
      {displayName && <Text size="sm">{displayName}</Text>}
      {username && <Text size="sm" c="dimmed">@{username}</Text>}
    </Group>
  );
}

function ChatHistory({ viewerId }: { viewerId: string }) {
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [includeCommands, setIncludeCommands] = useState(false);

  const query = useQuery({
    queryKey: ['admin-viewer-chat', viewerId, page, pageSize, includeCommands],
    queryFn: ({ signal }) => fetchViewerChat(viewerId, page, pageSize, includeCommands, signal),
    placeholderData: keepPreviousData,
  });

  return (
    <Stack gap="sm">
      <Group justify="space-between">
        <Group gap="xs">
          <Text fw={700}>Messages</Text>
          {query.data && <Badge variant="light">{query.data.totalCount.toLocaleString()}</Badge>}
        </Group>
        <Switch
          label="Include Bot Commands"
          checked={includeCommands}
          onChange={(e) => {
            setIncludeCommands(e.currentTarget.checked);
            setPage(1);
          }}
        />
      </Group>
      {query.isLoading ? (
        <Skeleton height={240} />
      ) : query.isError && !query.data ? (
        <QueryErrorAlert title="Could not load chat history" error={query.error} onRetry={() => void query.refetch()} />
      ) : !query.data || query.data.items.length === 0 ? (
        <Text size="sm" c="dimmed" ta="center" py="lg">No chat messages found.</Text>
      ) : (
        <>
          <Table.ScrollContainer minWidth={560}>
            <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th w={180}>Date</Table.Th>
                  <Table.Th>Message</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {query.data.items.map((m) => (
                  <Table.Tr key={m.id}>
                    <Table.Td><RelativeTime value={m.createdUtc} emptyLabel="Unknown" /></Table.Td>
                    <Table.Td><Text size="sm" style={{ wordBreak: 'break-word' }}>{m.message}</Text></Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
          <TablePaginationFooter
            page={page}
            pageSize={pageSize}
            totalCount={query.data.totalCount}
            onPageChange={setPage}
            onPageSizeChange={(size) => {
              setPageSize(size);
              setPage(1);
            }}
            compact
            labelPrefix="chat messages"
          />
        </>
      )}
    </Stack>
  );
}

function IpSecurity({ viewerId }: { viewerId: string }) {
  const query = useQuery({
    queryKey: ['admin-viewer-ip-logs', viewerId],
    queryFn: ({ signal }) => fetchViewerIpLogs(viewerId, signal),
  });

  if (query.isLoading) return <Skeleton height={240} />;
  if (query.isError) {
    return <QueryErrorAlert title="Could not load IP history" error={query.error} onRetry={() => void query.refetch()} />;
  }
  const data = query.data ?? { connections: [], sharedAccounts: [] };

  return (
    <SimpleGrid cols={{ base: 1, lg: 2 }} spacing="lg">
      <Stack gap="sm">
        <Group gap="xs">
          <Clock size={16} />
          <Text fw={700}>IP History</Text>
          <Badge variant="light">{data.connections.length}</Badge>
        </Group>
        {data.connections.length === 0 ? (
          <Text size="sm" c="dimmed" ta="center" py="lg">No IP records for this viewer.</Text>
        ) : (
          <IpTable rows={data.connections} showAccount={false} />
        )}
      </Stack>
      <Stack gap="sm">
        <Group gap="xs">
          <UserRound size={16} />
          <Text fw={700}>Accounts Sharing an IP</Text>
          <Badge variant="light" color={data.sharedAccounts.length > 0 ? 'ptbWarning' : undefined}>
            {data.sharedAccounts.length}
          </Badge>
        </Group>
        {data.sharedAccounts.length === 0 ? (
          <Text size="sm" c="dimmed" ta="center" py="lg">No other accounts share an IP with this viewer.</Text>
        ) : (
          <IpTable rows={data.sharedAccounts} showAccount />
        )}
      </Stack>
    </SimpleGrid>
  );
}

function IpTable({ rows, showAccount }: { rows: IpLogDto[]; showAccount: boolean }) {
  return (
    <Table.ScrollContainer minWidth={showAccount ? 480 : 360}>
      <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
        <Table.Thead>
          <Table.Tr>
            {showAccount && <Table.Th>Other Account</Table.Th>}
            <Table.Th>IP</Table.Th>
            <Table.Th>Times Seen</Table.Th>
            <Table.Th>Last Used</Table.Th>
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {rows.map((r) => (
            <Table.Tr key={`${r.username}|${r.ip}`}>
              {showAccount && (
                <Table.Td>
                  <Anchor component={Link} to={viewerProfilePath(r.username)} size="sm" fw={600}>
                    {r.username}
                  </Anchor>
                </Table.Td>
              )}
              <Table.Td><Code>{r.ip}</Code></Table.Td>
              <Table.Td><Badge size="sm" variant="light">{r.count.toLocaleString()}</Badge></Table.Td>
              <Table.Td><RelativeTime value={r.lastUsedUtc} /></Table.Td>
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
    </Table.ScrollContainer>
  );
}
