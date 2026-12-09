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
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, Hash, Minus, Pencil, Plus, Trash2 } from 'lucide-react';
import { useState } from 'react';
import {
  adjustCounter,
  createCounter,
  deleteCounter,
  fetchCountersAdmin,
  updateCounter,
  type CounterAdminDto,
} from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';

type CounterDraft = Omit<CounterAdminDto, 'id'> & { id?: string };

const EMPTY_COUNTER: CounterDraft = {
  counterName: '',
  displayName: '',
  amount: 0,
  initialValue: 0,
  step: 1,
  min: null,
  max: null,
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

  const query = useQuery({ queryKey: ['admin-counters'], queryFn: ({ signal }) => fetchCountersAdmin(signal) });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-counters'] });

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

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteCounter(id),
    onSuccess: () => {
      notifications.show({ title: 'Deleted', message: 'Counter removed.', color: 'ptbInfo' });
      invalidate();
    },
  });

  if (query.isLoading) return <Container size="xl" py="md"><Skeleton height={240} /></Container>;
  if (query.isError) return <Container size="xl" py="md"><Alert color="ptbError" icon={<AlertCircle size={16} />}>{query.error instanceof Error ? query.error.message : 'Error'}</Alert></Container>;

  const counters = query.data ?? [];

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group justify="space-between" wrap="wrap">
          <Group gap="xs">
            <Hash size={24} color="var(--ptb-primary)" />
            <Title order={2}>Counters</Title>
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
            <Table.ScrollContainer minWidth={520}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Counter</Table.Th>
                    <Table.Th>Value</Table.Th>
                    <Table.Th>Step / Bounds</Table.Th>
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {counters.map((c) => (
                    <Table.Tr key={c.id}>
                      <Table.Td>
                        <Text size="xs" fw={600}>{c.counterName}</Text>
                        {c.displayName && <Text size="10px" c="dimmed">{c.displayName}</Text>}
                      </Table.Td>
                      <Table.Td>
                        <Group gap={6} wrap="nowrap">
                          <ActionIcon size="xs" variant="light" onClick={() => adjustMutation.mutate({ id: c.id, delta: -c.step })} aria-label={`Decrement ${c.counterName}`}><Minus size={12} /></ActionIcon>
                          <Badge size="sm" variant="filled">{c.amount}</Badge>
                          <ActionIcon size="xs" variant="light" onClick={() => adjustMutation.mutate({ id: c.id, delta: c.step })} aria-label={`Increment ${c.counterName}`}><Plus size={12} /></ActionIcon>
                        </Group>
                      </Table.Td>
                      <Table.Td><Text size="xs">Step {c.step} ({c.min ?? '-inf'} to {c.max ?? '+inf'})</Text></Table.Td>
                      <Table.Td ta="right">
                        <Group gap={4} justify="flex-end">
                          <Tooltip label="Edit counter"><ActionIcon size="sm" variant="subtle" onClick={() => setEditing({ ...c })} aria-label={`Edit ${c.counterName}`}><Pencil size={14} /></ActionIcon></Tooltip>
                          <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => deleteMutation.mutate(c.id)} aria-label={`Delete ${c.counterName}`}><Trash2 size={14} /></ActionIcon>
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
            <TextInput label="Counter Name" required value={editing.counterName} onChange={(e) => setEditing({ ...editing, counterName: e.currentTarget.value })} />
            <TextInput label="Display Name (optional)" value={editing.displayName ?? ''} onChange={(e) => setEditing({ ...editing, displayName: e.currentTarget.value })} />
            <Group grow>
              <NumberInput label="Current Value" allowDecimal={false} value={editing.amount} onChange={(v) => setEditing({ ...editing, amount: typeof v === 'number' ? v : 0 })} />
              <NumberInput label="Initial Value" allowDecimal={false} value={editing.initialValue} onChange={(v) => setEditing({ ...editing, initialValue: typeof v === 'number' ? v : 0 })} />
              <NumberInput label="Step" min={1} allowDecimal={false} value={editing.step} onChange={(v) => setEditing({ ...editing, step: typeof v === 'number' ? v : 1 })} />
            </Group>
            <Group justify="flex-end">
              <Button variant="default" onClick={() => setEditing(null)}>Cancel</Button>
              <Button loading={saveMutation.isPending} disabled={!editing.counterName.trim()} onClick={() => saveMutation.mutate(editing)}>Save</Button>
            </Group>
          </Stack>
        )}
      </Modal>
    </Container>
  );
}
