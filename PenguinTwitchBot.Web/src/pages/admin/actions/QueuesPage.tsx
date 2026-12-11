import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Group,
  Menu,
  Modal,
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
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertCircle,
  Eraser,
  Layers,
  Lock,
  LockOpen,
  MoreVertical,
  Pause,
  Pencil,
  Play,
  Plus,
  RefreshCw,
  Trash2,
} from 'lucide-react';
import { useRef, useState } from 'react';
import {
  clearQueue,
  createQueue,
  deleteQueue,
  fetchQueuesAdmin,
  updateQueue,
  type QueueAdminDto,
} from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { useHubEvent } from '../../../realtime/SignalRProvider';
import { HelpButton } from '../../../components/help/HelpButton';

interface QueueDraft {
  isEdit: boolean;
  name: string;
  isBlocking: boolean;
  enabled: boolean;
  maxConcurrentActions: number;
}

function validateQueueName(name: string, isEdit: boolean): string | null {
  if (isEdit) return null;
  const trimmed = name.trim();
  if (!trimmed) return 'Queue name is required';
  if (trimmed.length < 2) return 'Queue name must be at least 2 characters';
  if (trimmed.length > 50) return 'Queue name must be less than 50 characters';
  if (trimmed.toLowerCase() === 'default') return "Cannot use 'Default' as a queue name";
  if (!/^[a-zA-Z0-9_-]+$/.test(trimmed)) return 'Queue name can only contain letters, numbers, hyphens, and underscores';
  return null;
}

export function QueuesPage() {
  return (
    <AdminAccessGuard>
      <QueuesContent />
    </AdminAccessGuard>
  );
}

