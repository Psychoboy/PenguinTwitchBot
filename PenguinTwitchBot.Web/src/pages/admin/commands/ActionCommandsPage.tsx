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
  Select,
  Skeleton,
  Stack,
  Switch,
  Table,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, Pencil, Plus, Search, Terminal, Trash2 } from 'lucide-react';
import { useMemo, useRef, useState } from 'react';
import {
  createActionCommand,
  deleteActionCommand,
  fetchActionCommandsAdmin,
  fetchCommandPointTypes,
  RANK_OPTIONS,
  updateActionCommand,
  type ActionCommandAdminDto,
} from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { RankBadge } from '../../../components/RankBadge';

const EMPTY_CMD: Omit<ActionCommandAdminDto, 'id'> = {
  commandName: '',
  category: '',
  description: '',
  minimumRank: 'Viewer',
  cost: 0,
  pointTypeId: null,
  userCooldown: 0,
  globalCooldown: 0,
  disabled: false,
  excludeFromUi: false,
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
  const [search, setSearch] = useState('');
  const [editing, setEditing] = useState<(Omit<ActionCommandAdminDto, 'id'> & { id?: string; sessionId: number }) | null>(null);
  const sessionSeqRef = useRef(0);
  const openEditor = (draft: Omit<ActionCommandAdminDto, 'id'> & { id?: string }) => {
    sessionSeqRef.current += 1;
    setEditing({ ...draft, sessionId: sessionSeqRef.current });
  };

  const query = useQuery({ queryKey: ['admin-action-commands'], queryFn: ({ signal }) => fetchActionCommandsAdmin(signal) });
  const pointTypesQuery = useQuery({ queryKey: ['admin-command-point-types'], queryFn: ({ signal }) => fetchCommandPointTypes(signal) });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-action-commands'] });

  const saveMutation = useMutation({
    mutationFn: async (cmd: Omit<ActionCommandAdminDto, 'id'> & { id?: string; sessionId: number }) => {
      if (cmd.id) await updateActionCommand(cmd.id, cmd);
      else await createActionCommand(cmd);
    },
    onSuccess: (_data, vars) => {
      setEditing((prev) => (prev && prev.sessionId === vars.sessionId ? null : prev));
      notifications.show({ title: 'Saved', message: 'Action command saved.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteActionCommand(id),
    onSuccess: () => {
      notifications.show({ title: 'Deleted', message: 'Action command removed.', color: 'ptbInfo' });
      invalidate();
    },
  });

  const raw = query.data;
  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return (raw ?? []).filter((c) => !term || c.commandName.toLowerCase().includes(term) || c.description.toLowerCase().includes(term));
  }, [raw, search]);

  if (query.isLoading) return <Container size="xl" py="md"><Skeleton height={240} /></Container>;
  if (query.isError) return <Container size="xl" py="md"><Alert color="ptbError" icon={<AlertCircle size={16} />}>{query.error instanceof Error ? query.error.message : 'Error'}</Alert></Container>;

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group justify="space-between" wrap="wrap">
          <Group gap="xs">
            <Terminal size={24} color="var(--ptb-primary)" />
            <Title order={2}>Action Commands</Title>
            <Badge color="ptbInfo" variant="light">{filtered.length}</Badge>
          </Group>
          <Group gap="xs">
            <TextInput size="xs" placeholder="Search..." leftSection={<Search size={14} />} value={search} onChange={(e) => setSearch(e.currentTarget.value)} />
            <Button size="xs" leftSection={<Plus size={14} />} onClick={() => openEditor({ ...EMPTY_CMD })}>New Action Command</Button>
          </Group>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          <Table.ScrollContainer minWidth={600}>
            <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Command</Table.Th>
                  <Table.Th>Category</Table.Th>
                  <Table.Th>Rank</Table.Th>
                  <Table.Th>Cost</Table.Th>
                  <Table.Th>Status</Table.Th>
                  <Table.Th ta="right">Actions</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {filtered.map((c) => (
                  <Table.Tr key={c.id}>
                    <Table.Td>
                      <Text size="xs" fw={600}>!{c.commandName}</Text>
                      {c.description && <Text size="10px" c="dimmed">{c.description}</Text>}
                    </Table.Td>
                    <Table.Td><Text size="xs">{c.category || '-'}</Text></Table.Td>
                    <Table.Td><RankBadge rank={c.minimumRank} /></Table.Td>
                    <Table.Td><Text size="xs">{c.cost > 0 ? c.cost : '-'}</Text></Table.Td>
                    <Table.Td><Badge size="xs" color={c.disabled ? 'gray' : 'ptbSuccess'}>{c.disabled ? 'Disabled' : 'Enabled'}</Badge></Table.Td>
                    <Table.Td ta="right">
                      <Group gap={4} justify="flex-end">
                        <ActionIcon size="sm" variant="subtle" onClick={() => openEditor({ ...c })} aria-label={`Edit ${c.commandName}`}><Pencil size={14} /></ActionIcon>
                        <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => deleteMutation.mutate(c.id)} aria-label={`Delete ${c.commandName}`}><Trash2 size={14} /></ActionIcon>
                      </Group>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        </Card>
      </Stack>

      <Modal opened={Boolean(editing)} onClose={() => setEditing(null)} title={editing?.id ? 'Edit Action Command' : 'New Action Command'} centered size="lg">
        {editing && (
          <Stack gap="sm">
            <TextInput label="Command Name" required value={editing.commandName} onChange={(e) => setEditing({ ...editing, commandName: e.currentTarget.value })} />
            <Group grow>
              <TextInput label="Category" value={editing.category} onChange={(e) => setEditing({ ...editing, category: e.currentTarget.value })} />
              <Select label="Minimum Rank" data={[...RANK_OPTIONS]} value={editing.minimumRank} onChange={(v) => v && setEditing({ ...editing, minimumRank: v })} />
            </Group>
            <TextInput label="Description" value={editing.description} onChange={(e) => setEditing({ ...editing, description: e.currentTarget.value })} />
            <Group grow>
              <NumberInput label="Cost" min={0} value={editing.cost} onChange={(v) => setEditing({ ...editing, cost: typeof v === 'number' ? v : 0 })} />
              <Select label="Point Type" clearable data={(pointTypesQuery.data ?? []).map((p) => ({ value: p.id, label: p.name }))} value={editing.pointTypeId ?? null} onChange={(v) => setEditing({ ...editing, pointTypeId: v })} />
            </Group>
            <Group grow>
              <NumberInput label="User Cooldown (s)" min={0} value={editing.userCooldown} onChange={(v) => setEditing({ ...editing, userCooldown: typeof v === 'number' ? v : 0 })} />
              <NumberInput label="Global Cooldown (s)" min={0} value={editing.globalCooldown} onChange={(v) => setEditing({ ...editing, globalCooldown: typeof v === 'number' ? v : 0 })} />
            </Group>
            <Group>
              <Switch label="Disabled" checked={editing.disabled} onChange={(e) => setEditing({ ...editing, disabled: e.currentTarget.checked })} />
              <Switch label="Exclude from UI" checked={editing.excludeFromUi} onChange={(e) => setEditing({ ...editing, excludeFromUi: e.currentTarget.checked })} />
            </Group>
            <Group justify="flex-end">
              <Button variant="default" onClick={() => setEditing(null)}>Cancel</Button>
              <Button loading={saveMutation.isPending} disabled={!editing.commandName.trim()} onClick={() => saveMutation.mutate(editing)}>Save</Button>
            </Group>
          </Stack>
        )}
      </Modal>
    </Container>
  );
}
