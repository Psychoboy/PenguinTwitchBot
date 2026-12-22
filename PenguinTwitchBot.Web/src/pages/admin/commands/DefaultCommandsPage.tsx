import {
  ActionIcon,
  Badge,
  Card,
  Container,
  Group,
  Skeleton,
  Stack,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { Code, Pencil, Search } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  fetchDefaultCommandsAdmin,
  type DefaultCommandAdminDto,
} from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { RankBadge } from '../../../components/RankBadge';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';
import { DefaultCommandEditorModal } from './DefaultCommandEditorModal';
import { HelpButton } from '../../../components/help/HelpButton';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { useDeepLink } from '../../../hooks/useDeepLink';

export function DefaultCommandsPage() {
  const [searchParams] = useSearchParams();
  return (
    <AdminAccessGuard>
      <DefaultCommandsContent key={searchParams.get('search') ?? ''} initialSearch={searchParams.get('search') ?? ''} />
    </AdminAccessGuard>
  );
}

function DefaultCommandsContent({ initialSearch }: { initialSearch: string }) {
  const [search, setSearch] = useState(initialSearch);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [editingCommand, setEditingCommand] = useState<DefaultCommandAdminDto | null>(null);

  const query = useQuery({
    queryKey: ['admin-default-commands'],
    queryFn: ({ signal }) => fetchDefaultCommandsAdmin(signal),
  });

  const raw = query.data;
  const clearLink = useDeepLink('commandId', Boolean(raw), (id) => {
    const match = raw?.find((c) => c.id === id);
    if (match) setEditingCommand(match);
    return Boolean(match);
  });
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
  if (query.isError) return <Container fluid py="md"><QueryErrorAlert title="Failed to load default commands" error={query.error} onRetry={() => void query.refetch()} /></Container>;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="center" wrap="wrap">
          <Group gap="xs">
            <Code size={24} color="var(--ptb-primary)" />
            <Title order={2}>Default Commands</Title>
            <HelpButton topic="default-commands" />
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
                        <ActionIcon size="sm" variant="subtle" onClick={() => setEditingCommand(c)} aria-label={`Edit ${c.customCommandName}`}>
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

      <DefaultCommandEditorModal
        command={editingCommand}
        onClose={() => {
          setEditingCommand(null);
          clearLink();
        }}
      />
    </Container>
  );
}
