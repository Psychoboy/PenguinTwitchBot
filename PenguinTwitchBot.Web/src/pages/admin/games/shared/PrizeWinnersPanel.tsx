import { Button, Group, Paper, Skeleton, Stack, Table, Text, TextInput } from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Search, Trash2 } from 'lucide-react';
import { useState } from 'react';
import { clearPrizeWinners, fetchPrizeWinners, type PrizeGame } from '../../../../api/gameRecordsApi';
import { ConfirmDialog } from '../../../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../../../components/QueryErrorAlert';
import { RelativeTime } from '../../../../components/RelativeTime';
import { TablePaginationFooter } from '../../../../components/TablePaginationFooter';
import { useAppBootstrap } from '../../../../hooks/useAppBootstrap';

export function PrizeWinnersPanel({ game, sourceLabel }: { game: PrizeGame; sourceLabel: string }) {
  const queryClient = useQueryClient();
  const { isStreamer } = useAppBootstrap();
  const [search, setSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(search, 350);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [confirmClear, setConfirmClear] = useState(false);

  const query = useQuery({
    queryKey: ['prize-winners', game, debouncedSearch, page, pageSize],
    queryFn: ({ signal }) => fetchPrizeWinners(game, debouncedSearch, page, pageSize, signal),
    placeholderData: keepPreviousData,
  });

  const clearMutation = useMutation({
    mutationFn: () => clearPrizeWinners(game),
    onSuccess: () => {
      setConfirmClear(false);
      setPage(1);
      notifications.show({ color: 'ptbSuccess', message: 'History cleared.' });
      void queryClient.invalidateQueries({ queryKey: ['prize-winners', game] });
    },
    onError: (err) =>
      notifications.show({ color: 'ptbError', message: err instanceof Error ? err.message : 'Could not clear the history.' }),
  });

  const items = query.data?.items ?? [];

  return (
    <Paper withBorder p="md" radius="sm" className="ptb-surface">
      <Stack gap="sm">
        <Group justify="space-between" align="center">
          <TextInput
            size="xs"
            w={240}
            aria-label="Search winners"
            placeholder="Search winners or prizes"
            leftSection={<Search size={14} />}
            value={search}
            onChange={(e) => {
              setSearch(e.currentTarget.value);
              setPage(1);
            }}
          />
          {isStreamer && (
            <Button
              size="xs"
              variant="outline"
              color="ptbError"
              leftSection={<Trash2 size={13} />}
              disabled={!query.data?.total}
              onClick={() => setConfirmClear(true)}
            >
              Clear History
            </Button>
          )}
        </Group>

        {query.isError ? (
          <QueryErrorAlert title="Could not load the history" error={query.error} onRetry={() => void query.refetch()} />
        ) : query.isLoading ? (
          <Skeleton height={160} />
        ) : items.length === 0 ? (
          <Text size="sm" c="dimmed">{debouncedSearch ? 'Nothing matches your search.' : 'No results saved yet.'}</Text>
        ) : (
          <Table.ScrollContainer minWidth={520}>
            <Table highlightOnHover verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Result</Table.Th>
                  <Table.Th>{sourceLabel}</Table.Th>
                  <Table.Th>Value</Table.Th>
                  <Table.Th>When</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {items.map((x) => (
                  <Table.Tr key={x.id}>
                    <Table.Td fw={600}>{x.label}</Table.Td>
                    <Table.Td>{x.sourceName}</Table.Td>
                    <Table.Td>{x.isViewer ? 'Viewer' : x.value || '-'}</Table.Td>
                    <Table.Td><RelativeTime value={x.wonAtUtc} /></Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        )}
        <TablePaginationFooter
          compact
          page={page}
          pageSize={pageSize}
          totalCount={query.data?.total ?? 0}
          onPageChange={setPage}
          onPageSizeChange={(size) => {
            setPageSize(size);
            setPage(1);
          }}
        />
      </Stack>

      <ConfirmDialog
        opened={confirmClear}
        title="Clear winner history"
        message="Delete every saved result on this page? This cannot be undone."
        confirmLabel="Clear History"
        pending={clearMutation.isPending}
        onConfirm={() => clearMutation.mutate()}
        onClose={() => setConfirmClear(false)}
      />
    </Paper>
  );
}
