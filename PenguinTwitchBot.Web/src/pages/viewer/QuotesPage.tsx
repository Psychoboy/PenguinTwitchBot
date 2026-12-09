import {
  Alert,
  Badge,
  Card,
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
import { AlertCircle, PowerOff, Quote, Search } from 'lucide-react';
import { useState } from 'react';
import { fetchQuotes } from '../../api/client';

const PAGE_SIZE_OPTIONS = ['10', '25', '50', '100'];

function formatLocalDate(iso: string): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  return date.toLocaleDateString();
}

export function QuotesPage() {
  const [search, setSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(search, 200);
  const [requestedPage, setRequestedPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [knownTotalPages, setKnownTotalPages] = useState<number | null>(null);

  const page = knownTotalPages !== null ? Math.min(requestedPage, knownTotalPages) : requestedPage;

  const query = useQuery({
    queryKey: ['quotes', debouncedSearch, page, pageSize],
    queryFn: async ({ signal }) => {
      const result = await fetchQuotes({ search: debouncedSearch, page, pageSize }, signal);
      const nextTotalPages = Math.max(1, Math.ceil(result.totalCount / result.pageSize));
      setKnownTotalPages(nextTotalPages);
      if (page > nextTotalPages) {
        setRequestedPage(nextTotalPages);
      }
      return result;
    },
    placeholderData: (prev) => prev,
  });

  const data = query.data;
  const totalPages = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1;
  const displayPage = Math.min(data?.page ?? page, totalPages);
  const rangeStart = data && data.totalCount > 0 ? (displayPage - 1) * data.pageSize + 1 : 0;
  const rangeEnd = data ? Math.min(displayPage * data.pageSize, data.totalCount) : 0;

  if (data && !data.featureEnabled) {
    return (
      <Container size="md" py="md">
        <Alert color="ptbWarning" icon={<PowerOff size={18} />} title="Quotes Disabled">
          Quotes are currently disabled by the streamer.
        </Alert>
      </Container>
    );
  }

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group gap="xs">
          <Quote size={24} />
          <Title order={2}>Quotes</Title>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          <Group justify="space-between" mb="md" gap="sm" wrap="wrap">
            <Group gap="sm">
              <Text fw={600}>All Quotes</Text>
              {data && (
                <Badge variant="light" color="ptbPrimary">
                  {data.totalCount} total
                </Badge>
              )}
            </Group>

            <TextInput
              placeholder="Search quotes..."
              leftSection={<Search size={16} />}
              value={search}
              onChange={(e) => {
                setSearch(e.currentTarget.value);
                setRequestedPage(1);
              }}
              w={260}
              aria-label="Search quotes"
            />
          </Group>

          {query.isError && (
            <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load quotes">
              {query.error instanceof Error ? query.error.message : 'Unexpected error'}
            </Alert>
          )}

          {query.isLoading ? (
            <Stack gap="xs">
              <Skeleton height={32} />
              <Skeleton height={32} />
              <Skeleton height={32} />
            </Stack>
          ) : (
            <>
              <Table.ScrollContainer minWidth={640}>
                <Table highlightOnHover verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>#</Table.Th>
                      <Table.Th>Quote</Table.Th>
                      <Table.Th>Game</Table.Th>
                      <Table.Th>Created By</Table.Th>
                      <Table.Th>Created On</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {data && data.items.length > 0 ? (
                      data.items.map((q) => (
                        <Table.Tr key={q.id}>
                          <Table.Td>
                            <Badge variant="light" color="ptbInfo">
                              #{q.number > 0 ? q.number : q.id.slice(0, 6)}
                            </Badge>
                          </Table.Td>
                          <Table.Td>{q.quote}</Table.Td>
                          <Table.Td>
                            {q.game ? (
                              q.game
                            ) : (
                              <Text size="sm" c="dimmed" fs="italic">
                                No game
                              </Text>
                            )}
                          </Table.Td>
                          <Table.Td>{q.createdBy}</Table.Td>
                          <Table.Td>{formatLocalDate(q.createdOn)}</Table.Td>
                        </Table.Tr>
                      ))
                    ) : (
                      <Table.Tr>
                        <Table.Td colSpan={5}>
                          <Text ta="center" c="dimmed" py="md">
                            No quotes found matching your search.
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
