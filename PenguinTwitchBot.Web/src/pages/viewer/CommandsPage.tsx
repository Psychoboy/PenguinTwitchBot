import {
  Alert,
  Badge,
  Card,
  Checkbox,
  Container,
  Group,
  Select,
  Skeleton,
  Stack,
  Table,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { useQuery } from '@tanstack/react-query';
import { AlertCircle, Search, Terminal } from 'lucide-react';
import { useState } from 'react';
import { fetchViewerCommands } from '../../api/client';
import { RankBadge } from '../../components/RankBadge';
import { TablePaginationFooter } from '../../components/TablePaginationFooter';

export function CommandsPage() {
  const [search, setSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(search, 200);
  const [category, setCategory] = useState<string | null>(null);
  const [includeAliases, setIncludeAliases] = useState(false);
  const [requestedPage, setRequestedPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [knownTotalPages, setKnownTotalPages] = useState<number | null>(null);

  const page = knownTotalPages !== null ? Math.min(requestedPage, knownTotalPages) : requestedPage;

  const commandsQuery = useQuery({
    queryKey: ['viewer-commands', debouncedSearch, category, includeAliases, page, pageSize],
    queryFn: async ({ signal }) => {
      const result = await fetchViewerCommands(
        {
          search: debouncedSearch,
          category: category ?? undefined,
          includeAliases,
          page,
          pageSize,
        },
        signal
      );
      const nextTotalPages = Math.max(1, Math.ceil(result.totalCount / result.pageSize));
      setKnownTotalPages(nextTotalPages);
      if (page > nextTotalPages) {
        setRequestedPage(nextTotalPages);
      }
      return result;
    },
    placeholderData: (prev) => prev,
  });

  const data = commandsQuery.data;

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group gap="xs">
          <Terminal size={24} />
          <Title order={2}>Chat Commands</Title>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          <Group justify="space-between" mb="md" gap="sm" wrap="wrap">
            <Group gap="sm" wrap="wrap">
              <Text fw={600}>Available Commands</Text>
              {data && (
                <Badge variant="light" color="ptbPrimary">
                  {data.totalCount} total
                </Badge>
              )}
            </Group>

            <Group gap="sm" wrap="wrap">
              <Select
                placeholder="All Categories"
                clearable
                data={data?.categories ?? []}
                value={category}
                onChange={(val) => {
                  setCategory(val);
                  setRequestedPage(1);
                }}
                w={200}
                aria-label="Filter by category"
              />
              {data?.aliasesEnabled !== false && (
                <Checkbox
                  label="Include Aliases"
                  checked={includeAliases}
                  onChange={(e) => {
                    setIncludeAliases(e.currentTarget.checked);
                    setRequestedPage(1);
                  }}
                />
              )}
              <TextInput
                placeholder="Search commands..."
                leftSection={<Search size={16} />}
                value={search}
                onChange={(e) => {
                  setSearch(e.currentTarget.value);
                  setRequestedPage(1);
                }}
                w={240}
                aria-label="Search commands"
              />
            </Group>
          </Group>

          {commandsQuery.isError && (
            <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load commands">
              {commandsQuery.error instanceof Error ? commandsQuery.error.message : 'Unexpected error'}
            </Alert>
          )}

          {commandsQuery.isLoading ? (
            <Stack gap="xs">
              <Skeleton height={32} />
              <Skeleton height={32} />
              <Skeleton height={32} />
              <Skeleton height={32} />
            </Stack>
          ) : (
            <>
              <Table.ScrollContainer minWidth={720}>
                <Table highlightOnHover verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Command</Table.Th>
                      <Table.Th>Category</Table.Th>
                      <Table.Th>Description</Table.Th>
                      <Table.Th>Rank</Table.Th>
                      <Table.Th>Cost</Table.Th>
                      <Table.Th>User Cooldown</Table.Th>
                      <Table.Th>Global Cooldown</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {data && data.items.length > 0 ? (
                      data.items.map((cmd) => (
                        <Table.Tr key={`${cmd.command}-${cmd.isAlias ? 'alias' : 'cmd'}`}>
                          <Table.Td>
                            <Group gap={6} wrap="nowrap">
                              <Text fw={600} ff="monospace">
                                {cmd.command}
                              </Text>
                              {cmd.isAlias && (
                                <Badge size="xs" variant="light" color="ptbInfo">
                                  Alias
                                </Badge>
                              )}
                            </Group>
                          </Table.Td>
                          <Table.Td>{cmd.category}</Table.Td>
                          <Table.Td>{cmd.description}</Table.Td>
                          <Table.Td>
                            <RankBadge rank={cmd.rank} />
                          </Table.Td>
                          <Table.Td>{cmd.cost > 0 ? cmd.cost : 'Free'}</Table.Td>
                          <Table.Td>{cmd.userCooldown > 0 ? `${cmd.userCooldown}s` : '-'}</Table.Td>
                          <Table.Td>{cmd.globalCooldown > 0 ? `${cmd.globalCooldown}s` : '-'}</Table.Td>
                        </Table.Tr>
                      ))
                    ) : (
                      <Table.Tr>
                        <Table.Td colSpan={7}>
                          <Text ta="center" c="dimmed" py="md">
                            No matching commands found.
                          </Text>
                        </Table.Td>
                      </Table.Tr>
                    )}
                  </Table.Tbody>
                </Table>
              </Table.ScrollContainer>

              {data && (
                <TablePaginationFooter
                  page={data.page}
                  pageSize={pageSize}
                  displayedPageSize={data.pageSize}
                  totalCount={data.totalCount}
                  onPageChange={setRequestedPage}
                  onPageSizeChange={(next) => {
                    setPageSize(next);
                    setRequestedPage(1);
                  }}
                />
              )}
            </>
          )}
        </Card>
      </Stack>
    </Container>
  );
}
