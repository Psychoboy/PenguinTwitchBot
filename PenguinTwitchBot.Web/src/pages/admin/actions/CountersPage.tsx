import {
  ActionIcon,
  Badge,
  Button,
  Card,
  Container,
  Divider,
  Group,
  NumberInput,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Text,
  Textarea,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Hash, Minus, Pencil, Plus, RotateCcw, Trash2 } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import {
  adjustCounter,
  createCounter,
  createCounterCommand,
  deleteCounter,
  fetchCounterCommand,
  fetchCountersAdmin,
  RANK_OPTIONS,
  updateCounter,
  type CounterAdminDto,
  type CounterCommandOptionsDto,
} from '../../../api/commandsAdminApi';
import { PageHeader } from '../../../components/PageHeader';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { useHubEvent } from '../../../realtime/SignalRProvider';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { EditorModal } from '../../../components/EditorModal';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { useDeepLink } from '../../../hooks/useDeepLink';

type CounterDraft = Omit<CounterAdminDto, 'id'> & { id?: string };

const EMPTY_COUNTER: CounterDraft = {
  counterName: '',
  displayName: '',
  amount: 0,
  initialValue: 0,
  step: 1,
  min: null,
  max: null,
  incrementRank: 'Moderator',
  decrementRank: 'Moderator',
  resetRank: 'Moderator',
  setRank: 'Moderator',
};

type CommandDraft = Required<CounterCommandOptionsDto> & { enabled: boolean; customized: boolean };

const newCommandDraft = (enabled: boolean): CommandDraft => ({
  enabled,
  customized: false,
  commandName: '',
  responseMessage: '%counter_display_name%: %counter_value%',
  minimumRank: 'Viewer',
  userCooldown: 5,
  globalCooldown: 0,
  group: 'Counters',
});

const commandNameFor = (counter: CounterDraft, command: CommandDraft) =>
  (command.customized ? command.commandName : counter.counterName).trim().replace(/^!/, '').toLowerCase();

function commandValidationError(counter: CounterDraft, command: CommandDraft): string | null {
  if (!command.enabled) return null;
  const name = commandNameFor(counter, command);
  if (!name) return 'Command name is required when creating a chat command.';
  if (/\s/.test(name)) return 'Command name cannot contain spaces.';
  return null;
}

function toCommandOptions(counter: CounterDraft, command: CommandDraft): CounterCommandOptionsDto {
  return {
    commandName: commandNameFor(counter, command),
    responseMessage: command.responseMessage,
    minimumRank: command.minimumRank,
    userCooldown: command.userCooldown,
    globalCooldown: command.globalCooldown,
    group: command.group,
  };
}

export function CountersPage() {
  return (
    <AdminAccessGuard>
      <CountersContent />
    </AdminAccessGuard>
  );
}

