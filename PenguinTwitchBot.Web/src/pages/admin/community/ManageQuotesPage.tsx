import {
  ActionIcon,
  Alert,
  Button,
  Card,
  Container,
  Group,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Text,
  Textarea,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ExternalLink, Pencil, Plus, Quote, Search, Trash2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  createQuote,
  deleteQuote,
  fetchManagedQuotes,
  QUOTE_CREATED_BY_MAX,
  QUOTE_GAME_MAX,
  QUOTE_TEXT_MAX,
  updateQuote,
  type ManagedQuoteDto,
} from '../../../api/communityAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { EditorModal } from '../../../components/EditorModal';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { RelativeTime } from '../../../components/RelativeTime';
import { SortableTh, type SortState } from '../../../components/SortableTh';
import { StatTile } from '../../../components/StatTile';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';
import { useAppBootstrap } from '../../../hooks/useAppBootstrap';

const QUERY_KEY = ['admin-quotes-manage'];
const NO_GAME = 'none';
const GAME_PREFIX = 'game:';

type SortKey = 'number' | 'quote' | 'game' | 'createdBy' | 'createdOn';

interface QuoteDraft {
  id: string | null;
  number: number | null;
  quote: string;
  game: string;
  createdBy: string;
}

function compareQuotes(a: ManagedQuoteDto, b: ManagedQuoteDto, key: SortKey): number {
  switch (key) {
    case 'number':
      return a.number - b.number;
    case 'createdOn':
      return new Date(a.createdOn).getTime() - new Date(b.createdOn).getTime();
    default:
      return a[key].localeCompare(b[key], undefined, { sensitivity: 'base' });
  }
}

export function truncateQuote(text: string, max = 60): string {
  return text.length > max ? `${text.slice(0, max)}...` : text;
}

export function ManageQuotesPage() {
  return (
    <AdminAccessGuard role="staff">
      <ManageQuotesContent />
    </AdminAccessGuard>
  );
}

