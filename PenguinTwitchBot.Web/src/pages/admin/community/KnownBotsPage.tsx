import { ActionIcon, Anchor, Badge, Button, Card, Container, Group, Skeleton, Stack, Table, Text, TextInput, Title, Tooltip } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Bot, Plus, Search, Trash2, UserRound } from 'lucide-react';
import { useMemo, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { ApiError } from '../../../api/client';
import { addKnownBot, fetchKnownBots, removeKnownBot, type KnownBotDto } from '../../../api/communityAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';
import { HelpButton } from '../../../components/help/HelpButton';

const QUERY_KEY = ['admin-known-bots'];
const USERNAME_PATTERN = /^[a-z0-9_]{1,25}$/;

export function normalizeBotName(name: string): string {
  return name.trim().replace(/^@+/, '').toLowerCase();
}

export function KnownBotsPage() {
  return (
    <AdminAccessGuard role="moderator">
      <KnownBotsContent />
    </AdminAccessGuard>
  );
}

function KnownBotsContent() {
  const queryClient = useQueryClient();
  const [newName, setNewName] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [confirmRemove, setConfirmRemove] = useState<KnownBotDto | null>(null);

  const query = useQuery({ queryKey: QUERY_KEY, queryFn: ({ signal }) => fetchKnownBots(signal) });
  const bots = useMemo(() => query.data ?? [], [query.data]);
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: QUERY_KEY });

  const addMutation = useMutation({
    mutationFn: (username: string) => addKnownBot(username),
    onSuccess: (bot) => {
      notifications.show({ title: 'Bot Added', message: `'${bot.username}' added to known bots.`, color: 'ptbSuccess' });
      setNewName('');
      invalidate();
    },
    onError: (err) =>
      notifications.show({ title: 'Add Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const removeMutation = useMutation({
    mutationFn: (bot: KnownBotDto) => removeKnownBot(bot.id),
    onSuccess: (_, bot) => {
      setConfirmRemove(null);
      notifications.show({ title: 'Bot Removed', message: `'${bot.username}' removed from known bots.`, color: 'ptbInfo' });
      invalidate();
    },
    onError: (err) => {
      if (err instanceof ApiError && err.status === 404) {
        setConfirmRemove(null);
        notifications.show({ title: 'Already Removed', message: 'That bot was already removed.', color: 'ptbInfo' });
        invalidate();
        return;
      }
      notifications.show({ title: 'Remove Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
    },
  });

  const normalized = normalizeBotName(newName);
  const addError = !normalized
    ? null
    : !USERNAME_PATTERN.test(normalized)
      ? 'Usernames may only contain letters, numbers, and underscores (max 25).'
      : bots.some((b) => b.username.toLowerCase() === normalized)
        ? `'${normalized}' is already a known bot.`
        : null;

  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return term ? bots.filter((b) => b.username.toLowerCase().includes(term)) : bots;
  }, [bots, search]);
  const totalPages = Math.max(1, Math.ceil(filtered.length / pageSize));
  const safePage = Math.min(page, totalPages);
  const pageRows = filtered.slice((safePage - 1) * pageSize, safePage * pageSize);

  const submit = (e: FormEvent) => {
    e.preventDefault();
    if (!normalized || addError || addMutation.isPending) return;
    addMutation.mutate(normalized);
  };

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Stack gap={2}>
          <Group gap="xs">
            <Bot size={26} color="var(--ptb-primary)" />
            <Title order={2}>Known Bots</Title>
            <HelpButton topic="known-bots" />
            {query.data && <Badge variant="light">{bots.length}</Badge>}
          </Group>
          <Text size="xs" c="dimmed">
            Accounts listed here are treated as bots and stop accruing viewer activity such as watch time and points.
          </Text>
        </Stack>

        <Card withBorder className="ptb-surface" padding="md">
          <form onSubmit={submit}>
            <Group align="flex-start" gap="sm">
              <TextInput
                flex={1}
                maw={360}
                placeholder="Bot username"
                value={newName}
                onChange={(e) => setNewName(e.currentTarget.value)}
                error={addError}
                maxLength={26}
                disabled={addMutation.isPending}
                aria-label="Bot username"
              />
              <Button type="submit" leftSection={<Plus size={14} />} loading={addMutation.isPending} disabled={!normalized || !!addError}>
                Add Bot
              </Button>
            </Group>
          </form>
        </Card>

        {query.isLoading ? (
          <Skeleton height={280} />
        ) : query.isError && !query.data ? (
          <QueryErrorAlert title="Could not load known bots" error={query.error} onRetry={() => void query.refetch()} />
        ) : (
          <Card withBorder className="ptb-surface" padding="md">
            <Stack gap="sm">
              <Group justify="flex-end">
                <TextInput
                  size="xs"
                  w={240}
                  placeholder="Search bots"
                  leftSection={<Search size={14} />}
                  value={search}
                  onChange={(e) => {
                    setSearch(e.currentTarget.value);
                    setPage(1);
                  }}
                  aria-label="Search bots"
                />
              </Group>

              {filtered.length === 0 ? (
                <Text size="sm" c="dimmed" ta="center" py="lg">
                  {bots.length === 0 ? 'No known bots configured yet.' : 'No bots match your search.'}
                </Text>
              ) : (
                <>
                  <Table.ScrollContainer minWidth={420}>
                    <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                      <Table.Thead>
                        <Table.Tr>
                          <Table.Th>Username</Table.Th>
                          <Table.Th ta="right">Actions</Table.Th>
                        </Table.Tr>
                      </Table.Thead>
                      <Table.Tbody>
                        {pageRows.map((bot) => (
                          <Table.Tr key={bot.id}>
                            <Table.Td>
                              <Anchor component={Link} to={`/community/viewers/edit?name=${encodeURIComponent(bot.username)}`} size="sm" fw={600}>
                                {bot.username}
                              </Anchor>
                            </Table.Td>
                            <Table.Td ta="right">
                              <Group gap={4} justify="flex-end" wrap="nowrap">
                                <Tooltip label="View profile">
                                  <ActionIcon
                                    size="sm"
                                    variant="subtle"
                                    component={Link}
                                    to={`/community/viewers/edit?name=${encodeURIComponent(bot.username)}`}
                                    aria-label={`View profile of ${bot.username}`}
                                  >
                                    <UserRound size={15} />
                                  </ActionIcon>
                                </Tooltip>
                                <Tooltip label="Remove bot">
                                  <ActionIcon
                                    size="sm"
                                    variant="subtle"
                                    color="ptbError"
                                    onClick={() => setConfirmRemove(bot)}
                                    aria-label={`Remove ${bot.username}`}
                                  >
                                    <Trash2 size={15} />
                                  </ActionIcon>
                                </Tooltip>
                              </Group>
                            </Table.Td>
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
                    onPageSizeChange={(size) => {
                      setPageSize(size);
                      setPage(1);
                    }}
                    compact
                    labelPrefix="bots"
                  />
                </>
              )}
            </Stack>
          </Card>
        )}
      </Stack>

      <ConfirmDialog
        opened={confirmRemove !== null}
        title="Remove Known Bot"
        message={
          confirmRemove
            ? `Remove '${confirmRemove.username}' from known bots? The bot will no longer be excluded from viewer activity.`
            : ''
        }
        confirmLabel="Remove"
        pending={removeMutation.isPending}
        onConfirm={() => confirmRemove && removeMutation.mutate(confirmRemove)}
        onClose={() => setConfirmRemove(null)}
      />
    </Container>
  );
}
