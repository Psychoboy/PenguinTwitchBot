import {
  ActionIcon,
  Badge,
  Button,
  Card,
  Checkbox,
  Chip,
  Container,
  Group,
  Modal,
  ScrollArea,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Tabs,
  Text,
  Textarea,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Megaphone, Pencil, Plus, Search, Settings2, Trash2, Users } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  bulkAddAutoShoutouts,
  createAutoShoutout,
  deleteAutoShoutout,
  fetchAutoShoutouts,
  fetchStreamTeamMembers,
  updateAutoShoutout,
  type AutoShoutoutDto,
  type SaveAutoShoutoutRequest,
  type StreamTeamMemberDto,
} from '../../../api/communityAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { EditorModal } from '../../../components/EditorModal';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { RelativeTime } from '../../../components/RelativeTime';
import { StatTile } from '../../../components/StatTile';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';
import { HelpButton } from '../../../components/help/HelpButton';
import { ShoutoutSettingsTab } from './ShoutoutSettingsTab';

const QUERY_KEY = ['admin-auto-shoutouts'];
const TEAM_QUERY_KEY = ['admin-auto-shoutouts-team'];

type FilterKey = 'team' | 'never' | 'ai' | 'clip';

interface ShoutoutDraft extends SaveAutoShoutoutRequest {
  id: string | null;
}

const EMPTY_DRAFT: ShoutoutDraft = {
  id: null,
  name: '',
  customMessage: '',
  autoPlayClip: false,
  useAi: true,
  additionalPrompt: '',
};

function normalizeName(name: string): string {
  return name.trim().replace(/^@+/, '').toLowerCase();
}

function toPayload(d: Omit<ShoutoutDraft, 'id'>): SaveAutoShoutoutRequest {
  return {
    name: d.name.trim(),
    customMessage: d.customMessage?.trim() ? d.customMessage.trim() : null,
    autoPlayClip: d.autoPlayClip,
    useAi: d.useAi,
    additionalPrompt: d.additionalPrompt.trim(),
  };
}

export function AutoShoutoutsPage() {
  return (
    <AdminAccessGuard>
      <AutoShoutoutsContent />
    </AdminAccessGuard>
  );
}