function ManageQuotesContent() {
  const queryClient = useQueryClient();
  const { user } = useAppBootstrap();
  const [search, setSearch] = useState('');
  const [gameFilter, setGameFilter] = useState<string | null>(null);
  const [sort, setSort] = useState<SortState<SortKey>>({ key: 'number', direction: 'desc' });
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [editing, setEditing] = useState<QuoteDraft | null>(null);
  const [confirmDelete, setConfirmDelete] = useState<ManagedQuoteDto | null>(null);

  const query = useQuery({ queryKey: QUERY_KEY, queryFn: ({ signal }) => fetchManagedQuotes(signal) });
  const quotes = useMemo(() => query.data?.items ?? [], [query.data]);
  const featureEnabled = query.data?.featureEnabled ?? true;
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: QUERY_KEY });

  const saveMutation = useMutation({
    mutationFn: (d: QuoteDraft) =>
      d.id ? updateQuote(d.id, d.quote.trim(), d.game.trim()) : createQuote(d.quote.trim(), d.game.trim(), d.createdBy.trim()),
    onSuccess: (saved, d) => {
      notifications.show({
        title: 'Saved',
        message: d.id ? `Quote #${saved.number} updated.` : `Quote #${saved.number} added.`,
        color: 'ptbSuccess',
      });
      setEditing(null);
      invalidate();
    },
    onError: (err) =>
      notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteMutation = useMutation({
    mutationFn: (q: ManagedQuoteDto) => deleteQuote(q.id),
    onSuccess: (_, q) => {
      setConfirmDelete(null);
      notifications.show({ title: 'Deleted', message: `Quote #${q.number} deleted.`, color: 'ptbInfo' });
      invalidate();
    },
    onError: (err) =>
      notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const games = useMemo(() => {
    const set = new Set<string>();
    for (const q of quotes) if (q.game.trim()) set.add(q.game.trim());
    return [...set].sort((a, b) => a.localeCompare(b));
  }, [quotes]);

  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    const numberTerm = term.replace(/^#/, '');
    const rows = quotes.filter((q) => {
      if (gameFilter === NO_GAME && q.game.trim()) return false;
      if (gameFilter?.startsWith(GAME_PREFIX) && q.game.trim() !== gameFilter.slice(GAME_PREFIX.length)) return false;
      if (!term) return true;
      return (
        q.quote.toLowerCase().includes(term) ||
        q.game.toLowerCase().includes(term) ||
        q.createdBy.toLowerCase().includes(term) ||
        String(q.number) === numberTerm ||
        q.id.toLowerCase().includes(term)
      );
    });
    const dir = sort.direction === 'asc' ? 1 : -1;
    return [...rows].sort((a, b) => compareQuotes(a, b, sort.key) * dir);
  }, [quotes, search, gameFilter, sort]);

  const totalPages = Math.max(1, Math.ceil(filtered.length / pageSize));
  const safePage = Math.min(page, totalPages);
  const pageRows = filtered.slice((safePage - 1) * pageSize, safePage * pageSize);

  const toggleSort = (key: SortKey) => {
    setSort((prev) =>
      prev.key === key
        ? { key, direction: prev.direction === 'asc' ? 'desc' : 'asc' }
        : { key, direction: key === 'number' || key === 'createdOn' ? 'desc' : 'asc' }
    );
    setPage(1);
  };

  const draftError = !editing
    ? null
    : !editing.quote.trim()
      ? 'Quote text is required.'
      : editing.quote.trim().length > QUOTE_TEXT_MAX
        ? `Quotes are limited to ${QUOTE_TEXT_MAX} characters.`
        : editing.game.trim().length > QUOTE_GAME_MAX
          ? `Game is limited to ${QUOTE_GAME_MAX} characters.`
          : !editing.id && editing.createdBy.trim().length > QUOTE_CREATED_BY_MAX
            ? `Created By is limited to ${QUOTE_CREATED_BY_MAX} characters.`
            : null;

  const latest = quotes.reduce<ManagedQuoteDto | null>((acc, q) => (!acc || q.number > acc.number ? q : acc), null);

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <Stack gap={2}>
            <Group gap="xs">
              <Quote size={26} color="var(--ptb-primary)" />
              <Title order={2}>Manage Quotes</Title>
            </Group>
            <Text size="xs" c="dimmed">
              Add, edit, and remove the quotes viewers can pull up in chat.
            </Text>
          </Stack>
          <Group gap="xs">
            <Button variant="light" component={Link} to="/quotes" leftSection={<ExternalLink size={14} />}>
              View Public Page
            </Button>
            <Button
              leftSection={<Plus size={14} />}
              disabled={!featureEnabled || !query.data}
              onClick={() => setEditing({ id: null, number: null, quote: '', game: '', createdBy: user?.username ?? '' })}
            >
              Add Quote
            </Button>
          </Group>
        </Group>

        {query.isLoading ? (
          <Skeleton height={320} />
        ) : query.isError && !query.data ? (
          <QueryErrorAlert title="Could not load quotes" error={query.error} onRetry={() => void query.refetch()} />
        ) : !featureEnabled ? (
          <Alert color="ptbWarning" title="Feature disabled">
            The Quote System feature is currently disabled.
          </Alert>
        ) : (
          <>
            <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
              <StatTile label="Total Quotes" value={quotes.length.toLocaleString()} />
              <StatTile label="Games" value={games.length.toLocaleString()} />
              <StatTile
                label="Latest Quote"
                value={latest ? `#${latest.number}` : '-'}
                hint={latest ? truncateQuote(latest.quote) : 'No quotes yet'}
              />
            </SimpleGrid>

            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Group justify="space-between" wrap="wrap" gap="sm">
                  <Select
                    size="xs"
                    w={240}
                    placeholder="All games"
                    clearable
                    searchable
                    allowDeselect={false}
                    value={gameFilter}
                    onChange={(v) => {
                      setGameFilter(v);
                      setPage(1);
                    }}
                    data={[{ value: NO_GAME, label: 'No game' }, ...games.map((g) => ({ value: `${GAME_PREFIX}${g}`, label: g }))]}
                    aria-label="Filter by game"
                  />
                  <TextInput
                    size="xs"
                    w={300}
                    placeholder="Search quotes by text, game, creator, or #"
                    leftSection={<Search size={14} />}
                    value={search}
                    onChange={(e) => {
                      setSearch(e.currentTarget.value);
                      setPage(1);
                    }}
                    aria-label="Search quotes"
                  />
                </Group>

                {filtered.length === 0 ? (
                  <Text size="sm" c="dimmed" ta="center" py="lg">
                    {quotes.length === 0 ? 'No quotes have been added yet.' : 'No quotes match your search.'}
                  </Text>
                ) : (
                  <>
                    <Table.ScrollContainer minWidth={860}>
                      <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                        <Table.Thead>
                          <Table.Tr>
                            <SortableTh sortKey="number" sort={sort} onSort={toggleSort}>#</SortableTh>
                            <SortableTh sortKey="quote" sort={sort} onSort={toggleSort}>Quote</SortableTh>
                            <SortableTh sortKey="game" sort={sort} onSort={toggleSort}>Game</SortableTh>
                            <SortableTh sortKey="createdBy" sort={sort} onSort={toggleSort}>Created By</SortableTh>
                            <SortableTh sortKey="createdOn" sort={sort} onSort={toggleSort}>Created On</SortableTh>
                            <Table.Th ta="right">Actions</Table.Th>
                          </Table.Tr>
                        </Table.Thead>
                        <Table.Tbody>
                          {pageRows.map((q) => (
                            <Table.Tr key={q.id}>
                              <Table.Td w={80}>
                                <Tooltip label={`ID: ${q.id}`}>
                                  <Text size="sm" fw={700} component="span">#{q.number}</Text>
                                </Tooltip>
                              </Table.Td>
                              <Table.Td>
                                <Text size="sm" style={{ whiteSpace: 'pre-wrap', wordBreak: 'break-word' }}>{q.quote}</Text>
                              </Table.Td>
                              <Table.Td>
                                {q.game.trim() ? <Text size="sm">{q.game}</Text> : <Text size="sm" c="dimmed">No game</Text>}
                              </Table.Td>
                              <Table.Td><Text size="sm">{q.createdBy}</Text></Table.Td>
                              <Table.Td><RelativeTime value={q.createdOn} dateOnly /></Table.Td>
                              <Table.Td ta="right">
                                <Group gap={4} justify="flex-end" wrap="nowrap">
                                  <Tooltip label="Edit quote">
                                    <ActionIcon
                                      size="sm"
                                      variant="subtle"
                                      onClick={() => setEditing({ id: q.id, number: q.number, quote: q.quote, game: q.game, createdBy: q.createdBy })}
                                      aria-label={`Edit quote #${q.number}`}
                                    >
                                      <Pencil size={15} />
                                    </ActionIcon>
                                  </Tooltip>
                                  <Tooltip label="Delete quote">
                                    <ActionIcon
                                      size="sm"
                                      variant="subtle"
                                      color="ptbError"
                                      onClick={() => setConfirmDelete(q)}
                                      aria-label={`Delete quote #${q.number}`}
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
                      labelPrefix="quotes"
                    />
                  </>
                )}
              </Stack>
            </Card>
          </>
        )}
      </Stack>

      <EditorModal
        opened={editing !== null}
        title={editing?.id ? `Edit Quote #${editing.number}` : 'Add Quote'}
        pending={saveMutation.isPending}
        submitLabel={editing?.id ? 'Save' : 'Add Quote'}
        validationError={draftError}
        onClose={() => setEditing(null)}
        onSubmit={() => editing && !draftError && saveMutation.mutate(editing)}
      >
        {editing && (
          <Stack gap="sm">
            <Textarea
              label="Quote"
              required
              autosize
              minRows={3}
              maxRows={10}
              maxLength={QUOTE_TEXT_MAX}
              value={editing.quote}
              onChange={(e) => setEditing({ ...editing, quote: e.currentTarget.value })}
              description={`${editing.quote.length} / ${QUOTE_TEXT_MAX}`}
              disabled={saveMutation.isPending}
              data-autofocus
            />
            <TextInput
              label="Game"
              placeholder="Optional"
              maxLength={QUOTE_GAME_MAX}
              value={editing.game}
              onChange={(e) => setEditing({ ...editing, game: e.currentTarget.value })}
              disabled={saveMutation.isPending}
            />
            {editing.id ? (
              <TextInput label="Created By" value={editing.createdBy} readOnly disabled />
            ) : (
              <TextInput
                label="Created By"
                description="Defaults to you when left blank."
                maxLength={QUOTE_CREATED_BY_MAX}
                value={editing.createdBy}
                onChange={(e) => setEditing({ ...editing, createdBy: e.currentTarget.value })}
                disabled={saveMutation.isPending}
              />
            )}
          </Stack>
        )}
      </EditorModal>

      <ConfirmDialog
        opened={confirmDelete !== null}
        title="Delete Quote"
        message={confirmDelete ? `Are you sure you want to delete quote #${confirmDelete.number} ("${truncateQuote(confirmDelete.quote)}")?` : ''}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => confirmDelete && deleteMutation.mutate(confirmDelete)}
        onClose={() => setConfirmDelete(null)}
      />
    </Container>
  );
}
