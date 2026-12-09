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
  TextInput,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, ArrowRight, Pencil, Plus, Trash2 } from 'lucide-react';
import { useRef, useState } from 'react';
import {
  createAlias,
  deleteAlias,
  fetchAliasesAdmin,
  updateAlias,
  type AliasAdminDto,
} from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';

export function AliasesPage() {
  return (
    <AdminAccessGuard>
      <AliasesContent />
    </AdminAccessGuard>
  );
}

function AliasesContent() {
  const queryClient = useQueryClient();
  const [editingId, setEditingId] = useState<string | null>(null);
  const [aliasName, setAliasName] = useState('');
  const [commandName, setCommandName] = useState('');
  const sessionSeqRef = useRef(0);

  const query = useQuery({ queryKey: ['admin-aliases'], queryFn: ({ signal }) => fetchAliasesAdmin(signal) });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-aliases'] });

  const saveMutation = useMutation({
    mutationFn: async (vars: { id: string | null; aliasName: string; commandName: string; sessionId: number }) => {
      if (vars.id) await updateAlias(vars.id, { aliasName: vars.aliasName, commandName: vars.commandName });
      else await createAlias({ aliasName: vars.aliasName, commandName: vars.commandName });
    },
    onSuccess: (_data, vars) => {
      if (sessionSeqRef.current === vars.sessionId) {
        setEditingId(null);
        setAliasName('');
        setCommandName('');
      }
      notifications.show({ title: 'Saved', message: 'Alias saved.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteAlias(id),
    onSuccess: () => {
      notifications.show({ title: 'Deleted', message: 'Alias removed.', color: 'ptbInfo' });
      invalidate();
    },
  });

  if (query.isLoading) return <Container size="xl" py="md"><Skeleton height={240} /></Container>;
  if (query.isError) return <Container size="xl" py="md"><Alert color="ptbError" icon={<AlertCircle size={16} />}>{query.error instanceof Error ? query.error.message : 'Error'}</Alert></Container>;

  const aliases = query.data ?? [];

  const startEdit = (a: AliasAdminDto) => {
    sessionSeqRef.current += 1;
    setEditingId(a.id);
    setAliasName(a.aliasName);
    setCommandName(a.commandName);
  };

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group gap="xs">
          <ArrowRight size={24} color="var(--ptb-primary)" />
          <Title order={2}>Command Aliases</Title>
          <Badge color="ptbInfo" variant="light">{aliases.length}</Badge>
        </Group>

        <Grid gap="md">
          <Grid.Col span={{ base: 12, md: 7 }}>
            <Card withBorder className="ptb-surface" padding="md">
              {aliases.length === 0 ? (
                <Text size="sm" c="dimmed">No aliases configured yet.</Text>
              ) : (
                <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Alias</Table.Th>
                      <Table.Th>Target Command</Table.Th>
                      <Table.Th ta="right">Actions</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {aliases.map((a) => (
                      <Table.Tr key={a.id}>
                        <Table.Td><Text size="xs" fw={600}>!{a.aliasName}</Text></Table.Td>
                        <Table.Td><Text size="xs">!{a.commandName}</Text></Table.Td>
                        <Table.Td ta="right">
                          <Group gap={4} justify="flex-end">
                            <ActionIcon size="sm" variant="subtle" onClick={() => startEdit(a)} aria-label={`Edit ${a.aliasName}`}><Pencil size={14} /></ActionIcon>
                            <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => deleteMutation.mutate(a.id)} aria-label={`Delete ${a.aliasName}`}><Trash2 size={14} /></ActionIcon>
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
                <Title order={5}>{editingId ? 'Edit Alias' : 'Create Alias'}</Title>
                <TextInput label="Alias Name (without !)" required value={aliasName} onChange={(e) => { sessionSeqRef.current += 1; setAliasName(e.currentTarget.value); }} />
                <TextInput label="Target Command (without !)" required value={commandName} onChange={(e) => { sessionSeqRef.current += 1; setCommandName(e.currentTarget.value); }} />
                <Group>
                  <Button
                    leftSection={<Plus size={14} />}
                    loading={saveMutation.isPending}
                    disabled={!aliasName.trim() || !commandName.trim()}
                    onClick={() =>
                      saveMutation.mutate({
                        id: editingId,
                        aliasName: aliasName.trim(),
                        commandName: commandName.trim(),
                        sessionId: sessionSeqRef.current,
                      })
                    }
                  >
                    {editingId ? 'Update Alias' : 'Add Alias'}
                  </Button>
                  {editingId && <Button variant="default" onClick={() => { sessionSeqRef.current += 1; setEditingId(null); setAliasName(''); setCommandName(''); }}>Cancel</Button>}
                </Group>
              </Stack>
            </Card>
          </Grid.Col>
        </Grid>
      </Stack>
    </Container>
  );
}
