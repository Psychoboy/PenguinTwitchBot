import {
  ActionIcon,
  Alert,
  Autocomplete,
  Badge,
  Button,
  Card,
  Container,
  Divider,
  Grid,
  Group,
  Paper,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Text,
  TextInput,
  Title,
  Tooltip,
  UnstyledButton,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ChevronDown, ChevronRight, Folder, Play, Plus, Save, Search, Terminal, Trash2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import {
  createActionCommand,
  deleteActionCommand,
  fetchActionCommandLinkedActions,
  fetchActionCommandsAdmin,
  fetchCommandPointTypes,
  updateActionCommand,
  type ActionCommandAdminDto,
} from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { BaseCommandFields, DEFAULT_BASE_COMMAND_FIELDS } from './BaseCommandFields';
import { HelpButton } from '../../../components/help/HelpButton';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { useDeepLink } from '../../../hooks/useDeepLink';

type ActionCommandDraft = Omit<ActionCommandAdminDto, 'id'> & { id?: string };

const EMPTY_CMD: ActionCommandDraft = {
  commandName: '',
  ...DEFAULT_BASE_COMMAND_FIELDS,
};

export function ActionCommandsPage() {
  return (
    <AdminAccessGuard>
      <ActionCommandsContent />
    </AdminAccessGuard>
  );
}

function ActionCommandsContent() {
  const queryClient = useQueryClient();
  const [searchParams, setSearchParams] = useSearchParams();
  const initialId = searchParams.get('commandId');

  const [search, setSearch] = useState('');
  const [categoryFilter, setCategoryFilter] = useState<string | null>(null);
  const [expandedCategories, setExpandedCategories] = useState<Record<string, boolean>>({});
  const [selectedId, setSelectedId] = useState<string | null>(initialId);
  const [isNew, setIsNew] = useState(false);
  const [draft, setDraft] = useState<ActionCommandDraft | null>(null);
  const [confirmDeleteOpen, setConfirmDeleteOpen] = useState(false);

  const query = useQuery({
    queryKey: ['admin-action-commands'],
    queryFn: ({ signal }) => fetchActionCommandsAdmin(signal),
  });
  const pointTypesQuery = useQuery({
    queryKey: ['admin-command-point-types'],
    queryFn: ({ signal }) => fetchCommandPointTypes(signal),
  });

  const commands = useMemo(() => query.data ?? [], [query.data]);
  const selectedCommand = useMemo(
    () => (isNew ? null : commands.find((c) => c.id === selectedId) ?? null),
    [isNew, commands, selectedId],
  );

  const currentDraft: ActionCommandDraft | null = isNew
    ? draft
    : draft && draft.id === selectedCommand?.id
      ? draft
      : selectedCommand
        ? { ...selectedCommand }
        : null;

  const linkedActionsQuery = useQuery({
    queryKey: ['admin-action-command-actions', selectedCommand?.id],
    queryFn: ({ signal }) => fetchActionCommandLinkedActions(selectedCommand!.id, signal),
    enabled: Boolean(selectedCommand?.id && !isNew),
  });

  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-action-commands'] });

  useDeepLink('commandId', true, (id) => {
    if (id === selectedId) return;
    setIsNew(false);
    setSelectedId(id);
    setDraft(null);
  });

  const selectCommand = (c: ActionCommandAdminDto) => {
    setIsNew(false);
    setSelectedId(c.id);
    setDraft(null);
    setSearchParams({ commandId: c.id }, { replace: true });
  };

  const startNew = () => {
    setIsNew(true);
    setSelectedId(null);
    setDraft({ ...EMPTY_CMD });
    setSearchParams({}, { replace: true });
  };

  const cancelEdit = () => {
    setIsNew(false);
    setSelectedId(null);
    setDraft(null);
    setSearchParams({}, { replace: true });
  };

  const saveMutation = useMutation({
    mutationFn: async (cmd: ActionCommandDraft) => {
      if (cmd.id && !isNew) {
        await updateActionCommand(cmd.id, cmd);
        return cmd.id;
      }
      const created = await createActionCommand(cmd);
      return created.id;
    },
    onSuccess: (savedId) => {
      notifications.show({ title: 'Saved', message: 'Action command saved.', color: 'ptbSuccess' });
      setIsNew(false);
      setSelectedId(savedId);
      setDraft(null);
      setSearchParams({ commandId: savedId }, { replace: true });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteActionCommand(id),
    onSuccess: () => {
      setConfirmDeleteOpen(false);
      cancelEdit();
      notifications.show({ title: 'Deleted', message: 'Action command removed.', color: 'ptbInfo' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const categories = useMemo(() => {
    const set = new Set<string>();
    for (const c of commands) {
      const cat = c.category?.trim();
      if (cat) set.add(cat);
    }
    return Array.from(set).sort((a, b) => a.localeCompare(b, undefined, { sensitivity: 'base' }));
  }, [commands]);

  const groupedCommands = useMemo(() => {
    const term = search.trim().toLowerCase();
    const filtered = commands.filter((c) => {
      const cat = c.category?.trim() || '';
      if (categoryFilter && cat !== categoryFilter) return false;
      return (
        !term ||
        c.commandName.toLowerCase().includes(term) ||
        c.description.toLowerCase().includes(term) ||
        cat.toLowerCase().includes(term)
      );
    });
    const map = new Map<string, ActionCommandAdminDto[]>();
    for (const c of filtered) {
      const grp = c.category?.trim() || 'None';
      const arr = map.get(grp) ?? [];
      arr.push(c);
      map.set(grp, arr);
    }
    return Array.from(map.entries()).sort(([a], [b]) => {
      if (a === 'None') return 1;
      if (b === 'None') return -1;
      return a.localeCompare(b, undefined, { sensitivity: 'base' });
    });
  }, [commands, search, categoryFilter]);

  const patchDraft = (patch: Partial<ActionCommandDraft>) => {
    if (!currentDraft) return;
    setDraft({ ...currentDraft, ...patch });
  };

  const canSave =
    currentDraft != null &&
    currentDraft.commandName.trim().length > 0 &&
    !(currentDraft.cost > 0 && !currentDraft.pointTypeId);

  if (query.isLoading) return <Container fluid py="md"><Skeleton height={360} /></Container>;
  if (query.isError) return <Container fluid py="md"><QueryErrorAlert title="Failed to load commands" error={query.error} onRetry={() => void query.refetch()} /></Container>;

  return (
    <Container fluid px="md" py="sm">
      <Stack gap="md">
        <Stack gap={2}>
          <Group gap="xs">
            <Terminal size={24} color="var(--ptb-primary)" />
            <Title order={2}>Action Commands</Title>
            <HelpButton topic="action-commands" />
            <Badge color="ptbInfo" variant="light">{commands.length}</Badge>
          </Group>
          <Text size="sm" c="dimmed">Manage action commands for the bot.</Text>
        </Stack>

        <Grid gap="md" align="stretch">
          {/* Left Panel - Commands List */}
          <Grid.Col span={{ base: 12, lg: 4 }}>
            <Card withBorder className="ptb-surface" padding="sm" style={{ height: 'calc(100vh - 155px)', minHeight: 500, display: 'flex', flexDirection: 'column' }}>
              <Stack gap="xs" style={{ flex: 1, minHeight: 0 }}>
                <Group justify="space-between">
                  <Text fw={600}>Commands ({commands.length})</Text>
                  <Tooltip label="New Action Command">
                    <ActionIcon color="cyan" variant="light" onClick={startNew} aria-label="New Action Command">
                      <Plus size={16} />
                    </ActionIcon>
                  </Tooltip>
                </Group>

                <TextInput
                  size="xs"
                  placeholder="Search commands..."
                  leftSection={<Search size={14} />}
                  value={search}
                  onChange={(e) => setSearch(e.currentTarget.value)}
                />
                <Select
                  size="xs"
                  clearable
                  placeholder="All Categories"
                  data={categories}
                  value={categoryFilter}
                  onChange={setCategoryFilter}
                />
                <Divider />

                <Stack gap={6} style={{ flex: 1, overflowY: 'auto', minHeight: 0 }}>
                  {groupedCommands.length === 0 ? (
                    <Text size="sm" c="dimmed" ta="center" py="md">No commands found.</Text>
                  ) : (
                    groupedCommands.map(([cat, items]) => {
                      const hasSel = items.some((c) => !isNew && c.id === selectedCommand?.id);
                      const isExpanded = Boolean(search.trim() || categoryFilter || expandedCategories[cat] || (hasSel && expandedCategories[cat] !== false));
                      return (
                        <Stack key={cat} gap={4}>
                          <UnstyledButton
                            onClick={() => setExpandedCategories((prev) => ({ ...prev, [cat]: !isExpanded }))}
                            px="xs"
                            py={4}
                            style={{ borderRadius: 'var(--mantine-radius-sm)', backgroundColor: 'rgba(255, 255, 255, 0.03)' }}
                          >
                            <Group justify="space-between" wrap="nowrap" gap="xs">
                              <Group gap={6} wrap="nowrap" style={{ minWidth: 0 }}>
                                {isExpanded ? <ChevronDown size={14} /> : <ChevronRight size={14} />}
                                <Folder size={13} color="var(--ptb-primary)" />
                                <Text size="xs" fw={700} truncate>{cat}</Text>
                              </Group>
                              <Badge size="xs" variant="light">{items.length}</Badge>
                            </Group>
                          </UnstyledButton>
                          {isExpanded && (
                            <Stack gap={4} pl="xs">
                              {items.map((c) => {
                                const isSel = !isNew && selectedCommand?.id === c.id;
                                return (
                                  <Paper
                                    key={c.id}
                                    withBorder
                                    p="xs"
                                    style={{
                                      cursor: 'pointer',
                                      borderColor: isSel ? 'var(--ptb-primary)' : undefined,
                                      backgroundColor: isSel ? 'rgba(0, 212, 255, 0.06)' : undefined,
                                    }}
                                    onClick={() => selectCommand(c)}
                                  >
                                    <Group justify="space-between" wrap="nowrap" gap="xs">
                                      <Text size="sm" fw={isSel ? 700 : 500} truncate>!{c.commandName}</Text>
                                      <Badge size="xs" color={c.disabled ? 'ptbError' : 'ptbSuccess'}>
                                        {c.disabled ? 'Disabled' : 'Enabled'}
                                      </Badge>
                                    </Group>
                                  </Paper>
                                );
                              })}
                            </Stack>
                          )}
                        </Stack>
                      );
                    })
                  )}
                </Stack>
              </Stack>
            </Card>
          </Grid.Col>

          {/* Right Panel - Triggered Actions + Inline CommandEditor */}
          <Grid.Col span={{ base: 12, lg: 8 }}>
            {!currentDraft ? (
              <Card withBorder className="ptb-surface" padding="xl" style={{ minHeight: 'calc(100vh - 155px)' }}>
                <Stack align="center" justify="center" h="100%" gap="xs" py="xl">
                  <Terminal size={36} color="var(--ptb-primary)" />
                  <Text fw={600} c="dimmed">Select a command to view details</Text>
                  <Text size="sm" c="dimmed">Or click + to create a new action command.</Text>
                </Stack>
              </Card>
            ) : (
              <Stack gap="md">
                {!isNew && selectedCommand && (
                  <Card withBorder className="ptb-surface" padding="md">
                    <Stack gap="sm">
                      <Group gap="xs">
                        <Play size={16} color="var(--ptb-primary)" />
                        <Text fw={700} size="sm">Actions Triggered by This Command</Text>
                      </Group>
                      {linkedActionsQuery.isLoading ? (
                        <Skeleton height={44} />
                      ) : (linkedActionsQuery.data?.length ?? 0) === 0 ? (
                        <Alert color="ptbInfo" variant="light">
                          This command does not trigger any actions yet. Associate actions by adding a Command trigger in{' '}
                          <Link to="/actions/manage">Manage Actions</Link>.
                        </Alert>
                      ) : (
                        <Stack gap="xs">
                          {(linkedActionsQuery.data ?? []).map((act) => (
                            <Group key={act.id} justify="space-between" p="xs" style={{ border: '1px solid var(--mantine-color-default-border)', borderRadius: 6 }}>
                              <Stack gap={0}>
                                <Link to={`/actions/manage?actionId=${encodeURIComponent(act.id)}`} style={{ fontWeight: 600 }}>
                                  {act.name}
                                </Link>
                                {act.group && <Text size="xs" c="dimmed">Group: {act.group}</Text>}
                              </Stack>
                              <Group gap="xs">
                                <Badge size="xs" color={act.enabled ? 'ptbSuccess' : 'ptbError'}>
                                  {act.enabled ? 'Enabled' : 'Disabled'}
                                </Badge>
                                <Badge size="xs" color="ptbInfo" variant="light">
                                  {act.subActionCount} SubActions
                                </Badge>
                              </Group>
                            </Group>
                          ))}
                        </Stack>
                      )}
                    </Stack>
                  </Card>
                )}

                <Card withBorder className="ptb-surface" padding="md">
                  <Stack gap="md">
                    <Group justify="space-between" wrap="wrap">
                      <Text fw={700} size="md">
                        {isNew ? 'New Command' : `Edit Command: !${selectedCommand?.commandName ?? currentDraft.commandName}`}
                      </Text>
                      <Group gap="xs">
                        <Button
                          size="xs"
                          leftSection={<Save size={14} />}
                          loading={saveMutation.isPending}
                          disabled={!canSave}
                          onClick={() => saveMutation.mutate(currentDraft)}
                        >
                          Save
                        </Button>
                        {!isNew && selectedCommand && (
                          <Button
                            size="xs"
                            color="ptbError"
                            leftSection={<Trash2 size={14} />}
                            onClick={() => setConfirmDeleteOpen(true)}
                          >
                            Delete
                          </Button>
                        )}
                        <Button size="xs" variant="default" onClick={cancelEdit}>
                          Cancel
                        </Button>
                      </Group>
                    </Group>

                    <Divider />

                    <Stack gap="xs">
                      <Text fw={700} size="sm" c="var(--ptb-primary)">Command Identity</Text>
                      <Divider />
                      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                        <TextInput
                          label="Command Name"
                          description="Do not include the ! prefix"
                          inputWrapperOrder={['label', 'input', 'description', 'error']}
                          required
                          value={currentDraft.commandName}
                          onChange={(e) => patchDraft({ commandName: e.currentTarget.value })}
                        />
                        <Autocomplete
                          label="Category"
                          placeholder="Pick or type a category"
                          data={categories}
                          value={currentDraft.category}
                          onChange={(v) => patchDraft({ category: v })}
                        />
                      </SimpleGrid>
                      <TextInput
                        label="Description"
                        value={currentDraft.description}
                        onChange={(e) => patchDraft({ description: e.currentTarget.value })}
                      />
                    </Stack>

                    <BaseCommandFields
                      value={currentDraft}
                      onChange={patchDraft}
                      pointTypes={pointTypesQuery.data ?? []}
                      requirePointTypeWhenCostPositive
                    />
                  </Stack>
                </Card>
              </Stack>
            )}
          </Grid.Col>
        </Grid>
      </Stack>

      <ConfirmDialog
        opened={confirmDeleteOpen}
        title="Delete Action Command"
        message={<>Delete action command <strong>!{selectedCommand?.commandName}</strong>?</>}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => selectedCommand && deleteMutation.mutate(selectedCommand.id)}
        onClose={() => setConfirmDeleteOpen(false)}
      />
    </Container>
  );
}
