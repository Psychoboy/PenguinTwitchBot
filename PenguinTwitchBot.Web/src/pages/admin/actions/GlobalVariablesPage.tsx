import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Card,
  Container,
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
import { Pencil, Plus, Search, Trash2, Variable } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  createGlobalVariable,
  deleteGlobalVariable,
  fetchGlobalVariables,
  updateGlobalVariable,
  type GlobalVariableDto,
} from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { HelpButton } from '../../../components/help/HelpButton';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { EditorModal } from '../../../components/EditorModal';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { useDeepLink } from '../../../hooks/useDeepLink';

export function GlobalVariablesPage() {
  return (
    <AdminAccessGuard>
      <GlobalVariablesContent />
    </AdminAccessGuard>
  );
}

function GlobalVariablesContent() {
  const queryClient = useQueryClient();
  const [modalOpen, setModalOpen] = useState(false);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [name, setName] = useState('');
  const [value, setValue] = useState('');
  const [search, setSearch] = useState('');
  const [confirmDelete, setConfirmDelete] = useState<GlobalVariableDto | null>(null);

  const query = useQuery({ queryKey: ['admin-global-variables'], queryFn: ({ signal }) => fetchGlobalVariables(signal) });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-global-variables'] });

  const saveMutation = useMutation({
    mutationFn: async () => {
      if (editingId) await updateGlobalVariable(editingId, { name: name.trim(), value });
      else await createGlobalVariable({ name: name.trim(), value });
    },
    onSuccess: () => {
      setModalOpen(false);
      clearLink();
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
      setConfirmDelete(null);
      notifications.show({ title: 'Deleted', message: 'Global variable deleted.', color: 'ptbInfo' });
      invalidate();
    },
  });

  const filteredVars = useMemo(() => {
    const term = search.trim().toLowerCase();
    return (query.data ?? []).filter(
      (v) => !term || v.name.toLowerCase().includes(term) || v.value.toLowerCase().includes(term),
    );
  }, [query.data, search]);

  const openAdd = () => {
    setEditingId(null);
    setName('');
    setValue('');
    setModalOpen(true);
  };

  const openEdit = (v: GlobalVariableDto) => {
    setEditingId(v.id);
    setName(v.name);
    setValue(v.value);
    setModalOpen(true);
  };

  const clearLink = useDeepLink('variableId', Boolean(query.data), (id) => {
    const match = query.data?.find((v) => v.id === id);
    if (match) openEdit(match);
    return Boolean(match);
  });

  if (query.isLoading) return <Container fluid py="md"><Skeleton height={240} /></Container>;
  if (query.isError) return <Container fluid py="md"><QueryErrorAlert title="Failed to load global variables" error={query.error} onRetry={() => void query.refetch()} /></Container>;

  const vars = query.data ?? [];

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-start" wrap="wrap">
          <Stack gap={2}>
            <Group gap="xs">
              <Variable size={24} color="var(--ptb-primary)" />
              <Title order={2}>Global Variables</Title>
              <HelpButton topic="global-variables" />
              <Badge color="ptbInfo" variant="light">{vars.length}</Badge>
            </Group>
            <Text size="sm" c="dimmed">
              Persist values that can be read and written by action subactions.
            </Text>
          </Stack>
          <Button variant="outline" leftSection={<Plus size={16} />} onClick={openAdd}>
            Add Variable
          </Button>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <TextInput
              placeholder="Search variables..."
              leftSection={<Search size={16} />}
              value={search}
              onChange={(e) => setSearch(e.currentTarget.value)}
            />

            {vars.length === 0 ? (
              <Alert color="ptbInfo" variant="light">No global variables defined yet.</Alert>
            ) : filteredVars.length === 0 ? (
              <Alert color="ptbInfo" variant="light">No variables match the current search.</Alert>
            ) : (
              <Table.ScrollContainer minWidth={520}>
                <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Name</Table.Th>
                      <Table.Th>Value</Table.Th>
                      <Table.Th ta="right">Actions</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {filteredVars.map((v) => (
                      <Table.Tr key={v.id}>
                        <Table.Td><Text fw={600}>{v.name}</Text></Table.Td>
                        <Table.Td><Text style={{ wordBreak: 'break-word' }}>{v.value}</Text></Table.Td>
                        <Table.Td ta="right">
                          <Group gap={4} justify="flex-end">
                            <ActionIcon size="sm" variant="subtle" onClick={() => openEdit(v)} aria-label={`Edit ${v.name}`}><Pencil size={15} /></ActionIcon>
                            <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => setConfirmDelete(v)} aria-label={`Delete ${v.name}`}><Trash2 size={15} /></ActionIcon>
                          </Group>
                        </Table.Td>
                      </Table.Tr>
                    ))}
                  </Table.Tbody>
                </Table>
              </Table.ScrollContainer>
            )}
          </Stack>
        </Card>
      </Stack>

      <EditorModal
        opened={modalOpen}
        title={editingId ? 'Edit Global Variable' : 'Add Global Variable'}
        size="md"
        pending={saveMutation.isPending}
        submitLabel={editingId ? 'Save Changes' : 'Add Variable'}
        validationError={!name.trim() ? 'A variable name is required.' : null}
        onClose={() => {
          setModalOpen(false);
          clearLink();
        }}
        onSubmit={() => saveMutation.mutate()}
      >
        <Stack gap="sm">
          <TextInput label="Name" required disabled={Boolean(editingId)} maxLength={255} value={name} onChange={(e) => setName(e.currentTarget.value)} />
          <Textarea label="Value" minRows={4} autosize value={value} onChange={(e) => setValue(e.currentTarget.value)} />
        </Stack>
      </EditorModal>

      <ConfirmDialog
        opened={Boolean(confirmDelete)}
        title="Delete Global Variable"
        message={<>Delete global variable <strong>{confirmDelete?.name}</strong>?</>}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => confirmDelete && deleteMutation.mutate(confirmDelete.id)}
        onClose={() => setConfirmDelete(null)}
      />
    </Container>
  );
}