function AutoShoutoutsContent() {
  const queryClient = useQueryClient();
  const [editing, setEditing] = useState<ShoutoutDraft | null>(null);
  const [settingsVisited, setSettingsVisited] = useState(false);
  const [teamDialogOpen, setTeamDialogOpen] = useState(false);
  const [search, setSearch] = useState('');
  const [filters, setFilters] = useState<FilterKey[]>([]);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [confirmDelete, setConfirmDelete] = useState<AutoShoutoutDto | null>(null);

  const query = useQuery({ queryKey: QUERY_KEY, queryFn: ({ signal }) => fetchAutoShoutouts(signal) });
  const teamQuery = useQuery({
    queryKey: TEAM_QUERY_KEY,
    queryFn: ({ signal }) => fetchStreamTeamMembers(signal),
    staleTime: 5 * 60 * 1000,
  });
  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: QUERY_KEY });
    void queryClient.invalidateQueries({ queryKey: TEAM_QUERY_KEY });
  };

  const shoutouts = useMemo(() => query.data ?? [], [query.data]);
  const teamByLogin = useMemo(() => {
    const map = new Map<string, StreamTeamMemberDto>();
    for (const member of teamQuery.data ?? []) map.set(member.login.toLowerCase(), member);
    return map;
  }, [teamQuery.data]);
  const unconfiguredTeam = (teamQuery.data ?? []).filter((m) => !m.isConfigured);

  const saveMutation = useMutation({
    mutationFn: (d: ShoutoutDraft) => (d.id ? updateAutoShoutout(d.id, toPayload(d)) : createAutoShoutout(toPayload(d))),
    onSuccess: (saved) => {
      notifications.show({ title: 'Saved', message: `Shoutout for '${saved.name}' saved.`, color: 'ptbSuccess' });
      setEditing(null);
      invalidate();
    },
    onError: (err) =>
      notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const toggleMutation = useMutation({
    mutationFn: (item: AutoShoutoutDto) => updateAutoShoutout(item.id, toPayload(item)),
    onSuccess: invalidate,
    onError: (err) => {
      notifications.show({ title: 'Update Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
      invalidate();
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (item: AutoShoutoutDto) => deleteAutoShoutout(item.id),
    onSuccess: (_, item) => {
      setConfirmDelete(null);
      notifications.show({ title: 'Deleted', message: `Shoutout for '${item.name}' deleted.`, color: 'ptbInfo' });
      invalidate();
    },
    onError: (err) =>
      notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return shoutouts.filter((s) => {
      if (term && !s.name.toLowerCase().includes(term) && !(s.customMessage ?? '').toLowerCase().includes(term)) return false;
      if (filters.includes('team') && !teamByLogin.has(s.name.toLowerCase())) return false;
      if (filters.includes('never') && s.lastShoutoutUtc) return false;
      if (filters.includes('ai') && !s.useAi) return false;
      if (filters.includes('clip') && !s.autoPlayClip) return false;
      return true;
    });
  }, [shoutouts, search, filters, teamByLogin]);

  const totalPages = Math.max(1, Math.ceil(filtered.length / pageSize));
  const safePage = Math.min(page, totalPages);
  const pageRows = filtered.slice((safePage - 1) * pageSize, safePage * pageSize);

  const draftNormalized = editing ? normalizeName(editing.name) : '';
  const draftError = !editing
    ? null
    : !draftNormalized
      ? 'A streamer username is required.'
      : shoutouts.some((s) => s.id !== editing.id && s.name.toLowerCase() === draftNormalized)
        ? `A shoutout for '${draftNormalized}' already exists.`
        : null;

  const teamCount = shoutouts.filter((s) => teamByLogin.has(s.name.toLowerCase())).length;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <Stack gap={2}>
            <Group gap="xs">
              <Megaphone size={26} color="var(--ptb-primary)" />
              <Title order={2}>Auto Shoutouts</Title>
              <HelpButton topic="auto-shoutouts" />
            </Group>
            <Text size="xs" c="dimmed">
              Automatically shout out fellow streamers when they chat, with optional clip playback and AI-generated messages.
            </Text>
          </Stack>
          <Group gap="xs">
            {unconfiguredTeam.length > 0 && (
              <Button
                variant="light"
                leftSection={<Users size={14} />}
                rightSection={<Badge size="xs" variant="filled" circle>{unconfiguredTeam.length}</Badge>}
                onClick={() => setTeamDialogOpen(true)}
              >
                Add Team Members
              </Button>
            )}
            <Button leftSection={<Plus size={14} />} onClick={() => setEditing({ ...EMPTY_DRAFT })}>
              Add Shoutout
            </Button>
          </Group>
        </Group>

        <Tabs defaultValue="streamers" onChange={(tab) => tab === 'settings' && setSettingsVisited(true)}>
          <Tabs.List mb="md">
            <Tabs.Tab value="streamers" leftSection={<Megaphone size={14} />}>Streamers</Tabs.Tab>
            <Tabs.Tab value="settings" leftSection={<Settings2 size={14} />}>Settings &amp; Clip Theme</Tabs.Tab>
          </Tabs.List>
          <Tabs.Panel value="streamers">
            <Stack gap="md">
              {query.isLoading ? (
                <Skeleton height={320} />
              ) : query.isError && !query.data ? (
                <QueryErrorAlert title="Could not load auto shoutouts" error={query.error} onRetry={() => void query.refetch()} />
              ) : (
                <>
                  <SimpleGrid cols={{ base: 2, md: 4 }} spacing="sm">
                    <StatTile label="Configured" value={shoutouts.length} />
                    <StatTile
                      label="Stream Team"
                      value={teamQuery.data ? `${teamCount} / ${teamQuery.data.length}` : '-'}
                      hint={teamQuery.data ? 'team members configured' : 'team not available'}
                    />
                    <StatTile label="Using AI" value={shoutouts.filter((s) => s.useAi).length} />
                    <StatTile label="Never Shouted Out" value={shoutouts.filter((s) => !s.lastShoutoutUtc).length} />
                  </SimpleGrid>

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
                            {teamByLogin.size > 0 && <Chip size="xs" value="team">Team members</Chip>}
                            <Chip size="xs" value="never">Never shouted out</Chip>
                            <Chip size="xs" value="ai">Uses AI</Chip>
                            <Chip size="xs" value="clip">Plays clip</Chip>
                          </Group>
                        </Chip.Group>
                        <TextInput
                          size="xs"
                          w={240}
                          placeholder="Search streamers or messages"
                          leftSection={<Search size={14} />}
                          value={search}
                          onChange={(e) => {
                            setSearch(e.currentTarget.value);
                            setPage(1);
                          }}
                          aria-label="Search shoutouts"
                        />
                      </Group>

                      {filtered.length === 0 ? (
                        <Text size="sm" c="dimmed" ta="center" py="lg">
                          {shoutouts.length === 0 ? 'No auto shoutouts configured yet.' : 'No shoutouts match the current filters.'}
                        </Text>
                      ) : (
                        <>
                          <Table.ScrollContainer minWidth={820}>
                            <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                              <Table.Thead>
                                <Table.Tr>
                                  <Table.Th>Streamer</Table.Th>
                                  <Table.Th>Message</Table.Th>
                                  <Table.Th>AI</Table.Th>
                                  <Table.Th>Clip</Table.Th>
                                  <Table.Th>Last Shoutout</Table.Th>
                                  <Table.Th ta="right">Actions</Table.Th>
                                </Table.Tr>
                              </Table.Thead>
                              <Table.Tbody>
                                {pageRows.map((item) => {
                                  const team = teamByLogin.get(item.name.toLowerCase());
                                  const rowPending = toggleMutation.isPending && toggleMutation.variables?.id === item.id;
                                  return (
                                    <Table.Tr key={item.id}>
                                      <Table.Td>
                                        <Group gap={6} wrap="nowrap">
                                          <Text size="sm" fw={600}>{item.name}</Text>
                                          {team && (
                                            <Tooltip label={`Stream Team: ${team.teamNames.join(', ')}`}>
                                              <Badge size="xs" variant="outline" color="ptbInfo" leftSection={<Users size={10} />}>
                                                Team
                                              </Badge>
                                            </Tooltip>
                                          )}
                                        </Group>
                                      </Table.Td>
                                      <Table.Td><MessageSummary item={item} /></Table.Td>
                                      <Table.Td>
                                        <Switch
                                          size="xs"
                                          checked={item.useAi}
                                          disabled={rowPending}
                                          onChange={(e) => toggleMutation.mutate({ ...item, useAi: e.currentTarget.checked })}
                                          aria-label={`Use AI for ${item.name}`}
                                        />
                                      </Table.Td>
                                      <Table.Td>
                                        <Switch
                                          size="xs"
                                          checked={item.autoPlayClip}
                                          disabled={rowPending}
                                          onChange={(e) => toggleMutation.mutate({ ...item, autoPlayClip: e.currentTarget.checked })}
                                          aria-label={`Play clip for ${item.name}`}
                                        />
                                      </Table.Td>
                                      <Table.Td><RelativeTime value={item.lastShoutoutUtc} /></Table.Td>
                                      <Table.Td ta="right">
                                        <Group gap={4} justify="flex-end" wrap="nowrap">
                                          <Tooltip label="Edit shoutout">
                                            <ActionIcon
                                              size="sm"
                                              variant="subtle"
                                              onClick={() => setEditing({ ...item, customMessage: item.customMessage ?? '' })}
                                              aria-label={`Edit ${item.name}`}
                                            >
                                              <Pencil size={15} />
                                            </ActionIcon>
                                          </Tooltip>
                                          <Tooltip label="Delete shoutout">
                                            <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => setConfirmDelete(item)} aria-label={`Delete ${item.name}`}>
                                              <Trash2 size={15} />
                                            </ActionIcon>
                                          </Tooltip>
                                        </Group>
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
                </>
              )}
            </Stack>
          </Tabs.Panel>
          <Tabs.Panel value="settings">{settingsVisited && <ShoutoutSettingsTab />}</Tabs.Panel>
        </Tabs>
      </Stack>

      <EditorModal
        opened={Boolean(editing)}
        title={editing?.id ? `Edit Shoutout: ${editing.name}` : 'Add Auto Shoutout'}
        pending={saveMutation.isPending}
        submitLabel={editing?.id ? 'Save Changes' : 'Add Shoutout'}
        validationError={draftError}
        onClose={() => setEditing(null)}
        onSubmit={() => editing && saveMutation.mutate(editing)}
      >
        {editing && <ShoutoutFields draft={editing} onChange={setEditing} />}
      </EditorModal>

      <TeamMembersDialog
        opened={teamDialogOpen}
        members={unconfiguredTeam}
        onClose={() => setTeamDialogOpen(false)}
        onAdded={() => {
          setTeamDialogOpen(false);
          invalidate();
        }}
      />

      <ConfirmDialog
        opened={Boolean(confirmDelete)}
        title="Delete Shoutout"
        message={<>Delete the auto shoutout for <strong>{confirmDelete?.name}</strong>?</>}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => confirmDelete && deleteMutation.mutate(confirmDelete)}
        onClose={() => setConfirmDelete(null)}
      />
    </Container>
  );
}

function MessageSummary({ item }: { item: AutoShoutoutDto }) {
  if (item.useAi) {
    return (
      <Group gap={4}>
        <Badge size="sm" variant="light" color="ptbSecondary">AI generated</Badge>
        {item.additionalPrompt && (
          <Tooltip label={item.additionalPrompt} multiline maw={360}>
            <Badge size="sm" variant="outline" color="ptbSecondary">Extra prompt</Badge>
          </Tooltip>
        )}
        {item.customMessage && (
          <Tooltip label={`Used if AI fails: ${item.customMessage}`} multiline maw={360}>
            <Badge size="sm" variant="outline" color="gray">Fallback</Badge>
          </Tooltip>
        )}
      </Group>
    );
  }

  if (item.customMessage) {
    return (
      <Tooltip label={item.customMessage} multiline maw={360}>
        <Group gap={6} wrap="nowrap">
          <Badge size="sm" variant="light">Custom</Badge>
          <Text size="sm" maw={260} truncate="end">{item.customMessage}</Text>
        </Group>
      </Tooltip>
    );
  }

  return <Badge size="sm" variant="light" color="gray">Default message</Badge>;
}

function ShoutoutFields({ draft, onChange }: { draft: ShoutoutDraft; onChange: (d: ShoutoutDraft) => void }) {
  return (
    <>
      <TextInput
        label="Streamer Username"
        description="Twitch username of the streamer to shout out when they chat."
        required
        data-autofocus
        value={draft.name}
        onChange={(e) => onChange({ ...draft, name: e.currentTarget.value })}
      />
      <Switch
        label="Use AI generated shoutout"
        description="The AI writes a personalized message from the streamer's title, game, and bio."
        checked={draft.useAi}
        onChange={(e) => onChange({ ...draft, useAi: e.currentTarget.checked })}
      />
      {draft.useAi && (
        <Textarea
          label="Additional AI Prompt (Optional)"
          description="Extra instructions for the AI, for example tone, lore, or inside jokes."
          autosize
          minRows={2}
          value={draft.additionalPrompt}
          onChange={(e) => onChange({ ...draft, additionalPrompt: e.currentTarget.value })}
        />
      )}
      <Textarea
        label={draft.useAi ? 'Fallback Message (Optional)' : 'Custom Message (Optional)'}
        description={
          draft.useAi
            ? 'Sent if AI generation fails. Use (name) and (game) as placeholders.'
            : 'Leave empty to use the default shoutout. Use (name) and (game) as placeholders.'
        }
        autosize
        minRows={2}
        value={draft.customMessage ?? ''}
        onChange={(e) => onChange({ ...draft, customMessage: e.currentTarget.value })}
      />
      <Switch
        label="Auto play clip"
        description="Plays one of the streamer's clips on the overlay."
        checked={draft.autoPlayClip}
        onChange={(e) => onChange({ ...draft, autoPlayClip: e.currentTarget.checked })}
      />
    </>
  );
}

interface TeamMembersDialogProps {
  opened: boolean;
  members: StreamTeamMemberDto[];
  onClose: () => void;
  onAdded: () => void;
}

function TeamMembersDialog({ opened, members, onClose, onAdded }: TeamMembersDialogProps) {
  const [selected, setSelected] = useState<string[]>([]);
  const [useAi, setUseAi] = useState(true);
  const [autoPlayClip, setAutoPlayClip] = useState(false);

  const mutation = useMutation({
    mutationFn: () => bulkAddAutoShoutouts(selected, autoPlayClip, useAi),
    onSuccess: (result) => {
      const skipped = result.skipped.length > 0 ? ` ${result.skipped.length} already existed.` : '';
      notifications.show({ title: 'Team Added', message: `Added ${result.added.length} streamer(s).${skipped}`, color: 'ptbSuccess' });
      setSelected([]);
      onAdded();
    },
    onError: (err) =>
      notifications.show({ title: 'Add Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const allSelected = members.length > 0 && selected.length === members.length;
  const close = () => {
    if (mutation.isPending) return;
    setSelected([]);
    onClose();
  };

  return (
    <Modal
      opened={opened}
      onClose={close}
      title="Add Stream Team Members"
      size="lg"
      centered
      closeOnClickOutside={!mutation.isPending}
      closeOnEscape={!mutation.isPending}
      withCloseButton={!mutation.isPending}
    >
      <Stack gap="sm">
        <Text size="sm" c="dimmed">
          These stream team members do not have an auto shoutout yet. Select who to add; you can fine tune each one afterwards.
        </Text>
        <Checkbox
          label={`Select all (${members.length})`}
          checked={allSelected}
          indeterminate={selected.length > 0 && !allSelected}
          onChange={() => setSelected(allSelected ? [] : members.map((m) => m.login))}
        />
        <ScrollArea.Autosize mah={320} offsetScrollbars>
          <Stack gap={6}>
            {members.map((m) => (
              <Checkbox
                key={m.login}
                checked={selected.includes(m.login)}
                onChange={(e) =>
                  setSelected((prev) => (e.currentTarget.checked ? [...prev, m.login] : prev.filter((x) => x !== m.login)))
                }
                label={
                  <Group gap={6}>
                    <Text size="sm" fw={600}>{m.displayName}</Text>
                    <Text size="xs" c="dimmed">{m.teamNames.join(', ')}</Text>
                  </Group>
                }
              />
            ))}
          </Stack>
        </ScrollArea.Autosize>
        <Group gap="lg">
          <Switch label="Use AI" checked={useAi} onChange={(e) => setUseAi(e.currentTarget.checked)} />
          <Switch label="Auto play clip" checked={autoPlayClip} onChange={(e) => setAutoPlayClip(e.currentTarget.checked)} />
        </Group>
        <Group justify="flex-end">
          <Button variant="default" disabled={mutation.isPending} onClick={close}>Cancel</Button>
          <Button loading={mutation.isPending} disabled={selected.length === 0} onClick={() => mutation.mutate()}>
            Add {selected.length > 0 ? selected.length : ''} Streamer{selected.length === 1 ? '' : 's'}
          </Button>
        </Group>
      </Stack>
    </Modal>
  );
}
