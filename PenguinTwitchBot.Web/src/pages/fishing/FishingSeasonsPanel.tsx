import { Alert, Badge, Group, Paper, ScrollArea, Select, SimpleGrid, Skeleton, Stack, Table, Text } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { fetchFishingSeason, fetchFishingSeasons } from '../../api/fishingProgressApi';
import { QueryErrorAlert } from '../../components/QueryErrorAlert';
import { formatLocalDate, SEASON_BOARD_TITLES } from './fishingHelpers';

const MEDALS = ['🥇', '🥈', '🥉'];

export function FishingSeasonsPanel() {
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const seasonsQuery = useQuery({ queryKey: ['fishing-seasons'], queryFn: ({ signal }) => fetchFishingSeasons(signal) });
  const seasons = seasonsQuery.data?.seasons ?? [];
  const season = seasons.find((x) => x.id === selectedId) ?? seasons[0];
  const mine = seasonsQuery.data?.mine.find((x) => x.seasonId === season?.id);

  const detailQuery = useQuery({
    queryKey: ['fishing-season', season?.id],
    queryFn: ({ signal }) => fetchFishingSeason(season!.id, signal),
    enabled: Boolean(season),
    staleTime: Infinity,
  });

  if (seasonsQuery.isLoading) return <Skeleton height={240} />;
  if (seasonsQuery.isError) {
    return <QueryErrorAlert title="Could not load seasons" error={seasonsQuery.error} onRetry={() => void seasonsQuery.refetch()} />;
  }
  if (!season) return <Alert color="ptbInfo">No season has ended yet. The other tabs show the current season.</Alert>;

  return (
    <Stack gap="md">
      <Group align="flex-end" justify="space-between" gap="sm">
        <Select
          label="Season"
          maw={360}
          allowDeselect={false}
          data={seasons.map((x) => ({ value: x.id, label: x.name }))}
          value={season.id}
          onChange={setSelectedId}
        />
        <Text size="xs" c="dimmed">
          {formatLocalDate(season.startedAtUtc)} to {formatLocalDate(season.endedAtUtc)} · {season.playerCount.toLocaleString()} players ·{' '}
          {season.totalCatches.toLocaleString()} catches · {season.totalGold.toLocaleString()}g
        </Text>
      </Group>

      {season.champions.length > 0 && (
        <Group gap="xs">
          {season.champions.map((x) => (
            <Badge key={`${x.rank}-${x.name}`} size="lg" variant="light" color="ptbWarning" tt="none">
              {MEDALS[x.rank - 1]} {x.name} ({x.value})
            </Badge>
          ))}
        </Group>
      )}

      {mine && (
        <Paper withBorder className="ptb-surface" p="sm" radius="md">
          <Text size="sm">
            You finished <b>#{mine.goldRank}</b> with {mine.gold.toLocaleString()}g from {mine.catches.toLocaleString()} catches of{' '}
            {mine.species.toLocaleString()} fish types. Heaviest: {mine.heaviestFishName || 'none'} ({mine.heaviestWeight.toLocaleString(undefined, { maximumFractionDigits: 2 })} kg).
          </Text>
        </Paper>
      )}

      {detailQuery.isError ? (
        <QueryErrorAlert title="Could not load the season" error={detailQuery.error} onRetry={() => void detailQuery.refetch()} />
      ) : !detailQuery.data ? (
        <Skeleton height={200} />
      ) : (
        <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md">
          {detailQuery.data.boards.filter((x) => x.standings.length > 0).map((board) => (
            <Paper key={board.board} withBorder className="ptb-surface" p="sm" radius="md">
              <Text fw={600} size="sm" mb="xs">{SEASON_BOARD_TITLES[board.board] ?? board.board}</Text>
              <ScrollArea.Autosize mah={360}>
              <Table verticalSpacing={4} className="ptb-table">
                <Table.Tbody>
                  {board.standings.map((x) => (
                    <Table.Tr key={`${x.rank}-${x.name}`}>
                      <Table.Td w={48}>#{x.rank}</Table.Td>
                      <Table.Td>
                        {x.name}
                        {x.fishName && <Text size="xs" c="dimmed">{x.fishName}{x.stars ? ` ${'★'.repeat(x.stars)}` : ''}</Text>}
                      </Table.Td>
                      <Table.Td ta="right" fw={600}>{x.value}</Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
              </ScrollArea.Autosize>
            </Paper>
          ))}
        </SimpleGrid>
      )}
    </Stack>
  );
}