function CountersContent() {
  const queryClient = useQueryClient();
  const [editing, setEditing] = useState<CounterDraft | null>(null);
  const [command, setCommand] = useState<CommandDraft>(() => newCommandDraft(true));
  const [confirmDelete, setConfirmDelete] = useState<CounterAdminDto | null>(null);
  const [confirmReset, setConfirmReset] = useState<CounterAdminDto | null>(null);

  const query = useQuery({ queryKey: ['admin-counters'], queryFn: ({ signal }) => fetchCountersAdmin(signal) });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-counters'] });

  useHubEvent('CounterUpdated', () => {
    invalidate();
  });

  const linkedCommandQuery = useQuery({
    queryKey: ['admin-counter-command', editing?.id],
    queryFn: ({ signal }) => fetchCounterCommand(editing!.id!, signal),
    enabled: Boolean(editing?.id),
  });
  const linkedCommand = editing?.id ? linkedCommandQuery.data ?? null : null;
  const canCreateCommand = !editing?.id || linkedCommandQuery.isSuccess && !linkedCommand;

  const openEditor = (draft: CounterDraft) => {
    setCommand(newCommandDraft(!draft.id));
    setEditing(draft);
  };

  const clearLink = useDeepLink('counterId', Boolean(query.data), (id) => {
    const match = query.data?.find((c) => c.id === id);
    if (match) openEditor({ ...match });
    return Boolean(match);
  });

  const saveMutation = useMutation({
    mutationFn: async ({ counter, options }: { counter: CounterDraft; options: CounterCommandOptionsDto | null }) => {
      if (counter.id) {
        await updateCounter(counter.id, counter);
        if (options) await createCounterCommand(counter.id, options);
      } else {
        await createCounter({ ...counter, command: options });
      }
    },
    onSuccess: (_, { counter, options }) => {
      setEditing(null);
      clearLink();
      notifications.show({
        title: 'Saved',
        message: options ? `Counter saved with command '!${options.commandName}'.` : 'Counter saved.',
        color: 'ptbSuccess',
      });
      invalidate();
      if (counter.id) void queryClient.invalidateQueries({ queryKey: ['admin-counter-command', counter.id] });
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const adjustMutation = useMutation({
    mutationFn: ({ id, delta }: { id: string; delta: number }) => adjustCounter(id, delta),
    onSuccess: invalidate,
  });

  const resetMutation = useMutation({
    mutationFn: (c: CounterAdminDto) => updateCounter(c.id, { ...c, amount: c.initialValue }),
    onSuccess: () => {
      notifications.show({ title: 'Reset', message: 'Counter reset to initial value.', color: 'ptbInfo' });
      setConfirmReset(null);
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Reset Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteCounter(id),
    onSuccess: () => {
      setConfirmDelete(null);
      notifications.show({ title: 'Deleted', message: 'Counter removed.', color: 'ptbInfo' });
      invalidate();
    },
  });

  if (query.isLoading) return <Container fluid py="sm"><Skeleton height={240} /></Container>;
  if (query.isError) return <Container fluid py="sm"><QueryErrorAlert title="Failed to load counters" error={query.error} onRetry={() => void query.refetch()} /></Container>;

  const counters = query.data ?? [];

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <PageHeader
          icon={Hash}
          title="Counters"
          helpTopic="counters"
          badge={<Badge color="ptbInfo" variant="light">{counters.length}</Badge>}
          actions={
            <Button size="sm" leftSection={<Plus size={14} />} onClick={() => openEditor({ ...EMPTY_COUNTER })}>
              New Counter
            </Button>
          }
        />

        <Card withBorder className="ptb-surface" padding="md">
          {counters.length === 0 ? (
            <Text size="sm" c="dimmed">No counters configured.</Text>
          ) : (
            <Table.ScrollContainer minWidth={720}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Name</Table.Th>
                    <Table.Th>Display Name</Table.Th>
                    <Table.Th>Value</Table.Th>
                    <Table.Th>Step</Table.Th>
                    <Table.Th>Bounds (Min / Max)</Table.Th>
                    <Table.Th>Permissions (Inc / Dec / Reset / Set)</Table.Th>
                    <Table.Th>Adjust</Table.Th>
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {counters.map((c) => (
                    <Table.Tr key={c.id}>
                      <Table.Td><Text fw={600}>{c.counterName}</Text></Table.Td>
                      <Table.Td><Text c="dimmed">{c.displayName || '-'}</Text></Table.Td>
                      <Table.Td><Badge size="md" variant="filled">{c.amount}</Badge></Table.Td>
                      <Table.Td><Text>{c.step}</Text></Table.Td>
                      <Table.Td><Text>{c.min ?? '-inf'} / {c.max ?? '+inf'}</Text></Table.Td>
                      <Table.Td>
                        <Text size="xs" c="dimmed">
                          +:{c.incrementRank ?? 'Moderator'} | -:{c.decrementRank ?? 'Moderator'} | 0:{c.resetRank ?? 'Moderator'} | =:{c.setRank ?? 'Moderator'}
                        </Text>
                      </Table.Td>
                      <Table.Td>
                        <Group gap={6} wrap="nowrap">
                          <ActionIcon size="sm" variant="light" color="ptbWarning" onClick={() => adjustMutation.mutate({ id: c.id, delta: -c.step })} aria-label={`Decrement ${c.counterName}`}><Minus size={14} /></ActionIcon>
                          <ActionIcon size="sm" variant="light" color="ptbSuccess" onClick={() => adjustMutation.mutate({ id: c.id, delta: c.step })} aria-label={`Increment ${c.counterName}`}><Plus size={14} /></ActionIcon>
                          <Tooltip label={`Reset to ${c.initialValue}`}>
                            <ActionIcon size="sm" variant="subtle" onClick={() => setConfirmReset(c)} aria-label={`Reset ${c.counterName}`}><RotateCcw size={14} /></ActionIcon>
                          </Tooltip>
                        </Group>
                      </Table.Td>
                      <Table.Td ta="right">
                        <Group gap={4} justify="flex-end">
                          <Tooltip label="Edit counter"><ActionIcon size="sm" variant="subtle" onClick={() => openEditor({ ...c })} aria-label={`Edit ${c.counterName}`}><Pencil size={15} /></ActionIcon></Tooltip>
                          <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => setConfirmDelete(c)} aria-label={`Delete ${c.counterName}`}><Trash2 size={15} /></ActionIcon>
                        </Group>
                      </Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
          )}
        </Card>
      </Stack>

      <EditorModal
        opened={Boolean(editing)}
        title={editing?.id ? 'Edit Counter' : 'New Counter'}
        size="md"
        pending={saveMutation.isPending}
        submitLabel="Save"
        validationError={!editing
          ? null
          : !editing.counterName.trim()
            ? 'A counter name is required.'
            : editing.min != null && editing.max != null && editing.min > editing.max
              ? 'Minimum cannot be greater than maximum.'
              : canCreateCommand
                ? commandValidationError(editing, command)
                : null}
        onClose={() => {
          setEditing(null);
          clearLink();
        }}
        onSubmit={() => editing && saveMutation.mutate({
          counter: editing,
          options: canCreateCommand && command.enabled ? toCommandOptions(editing, command) : null,
        })}
      >
        {editing && (
          <Stack gap="sm">
            <TextInput label="Counter Name" required disabled={Boolean(editing.id)} value={editing.counterName} onChange={(e) => setEditing({ ...editing, counterName: e.currentTarget.value })} />
            <TextInput label="Display Name (optional)" value={editing.displayName ?? ''} onChange={(e) => setEditing({ ...editing, displayName: e.currentTarget.value })} />
            <Group grow>
              <NumberInput label="Current Value" allowDecimal={false} value={editing.amount} onChange={(v) => setEditing({ ...editing, amount: typeof v === 'number' ? v : 0 })} />
              <NumberInput label="Initial Value" allowDecimal={false} value={editing.initialValue} onChange={(v) => setEditing({ ...editing, initialValue: typeof v === 'number' ? v : 0 })} />
              <NumberInput label="Step" min={1} allowDecimal={false} value={editing.step} onChange={(v) => setEditing({ ...editing, step: typeof v === 'number' ? v : 1 })} />
            </Group>
            <Group grow>
              <NumberInput label="Minimum (optional)" allowDecimal={false} value={editing.min ?? ''} onChange={(v) => setEditing({ ...editing, min: typeof v === 'number' ? v : null })} />
              <NumberInput label="Maximum (optional)" allowDecimal={false} value={editing.max ?? ''} onChange={(v) => setEditing({ ...editing, max: typeof v === 'number' ? v : null })} />
            </Group>
            <Divider label="Permissions (Minimum Rank)" labelPosition="left" />
            <SimpleGrid cols={2} spacing="sm">
              <Select label="Increment (+)" data={[...RANK_OPTIONS]} value={editing.incrementRank ?? 'Moderator'} onChange={(v) => v && setEditing({ ...editing, incrementRank: v })} />
              <Select label="Decrement (-)" data={[...RANK_OPTIONS]} value={editing.decrementRank ?? 'Moderator'} onChange={(v) => v && setEditing({ ...editing, decrementRank: v })} />
              <Select label="Reset (0)" data={[...RANK_OPTIONS]} value={editing.resetRank ?? 'Moderator'} onChange={(v) => v && setEditing({ ...editing, resetRank: v })} />
              <Select label="Set (=)" data={[...RANK_OPTIONS]} value={editing.setRank ?? 'Moderator'} onChange={(v) => v && setEditing({ ...editing, setRank: v })} />
            </SimpleGrid>
            <Divider label="Chat Command" labelPosition="left" />
            {editing.id && linkedCommandQuery.isLoading && <Skeleton height={36} />}
            {editing.id && linkedCommandQuery.isError && (
              <QueryErrorAlert title="Failed to load linked command" error={linkedCommandQuery.error} onRetry={() => void linkedCommandQuery.refetch()} />
            )}
            {linkedCommand && (
              <Card withBorder padding="sm">
                <Text size="sm">
                  Command: <code>!{linkedCommand.commandName}</code> | Min Rank: {linkedCommand.minimumRank} | Cooldown: {linkedCommand.userCooldown}s
                </Text>
                <Text size="xs" c="dimmed">
                  To customize subactions or triggers, visit the <Link to="/actions/commands">Action Commands</Link> or <Link to="/actions/manage">Actions</Link> page.
                </Text>
              </Card>
            )}
            {canCreateCommand && (
              <CounterCommandFields counter={editing} command={command} onChange={setCommand} />
            )}
          </Stack>
        )}
      </EditorModal>

      <ConfirmDialog
        opened={Boolean(confirmDelete)}
        title="Delete Counter"
        message={<>Delete counter <strong>{confirmDelete?.counterName}</strong>?</>}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => confirmDelete && deleteMutation.mutate(confirmDelete.id)}
        onClose={() => setConfirmDelete(null)}
      />

      <ConfirmDialog
        opened={confirmReset !== null}
        title="Reset Counter?"
        message={<>Set <strong>{confirmReset?.counterName}</strong> from {confirmReset?.amount} back to {confirmReset?.initialValue}?</>}
        confirmLabel="Reset"
        pending={resetMutation.isPending}
        onConfirm={() => confirmReset && resetMutation.mutate(confirmReset)}
        onClose={() => setConfirmReset(null)}
      />
    </Container>
  );
}

function CounterCommandFields({ counter, command, onChange }: { counter: CounterDraft; command: CommandDraft; onChange: (next: CommandDraft) => void }) {
  return (
    <Stack gap="sm">
      <Switch
        label={counter.id ? 'Generate chat command & action for this counter' : 'Create chat command, action & subactions'}
        checked={command.enabled}
        onChange={(e) => onChange({ ...command, enabled: e.currentTarget.checked })}
      />
      {command.enabled && (
        <Card withBorder padding="sm">
          <Stack gap="sm">
            <Text size="xs" c="dimmed">
              Creates a chat command, an action, a counter subaction that handles arguments (+, -, reset, set), and a chat response message.
            </Text>
            <Group grow align="flex-start">
              <TextInput
                label="Command Name"
                leftSection="!"
                maxLength={50}
                description="Without '!' (e.g. 'deaths', 'wins')."
                value={command.customized ? command.commandName : counter.counterName.trim().toLowerCase()}
                onChange={(e) => onChange({ ...command, commandName: e.currentTarget.value, customized: true })}
              />
              <Select
                label="Command Minimum Rank"
                data={[...RANK_OPTIONS]}
                value={command.minimumRank}
                onChange={(v) => v && onChange({ ...command, minimumRank: v })}
              />
            </Group>
            <Textarea
              label="Chat Response Message"
              maxLength={500}
              autosize
              minRows={2}
              description="Variables: %counter_display_name%, %counter_value%, %counter_NAME%, %user%. Leave empty for no chat reply."
              value={command.responseMessage ?? ''}
              onChange={(e) => onChange({ ...command, responseMessage: e.currentTarget.value })}
            />
            <Group grow>
              <NumberInput label="User Cooldown (s)" min={0} allowDecimal={false} value={command.userCooldown} onChange={(v) => onChange({ ...command, userCooldown: typeof v === 'number' ? v : 0 })} />
              <NumberInput label="Global Cooldown (s)" min={0} allowDecimal={false} value={command.globalCooldown} onChange={(v) => onChange({ ...command, globalCooldown: typeof v === 'number' ? v : 0 })} />
              <TextInput label="Action Group" maxLength={50} value={command.group ?? ''} onChange={(e) => onChange({ ...command, group: e.currentTarget.value })} />
            </Group>
          </Stack>
        </Card>
      )}
    </Stack>
  );
}