function QueuesContent() {
  const queryClient = useQueryClient();
  const [editing, setEditing] = useState<(QueueDraft & { sessionId: number }) | null>(null);
  const [confirmClear, setConfirmClear] = useState<string | null>(null);
  const [confirmDelete, setConfirmDelete] = useState<string | null>(null);
  const sessionSeqRef = useRef(0);
  const openEditor = (draft: QueueDraft) => {
    sessionSeqRef.current += 1;
    setEditing({ ...draft, sessionId: sessionSeqRef.current });
  };

  const query = useQuery({
    queryKey: ['admin-queues'],
    queryFn: ({ signal }) => fetchQueuesAdmin(signal),
    refetchInterval: 5000,
  });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-queues'] });

  useHubEvent('QueueStatsUpdated', () => {
    invalidate();
  });

  const saveMutation = useMutation({
    mutationFn: async (q: QueueDraft & { sessionId: number }) => {
      const payload = {
        name: q.name.trim(),
        isBlocking: q.isBlocking,
        enabled: q.enabled,
        maxConcurrentActions: q.isBlocking ? 1 : Math.max(1, Math.min(100, q.maxConcurrentActions)),
      };
      if (q.isEdit) await updateQueue(q.name, payload);
      else await createQueue(payload);
    },
    onSuccess: (_data, vars) => {
      setEditing((prev) => (prev && prev.sessionId === vars.sessionId ? null : prev));
      notifications.show({
        title: 'Saved',
        message: vars.isEdit
          ? `Queue '${vars.name}' updated successfully.`
          : `Queue '${vars.name.trim()}' created successfully.`,
        color: 'ptbSuccess',
      });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const clearMutation = useMutation({
    mutationFn: (name: string) => clearQueue(name),
    onSuccess: (_data, name) => {
      setConfirmClear(null);
      notifications.show({ title: 'Cleared', message: `Cleared pending actions from queue '${name}'.`, color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Clear Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteMutation = useMutation({
    mutationFn: (name: string) => deleteQueue(name),
    onSuccess: (_data, name) => {
      setConfirmDelete(null);
      notifications.show({ title: 'Deleted', message: `Queue '${name}' deleted successfully.`, color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const toggleEnabledMutation = useMutation({
    mutationFn: (q: QueueAdminDto) =>
      updateQueue(q.name, {
        name: q.name,
        isBlocking: q.isBlocking,
        enabled: !q.enabled,
        maxConcurrentActions: q.isBlocking ? 1 : q.maxConcurrentActions,
      }),
    onSuccess: (_data, q) => {
      notifications.show({
        title: q.enabled ? 'Queue Paused' : 'Queue Resumed',
        message: `Queue '${q.name}' ${q.enabled ? 'paused' : 'resumed'} successfully.`,
        color: 'ptbSuccess',
      });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Update Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  if (query.isLoading) return <Container fluid py="md"><Skeleton height={240} /></Container>;
  if (query.isError) return <Container fluid py="md"><Alert color="ptbError" icon={<AlertCircle size={16} />}>{query.error instanceof Error ? query.error.message : 'Error'}</Alert></Container>;

  const queues = query.data ?? [];
  const nameError = editing ? validateQueueName(editing.name, editing.isEdit) : null;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" wrap="wrap">
          <Group gap="xs">
            <Layers size={24} color="var(--ptb-primary)" />
            <Stack gap={0}>
              <Group gap="xs">
                <Title order={2}>Queues</Title>
                <HelpButton topic="action-queues" />
                <Badge color="ptbInfo" variant="light">{queues.length}</Badge>
              </Group>
              <Text size="xs" c="dimmed">Manage action execution queues.</Text>
            </Stack>
          </Group>
          <Group gap="xs">
            <Tooltip label="Refresh queues">
              <ActionIcon variant="subtle" onClick={() => void query.refetch()} aria-label="Refresh queues">
                <RefreshCw size={15} />
              </ActionIcon>
            </Tooltip>
            <Button
              size="xs"
              leftSection={<Plus size={14} />}
              onClick={() => openEditor({ isEdit: false, name: '', isBlocking: true, enabled: true, maxConcurrentActions: 1 })}
            >
              Add New Queue
            </Button>
          </Group>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          {queues.length === 0 ? (
            <Alert color="ptbInfo">No queues found. The default queue should always be present.</Alert>
          ) : (
            <Table.ScrollContainer minWidth={680}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Name</Table.Th>
                    <Table.Th>Pending</Table.Th>
                    <Table.Th>Completed</Table.Th>
                    <Table.Th>Currently Executing</Table.Th>
                    <Table.Th>Enabled</Table.Th>
                    <Table.Th>Blocking</Table.Th>
                    <Table.Th>Max Concurrent</Table.Th>
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {queues.map((q) => {
                    const isDefault = q.name.toLowerCase() === 'default';
                    const isToggling = toggleEnabledMutation.isPending && toggleEnabledMutation.variables?.name === q.name;
                    return (
                      <Table.Tr key={q.name}>
                        <Table.Td>
                          <Badge size="sm" color={isDefault ? 'ptbPrimary' : 'gray'} variant={isDefault ? 'filled' : 'light'}>
                            {q.name}
                          </Badge>
                        </Table.Td>
                        <Table.Td>
                          <Badge size="sm" color={q.queuedCount > 0 ? 'ptbWarning' : 'gray'} variant={q.queuedCount > 0 ? 'light' : 'outline'}>
                            {q.queuedCount}
                          </Badge>
                        </Table.Td>
                        <Table.Td><Text size="xs">{q.completedCount}</Text></Table.Td>
                        <Table.Td>
                          <Badge size="sm" color={q.runningCount > 0 ? 'ptbSuccess' : 'gray'} variant={q.runningCount > 0 ? 'light' : 'outline'}>
                            {q.runningCount}
                          </Badge>
                        </Table.Td>
                        <Table.Td>
                          <Tooltip label={q.enabled ? 'Click to pause queue' : 'Click to resume queue'}>
                            <ActionIcon
                              size="sm"
                              variant="subtle"
                              color={q.enabled ? 'ptbSuccess' : 'ptbWarning'}
                              loading={isToggling}
                              onClick={() => toggleEnabledMutation.mutate(q)}
                              aria-label={q.enabled ? `Pause ${q.name}` : `Resume ${q.name}`}
                            >
                              {q.enabled ? <Pause size={15} /> : <Play size={15} />}
                            </ActionIcon>
                          </Tooltip>
                        </Table.Td>
                        <Table.Td>
                          <Tooltip label={q.isBlocking ? 'Sequential Execution' : 'Concurrent Execution'}>
                            <span style={{ display: 'inline-flex', alignItems: 'center' }}>
                              {q.isBlocking ? (
                                <Lock size={15} color="var(--ptb-primary)" />
                              ) : (
                                <LockOpen size={15} color="var(--ptb-text-secondary)" />
                              )}
                            </span>
                          </Tooltip>
                        </Table.Td>
                        <Table.Td><Text size="xs">{q.maxConcurrentActions}</Text></Table.Td>
                        <Table.Td ta="right">
                          <Menu position="bottom-end" withinPortal>
                            <Menu.Target>
                              <ActionIcon size="sm" variant="subtle" aria-label={`Queue actions for ${q.name}`}>
                                <MoreVertical size={15} />
                              </ActionIcon>
                            </Menu.Target>
                            <Menu.Dropdown>
                              <Menu.Item
                                leftSection={<Pencil size={14} />}
                                disabled={isDefault}
                                onClick={() => openEditor({
                                  isEdit: true,
                                  name: q.name,
                                  isBlocking: q.isBlocking,
                                  enabled: q.enabled,
                                  maxConcurrentActions: q.maxConcurrentActions,
                                })}
                              >
                                Edit Queue
                              </Menu.Item>
                              <Menu.Item
                                leftSection={<Eraser size={14} />}
                                onClick={() => setConfirmClear(q.name)}
                              >
                                Clear Queue
                              </Menu.Item>
                              <Menu.Divider />
                              <Menu.Item
                                color="red"
                                leftSection={<Trash2 size={14} />}
                                disabled={isDefault}
                                onClick={() => setConfirmDelete(q.name)}
                              >
                                Delete Queue
                              </Menu.Item>
                            </Menu.Dropdown>
                          </Menu>
                        </Table.Td>
                      </Table.Tr>
                    );
                  })}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
          )}
        </Card>
      </Stack>

      <Modal opened={Boolean(editing)} onClose={() => setEditing(null)} title={editing?.isEdit ? `Edit Queue: ${editing.name}` : 'Add New Queue'} centered>
        {editing && (
          <Stack gap="md">
            <TextInput
              label="Queue Name"
              description={editing.isEdit ? 'Queue name cannot be changed' : 'Choose a unique name for this queue'}
              inputWrapperOrder={['label', 'input', 'description', 'error']}
              required
              disabled={editing.isEdit}
              value={editing.name}
              error={editing.name.length > 0 ? nameError ?? undefined : undefined}
              onChange={(e) => setEditing({ ...editing, name: e.currentTarget.value })}
            />
            <Switch
              label="Blocking Queue"
              description={editing.isBlocking ? 'Actions execute sequentially (one at a time)' : 'Actions execute concurrently'}
              checked={editing.isBlocking}
              onChange={(e) => setEditing({ ...editing, isBlocking: e.currentTarget.checked })}
            />
            <Switch
              label="Enabled"
              color="green"
              description={editing.enabled ? 'Queue is active and processing actions' : 'Queue is paused'}
              checked={editing.enabled}
              onChange={(e) => setEditing({ ...editing, enabled: e.currentTarget.checked })}
            />
            <NumberInput
              label="Max Concurrent Actions"
              description={editing.isBlocking ? 'Ignored for blocking queues (always 1)' : 'Maximum number of actions to run simultaneously'}
              inputWrapperOrder={['label', 'input', 'description', 'error']}
              min={1}
              max={100}
              allowDecimal={false}
              disabled={editing.isBlocking}
              value={editing.isBlocking ? 1 : editing.maxConcurrentActions}
              onChange={(v) => setEditing({ ...editing, maxConcurrentActions: typeof v === 'number' ? Math.trunc(v) : 1 })}
            />
            <Group justify="flex-end">
              <Button variant="default" onClick={() => setEditing(null)}>Cancel</Button>
              <Button
                loading={saveMutation.isPending}
                disabled={Boolean(nameError)}
                onClick={() => saveMutation.mutate(editing)}
              >
                {editing.isEdit ? 'Update' : 'Create'}
              </Button>
            </Group>
          </Stack>
        )}
      </Modal>

      <Modal opened={Boolean(confirmClear)} onClose={() => setConfirmClear(null)} title="Clear Queue" centered>
        <Stack gap="md">
          <Text size="sm">Are you sure you want to clear all pending actions from the queue <strong>{confirmClear}</strong>?</Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setConfirmClear(null)}>Cancel</Button>
            <Button color="ptbWarning" loading={clearMutation.isPending} onClick={() => confirmClear && clearMutation.mutate(confirmClear)}>Clear</Button>
          </Group>
        </Stack>
      </Modal>

      <Modal opened={Boolean(confirmDelete)} onClose={() => setConfirmDelete(null)} title="Delete Queue" centered>
        <Stack gap="md">
          <Text size="sm">Are you sure you want to delete the queue <strong>{confirmDelete}</strong>? This action cannot be undone.</Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setConfirmDelete(null)}>Cancel</Button>
            <Button color="ptbError" loading={deleteMutation.isPending} onClick={() => confirmDelete && deleteMutation.mutate(confirmDelete)}>Delete</Button>
          </Group>
        </Stack>
      </Modal>
    </Container>
  );
}
