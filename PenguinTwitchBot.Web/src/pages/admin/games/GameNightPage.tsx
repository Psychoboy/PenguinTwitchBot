import { Accordion, ActionIcon, Badge, Button, Container, Group, MultiSelect, Paper, Skeleton, Stack, Table, Text, TextInput, Title } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Flag, Play, Trash2, Trophy } from 'lucide-react';
import { useState } from 'react';
import {
  deleteGameNight,
  endGameNight,
  fetchGameNights,
  fetchScoredGames,
  startGameNight,
  type GameNightDto,
} from '../../../api/gameRecordsApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { PageHeader } from '../../../components/PageHeader';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { useAppBootstrap } from '../../../hooks/useAppBootstrap';
import { parsePlacePoints } from './gameNightHelpers';

export function GameNightPage() {
  return (
    <AdminAccessGuard>
      <Container fluid py="sm">
        <GameNightContent />
      </Container>
    </AdminAccessGuard>
  );
}

function Standings({ night }: { night: GameNightDto }) {
  if (night.standings.length === 0) return <Text size="sm" c="dimmed">No rounds finished yet.</Text>;
  return (
    <Table.ScrollContainer minWidth={420}>
      <Table verticalSpacing="xs" className="ptb-table">
        <Table.Thead>
          <Table.Tr>
            <Table.Th>Place</Table.Th>
            <Table.Th>Name</Table.Th>
            <Table.Th ta="right">Points</Table.Th>
            <Table.Th ta="right">Rounds won</Table.Th>
            <Table.Th ta="right">Rounds played</Table.Th>
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {night.standings.map((x) => (
            <Table.Tr key={`${x.place}-${x.name}`}>
              <Table.Td>#{x.place}</Table.Td>
              <Table.Td>{x.name}</Table.Td>
              <Table.Td ta="right" fw={600}>{x.points}</Table.Td>
              <Table.Td ta="right">{x.roundWins}</Table.Td>
              <Table.Td ta="right">{x.rounds}</Table.Td>
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
    </Table.ScrollContainer>
  );
}

function GameNightContent() {
  const queryClient = useQueryClient();
  const { isStreamer } = useAppBootstrap();
  const [name, setName] = useState('');
  const [games, setGames] = useState<string[]>([]);
  const [pointsText, setPointsText] = useState<string | null>(null);
  const [confirmEnd, setConfirmEnd] = useState(false);
  const [deleting, setDeleting] = useState<GameNightDto | null>(null);

  const query = useQuery({
    queryKey: ['game-nights'],
    queryFn: ({ signal }) => fetchGameNights(signal),
    refetchInterval: (q) => (q.state.data?.current ? 10_000 : false),
  });
  const gamesQuery = useQuery({ queryKey: ['scored-games'], queryFn: ({ signal }) => fetchScoredGames(signal), staleTime: Infinity });

  const onError = (err: unknown) =>
    notifications.show({ color: 'ptbError', message: err instanceof Error ? err.message : 'Could not change the game night.' });
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['game-nights'] });

  const startMutation = useMutation({ mutationFn: startGameNight, onSuccess: () => void refresh(), onError });
  const endMutation = useMutation({
    mutationFn: endGameNight,
    onSuccess: () => {
      setConfirmEnd(false);
      void refresh();
    },
    onError,
  });
  const deleteMutation = useMutation({
    mutationFn: deleteGameNight,
    onSuccess: () => {
      setDeleting(null);
      void refresh();
    },
    onError,
  });

  if (query.isLoading) return <Skeleton height={320} />;
  if (!query.data) {
    return <QueryErrorAlert title="Could not load game nights" error={query.error} onRetry={() => void query.refetch()} />;
  }

  const { current, history, defaultPlacePoints } = query.data;
  const shownPoints = pointsText ?? defaultPlacePoints.join(', ');
  const placePoints = parsePlacePoints(shownPoints);

  return (
    <Stack gap="md">
      <PageHeader
        icon={Trophy}
        title="Game Night"
        description="Add up results across several overlay game rounds and crown a winner."
        helpTopic="game-records"
      />

      {current ? (
        <Paper withBorder p="md" radius="sm" className="ptb-surface">
          <Stack gap="sm">
            <Group justify="space-between">
              <div>
                <Group gap="xs">
                  <Title order={4}>{current.name}</Title>
                  <Badge color="ptbSuccess">Live</Badge>
                  <Badge variant="light">{current.rounds} {current.rounds === 1 ? 'round' : 'rounds'}</Badge>
                </Group>
                <Text size="xs" c="dimmed">{current.games.join(', ')}</Text>
              </div>
              <Button color="ptbError" leftSection={<Flag size={14} />} onClick={() => setConfirmEnd(true)}>
                End Game Night
              </Button>
            </Group>
            <Standings night={current} />
          </Stack>
        </Paper>
      ) : (
        <Paper withBorder p="md" radius="sm" className="ptb-surface">
          <Stack gap="sm">
            <Text fw={600}>Start a game night</Text>
            <TextInput label="Name" placeholder="Game Night" maxLength={100} value={name} onChange={(e) => setName(e.currentTarget.value)} />
            <MultiSelect
              label="Games that count"
              description="Leave empty to count every game played in rounds."
              data={(gamesQuery.data ?? []).filter((x) => x.inGameNights).map((x) => ({ value: x.key, label: x.name }))}
              value={games}
              onChange={setGames}
              clearable
            />
            <TextInput
              label="Points for each place"
              description="First place first, separated by commas. The last number also goes to everyone else who played."
              value={shownPoints}
              onChange={(e) => setPointsText(e.currentTarget.value)}
              error={placePoints ? undefined : 'Use up to 20 whole numbers from 0 to 1000, such as 10, 7, 5.'}
            />
            <Group>
              <Button
                leftSection={<Play size={14} />}
                disabled={!placePoints}
                loading={startMutation.isPending}
                onClick={() => startMutation.mutate({ name: name.trim() || null, games, placePoints })}
              >
                Start Game Night
              </Button>
            </Group>
          </Stack>
        </Paper>
      )}

      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Text fw={600} mb="sm">Past game nights</Text>
        {history.length === 0 ? (
          <Text size="sm" c="dimmed">Finished game nights are listed here.</Text>
        ) : (
          <Accordion variant="separated">
            {history.map((night) => (
              <Accordion.Item key={night.id} value={night.id}>
                <Accordion.Control>
                  <Group gap="xs">
                    <Text size="sm" fw={600}>{night.name}</Text>
                    <Text size="xs" c="dimmed">{new Date(night.startedAtUtc).toLocaleDateString()}</Text>
                    {night.standings[0] && <Badge variant="light" color="ptbWarning">Winner: {night.standings[0].name}</Badge>}
                  </Group>
                </Accordion.Control>
                <Accordion.Panel>
                  <Standings night={night} />
                  {isStreamer && (
                    <Group justify="flex-end" mt="xs">
                      <ActionIcon variant="subtle" color="ptbError" aria-label={`Delete ${night.name}`} onClick={() => setDeleting(night)}>
                        <Trash2 size={16} />
                      </ActionIcon>
                    </Group>
                  )}
                </Accordion.Panel>
              </Accordion.Item>
            ))}
          </Accordion>
        )}
      </Paper>

      <ConfirmDialog
        opened={confirmEnd}
        title="End game night"
        message="Save the final standings and announce the winners? Rounds still being played will not count."
        confirmLabel="End Game Night"
        confirmColor="ptbPrimary"
        pending={endMutation.isPending}
        onConfirm={() => endMutation.mutate()}
        onClose={() => setConfirmEnd(false)}
      />
      <ConfirmDialog
        opened={deleting !== null}
        title="Delete game night"
        message={`Delete the saved standings of ${deleting?.name}? This cannot be undone.`}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => deleting && deleteMutation.mutate(deleting.id)}
        onClose={() => setDeleting(null)}
      />
    </Stack>
  );
}
