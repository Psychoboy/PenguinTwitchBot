import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Divider,
  Grid,
  Group,
  NumberInput,
  ScrollArea,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Text,
  TextInput,
  Tooltip,
  UnstyledButton,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Clock, Play, Plus, Save, Search, Trash2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { fetchActionsWorkspace } from '../../../api/actionsAdminApi';
import {
  addActionToTimerGroup,
  createTimerGroup,
  deleteTimerGroup,
  fetchTimerGroupActions,
  fetchTimersAdmin,
  removeActionFromTimerGroup,
  runTimerGroup,
  updateTimerGroup,
  type TimerGroupAdminDto,
} from '../../../api/commandsAdminApi';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { PageHeader } from '../../../components/PageHeader';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { EditorModal } from '../../../components/EditorModal';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { useDeepLink } from '../../../hooks/useDeepLink';

type TimerDraft = Omit<TimerGroupAdminDto, 'id' | 'lastRunUtc' | 'nextRunUtc'> & { id?: string };

const EMPTY_TIMER: TimerDraft = {
  name: '',
  active: true,
  repeat: true,
  onlineOnly: true,
  intervalMinimumSeconds: 300,
  intervalMaximumSeconds: 900,
  minimumMessages: 15,
  shuffle: true,
};

function formatLocal(iso?: string | null): string {
  if (!iso) return '-';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime()) || d.getFullYear() < 1971) return '-';
  return d.toLocaleString();
}

function formatShortTime(iso?: string | null): string {
  if (!iso) return '-';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime()) || d.getFullYear() < 1971) return '-';
  return d.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
}

export function TimersPage() {
  return (
    <AdminAccessGuard>
      <TimersContent />
    </AdminAccessGuard>
  );
}

