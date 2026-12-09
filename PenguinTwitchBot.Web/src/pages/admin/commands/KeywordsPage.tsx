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
  Textarea,
  TextInput,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, KeyRound, Pencil, Plus, Search, Trash2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  createKeyword,
  deleteKeyword,
  fetchKeywordsAdmin,
  RANK_OPTIONS,
  updateKeyword,
  type KeywordAdminDto,
} from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { RankBadge } from '../../../components/RankBadge';

const EMPTY_KW: Omit<KeywordAdminDto, 'id'> = {
  commandName: '',
  response: '',
  category: '',
  description: '',
  minimumRank: 'Viewer',
  userCooldown: 0,
  globalCooldown: 0,
  isRegex: false,
  isCaseSensitive: false,
  disabled: false,
};

export function KeywordsPage() {
  return (
    <AdminAccessGuard>
      <KeywordsContent />
    </AdminAccessGuard>
  );
}

function KeywordsContent() {
  const queryClient = useQueryClient();
  const [search, setSearch] = useState('');
  const [editing, setEditing] = useState<(Omit<KeywordAdminDto, 'id'> & { id?: string }) | null>(null);

  const query = useQuery({ queryKey: ['admin-keywords'], queryFn: ({ signal }) => fetchKeywordsAdmin(signal) });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-keywords'] });

  const saveMutation = useMutation({
    mutationFn: async (kw: Omit<KeywordAdminDto, 'id'> & { id?: string }) => {
      if (kw.id) await updateKeyword(kw.id, kw);
      else await createKeyword(kw);
    },
    onSuccess: () => {
      setEditing(null);
      notifications.show({ title: 'Saved', message: 'Keyword saved.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteKeyword(id),
    onSuccess: () => {
      notifications.show({ title: 'Deleted', message: 'Keyword removed.', color: 'ptbInfo' });
      invalidate();
    },
  });

  const raw = query.data;
  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return (raw ?? []).filter((k) => !term || k.commandName.toLowerCase().includes(term) || k.response.toLowerCase().includes(term));
  }, [raw, search]);

  if (query.isLoading) return <Container size="xl" py="md"><Skeleton height={240} /></Container>;
  if (query.isError) return <Container size="xl" py="md"><Alert color="ptbError" icon={<AlertCircle size={16} />}>{query.error instanceof Error ? query.error.message : 'Error'}</Alert></Container>;

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group justify="space-between" wrap="wrap">
          <Group gap="xs">
            <KeyRound size={24} color="var(--ptb-primary)" />
            <Title order={2}>Keywords</Title>
            <Badge color="ptbInfo" variant="light">{filtered.length}</Badge>
          </Group>
          <Group gap="xs">
            <TextInput size="xs" placeholder="Search keywords..." leftSection={<Search size={14} />} value={search} onChange={(e) => setSearch(e.currentTarget.value)} />
            <Button size="xs" leftSection={<Plus size={14} />} onClick={() => setEditing({ ...EMPTY_KW })}>New Keyword</Button>
          </Group>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          <Table.ScrollContainer minWidth={600}>
            <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Keyword / Pattern</Table.Th>
                  <Table.Th>Response</Table.Th>
                  <Table.Th>Rank</Table.Th>
                  <Table.Th>Flags</Table.Th>
                  <Table.Th ta="right">Actions</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {filtered.map((k) => (
                  <Table.Tr key={k.id}>
                    <Table.Td><Text size="xs" fw={600}>{k.commandName}</Text></Table.Td>
                    <Table.Td><Text size="xs" lineClamp={1}>{k.response || '-'}</Text></Table.Td>
                    <Table.Td><RankBadge rank={k.minimumRank} /></Table.Td>
                    <Table.Td>
                      <Group gap={4}>
                        {k.isRegex && <Badge size="xs" color="ptbInfo">Regex</Badge>}
                        {k.isCaseSensitive && <Badge size="xs" color="ptbWarning">Case</Badge>}
                        <Badge size="xs" color={k.disabled ? 'gray' : 'ptbSuccess'}>{k.disabled ? 'Disabled' : 'Enabled'}</Badge>
                      </Group>
                    </Table.Td>
                    <Table.Td ta="right">
                      <Group gap={4} justify="flex-end">
                        <ActionIcon size="sm" variant="subtle" onClick={() => setEditing({ ...k })} aria-label={`Edit ${k.commandName}`}><Pencil size={14} /></ActionIcon>
                        <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => deleteMutation.mutate(k.id)} aria-label={`Delete ${k.commandName}`}><Trash2 size={14} /></ActionIcon>
                      </Group>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        </Card>
      </Stack>

      <Modal opened={Boolean(editing)} onClose={() => setEditing(null)} title={editing?.id ? 'Edit Keyword' : 'New Keyword'} centered size="lg">
        {editing && (
          <Stack gap="sm">
            <TextInput label="Keyword / Pattern" required value={editing.commandName} onChange={(e) => setEditing({ ...editing, commandName: e.currentTarget.value })} />
            <Textarea label="Chat Response (optional)" minRows={2} value={editing.response} onChange={(e) => setEditing({ ...editing, response: e.currentTarget.value })} />
            <Group grow>
              <TextInput label="Category" value={editing.category} onChange={(e) => setEditing({ ...editing, category: e.currentTarget.value })} />
              <Select label="Minimum Rank" data={[...RANK_OPTIONS]} value={editing.minimumRank} onChange={(v) => v && setEditing({ ...editing, minimumRank: v })} />
            </Group>
            <Group grow>
              <NumberInput label="User Cooldown (s)" min={0} value={editing.userCooldown} onChange={(v) => setEditing({ ...editing, userCooldown: typeof v === 'number' ? v : 0 })} />
              <NumberInput label="Global Cooldown (s)" min={0} value={editing.globalCooldown} onChange={(v) => setEditing({ ...editing, globalCooldown: typeof v === 'number' ? v : 0 })} />
            </Group>
            <Group wrap="wrap">
              <Switch label="Regex" checked={editing.isRegex} onChange={(e) => setEditing({ ...editing, isRegex: e.currentTarget.checked })} />
              <Switch label="Case Sensitive" checked={editing.isCaseSensitive} onChange={(e) => setEditing({ ...editing, isCaseSensitive: e.currentTarget.checked })} />
              <Switch label="Disabled" checked={editing.disabled} onChange={(e) => setEditing({ ...editing, disabled: e.currentTarget.checked })} />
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
