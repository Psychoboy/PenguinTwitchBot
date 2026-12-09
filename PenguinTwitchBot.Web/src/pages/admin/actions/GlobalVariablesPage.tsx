import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Grid,
  Group,
  Skeleton,
  Stack,
  Table,
  Text,
  Textarea,
  TextInput,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, Pencil, Plus, Trash2, Variable } from 'lucide-react';
import { useState } from 'react';
import {
  createGlobalVariable,
  deleteGlobalVariable,
  fetchGlobalVariables,
  updateGlobalVariable,
  type GlobalVariableDto,
} from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';

export function GlobalVariablesPage() {
  return (
    <AdminAccessGuard>
      <GlobalVariablesContent />
    </AdminAccessGuard>
  );
}

function GlobalVariablesContent() {
  const queryClient = useQueryClient();
  const [editingId, setEditingId] = useState<string | null>(null);
  const [name, setName] = useState('');
  const [value, setValue] = useState('');

  const query = useQuery({ queryKey: ['admin-global-variables'], queryFn: ({ signal }) => fetchGlobalVariables(signal) });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-global-variables'] });

  const saveMutation = useMutation({
    mutationFn: async () => {
      if (editingId) await updateGlobalVariable(editingId, { name: name.trim(), value });
      else await createGlobalVariable({ name: name.trim(), value });
    },
    onSuccess: () => {
      setEditingId(null);
      setName('');
      setValue('');
      notifications.show({ title: 'Saved', message: 'Global variable saved.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteGlobalVariable(id),
    onSuccess: () => {
      notifications.show({ title: 'Deleted', message: 'Global variable deleted.', color: 'ptbInfo' });
      invalidate();
    },
  });

  if (query.isLoading) return <Container size="xl" py="md"><Skeleton height={240} /></Container>;
  if (query.isError) return <Container size="xl" py="md"><Alert color="ptbError" icon={<AlertCircle size={16} />}>{query.error instanceof Error ? query.error.message : 'Error'}</Alert></Container>;

  const vars = query.data ?? [];

  const startEdit = (v: GlobalVariableDto) => {
    setEditingId(v.id);
    setName(v.name);
    setValue(v.value);
  };

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group gap="xs">
          <Variable size={24} color="var(--ptb-primary)" />
          <Title order={2}>Global Variables</Title>
          <Badge color="ptbInfo" variant="light">{vars.length}</Badge>
        </Group>

        <Grid gap="md">
          <Grid.Col span={{ base: 12, md: 7 }}>
            <Card withBorder className="ptb-surface" padding="md">
              {vars.length === 0 ? (
                <Text size="sm" c="dimmed">No global variables stored.</Text>
              ) : (
                <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Name</Table.Th>
                      <Table.Th>Value</Table.Th>
                      <Table.Th ta="right">Actions</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {vars.map((v) => (
                      <Table.Tr key={v.id}>
                        <Table.Td><Text size="xs" fw={600}>{v.name}</Text></Table.Td>
                        <Table.Td><Text size="xs" lineClamp={2}>{v.value}</Text></Table.Td>
                        <Table.Td ta="right">
                          <Group gap={4} justify="flex-end">
                            <ActionIcon size="sm" variant="subtle" onClick={() => startEdit(v)} aria-label={`Edit ${v.name}`}><Pencil size={14} /></ActionIcon>
                            <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => deleteMutation.mutate(v.id)} aria-label={`Delete ${v.name}`}><Trash2 size={14} /></ActionIcon>
                          </Group>
                        </Table.Td>
                      </Table.Tr>
                    ))}
                  </Table.Tbody>
                </Table>
              )}
            </Card>
          </Grid.Col>
          <Grid.Col span={{ base: 12, md: 5 }}>
            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Title order={5}>{editingId ? 'Edit Variable' : 'New Global Variable'}</Title>
                <TextInput label="Name" required value={name} onChange={(e) => setName(e.currentTarget.value)} />
                <Textarea label="Value" minRows={3} value={value} onChange={(e) => setValue(e.currentTarget.value)} />
                <Group>
                  <Button leftSection={<Plus size={14} />} loading={saveMutation.isPending} disabled={!name.trim()} onClick={() => saveMutation.mutate()}>
                    {editingId ? 'Update' : 'Create'}
                  </Button>
                  {editingId && <Button variant="default" onClick={() => { setEditingId(null); setName(''); setValue(''); }}>Cancel</Button>}
                </Group>
              </Stack>
            </Card>
          </Grid.Col>
        </Grid>
      </Stack>
    </Container>
  );
}
