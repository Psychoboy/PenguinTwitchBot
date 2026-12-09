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
import { AlertCircle, Code, Pencil, Search } from 'lucide-react';
import { useMemo, useRef, useState } from 'react';
import {
  fetchCommandPointTypes,
  fetchDefaultCommandsAdmin,
  updateDefaultCommand,
  type DefaultCommandAdminDto,
} from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { RankBadge } from '../../../components/RankBadge';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';
import { BaseCommandFields } from './BaseCommandFields';

export function DefaultCommandsPage() {
  return (
    <AdminAccessGuard>
      <DefaultCommandsContent />
    </AdminAccessGuard>
  );
}

function DefaultCommandsContent() {
  const queryClient = useQueryClient();
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [editing, setEditing] = useState<(DefaultCommandAdminDto & { sessionId: number }) | null>(null);
  const sessionSeqRef = useRef(0);
  const openEditor = (cmd: DefaultCommandAdminDto) => {
    sessionSeqRef.current += 1;
    setEditing({ ...cmd, sessionId: sessionSeqRef.current });
  };

  const query = useQuery({
    queryKey: ['admin-default-commands'],
    queryFn: ({ signal }) => fetchDefaultCommandsAdmin(signal),
  });
  const pointTypesQuery = useQuery({
    queryKey: ['admin-command-point-types'],
    queryFn: ({ signal }) => fetchCommandPointTypes(signal),
  });

  const saveMutation = useMutation({
    mutationFn: (cmd: DefaultCommandAdminDto & { sessionId: number }) =>
      updateDefaultCommand(cmd.id, {
        customCommandName: cmd.customCommandName,
        category: cmd.category,
        description: cmd.description,
        minimumRank: cmd.minimumRank,
        specificRanks: cmd.specificRanks,
        specificUserOnly: cmd.specificUserOnly ?? null,
        specificUsersOnly: cmd.specificUsersOnly,
        cost: cmd.cost,
        pointTypeId: cmd.pointTypeId ?? null,
        userCooldown: cmd.userCooldown,
        userCooldownMax: cmd.userCooldownMax,
        globalCooldown: cmd.globalCooldown,
        globalCooldownMax: cmd.globalCooldownMax,
        disabled: cmd.disabled,
        sayCooldown: cmd.sayCooldown,
        sayRankRequirement: cmd.sayRankRequirement,
        excludeFromUi: cmd.excludeFromUi,
        sourceOnly: cmd.sourceOnly,
      }),
    onSuccess: (_data, vars) => {
      setEditing((prev) => (prev && prev.sessionId === vars.sessionId ? null : prev));
      notifications.show({ title: 'Saved', message: 'Default command updated.', color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['admin-default-commands'] });
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const raw = query.data;
  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return (raw ?? []).filter(
      (c) =>
        !term ||
        c.customCommandName.toLowerCase().includes(term) ||
        c.commandName.toLowerCase().includes(term) ||
        c.moduleName.toLowerCase().includes(term) ||
        c.category.toLowerCase().includes(term) ||
        c.description.toLowerCase().includes(term)
    );
  }, [raw, search]);

  const safePage = Math.min(page, Math.max(1, Math.ceil(filtered.length / pageSize)));
  const paged = filtered.slice((safePage - 1) * pageSize, safePage * pageSize);

  if (query.isLoading) return <Container fluid py="md"><Skeleton height={300} /></Container>;
  if (query.isError) return <Container fluid py="md"><Alert color="ptbError" icon={<AlertCircle size={16} />}>{query.error instanceof Error ? query.error.message : 'Error'}</Alert></Container>;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="center" wrap="wrap">
          <Group gap="xs">
            <Code size={24} color="var(--ptb-primary)" />
            <Title order={2}>Default Commands</Title>
            <Badge color="ptbInfo" variant="light">{filtered.length}</Badge>
          </Group>
          <TextInput
            size="xs"
            placeholder="Search default commands..."
            leftSection={<Search size={14} />}
            value={search}
            onChange={(e) => { setSearch(e.currentTarget.value); setPage(1); }}
            w={{ base: '100%', sm: 260 }}
          />
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          <Table.ScrollContainer minWidth={680}>
            <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Trigger</Table.Th>
                  <Table.Th>Default</Table.Th>
                  <Table.Th>Module</Table.Th>
                  <Table.Th>Category</Table.Th>
                  <Table.Th>Rank</Table.Th>
                  <Table.Th>Cooldowns</Table.Th>
                  <Table.Th>Status</Table.Th>
                  <Table.Th ta="right">Actions</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {paged.map((c) => (
                  <Table.Tr key={c.id}>
                    <Table.Td>
                      <Text size="xs" fw={600}>!{c.customCommandName}</Text>
                      {c.description && <Text size="10px" c="dimmed">{c.description}</Text>}
                    </Table.Td>
                    <Table.Td><Text size="xs" c="dimmed">!{c.commandName}</Text></Table.Td>
                    <Table.Td><Text size="xs">{c.moduleName}</Text></Table.Td>
                    <Table.Td><Text size="xs">{c.category || '-'}</Text></Table.Td>
                    <Table.Td><RankBadge rank={c.minimumRank} /></Table.Td>
                    <Table.Td><Text size="xs">{c.userCooldown}s / {c.globalCooldown}s</Text></Table.Td>
                    <Table.Td>
                      <Badge size="xs" color={c.disabled || c.disabledByFeature ? 'gray' : 'ptbSuccess'}>
                        {c.disabledByFeature ? 'Feature Off' : c.disabled ? 'Disabled' : 'Enabled'}
                      </Badge>
                    </Table.Td>
                    <Table.Td ta="right">
                      <Tooltip label="Edit command">
                        <ActionIcon size="sm" variant="subtle" onClick={() => openEditor(c)} aria-label={`Edit ${c.customCommandName}`}>
                          <Pencil size={14} />
                        </ActionIcon>
                      </Tooltip>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
          <TablePaginationFooter
            page={safePage}
            pageSize={pageSize}
            totalCount={filtered.length}
            onPageChange={setPage}
            onPageSizeChange={(n) => { setPageSize(n); setPage(1); }}
            compact
          />
        </Card>
      </Stack>

      <Modal opened={Boolean(editing)} onClose={() => setEditing(null)} title={`Edit Default Command: !${editing?.commandName ?? ''}`} centered size="xl">
        {editing && (
          <Stack gap="md">
            <Stack gap="xs">
              <Text fw={700} size="sm" c="var(--ptb-primary)">
                Command Identity
              </Text>
              <Divider />
              <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                <TextInput
                  label="Custom Command Trigger"
                  required
                  description="The chat trigger viewers type (without prefix !)"
                  inputWrapperOrder={['label', 'input', 'description', 'error']}
                  value={editing.customCommandName}
                  onChange={(e) => setEditing({ ...editing, customCommandName: e.currentTarget.value })}
                />
                <TextInput
                  label="Original System Command"
                  description={`Provided by module: ${editing.moduleName}`}
                  inputWrapperOrder={['label', 'input', 'description', 'error']}
                  value={editing.commandName}
                  readOnly
                  disabled
                />
                <TextInput
                  label="Category"
                  value={editing.category}
                  onChange={(e) => setEditing({ ...editing, category: e.currentTarget.value })}
                />
                <TextInput
                  label="Description"
                  value={editing.description}
                  onChange={(e) => setEditing({ ...editing, description: e.currentTarget.value })}
                />
              </SimpleGrid>
            </Stack>

            <BaseCommandFields
              value={editing}
              onChange={(patch) => setEditing((prev) => (prev ? { ...prev, ...patch } : prev))}
              pointTypes={pointTypesQuery.data ?? []}
            />

            <Group justify="flex-end" pt="xs">
              <Button variant="default" onClick={() => setEditing(null)}>Cancel</Button>
              <Button
                loading={saveMutation.isPending}
                disabled={!editing.customCommandName.trim()}
                onClick={() => saveMutation.mutate(editing)}
              >
                Save Changes
              </Button>
            </Group>
          </Stack>
        )}
      </Modal>
    </Container>
  );
}
