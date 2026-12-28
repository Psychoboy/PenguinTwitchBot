import {
  ActionIcon,
  Badge,
  Button,
  Card,
  Container,
  Divider,
  Group,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Text,
  TextInput,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Globe, Pencil, Plus, Search, Trash2 } from 'lucide-react';
import { useMemo, useRef, useState } from 'react';
import {
  createExternalCommand,
  deleteExternalCommand,
  fetchCommandPointTypes,
  fetchExternalCommandsAdmin,
  updateExternalCommand,
  type ExternalCommandAdminDto,
} from '../../../api/commandsAdminApi';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { PageHeader } from '../../../components/PageHeader';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { RankBadge } from '../../../components/RankBadge';
import { BaseCommandFields, DEFAULT_BASE_COMMAND_FIELDS } from './BaseCommandFields';
import { EditorModal } from '../../../components/EditorModal';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { useDeepLink } from '../../../hooks/useDeepLink';

const EMPTY_EXT: Omit<ExternalCommandAdminDto, 'id'> = {
  commandName: '',
  ...DEFAULT_BASE_COMMAND_FIELDS,
};

export function ExternalCommandsPage() {
  return (
    <AdminAccessGuard>
      <ExternalCommandsContent />
    </AdminAccessGuard>
  );
}

function ExternalCommandsContent() {
  const queryClient = useQueryClient();
  const [search, setSearch] = useState('');
  const [confirmDelete, setConfirmDelete] = useState<ExternalCommandAdminDto | null>(null);
  const [editing, setEditing] = useState<(Omit<ExternalCommandAdminDto, 'id'> & { id?: string; sessionId: number }) | null>(null);
  const sessionSeqRef = useRef(0);
  const openEditor = (draft: Omit<ExternalCommandAdminDto, 'id'> & { id?: string }) => {
    sessionSeqRef.current += 1;
    setEditing({ ...draft, sessionId: sessionSeqRef.current });
  };

  const query = useQuery({ queryKey: ['admin-external-commands'], queryFn: ({ signal }) => fetchExternalCommandsAdmin(signal) });
  const pointTypesQuery = useQuery({ queryKey: ['admin-command-point-types'], queryFn: ({ signal }) => fetchCommandPointTypes(signal) });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-external-commands'] });

  const saveMutation = useMutation({
    mutationFn: async (cmd: Omit<ExternalCommandAdminDto, 'id'> & { id?: string; sessionId: number }) => {
      if (cmd.id) await updateExternalCommand(cmd.id, cmd);
      else await createExternalCommand(cmd);
    },
    onSuccess: (_data, vars) => {
      setEditing((prev) => (prev && prev.sessionId === vars.sessionId ? null : prev));
      clearLink();
      notifications.show({ title: 'Saved', message: 'External command saved.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteExternalCommand(id),
    onSuccess: () => {
      setConfirmDelete(null);
      notifications.show({ title: 'Deleted', message: 'External command removed.', color: 'ptbInfo' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const raw = query.data;
  const clearLink = useDeepLink('commandId', Boolean(raw), (id) => {
    const match = raw?.find((c) => c.id === id);
    if (match) openEditor({ ...match });
    return Boolean(match);
  });
  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return (raw ?? []).filter((c) => !term || c.commandName.toLowerCase().includes(term) || c.description.toLowerCase().includes(term));
  }, [raw, search]);

  if (query.isLoading) return <Container fluid py="sm"><Skeleton height={240} /></Container>;
  if (query.isError) return <Container fluid py="sm"><QueryErrorAlert title="Failed to load external commands" error={query.error} onRetry={() => void query.refetch()} /></Container>;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <PageHeader
          icon={Globe}
          title="External Commands"
          helpTopic="external-commands"
          badge={<Badge color="ptbInfo" variant="light">{filtered.length}</Badge>}
          actions={
            <>
              <TextInput size="sm" placeholder="Search..." leftSection={<Search size={14} />} value={search} onChange={(e) => setSearch(e.currentTarget.value)} />
              <Button size="sm" leftSection={<Plus size={14} />} onClick={() => openEditor({ ...EMPTY_EXT })}>Add External Command</Button>
            </>
          }
        />

        <Card withBorder className="ptb-surface" padding="md">
          <Table.ScrollContainer minWidth={560}>
            <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Command</Table.Th>
                  <Table.Th>Category</Table.Th>
                  <Table.Th>Rank</Table.Th>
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
                    <Table.Td><Badge size="xs" color={c.disabled ? 'gray' : 'ptbSuccess'}>{c.disabled ? 'Disabled' : 'Enabled'}</Badge></Table.Td>
                    <Table.Td ta="right">
                      <Group gap={4} justify="flex-end">
                        <ActionIcon size="sm" variant="subtle" onClick={() => openEditor({ ...c })} aria-label={`Edit ${c.commandName}`}><Pencil size={14} /></ActionIcon>
                        <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => setConfirmDelete(c)} aria-label={`Delete ${c.commandName}`}><Trash2 size={14} /></ActionIcon>
                      </Group>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        </Card>
      </Stack>

      <EditorModal
        opened={Boolean(editing)}
        title={editing?.id ? `Edit External Command: !${editing.commandName}` : 'New External Command'}
        size="xl"
        pending={saveMutation.isPending}
        submitLabel="Save Changes"
        validationError={!editing
          ? null
          : !editing.commandName.trim() ? 'A command name is required.' : null}
        onClose={() => {
          setEditing(null);
          clearLink();
        }}
        onSubmit={() => editing && saveMutation.mutate(editing)}
      >
        {editing && (
          <Stack gap="md">
            <Stack gap="xs">
              <Text fw={700} size="sm" c="var(--ptb-primary)">
                Command Identity
              </Text>
              <Divider />
              <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                <TextInput
                  label="Command Trigger"
                  description="Chat trigger name (without prefix !)"
                  inputWrapperOrder={['label', 'input', 'description', 'error']}
                  required
                  value={editing.commandName}
                  onChange={(e) => setEditing({ ...editing, commandName: e.currentTarget.value })}
                />
                <TextInput
                  label="Category"
                  value={editing.category}
                  onChange={(e) => setEditing({ ...editing, category: e.currentTarget.value })}
                />
              </SimpleGrid>
              <TextInput
                label="Description"
                value={editing.description}
                onChange={(e) => setEditing({ ...editing, description: e.currentTarget.value })}
              />
            </Stack>

            <BaseCommandFields
              value={editing}
              onChange={(patch) => setEditing((prev) => (prev ? { ...prev, ...patch } : prev))}
              pointTypes={pointTypesQuery.data ?? []}
            />
          </Stack>
        )}
      </EditorModal>

      <ConfirmDialog
        opened={confirmDelete !== null}
        title="Delete External Command?"
        message={<>Delete <strong>!{confirmDelete?.commandName}</strong>? It disappears from the commands page viewers see.</>}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => confirmDelete && deleteMutation.mutate(confirmDelete.id)}
        onClose={() => setConfirmDelete(null)}
      />
    </Container>
  );
}