function TimersContent() {
  const queryClient = useQueryClient();
  const [searchParams, setSearchParams] = useSearchParams();
  const initialId = searchParams.get('timerGroupId');

  const [search, setSearch] = useState('');
  const [selectedId, setSelectedId] = useState<string | null>(initialId);
  const [isNew, setIsNew] = useState(false);
  const [draft, setDraft] = useState<TimerDraft | null>(null);
  const [addActionOpen, setAddActionOpen] = useState(false);
  const [confirmDelete, setConfirmDelete] = useState<{ id: string; name: string } | null>(null);
  const [selectedActionToAdd, setSelectedActionToAdd] = useState<string | null>(null);

  const timersQuery = useQuery({
    queryKey: ['admin-timers'],
    queryFn: ({ signal }) => fetchTimersAdmin(signal),
  });

  const timers = useMemo(() => timersQuery.data ?? [], [timersQuery.data]);
  const selectedTimer = useMemo(
    () => (isNew ? null : timers.find((t) => t.id === selectedId) ?? null),
    [isNew, timers, selectedId],
  );

  const currentDraft: TimerDraft | null = isNew
    ? draft
    : draft && draft.id === selectedTimer?.id
      ? draft
      : selectedTimer
        ? {
            id: selectedTimer.id,
            name: selectedTimer.name,
            active: selectedTimer.active,
            repeat: selectedTimer.repeat,
            onlineOnly: selectedTimer.onlineOnly,
            intervalMinimumSeconds: selectedTimer.intervalMinimumSeconds,
            intervalMaximumSeconds: selectedTimer.intervalMaximumSeconds,
            minimumMessages: selectedTimer.minimumMessages,
            shuffle: selectedTimer.shuffle,
          }
        : null;

  const actionsQuery = useQuery({
    queryKey: ['admin-timer-actions', selectedTimer?.id],
    queryFn: ({ signal }) => fetchTimerGroupActions(selectedTimer!.id, signal),
    enabled: Boolean(selectedTimer?.id && !isNew),
  });

  const allActionsQuery = useQuery({
    queryKey: ['admin-actions-workspace'],
    queryFn: ({ signal }) => fetchActionsWorkspace(signal),
    enabled: addActionOpen,
  });

  const invalidateTimers = () => void queryClient.invalidateQueries({ queryKey: ['admin-timers'] });
  const invalidateTimerActions = (id?: string) => {
    if (id) void queryClient.invalidateQueries({ queryKey: ['admin-timer-actions', id] });
  };

  useDeepLink('timerGroupId', true, (id) => {
    if (id === selectedId) return;
    setIsNew(false);
    setSelectedId(id);
    setDraft(null);
  });

  const selectTimer = (t: TimerGroupAdminDto) => {
    setIsNew(false);
    setSelectedId(t.id);
    setDraft(null);
    setSearchParams({ timerGroupId: t.id }, { replace: true });
  };

  const startNewTimer = () => {
    setIsNew(true);
    setSelectedId(null);
    setDraft({ ...EMPTY_TIMER });
    setSearchParams({}, { replace: true });
  };

  const cancelEdit = () => {
    setIsNew(false);
    setSelectedId(null);
    setDraft(null);
    setSearchParams({}, { replace: true });
  };

  const saveMutation = useMutation({
    mutationFn: async (t: TimerDraft) => {
      if (t.id && !isNew) {
        await updateTimerGroup(t.id, t);
        return t.id;
      }
      const created = await createTimerGroup(t);
      return created.id;
    },
    onSuccess: (savedId) => {
      notifications.show({ title: 'Saved', message: 'Timer group saved.', color: 'ptbSuccess' });
      setIsNew(false);
      setSelectedId(savedId);
      setDraft(null);
      setSearchParams({ timerGroupId: savedId }, { replace: true });
      invalidateTimers();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteTimerGroup(id),
    onSuccess: () => {
      setConfirmDelete(null);
      notifications.show({ title: 'Deleted', message: 'Timer group deleted.', color: 'ptbInfo' });
      cancelEdit();
      invalidateTimers();
    },
    onError: (err) => notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const runMutation = useMutation({
    mutationFn: (id: string) => runTimerGroup(id),
    onSuccess: () => {
      notifications.show({ title: 'Triggered', message: 'Timer group executed.', color: 'ptbSuccess' });
      invalidateTimers();
    },
    onError: (err) => notifications.show({ title: 'Run Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const addActionMutation = useMutation({
    mutationFn: ({ timerId, actionId }: { timerId: string; actionId: string }) => addActionToTimerGroup(timerId, actionId),
    onSuccess: (_d, vars) => {
      notifications.show({ title: 'Added', message: 'Action added to timer group.', color: 'ptbSuccess' });
      setAddActionOpen(false);
      setSelectedActionToAdd(null);
      invalidateTimerActions(vars.timerId);
    },
    onError: (err) => notifications.show({ title: 'Add Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const removeActionMutation = useMutation({
    mutationFn: ({ timerId, actionId }: { timerId: string; actionId: string }) => removeActionFromTimerGroup(timerId, actionId),
    onSuccess: (_d, vars) => {
      notifications.show({ title: 'Removed', message: 'Action removed from timer group.', color: 'ptbInfo' });
      invalidateTimerActions(vars.timerId);
    },
    onError: (err) => notifications.show({ title: 'Remove Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const filteredTimers = useMemo(() => {
    const term = search.trim().toLowerCase();
    return timers.filter((t) => !term || t.name.toLowerCase().includes(term));
  }, [timers, search]);

  const availableActionsToAdd = useMemo(() => {
    const existingIds = new Set((actionsQuery.data ?? []).map((a) => a.id));
    return (allActionsQuery.data?.actions ?? [])
      .filter((a) => !existingIds.has(a.id))
      .map((a) => ({
        value: a.id,
        label: a.group ? `${a.name} (${a.group})` : a.name,
      }));
  }, [actionsQuery.data, allActionsQuery.data]);

  const canSave =
    currentDraft != null &&
    currentDraft.name.trim().length > 0 &&
    currentDraft.intervalMaximumSeconds >= currentDraft.intervalMinimumSeconds;

  const patchDraft = (patch: Partial<TimerDraft>) => {
    if (!currentDraft) return;
    setDraft({ ...currentDraft, ...patch });
  };

  if (timersQuery.isLoading) return <Container fluid py="sm"><Skeleton height={360} /></Container>;
  if (timersQuery.isError) {
    return (
      <Container fluid py="sm">
        <QueryErrorAlert title="Error loading timers" error={timersQuery.error} onRetry={() => void timersQuery.refetch()} />
      </Container>
    );
  }

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <PageHeader
          icon={Clock}
          title="Timers"
          description="Manage automated timers and their associated actions."
          helpTopic="manage-timers"
          badge={<Badge color="ptbInfo" variant="light">{timers.length}</Badge>}
        />

        <Grid gap="md">
          {/* Left Panel - Timers List */}
          <Grid.Col span={{ base: 12, md: 4 }}>
            <Card withBorder className="ptb-surface" padding="sm">
              <Stack gap="xs">
                <Group justify="space-between">
                  <Text fw={600} size="sm">Timers ({timers.length})</Text>
                  <Tooltip label="New Timer Group">
                    <ActionIcon color="ptbInfo" variant="light" onClick={startNewTimer} aria-label="New Timer Group">
                      <Plus size={16} />
                    </ActionIcon>
                  </Tooltip>
                </Group>

                <TextInput
                  size="xs"
                  placeholder="Search timers..."
                  leftSection={<Search size={14} />}
                  value={search}
                  onChange={(e) => setSearch(e.currentTarget.value)}
                />
                <Divider />

                <ScrollArea.Autosize mah="calc(100vh - 260px)">
                  {filteredTimers.length === 0 ? (
                    <Text size="xs" c="dimmed" ta="center" py="md">No timer groups found.</Text>
                  ) : (
                    <Stack gap={4}>
                      {filteredTimers.map((t) => {
                        const isSelected = !isNew && selectedTimer?.id === t.id;
                        return (
                          <UnstyledButton
                            key={t.id}
                            onClick={() => selectTimer(t)}
                            p="xs"
                            style={{
                              borderRadius: 'var(--mantine-radius-sm)',
                              border: isSelected ? '1px solid var(--ptb-primary)' : '1px solid transparent',
                              backgroundColor: isSelected ? 'rgba(0, 212, 255, 0.08)' : undefined,
                            }}
                          >
                            <Stack gap={4}>
                              <Text size="sm" fw={600}>{t.name}</Text>
                              <Group gap={4} wrap="wrap">
                                <Badge size="xs" color={t.active ? 'ptbSuccess' : 'ptbError'}>
                                  {t.active ? 'Active' : 'Inactive'}
                                </Badge>
                                <Badge size="xs" color="ptbInfo" variant="light">
                                  {t.intervalMinimumSeconds}-{t.intervalMaximumSeconds} sec
                                </Badge>
                                {!t.repeat && <Badge size="xs" color="ptbWarning">Once</Badge>}
                              </Group>
                              <Text size="11px" c="dimmed">Next: {formatShortTime(t.nextRunUtc)}</Text>
                            </Stack>
                          </UnstyledButton>
                        );
                      })}
                    </Stack>
                  )}
                </ScrollArea.Autosize>
              </Stack>
            </Card>
          </Grid.Col>

          {/* Right Panel - Timer Details & Actions */}
          <Grid.Col span={{ base: 12, md: 8 }}>
            {!currentDraft ? (
              <Card withBorder className="ptb-surface" padding="xl" mih={360}>
                <Stack align="center" justify="center" h="100%" gap="xs" py="xl">
                  <Clock size={36} color="var(--ptb-primary)" />
                  <Text fw={600} c="dimmed">Select a timer group to view details</Text>
                  <Text size="xs" c="dimmed">Or click + to create a new timer group.</Text>
                </Stack>
              </Card>
            ) : (
              <Stack gap="md">
                {/* Actions in This Timer Group */}
                {!isNew && selectedTimer && (
                  <Card withBorder className="ptb-surface" padding="md">
                    <Stack gap="sm">
                      <Group justify="space-between">
                        <Group gap="xs">
                          <Play size={16} color="var(--ptb-primary)" />
                          <Text fw={600} size="sm">Actions in This Timer Group</Text>
                        </Group>
                        <Button
                          size="xs"
                          variant="light"
                          leftSection={<Plus size={14} />}
                          onClick={() => setAddActionOpen(true)}
                        >
                          Add Action
                        </Button>
                      </Group>

                      {actionsQuery.isLoading ? (
                        <Skeleton height={48} />
                      ) : (actionsQuery.data?.length ?? 0) === 0 ? (
                        <Alert color="ptbInfo" variant="light">
                          This timer group does not have any actions yet. Add actions to execute when the timer fires.
                        </Alert>
                      ) : (
                        <Stack gap="xs">
                          {(actionsQuery.data ?? []).map((act) => (
                            <Group key={act.id} justify="space-between" p="xs" style={{ border: '1px solid var(--mantine-color-default-border)', borderRadius: 6 }}>
                              <Stack gap={0}>
                                <Link to={`/actions/manage?actionId=${encodeURIComponent(act.id)}`} style={{ fontWeight: 600, fontSize: 13 }}>
                                  {act.name}
                                </Link>
                                {act.group && <Text size="11px" c="dimmed">Group: {act.group}</Text>}
                              </Stack>
                              <Group gap="xs">
                                <Badge size="xs" color={act.enabled ? 'ptbSuccess' : 'ptbError'}>
                                  {act.enabled ? 'Enabled' : 'Disabled'}
                                </Badge>
                                <Badge size="xs" color="ptbInfo" variant="light">
                                  {act.subActionCount} SubActions
                                </Badge>
                                <Tooltip label="Remove from timer group">
                                  <ActionIcon
                                    size="sm"
                                    variant="subtle"
                                    color="ptbError"
                                    aria-label={`Remove ${act.name}`}
                                    onClick={() => removeActionMutation.mutate({ timerId: selectedTimer.id, actionId: act.id })}
                                  >
                                    <Trash2 size={14} />
                                  </ActionIcon>
                                </Tooltip>
                              </Group>
                            </Group>
                          ))}
                        </Stack>
                      )}

                      <Divider />
                      <Group>
                        <Button
                          size="xs"
                          variant="outline"
                          leftSection={<Play size={14} />}
                          loading={runMutation.isPending}
                          onClick={() => runMutation.mutate(selectedTimer.id)}
                        >
                          Run Timer Group Now
                        </Button>
                      </Group>
                    </Stack>
                  </Card>
                )}

                {/* Inline TimerGroupEditor */}
                <Card withBorder className="ptb-surface" padding="md">
                  <Stack gap="md">
                    <Group justify="space-between" wrap="wrap">
                      <Text fw={700} size="md">
                        {isNew ? 'New Timer' : `Edit Timer: ${selectedTimer?.name ?? currentDraft.name}`}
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
                        {!isNew && selectedTimer && (
                          <Button
                            size="xs"
                            color="ptbError"
                            leftSection={<Trash2 size={14} />}
                            onClick={() => setConfirmDelete(selectedTimer)}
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
                      <Text fw={600} size="sm">Basic Information</Text>
                      <TextInput
                        label="Name"
                        description="A unique name for this timer group"
                        required
                        value={currentDraft.name}
                        onChange={(e) => patchDraft({ name: e.currentTarget.value })}
                      />
                    </Stack>

                    <Divider />

                    <Stack gap="xs">
                      <Text fw={600} size="sm">Timing Settings</Text>
                      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                        <NumberInput
                          label="Minimum Interval (seconds)"
                          description="Minimum time between timer executions"
                          min={10}
                          allowDecimal={false}
                          value={currentDraft.intervalMinimumSeconds}
                          onChange={(v) => patchDraft({ intervalMinimumSeconds: typeof v === 'number' ? v : 10 })}
                        />
                        <NumberInput
                          label="Maximum Interval (seconds)"
                          description="Maximum time between timer executions"
                          min={10}
                          allowDecimal={false}
                          value={currentDraft.intervalMaximumSeconds}
                          error={currentDraft.intervalMaximumSeconds < currentDraft.intervalMinimumSeconds ? 'Max must be >= Min' : undefined}
                          onChange={(v) => patchDraft({ intervalMaximumSeconds: typeof v === 'number' ? v : 10 })}
                        />
                        <NumberInput
                          label="Minimum Messages"
                          description="Minimum chat messages required since last execution"
                          min={0}
                          allowDecimal={false}
                          value={currentDraft.minimumMessages}
                          onChange={(v) => patchDraft({ minimumMessages: typeof v === 'number' ? v : 0 })}
                        />
                      </SimpleGrid>

                      {!isNew && selectedTimer && (
                        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm" pt="xs">
                          <TextInput label="Last Run" value={formatLocal(selectedTimer.lastRunUtc)} readOnly />
                          <TextInput label="Next Run" value={formatLocal(selectedTimer.nextRunUtc)} readOnly />
                        </SimpleGrid>
                      )}
                    </Stack>

                    <Divider />

                    <Stack gap="xs">
                      <Text fw={600} size="sm">Settings</Text>
                      <Group wrap="wrap" gap="lg">
                        <Switch label="Active" color="ptbSuccess" checked={currentDraft.active} onChange={(e) => patchDraft({ active: e.currentTarget.checked })} />
                        <Tooltip label="If disabled, timer will run once and then deactivate">
                          <div>
                            <Switch label="Repeat" checked={currentDraft.repeat} onChange={(e) => patchDraft({ repeat: e.currentTarget.checked })} />
                          </div>
                        </Tooltip>
                        <Tooltip label="Randomly select from associated actions">
                          <div>
                            <Switch label="Shuffle" checked={currentDraft.shuffle} onChange={(e) => patchDraft({ shuffle: e.currentTarget.checked })} />
                          </div>
                        </Tooltip>
                        <Tooltip label="If enabled, timer only runs when stream is online">
                          <div>
                            <Switch label="Online Only" color="ptbWarning" checked={currentDraft.onlineOnly} onChange={(e) => patchDraft({ onlineOnly: e.currentTarget.checked })} />
                          </div>
                        </Tooltip>
                      </Group>
                    </Stack>
                  </Stack>
                </Card>
              </Stack>
            )}
          </Grid.Col>
        </Grid>
      </Stack>

      <EditorModal
        opened={addActionOpen}
        title="Add Action to Timer Group"
        size="md"
        pending={addActionMutation.isPending}
        submitLabel="Add Action"
        validationError={!selectedActionToAdd || !selectedTimer ? 'Select an action to add.' : null}
        onClose={() => { setAddActionOpen(false); setSelectedActionToAdd(null); }}
        onSubmit={() => selectedTimer && selectedActionToAdd && addActionMutation.mutate({ timerId: selectedTimer.id, actionId: selectedActionToAdd })}
      >
        <Stack gap="sm">
          {availableActionsToAdd.length === 0 ? (
            <Alert color="ptbInfo" variant="light">
              No available actions to add. All actions are already associated with this timer group.
            </Alert>
          ) : (
            <Select
              label="Select Action"
              searchable
              data={availableActionsToAdd}
              value={selectedActionToAdd}
              onChange={setSelectedActionToAdd}
              placeholder="Choose an action..."
            />
          )}
        </Stack>
      </EditorModal>

      <ConfirmDialog
        opened={confirmDelete !== null}
        title="Delete Timer Group?"
        message={<>Delete <strong>{confirmDelete?.name}</strong>? Its actions stay, but this timer stops running them.</>}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => confirmDelete && deleteMutation.mutate(confirmDelete.id)}
        onClose={() => setConfirmDelete(null)}
      />
    </Container>
  );
}
