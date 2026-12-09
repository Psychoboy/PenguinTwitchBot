import {
  Alert,
  Badge,
  Button,
  Card,
  Checkbox,
  Container,
  Group,
  Pagination,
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
import { AlertCircle, ExternalLink, Search, Terminal } from 'lucide-react';
import { useState } from 'react';
import { fetchViewerCommands } from '../../api/client';

const PAGE_SIZE_OPTIONS = ['10', '25', '50', '100'];

function getRankBadgeColor(rank: string): string {
  switch (rank.toLowerCase()) {
    case 'viewer':
      return 'ptbSuccess';
    case 'subscriber':
      return 'ptbSecondary';
    case 'vip':
      return 'ptbInfo';
    case 'moderator':
      return 'ptbWarning';
    case 'streamer':
      return 'ptbError';
    default:
      return 'ptbPrimary';
  }
}

export function PreviewCommandsPage() {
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
  const totalPages = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1;
  const displayPage = Math.min(data?.page ?? page, totalPages);
  const rangeStart = data && data.totalCount > 0 ? (displayPage - 1) * data.pageSize + 1 : 0;
  const rangeEnd = data ? Math.min(displayPage * data.pageSize, data.totalCount) : 0;

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <div>
            <Group gap="xs">
              <Terminal size={22} />
              <Title order={2}>Chat Commands</Title>
            </Group>
            <Text c="dimmed" size="sm" mt={4}>
              Powered by GET /api/v1/commands with zero Blazor Server circuit.
            </Text>
          </div>
          <Button component="a" href="/commands" variant="outline" size="sm" rightSection={<ExternalLink size={14} />}>
            Compare with Blazor /commands
          </Button>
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
                            <Badge size="sm" variant="light" color={getRankBadgeColor(cmd.rank)}>
                              {cmd.rank}
                            </Badge>
                          </Table.Td>
                          <Table.Td>{cmd.cost > 0 ? cmd.cost : '-'}</Table.Td>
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

              {data && data.totalCount > 0 && (
                <Group justify="space-between" align="center" mt="md" gap="sm" wrap="wrap">
                  <Group gap="xs" align="center">
                    <Text size="sm" c="dimmed">
                      Rows per page:
                    </Text>
                    <Select
                      size="xs"
                      w={80}
                      allowDeselect={false}
                      data={PAGE_SIZE_OPTIONS}
                      value={String(pageSize)}
                      onChange={(val) => {
                        if (val) {
                          setPageSize(Number(val));
                          setRequestedPage(1);
                        }
                      }}
                      aria-label="Rows per page"
                    />
                    <Text size="sm" c="dimmed">
                      {rangeStart}-{rangeEnd} of {data.totalCount}
                    </Text>
                  </Group>
                  {totalPages > 1 && <Pagination value={displayPage} onChange={setRequestedPage} total={totalPages} size="sm" />}
                </Group>
              )}
            </>
          )}
        </Card>
      </Stack>
    </Container>
  );
}
