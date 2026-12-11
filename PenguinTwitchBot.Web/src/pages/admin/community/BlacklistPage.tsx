import {
  ActionIcon,
  Alert,
  Anchor,
  Badge,
  Button,
  Card,
  Checkbox,
  Chip,
  Code,
  Container,
  Divider,
  Group,
  NumberInput,
  Skeleton,
  Stack,
  Switch,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Ban, CheckCircle2, FlaskConical, Pencil, Plus, Search, Trash2, TriangleAlert } from 'lucide-react';
import { useMemo, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import {
  createWordFilter,
  deleteWordFilter,
  fetchWordFilter,
  fetchWordFilters,
  testWordFilters,
  updateWordFilter,
  WORD_FILTER_MAX_TIMEOUT_SECONDS,
  type SaveWordFilterRequest,
  type TestWordFilterResponse,
  type WordFilterDto,
} from '../../../api/communityAdminApi';
import { ApiError } from '../../../api/client';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { EditorModal } from '../../../components/EditorModal';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';
import { formatDuration } from '../../../utils/format';
import { HelpButton } from '../../../components/help/HelpButton';

const QUERY_KEY = ['admin-blacklist'];
const EMPTY_GUID = '00000000-0000-0000-0000-000000000000';

const TIMEOUT_PRESETS = [
  { label: '1m', seconds: 60 },
  { label: '10m', seconds: 600 },
  { label: '1h', seconds: 3600 },
  { label: '1d', seconds: 86400 },
  { label: '1w', seconds: 604800 },
];

type FilterDraft = SaveWordFilterRequest & { id: string | null };
type FilterKey = 'regex' | 'perma' | 'silent' | 'exempt';

const EMPTY_DRAFT: FilterDraft = {
  id: null,
  phrase: '',
  isRegex: false,
  permaBan: false,
  timeOutLength: 300,
  banReason: 'Using a blacklisted phrase',
  isSilent: false,
  message: 'Bad phrase used',
  excludeRegulars: false,
  excludeSubscribers: false,
  excludeVips: false,
};

function hasExemptions(f: Pick<WordFilterDto, 'excludeRegulars' | 'excludeSubscribers' | 'excludeVips'>): boolean {
  return f.excludeRegulars || f.excludeSubscribers || f.excludeVips;
}

function clampTimeout(value: number): number {
  if (!Number.isFinite(value)) return 300;
  return Math.min(WORD_FILTER_MAX_TIMEOUT_SECONDS, Math.max(1, Math.round(value)));
}

function draftError(draft: FilterDraft): string | null {
  if (!draft.phrase.trim()) return 'A phrase or pattern is required.';
  if (!draft.banReason.trim()) return 'A ban or timeout reason is required.';
  if (!draft.isSilent && !draft.message.trim()) return 'A chat response is required unless the filter is silent.';
  return null;
}

export function BlacklistPage() {
  return (
    <AdminAccessGuard>
      <BlacklistRoute />
    </AdminAccessGuard>
  );
}

function BlacklistRoute() {
  const { id } = useParams<{ id?: string }>();
  if (!id) return <BlacklistContent initialEditing={null} fromEditRoute={false} />;
  if (id === EMPTY_GUID) return <BlacklistContent initialEditing={{ ...EMPTY_DRAFT }} fromEditRoute />;
  return <BlacklistEditLoader id={id} />;
}

function BlacklistEditLoader({ id }: { id: string }) {
  const query = useQuery({ queryKey: ['admin-blacklist-filter', id], queryFn: ({ signal }) => fetchWordFilter(id, signal) });

  if (query.isLoading) {
    return (
      <Container fluid py="md">
        <Skeleton height={320} />
      </Container>
    );
  }

  if (query.isError) {
    return (
      <Container fluid py="md">
        {query.error instanceof ApiError && query.error.status === 404 ? (
          <Alert color="ptbWarning" title="Word filter not found">
            Return to the <Anchor component={Link} to="/blacklist">Blacklist</Anchor>.
          </Alert>
        ) : (
          <QueryErrorAlert title="Could not load word filter" error={query.error} onRetry={() => void query.refetch()} />
        )}
      </Container>
    );
  }

  return <BlacklistContent key={id} initialEditing={{ ...query.data! }} fromEditRoute />;
}

interface BlacklistContentProps {
  initialEditing: FilterDraft | null;
  fromEditRoute: boolean;
}

function BlacklistContent({ initialEditing, fromEditRoute }: BlacklistContentProps) {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const [editing, setEditing] = useState<FilterDraft | null>(initialEditing);
  const [search, setSearch] = useState('');
  const [filters, setFilters] = useState<FilterKey[]>([]);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [confirmDelete, setConfirmDelete] = useState<WordFilterDto | null>(null);

  const query = useQuery({ queryKey: QUERY_KEY, queryFn: ({ signal }) => fetchWordFilters(signal) });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: QUERY_KEY });
  const wordFilters = useMemo(() => query.data ?? [], [query.data]);

  const closeEditor = () => {
    setEditing(null);
    if (fromEditRoute) navigate('/blacklist');
  };

  const saveMutation = useMutation({
    mutationFn: (d: FilterDraft) => {
      const { id, ...rest } = d;
      const payload: SaveWordFilterRequest = {
        ...rest,
        phrase: rest.phrase.trim(),
        banReason: rest.banReason.trim(),
        message: rest.isSilent ? '' : rest.message.trim(),
        timeOutLength: clampTimeout(rest.timeOutLength),
      };
      return id ? updateWordFilter(id, payload) : createWordFilter(payload);
    },
    onSuccess: (saved, d) => {
      notifications.show({
        title: 'Saved',
        message: d.id ? `Updated filter '${saved.phrase}'.` : `Added filter '${saved.phrase}'.`,
        color: 'ptbSuccess',
      });
      invalidate();
      void queryClient.invalidateQueries({ queryKey: ['admin-blacklist-filter'] });
      closeEditor();
    },
    onError: (err) =>
      notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteMutation = useMutation({
    mutationFn: (item: WordFilterDto) => deleteWordFilter(item.id),
    onSuccess: (_, item) => {
      setConfirmDelete(null);
      notifications.show({ title: 'Deleted', message: `Deleted filter '${item.phrase}'.`, color: 'ptbInfo' });
      invalidate();
    },
    onError: (err) =>
      notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return wordFilters.filter((f) => {
      if (filters.includes('regex') && !f.isRegex) return false;
      if (filters.includes('perma') && !f.permaBan) return false;
      if (filters.includes('silent') && !f.isSilent) return false;
      if (filters.includes('exempt') && !hasExemptions(f)) return false;
      if (!term) return true;
      return (
        f.phrase.toLowerCase().includes(term) ||
        f.message.toLowerCase().includes(term) ||
        f.banReason.toLowerCase().includes(term)
      );
    });
  }, [wordFilters, search, filters]);

  const totalPages = Math.max(1, Math.ceil(filtered.length / pageSize));
  const safePage = Math.min(page, totalPages);
  const pageRows = filtered.slice((safePage - 1) * pageSize, safePage * pageSize);

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <Stack gap={2}>
            <Group gap="xs">
              <Ban size={26} color="var(--ptb-primary)" />
              <Title order={2}>Blacklist</Title>
              <HelpButton topic="blacklist" />
              {query.data && <Badge variant="light" color="ptbError">{wordFilters.length}</Badge>}
            </Group>
            <Text size="xs" c="dimmed">
              Filter banned words and phrases from Twitch chat, automatically applying timeouts or bans.
            </Text>
          </Stack>
          <Button leftSection={<Plus size={14} />} onClick={() => setEditing({ ...EMPTY_DRAFT })}>
            Add Filter
          </Button>
        </Group>

        <AllRulesTester dataVersion={query.dataUpdatedAt} />

        {query.isLoading ? (
          <Skeleton height={320} />
        ) : query.isError && !query.data ? (
          <QueryErrorAlert title="Could not load blacklist" error={query.error} onRetry={() => void query.refetch()} />
        ) : (
          <Card withBorder className="ptb-surface" padding="md">
            <Stack gap="sm">
              <Group justify="space-between" wrap="wrap" gap="sm">
                <Chip.Group
                  multiple
                  value={filters}
                  onChange={(v) => {
                    setFilters(v as FilterKey[]);
                    setPage(1);
                  }}
                >
                  <Group gap={6}>
                    <Chip size="xs" value="regex">Regex</Chip>
                    <Chip size="xs" value="perma">Perma-ban</Chip>
                    <Chip size="xs" value="silent">Silent</Chip>
                    <Chip size="xs" value="exempt">Has exemptions</Chip>
                  </Group>
                </Chip.Group>
                <TextInput
                  size="xs"
                  w={240}
                  placeholder="Search phrases, replies, reasons"
                  leftSection={<Search size={14} />}
                  value={search}
                  onChange={(e) => {
                    setSearch(e.currentTarget.value);
                    setPage(1);
                  }}
                  aria-label="Search filters"
                />
              </Group>

              {filtered.length === 0 ? (
                <Text size="sm" c="dimmed" ta="center" py="lg">
                  {wordFilters.length === 0 ? 'No word filters defined yet.' : 'No filters match the current filters.'}
                </Text>
              ) : (
                <>
                  <Table.ScrollContainer minWidth={720}>
                    <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                      <Table.Thead>
                        <Table.Tr>
                          <Table.Th>Pattern / Phrase</Table.Th>
                          <Table.Th>Penalty</Table.Th>
                          <Table.Th>Chat Response</Table.Th>
                          <Table.Th>Exemptions</Table.Th>
                          <Table.Th ta="right">Actions</Table.Th>
                        </Table.Tr>
                      </Table.Thead>
                      <Table.Tbody>
                        {pageRows.map((f) => (
                          <Table.Tr key={f.id}>
                            <Table.Td>
                              <Group gap={6} wrap="nowrap">
                                <Code>{f.phrase}</Code>
                                {f.isRegex && <Badge size="xs" variant="outline" color="ptbInfo">Regex</Badge>}
                              </Group>
                            </Table.Td>
                            <Table.Td><PenaltyBadge filter={f} /></Table.Td>
                            <Table.Td>
                              {f.isSilent ? (
                                <Badge size="sm" color="gray" variant="light">Silent</Badge>
                              ) : (
                                <Text size="sm" maw={240} truncate="end">{f.message}</Text>
                              )}
                            </Table.Td>
                            <Table.Td><ExemptionBadges filter={f} /></Table.Td>
                            <Table.Td ta="right">
                              <Group gap={4} justify="flex-end" wrap="nowrap">
                                <Tooltip label="Edit and test filter">
                                  <ActionIcon size="sm" variant="subtle" onClick={() => setEditing({ ...f })} aria-label={`Edit ${f.phrase}`}>
                                    <Pencil size={15} />
                                  </ActionIcon>
                                </Tooltip>
                                <Tooltip label="Delete filter">
                                  <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => setConfirmDelete(f)} aria-label={`Delete ${f.phrase}`}>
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
                    onPageSizeChange={(n) => {
                      setPageSize(n);
                      setPage(1);
                    }}
                    compact
                  />
                </>
              )}
            </Stack>
          </Card>
        )}
      </Stack>

      <EditorModal
        opened={Boolean(editing)}
        title={editing?.id ? 'Edit Word Filter' : 'Add Word Filter'}
        pending={saveMutation.isPending}
        submitLabel={editing?.id ? 'Save Changes' : 'Add Filter'}
        validationError={editing ? draftError(editing) : null}
        onClose={closeEditor}
        onSubmit={() => editing && saveMutation.mutate(editing)}
      >
        {editing && <FilterFields draft={editing} onChange={setEditing} />}
      </EditorModal>

      <ConfirmDialog
        opened={Boolean(confirmDelete)}
        title="Delete Filter"
        message={<>Delete the filter <strong>{confirmDelete?.phrase}</strong>?</>}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => confirmDelete && deleteMutation.mutate(confirmDelete)}
        onClose={() => setConfirmDelete(null)}
      />
    </Container>
  );
}

function FilterFields({ draft, onChange }: { draft: FilterDraft; onChange: (d: FilterDraft) => void }) {
  const set = (patch: Partial<FilterDraft>) => onChange({ ...draft, ...patch });
  return (
    <>
      <Text size="sm" fw={700} c="var(--ptb-primary)">Match</Text>
      <TextInput
        label="Phrase / Pattern"
        description={draft.isRegex ? 'A .NET regular expression, matched case-sensitively unless the pattern says otherwise.' : 'Matched anywhere in the message, ignoring case.'}
        required
        data-autofocus
        value={draft.phrase}
        onChange={(e) => set({ phrase: e.currentTarget.value })}
      />
      <Switch label="Use regular expression" checked={draft.isRegex} onChange={(e) => set({ isRegex: e.currentTarget.checked })} />
      <PatternTester phrase={draft.phrase} isRegex={draft.isRegex} />

      <Divider />
      <Text size="sm" fw={700} c="var(--ptb-primary)">Penalty</Text>
      <Switch label="Permanent ban" color="ptbError" checked={draft.permaBan} onChange={(e) => set({ permaBan: e.currentTarget.checked })} />
      {!draft.permaBan && (
        <Stack gap={6}>
          <Group align="flex-end" gap="sm" wrap="wrap">
            <NumberInput
              label="Timeout Length (Seconds)"
              min={1}
              max={WORD_FILTER_MAX_TIMEOUT_SECONDS}
              allowDecimal={false}
              allowNegative={false}
              w={200}
              value={draft.timeOutLength}
              onChange={(v) => set({ timeOutLength: typeof v === 'number' ? v : draft.timeOutLength })}
              onBlur={() => set({ timeOutLength: clampTimeout(draft.timeOutLength) })}
            />
            <Group gap={4}>
              {TIMEOUT_PRESETS.map((p) => (
                <Button
                  key={p.label}
                  size="compact-sm"
                  variant={draft.timeOutLength === p.seconds ? 'filled' : 'default'}
                  onClick={() => set({ timeOutLength: p.seconds })}
                >
                  {p.label}
                </Button>
              ))}
            </Group>
          </Group>
          <Text size="xs" c="dimmed">Chatters are timed out for {formatDuration(clampTimeout(draft.timeOutLength))}.</Text>
        </Stack>
      )}
      <TextInput
        label="Ban / Timeout Reason"
        description="Shown in the Twitch moderation log."
        required
        value={draft.banReason}
        onChange={(e) => set({ banReason: e.currentTarget.value })}
      />

      <Divider />
      <Text size="sm" fw={700} c="var(--ptb-primary)">Chat Response</Text>
      <Switch label="Silent (no bot message in chat)" checked={draft.isSilent} onChange={(e) => set({ isSilent: e.currentTarget.checked })} />
      {!draft.isSilent && (
        <TextInput
          label="Chat Response Message"
          description="Announced in chat when the filter triggers."
          required
          value={draft.message}
          onChange={(e) => set({ message: e.currentTarget.value })}
        />
      )}

      <Divider />
      <Text size="sm" fw={700} c="var(--ptb-primary)">Exempt Roles</Text>
      <Group gap="md">
        <Checkbox label="Regulars" checked={draft.excludeRegulars} onChange={(e) => set({ excludeRegulars: e.currentTarget.checked })} />
        <Checkbox label="Subscribers" checked={draft.excludeSubscribers} onChange={(e) => set({ excludeSubscribers: e.currentTarget.checked })} />
        <Checkbox label="VIPs" checked={draft.excludeVips} onChange={(e) => set({ excludeVips: e.currentTarget.checked })} />
      </Group>
    </>
  );
}

function PatternTester({ phrase, isRegex }: { phrase: string; isRegex: boolean }) {
  const [message, setMessage] = useState('');
  const [debouncedMessage] = useDebouncedValue(message, 250);
  const [debouncedPhrase] = useDebouncedValue(phrase.trim(), 250);
  const enabled = debouncedMessage.trim().length > 0 && debouncedPhrase.length > 0;

  const query = useQuery({
    queryKey: ['admin-blacklist-test', 'pattern', debouncedMessage, debouncedPhrase, isRegex],
    queryFn: ({ signal }) => testWordFilters(debouncedMessage, { phrase: debouncedPhrase, isRegex }, signal),
    enabled,
    staleTime: Infinity,
  });

  return (
    <Card withBorder padding="sm" radius="sm">
      <Stack gap={6}>
        <TextInput
          size="xs"
          label="Try it"
          placeholder="Type a sample chat message"
          leftSection={<FlaskConical size={14} />}
          value={message}
          onChange={(e) => setMessage(e.currentTarget.value)}
        />
        {enabled && query.isError && <Text size="xs" c="ptbError">Test failed: {query.error instanceof Error ? query.error.message : 'Error'}</Text>}
        {enabled && query.data && (
          query.data.error ? (
            <Text size="xs" c="ptbError">Regex error: {query.data.error}</Text>
          ) : query.data.matched ? (
            <Group gap={6}>
              <TriangleAlert size={14} color="var(--mantine-color-ptbError-filled)" />
              <Text size="xs" c="ptbError" fw={600}>This message would be caught.</Text>
            </Group>
          ) : (
            <Group gap={6}>
              <CheckCircle2 size={14} color="var(--mantine-color-ptbSuccess-filled)" />
              <Text size="xs" c="ptbSuccess" fw={600}>No match.</Text>
            </Group>
          )
        )}
      </Stack>
    </Card>
  );
}

function AllRulesTester({ dataVersion }: { dataVersion: number }) {
  const [message, setMessage] = useState('');
  const [debouncedMessage] = useDebouncedValue(message, 250);
  const enabled = debouncedMessage.trim().length > 0;

  const query = useQuery({
    queryKey: ['admin-blacklist-test', 'all', debouncedMessage, dataVersion],
    queryFn: ({ signal }) => testWordFilters(debouncedMessage, null, signal),
    enabled,
    staleTime: Infinity,
  });

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group gap="xs">
          <FlaskConical size={18} color="var(--ptb-primary)" />
          <Title order={5}>Test All Rules</Title>
        </Group>
        <TextInput
          label="Sample Chat Message"
          description="Checks the message against every saved filter, exactly as the bot would."
          placeholder="Type a chat message to see which filters would catch it"
          value={message}
          onChange={(e) => setMessage(e.currentTarget.value)}
        />
        {enabled && query.isError && (
          <QueryErrorAlert title="Test failed" error={query.error} onRetry={() => void query.refetch()} />
        )}
        {enabled && query.data && <AllRulesResult result={query.data} />}
      </Stack>
    </Card>
  );
}

