import { Button, Card, Group, Select, Skeleton, Stack, Table, Text } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Trash2 } from 'lucide-react';
import { useState } from 'react';
import { clearGameRecords, fetchGameLeaders, fetchScoredGames } from '../../api/gameRecordsApi';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../components/QueryErrorAlert';

const PERIODS = [
  { value: 'all', label: 'All time' },
  { value: 'month', label: 'This month' },
  { value: 'week', label: 'This week' },
];

export function GameLeadersPanel({ canClear }: { canClear: boolean }) {
  const queryClient = useQueryClient();
  const [gameKey, setGameKey] = useState<string | null>(null);
  const [period, setPeriod] = useState('all');
  const [sort, setSort] = useState('best');
  const [confirmClear, setConfirmClear] = useState(false);

  const gamesQuery = useQuery({
    queryKey: ['scored-games'],
    queryFn: ({ signal }) => fetchScoredGames(signal),
    staleTime: Infinity,
  });
  const game = gamesQuery.data?.find((x) => x.key === gameKey) ?? gamesQuery.data?.[0];
  const shownSort = sort === 'best' && game && !game.hasBest ? 'wins' : sort;

  const leadersQuery = useQuery({
    queryKey: ['game-leaders', game?.key, period, shownSort],
    queryFn: ({ signal }) => fetchGameLeaders(game!.key, period, shownSort, signal),
    enabled: Boolean(game),
  });

  const clearMutation = useMutation({
    mutationFn: clearGameRecords,
    onSuccess: () => {
      setConfirmClear(false);
      notifications.show({ color: 'ptbSuccess', message: 'Records cleared.' });
      void queryClient.invalidateQueries({ queryKey: ['game-leaders'] });
    },
    onError: (err) =>
      notifications.show({ color: 'ptbError', message: err instanceof Error ? err.message : 'Could not clear the records.' }),
  });

  if (gamesQuery.isError) {
    return <QueryErrorAlert title="Could not load games" error={gamesQuery.error} onRetry={() => void gamesQuery.refetch()} />;
  }
  if (!game) return <Skeleton height={240} />;

  const items = leadersQuery.data?.items ?? [];

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="md">
        <Group align="flex-end" justify="space-between" gap="sm">
          <Group align="flex-end" gap="sm">
            <Select
              label="Game"
              allowDeselect={false}
              data={gamesQuery.data!.map((x) => ({ value: x.key, label: x.name }))}
              value={game.key}
              onChange={setGameKey}
            />
            <Select label="Period" w={150} allowDeselect={false} data={PERIODS} value={period} onChange={(v) => v && setPeriod(v)} />
            <Select
              label="Sort by"
              w={150}
              allowDeselect={false}
              data={[
                ...(game.hasBest ? [{ value: 'best', label: 'Best' }] : []),
                { value: 'wins', label: 'Wins' },
                { value: 'plays', label: 'Plays' },
              ]}
              value={shownSort}
              onChange={(v) => v && setSort(v)}
            />
          </Group>
          {canClear && (
            <Button
              variant="outline"
              color="ptbError"
              leftSection={<Trash2 size={14} />}
              disabled={items.length === 0 && period === 'all'}
              onClick={() => setConfirmClear(true)}
            >
              Clear Records
            </Button>
          )}
        </Group>

        {leadersQuery.isError ? (
          <QueryErrorAlert title="Could not load records" error={leadersQuery.error} onRetry={() => void leadersQuery.refetch()} />
        ) : leadersQuery.isLoading ? (
          <Skeleton height={180} />
        ) : items.length === 0 ? (
          <Text size="sm" c="dimmed">Nobody has played {game.name} in this period yet.</Text>
        ) : (
          <Table.ScrollContainer minWidth={420}>
            <Table highlightOnHover verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Rank</Table.Th>
                  <Table.Th>Name</Table.Th>
                  {game.hasBest && <Table.Th ta="right">Best</Table.Th>}
                  <Table.Th ta="right">Wins</Table.Th>
                  <Table.Th ta="right">Plays</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {items.map((x) => (
                  <Table.Tr key={`${x.rank}-${x.name}`}>
                    <Table.Td>#{x.rank}</Table.Td>
                    <Table.Td>{x.name}</Table.Td>
                    {game.hasBest && <Table.Td ta="right" fw={600}>{x.best}</Table.Td>}
                    <Table.Td ta="right">{x.wins.toLocaleString()}</Table.Td>
                    <Table.Td ta="right">{x.plays.toLocaleString()}</Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        )}
      </Stack>

      <ConfirmDialog
        opened={confirmClear}
        title={`Clear ${game.name} records`}
        message={`Delete every saved ${game.name} result? This cannot be undone.`}
        confirmLabel="Clear Records"
        pending={clearMutation.isPending}
        onConfirm={() => clearMutation.mutate(game.key)}
        onClose={() => setConfirmClear(false)}
      />
    </Card>
  );
}
