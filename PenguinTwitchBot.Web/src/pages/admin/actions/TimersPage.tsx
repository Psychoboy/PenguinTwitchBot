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
import { AlertCircle, Clock, Pencil, Play, Plus, Trash2 } from 'lucide-react';
import { useRef, useState } from 'react';
import {
  createTimerGroup,
  deleteTimerGroup,
  fetchTimersAdmin,
  runTimerGroup,
  updateTimerGroup,
  type TimerGroupAdminDto,
} from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';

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

export function TimersPage() {
  return (
    <AdminAccessGuard>
      <TimersContent />
    </AdminAccessGuard>
  );
}

function TimersContent() {
  const queryClient = useQueryClient();
  const [editing, setEditing] = useState<(TimerDraft & { sessionId: number }) | null>(null);
  const sessionSeqRef = useRef(0);
  const openEditor = (draft: TimerDraft) => {
    sessionSeqRef.current += 1;
    setEditing({ ...draft, sessionId: sessionSeqRef.current });
  };

  const query = useQuery({ queryKey: ['admin-timers'], queryFn: ({ signal }) => fetchTimersAdmin(signal) });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-timers'] });

  const saveMutation = useMutation({
    mutationFn: async (t: TimerDraft & { sessionId: number }) => {
      if (t.id) await updateTimerGroup(t.id, t);
      else await createTimerGroup(t);
    },
    onSuccess: (_data, vars) => {
      setEditing((prev) => (prev && prev.sessionId === vars.sessionId ? null : prev));
      notifications.show({ title: 'Saved', message: 'Timer group saved.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const runMutation = useMutation({
    mutationFn: (id: string) => runTimerGroup(id),
    onSuccess: () => notifications.show({ title: 'Triggered', message: 'Timer group executed.', color: 'ptbInfo' }),
    onError: (err) => notifications.show({ title: 'Run Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteTimerGroup(id),
    onSuccess: () => {
      notifications.show({ title: 'Deleted', message: 'Timer group deleted.', color: 'ptbInfo' });
      invalidate();
    },
  });

  if (query.isLoading) return <Container size="xl" py="md"><Skeleton height={240} /></Container>;
  if (query.isError) return <Container size="xl" py="md"><Alert color="ptbError" icon={<AlertCircle size={16} />}>{query.error instanceof Error ? query.error.message : 'Error'}</Alert></Container>;

  const timers = query.data ?? [];

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group justify="space-between" wrap="wrap">
          <Group gap="xs">
            <Clock size={24} color="var(--ptb-primary)" />
            <Title order={2}>Timers</Title>
            <Badge color="ptbInfo" variant="light">{timers.length}</Badge>
          </Group>
          <Button size="xs" leftSection={<Plus size={14} />} onClick={() => openEditor({ ...EMPTY_TIMER })}>
            New Timer Group
          </Button>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          {timers.length === 0 ? (
            <Text size="sm" c="dimmed">No timer groups configured.</Text>
          ) : (
            <Table.ScrollContainer minWidth={600}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Name</Table.Th>
                    <Table.Th>Interval</Table.Th>
                    <Table.Th>Min Messages</Table.Th>
                    <Table.Th>Status</Table.Th>
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {timers.map((t) => (
                    <Table.Tr key={t.id}>
                      <Table.Td><Text size="xs" fw={600}>{t.name}</Text></Table.Td>
                      <Table.Td><Text size="xs">{t.intervalMinimumSeconds}s - {t.intervalMaximumSeconds}s</Text></Table.Td>
                      <Table.Td><Text size="xs">{t.minimumMessages}</Text></Table.Td>
                      <Table.Td>
                        <Group gap={4}>
                          <Badge size="xs" color={t.active ? 'ptbSuccess' : 'gray'}>{t.active ? 'Active' : 'Paused'}</Badge>
                          {t.onlineOnly && <Badge size="xs" variant="outline" color="ptbInfo">Online Only</Badge>}
                        </Group>
                      </Table.Td>
                      <Table.Td ta="right">
                        <Group gap={4} justify="flex-end">
                          <Tooltip label="Run now">
                            <ActionIcon size="sm" variant="subtle" color="ptbSuccess" onClick={() => runMutation.mutate(t.id)} aria-label={`Run ${t.name}`}><Play size={14} /></ActionIcon>
                          </Tooltip>
                          <ActionIcon size="sm" variant="subtle" onClick={() => openEditor({ ...t })} aria-label={`Edit ${t.name}`}><Pencil size={14} /></ActionIcon>
                          <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => deleteMutation.mutate(t.id)} aria-label={`Delete ${t.name}`}><Trash2 size={14} /></ActionIcon>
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

      <Modal opened={Boolean(editing)} onClose={() => setEditing(null)} title={editing?.id ? 'Edit Timer Group' : 'New Timer Group'} centered>
        {editing && (
          <Stack gap="sm">
            <TextInput label="Name" required value={editing.name} onChange={(e) => setEditing({ ...editing, name: e.currentTarget.value })} />
            <Group grow>
              <NumberInput label="Min Interval (s)" min={10} value={editing.intervalMinimumSeconds} onChange={(v) => setEditing({ ...editing, intervalMinimumSeconds: typeof v === 'number' ? v : 300 })} />
              <NumberInput label="Max Interval (s)" min={10} value={editing.intervalMaximumSeconds} onChange={(v) => setEditing({ ...editing, intervalMaximumSeconds: typeof v === 'number' ? v : 900 })} />
            </Group>
            <NumberInput label="Minimum Chat Messages" min={0} value={editing.minimumMessages} onChange={(v) => setEditing({ ...editing, minimumMessages: typeof v === 'number' ? v : 0 })} />
            <Group wrap="wrap">
              <Switch label="Active" checked={editing.active} onChange={(e) => setEditing({ ...editing, active: e.currentTarget.checked })} />
              <Switch label="Repeat" checked={editing.repeat} onChange={(e) => setEditing({ ...editing, repeat: e.currentTarget.checked })} />
              <Switch label="Online Only" checked={editing.onlineOnly} onChange={(e) => setEditing({ ...editing, onlineOnly: e.currentTarget.checked })} />
              <Switch label="Shuffle" checked={editing.shuffle} onChange={(e) => setEditing({ ...editing, shuffle: e.currentTarget.checked })} />
            </Group>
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