function AllRulesResult({ result }: { result: TestWordFilterResponse }) {
  if (!result.matched) {
    return (
      <Alert color="ptbSuccess" variant="outline" icon={<CheckCircle2 size={16} />}>
        <Text size="sm"><strong>Safe:</strong> no filters would trigger for this message.</Text>
        {result.error && <Text size="xs" mt={4}>Note: {result.error}</Text>}
      </Alert>
    );
  }

  return (
    <Alert color="ptbError" icon={<TriangleAlert size={16} />} title={`Caught by ${result.matches.length} filter(s)`}>
      <Stack gap={6}>
        {result.matches.map((m) => (
          <Group key={m.id} gap={6} wrap="wrap">
            <Code>{m.phrase}</Code>
            {m.isRegex && <Badge size="xs" variant="outline">Regex</Badge>}
            <PenaltyBadge filter={m} />
            {m.isSilent ? (
              <Badge size="sm" color="gray" variant="light">Silent</Badge>
            ) : (
              <Text size="xs">Bot response: <em>"{m.message}"</em></Text>
            )}
          </Group>
        ))}
        {result.error && <Text size="xs">Note: {result.error}</Text>}
      </Stack>
    </Alert>
  );
}

function PenaltyBadge({ filter }: { filter: Pick<WordFilterDto, 'permaBan' | 'timeOutLength'> }) {
  return filter.permaBan ? (
    <Badge size="sm" color="ptbError">Perma-ban</Badge>
  ) : (
    <Tooltip label={`${filter.timeOutLength} seconds`}>
      <Badge size="sm" color="ptbWarning">{formatDuration(filter.timeOutLength)} timeout</Badge>
    </Tooltip>
  );
}

function ExemptionBadges({ filter }: { filter: WordFilterDto }) {
  const exemptions = [
    filter.excludeRegulars && 'Regulars',
    filter.excludeSubscribers && 'Subs',
    filter.excludeVips && 'VIPs',
  ].filter(Boolean) as string[];
  if (exemptions.length === 0) return <Text size="xs" c="dimmed">None</Text>;
  return (
    <Group gap={4}>
      {exemptions.map((e) => (
        <Badge key={e} size="sm" variant="light" color="gray">{e}</Badge>
      ))}
    </Group>
  );
}
