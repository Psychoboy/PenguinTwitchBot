import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Group,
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
import { AlertCircle, Eraser, Layers, Pencil, Plus, Trash2 } from 'lucide-react';
import { useRef, useState } from 'react';
import {
  clearQueue,
  createQueue,
  deleteQueue,
  fetchQueuesAdmin,
  updateQueue,
} from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';

interface QueueDraft {
  isEdit: boolean;
  name: string;
  isBlocking: boolean;
  enabled: boolean;
  maxConcurrentActions: number;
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
  const sessionSeqRef = useRef(0);
  const openEditor = (draft: QueueDraft) => {
    sessionSeqRef.current += 1;
    setEditing({ ...draft, sessionId: sessionSeqRef.current });
  };

  const query = useQuery({
    queryKey: ['admin-queues'],
    queryFn: ({ signal }) => fetchQueuesAdmin(signal),
    refetchInterval: 3000,
  });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-queues'] });

  const saveMutation = useMutation({
    mutationFn: async (q: QueueDraft & { sessionId: number }) => {
      if (q.isEdit) await updateQueue(q.name, q);
      else await createQueue(q);
    },
    onSuccess: (_data, vars) => {
      setEditing((prev) => (prev && prev.sessionId === vars.sessionId ? null : prev));
      notifications.show({ title: 'Saved', message: 'Queue configuration saved.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const clearMutation = useMutation({
    mutationFn: (name: string) => clearQueue(name),
    onSuccess: () => {
      notifications.show({ title: 'Cleared', message: 'Queue cleared.', color: 'ptbInfo' });
      invalidate();
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (name: string) => deleteQueue(name),
    onSuccess: () => {
      notifications.show({ title: 'Deleted', message: 'Queue deleted.', color: 'ptbInfo' });
      invalidate();
    },
  });

  if (query.isLoading) return <Container size="xl" py="md"><Skeleton height={240} /></Container>;
  if (query.isError) return <Container size="xl" py="md"><Alert color="ptbError" icon={<AlertCircle size={16} />}>{query.error instanceof Error ? query.error.message : 'Error'}</Alert></Container>;

  const queues = query.data ?? [];

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group justify="space-between" wrap="wrap">
          <Group gap="xs">
            <Layers size={24} color="var(--ptb-primary)" />
            <Title order={2}>Action Queues</Title>
            <Badge color="ptbInfo" variant="light">{queues.length}</Badge>
          </Group>
          <Button size="xs" leftSection={<Plus size={14} />} onClick={() => openEditor({ isEdit: false, name: '', isBlocking: true, enabled: true, maxConcurrentActions: 50 })}>
            New Queue
          </Button>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          <Table.ScrollContainer minWidth={560}>
            <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Queue</Table.Th>
                  <Table.Th>Mode</Table.Th>
                  <Table.Th>Pending / Running / Completed</Table.Th>
                  <Table.Th>Status</Table.Th>
                  <Table.Th ta="right">Actions</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {queues.map((q) => (
                  <Table.Tr key={q.id}>
                    <Table.Td><Text size="xs" fw={600}>{q.name}</Text></Table.Td>
                    <Table.Td><Badge size="xs" variant="outline">{q.isBlocking ? 'Blocking' : `Parallel (${q.maxConcurrentActions})`}</Badge></Table.Td>
                    <Table.Td><Text size="xs">{q.queuedCount} / {q.runningCount} / {q.completedCount}</Text></Table.Td>
                    <Table.Td><Badge size="xs" color={q.enabled ? 'ptbSuccess' : 'gray'}>{q.enabled ? 'Enabled' : 'Disabled'}</Badge></Table.Td>
                    <Table.Td ta="right">
                      <Group gap={4} justify="flex-end">
                        <Tooltip label="Clear pending items"><ActionIcon size="sm" variant="subtle" color="ptbWarning" onClick={() => clearMutation.mutate(q.name)} aria-label={`Clear ${q.name}`}><Eraser size={14} /></ActionIcon></Tooltip>
                        <ActionIcon size="sm" variant="subtle" onClick={() => openEditor({ isEdit: true, name: q.name, isBlocking: q.isBlocking, enabled: q.enabled, maxConcurrentActions: q.maxConcurrentActions })} aria-label={`Edit ${q.name}`}><Pencil size={14} /></ActionIcon>
                        {q.name.toLowerCase() !== 'default' && (
                          <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => deleteMutation.mutate(q.name)} aria-label={`Delete ${q.name}`}><Trash2 size={14} /></ActionIcon>
                        )}
                      </Group>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        </Card>
      </Stack>

      <Modal opened={Boolean(editing)} onClose={() => setEditing(null)} title={editing?.isEdit ? `Edit Queue: ${editing.name}` : 'New Queue'} centered>
        {editing && (
          <Stack gap="sm">
            <TextInput label="Queue Name" required disabled={editing.isEdit} value={editing.name} onChange={(e) => setEditing({ ...editing, name: e.currentTarget.value })} />
            <Switch label="Blocking (FIFO sequential)" checked={editing.isBlocking} onChange={(e) => setEditing({ ...editing, isBlocking: e.currentTarget.checked })} />
            {!editing.isBlocking && (
              <NumberInput label="Max Concurrent Actions" min={1} max={500} allowDecimal={false} value={editing.maxConcurrentActions} onChange={(v) => setEditing({ ...editing, maxConcurrentActions: typeof v === 'number' ? Math.trunc(v) : 50 })} />
            )}
            <Switch label="Enabled" checked={editing.enabled} onChange={(e) => setEditing({ ...editing, enabled: e.currentTarget.checked })} />
            <Group justify="flex-end">
              <Button variant="default" onClick={() => setEditing(null)}>Cancel</Button>
              <Button loading={saveMutation.isPending} disabled={!editing.name.trim()} onClick={() => saveMutation.mutate(editing)}>Save</Button>
            </Group>
          </Stack>
        )}
      </Modal>
    </Container>
  );
}
