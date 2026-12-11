import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Divider,
  Group,
  Modal,
  NumberInput,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, Hash, Minus, Pencil, Plus, RotateCcw, Trash2 } from 'lucide-react';
import { useState } from 'react';
import {
  adjustCounter,
  createCounter,
  deleteCounter,
  fetchCountersAdmin,
  RANK_OPTIONS,
  updateCounter,
  type CounterAdminDto,
} from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { useHubEvent } from '../../../realtime/SignalRProvider';
import { HelpButton } from '../../../components/help/HelpButton';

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
  const [confirmDelete, setConfirmDelete] = useState<CounterAdminDto | null>(null);

  const query = useQuery({ queryKey: ['admin-counters'], queryFn: ({ signal }) => fetchCountersAdmin(signal) });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-counters'] });

  useHubEvent('CounterUpdated', () => {
    invalidate();
  });

  const saveMutation = useMutation({
    mutationFn: async (c: CounterDraft) => {
      if (c.id) await updateCounter(c.id, c);
      else await createCounter(c);
    },
    onSuccess: () => {
      setEditing(null);
      notifications.show({ title: 'Saved', message: 'Counter saved.', color: 'ptbSuccess' });
      invalidate();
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
      invalidate();
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteCounter(id),
    onSuccess: () => {
      setConfirmDelete(null);
      notifications.show({ title: 'Deleted', message: 'Counter removed.', color: 'ptbInfo' });
      invalidate();
    },
  });

  if (query.isLoading) return <Container fluid py="md"><Skeleton height={240} /></Container>;
  if (query.isError) return <Container fluid py="md"><Alert color="ptbError" icon={<AlertCircle size={16} />}>{query.error instanceof Error ? query.error.message : 'Error'}</Alert></Container>;

  const counters = query.data ?? [];

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" wrap="wrap">
          <Group gap="xs">
            <Hash size={24} color="var(--ptb-primary)" />
            <Title order={2}>Counters</Title>
            <HelpButton topic="counters" />
            <Badge color="ptbInfo" variant="light">{counters.length}</Badge>
          </Group>
          <Button size="xs" leftSection={<Plus size={14} />} onClick={() => setEditing({ ...EMPTY_COUNTER })}>
            New Counter
          </Button>
        </Group>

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
                            <ActionIcon size="sm" variant="subtle" onClick={() => resetMutation.mutate(c)} aria-label={`Reset ${c.counterName}`}><RotateCcw size={14} /></ActionIcon>
                          </Tooltip>
                        </Group>
                      </Table.Td>
                      <Table.Td ta="right">
                        <Group gap={4} justify="flex-end">
                          <Tooltip label="Edit counter"><ActionIcon size="sm" variant="subtle" onClick={() => setEditing({ ...c })} aria-label={`Edit ${c.counterName}`}><Pencil size={15} /></ActionIcon></Tooltip>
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

      <Modal opened={Boolean(editing)} onClose={() => setEditing(null)} title={editing?.id ? 'Edit Counter' : 'New Counter'} centered>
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
            <Group justify="flex-end">
              <Button variant="default" onClick={() => setEditing(null)}>Cancel</Button>
              <Button
                loading={saveMutation.isPending}
                disabled={!editing.counterName.trim() || (editing.min != null && editing.max != null && editing.min > editing.max)}
                onClick={() => saveMutation.mutate(editing)}
              >
                Save
              </Button>
            </Group>
          </Stack>
        )}
      </Modal>

      <Modal opened={Boolean(confirmDelete)} onClose={() => setConfirmDelete(null)} title="Delete Counter" centered>
        <Stack gap="md">
          <Text size="sm">Delete counter <strong>{confirmDelete?.counterName}</strong>?</Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setConfirmDelete(null)}>Cancel</Button>
            <Button color="ptbError" loading={deleteMutation.isPending} onClick={() => confirmDelete && deleteMutation.mutate(confirmDelete.id)}>Delete</Button>
          </Group>
        </Stack>
      </Modal>
    </Container>
  );
}
