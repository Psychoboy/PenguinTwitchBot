import {
  Alert,
  Badge,
  Box,
  Button,
  Card,
  Container,
  Divider,
  Group,
  Image,
  Paper,
  Progress,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Tabs,
  Text,
  Title,
} from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import {
  AlertCircle,
  AlertTriangle,
  ArrowDown,
  ArrowUp,
  BarChart3,
  BookOpen,
  Coins,
  Diamond,
  History,
  Lock,
  LogIn,
  RefreshCw,
  Star,
  Trophy,
} from 'lucide-react';
import { useMemo, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { fetchFishingFishTopCatches, fetchFishingLeaderboard } from '../../api/fishingApi';
import { useAppBootstrap } from '../../hooks/useAppBootstrap';
import { FishingGoalsCard } from './FishingGoalsCard';
import { FishingNavBar } from './FishingNavBar';
import { FishingSeasonsPanel } from './FishingSeasonsPanel';
import { formatLocalDateTime, getRarityColor } from './fishingHelpers';
import { QueryErrorAlert } from '../../components/QueryErrorAlert';

type DexSortField = 'rarity' | 'caught' | 'stars' | 'weight';

function StarsDisplay({ count }: { count: number }) {
  return (
    <Group gap={2} wrap="nowrap">
      {Array.from({ length: Math.max(0, count) }).map((_, i) => (
        <Star key={i} size={14} fill="var(--ptb-warning)" color="var(--ptb-warning)" />
      ))}
    </Group>
  );
}

function LeaderboardRank({ rank }: { rank: number }) {
  if (rank === 1) {
    return (
      <Group gap={4} wrap="nowrap">
        <Trophy size={15} color="var(--ptb-warning)" />
        <Text fw={700} size="sm">#{rank}</Text>
      </Group>
    );
  }
  if (rank === 2) {
    return (
      <Group gap={4} wrap="nowrap">
        <Trophy size={15} color="#c0c0c0" />
        <Text fw={700} size="sm">#{rank}</Text>
      </Group>
    );
  }
  if (rank === 3) {
    return (
      <Group gap={4} wrap="nowrap">
        <Trophy size={15} color="#cd7f32" />
        <Text fw={700} size="sm">#{rank}</Text>
      </Group>
    );
  }
  return <Text fw={700} size="sm">#{rank}</Text>;
}

export function FishingLeaderboardPage() {
  const { isAuthenticated } = useAppBootstrap();
  const [searchParams, setSearchParams] = useSearchParams();
  const [personalRecent, setPersonalRecent] = useState(false);
  const [selectedFishTypeId, setSelectedFishTypeId] = useState<string | null>(null);
  const [dexSortField, setDexSortField] = useState<DexSortField>('rarity');
  const [dexSortDesc, setDexSortDesc] = useState(false);

  const validTabs = isAuthenticated
    ? ['valuable', 'fish', 'gold', 'shame', 'recent', 'seasons', 'dex']
    : ['valuable', 'fish', 'gold', 'shame', 'recent', 'seasons'];
  const requestedTab = (searchParams.get('tab') ?? 'valuable').toLowerCase();
  const activeTab = validTabs.includes(requestedTab) ? requestedTab : 'valuable';

  const leaderboardQuery = useQuery({
    queryKey: ['fishing-leaderboard', personalRecent],
    queryFn: ({ signal }) => fetchFishingLeaderboard(personalRecent, undefined, signal),
  });

  const data = leaderboardQuery.data;
  const effectiveFishId = selectedFishTypeId ?? data?.selectedFishTypeId ?? null;

  const fishTopQuery = useQuery({
    queryKey: ['fishing-fish-top', effectiveFishId],
    queryFn: ({ signal }) => fetchFishingFishTopCatches(effectiveFishId!, signal),
    enabled: Boolean(effectiveFishId && effectiveFishId !== data?.selectedFishTypeId),
  });

  const selectedFish = useMemo(
    () => data?.fishTypesWithCatches.find((f) => f.id === effectiveFishId) ?? null,
    [data?.fishTypesWithCatches, effectiveFishId]
  );

  const displayedFishCatches =
    effectiveFishId && effectiveFishId !== data?.selectedFishTypeId
      ? (fishTopQuery.data?.catches ?? [])
      : (data?.selectedFishTopCatches ?? []);

  const sortedDexEntries = useMemo(() => {
    const entries = [...(data?.dex?.entries ?? [])];
    const dir = dexSortDesc ? -1 : 1;
    entries.sort((a, b) => {
      let cmp = 0;
      switch (dexSortField) {
        case 'rarity':
          cmp = a.fish.rarityValue - b.fish.rarityValue;
          break;
        case 'caught':
          cmp = Number(a.hasCaught) - Number(b.hasCaught);
          break;
        case 'stars':
          cmp = (a.userBest?.stars ?? 0) - (b.userBest?.stars ?? 0);
          break;
        case 'weight':
          cmp = (a.userBest?.weight ?? 0) - (b.userBest?.weight ?? 0);
          break;
      }
      if (cmp !== 0) return cmp * dir;
      return a.fish.name.localeCompare(b.fish.name);
    });
    return entries;
  }, [data?.dex?.entries, dexSortField, dexSortDesc]);

  const handleTabChange = (nextTab: string | null) => {
    if (!nextTab) return;
    const next = new URLSearchParams(searchParams);
    next.set('tab', nextTab);
    setSearchParams(next, { replace: true });
  };

  const handleRefreshAll = () => {
    void leaderboardQuery.refetch();
    if (effectiveFishId && effectiveFishId !== data?.selectedFishTypeId) {
      void fishTopQuery.refetch();
    }
  };

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <FishingNavBar
          activeTab="leaderboard"
          onDataChanged={handleRefreshAll}
        />

        <Group justify="center" gap="xs">
          <BarChart3 size={28} color="var(--ptb-primary)" />
          <Title order={2}>Fishing Leaderboard</Title>
        </Group>

        <FishingGoalsCard />

        {data?.myDexSummary && (
          <Paper withBorder className="ptb-surface" p="sm" radius="md">
            <SimpleGrid cols={{ base: 1, sm: 4 }} spacing="sm">
              <Stack gap={4}>
                <Group justify="space-between">
                  <Text size="xs" fw={600}>Your Fish Dex</Text>
                  <Text size="xs" fw={600} style={{ color: 'var(--ptb-primary)' }}>
                    {data.myDexSummary.caughtSpeciesCount} / {data.myDexSummary.totalSpeciesCount} (
                    {data.myDexSummary.completionPercent.toFixed(1)}%)
                  </Text>
                </Group>
                <Progress value={data.myDexSummary.completionPercent} color="ptbSuccess" radius="xl" />
                <PeopleDexLines groups={data.myDexSummary.peopleGroups} />
              </Stack>
              <div>
                <Text size="xs" c="dimmed">Total Catches</Text>
                <Text fw={700}>{data.myDexSummary.totalCatches.toLocaleString()}</Text>
              </div>
              <div>
                <Text size="xs" c="dimmed">Fishing Gold</Text>
                <Text fw={700} style={{ color: 'var(--ptb-warning)' }}>
                  {data.myDexSummary.totalGold.toLocaleString()}g
                </Text>
              </div>
              <div>
                <Text size="xs" c="dimmed">Best Catch</Text>
                <Text size="sm" fw={600}>
                  {data.myDexSummary.bestCatchFishName
                    ? `${data.myDexSummary.bestCatchStars}★ ${data.myDexSummary.bestCatchFishName} (${data.myDexSummary.bestCatchGold.toLocaleString()}g)`
                    : 'None yet'}
                </Text>
              </div>
            </SimpleGrid>
          </Paper>
        )}

        {leaderboardQuery.isLoading ? (
          <Stack gap="sm">
            <Skeleton height={44} />
            <Skeleton height={280} />
          </Stack>
        ) : leaderboardQuery.isError && !leaderboardQuery.data ? (
          <QueryErrorAlert title="Could not load fishing leaderboard" error={leaderboardQuery.error} onRetry={() => void leaderboardQuery.refetch()} />
        ) : !data?.featureEnabled ? (
          <Alert color="ptbWarning">Fishing is currently disabled by the streamer.</Alert>
        ) : (
          <>
            <Card withBorder className="ptb-surface" padding="md">
              <Tabs value={activeTab} onChange={handleTabChange}>
                <Group justify="space-between" align="center" mb="sm" wrap="wrap" gap="xs">
                  <Tabs.List>
                    <Tabs.Tab value="valuable" leftSection={<Diamond size={14} />}>
                      Valuable Catches
                    </Tabs.Tab>
                    <Tabs.Tab value="fish" leftSection={<BarChart3 size={14} />}>
                      Fish Leaderboard
                    </Tabs.Tab>
                    <Tabs.Tab value="gold" leftSection={<Coins size={14} />}>
                      Gold Earned
                    </Tabs.Tab>
                    <Tabs.Tab value="shame" leftSection={<AlertTriangle size={14} />}>
                      Wall of Shame
                    </Tabs.Tab>
                    <Tabs.Tab value="recent" leftSection={<History size={14} />}>
                      Recent Catches
                    </Tabs.Tab>
                    <Tabs.Tab value="seasons" leftSection={<Trophy size={14} />}>
                      Past Seasons
                    </Tabs.Tab>
                    {isAuthenticated && (
                      <Tabs.Tab value="dex" leftSection={<BookOpen size={14} />}>
                        Dex
                      </Tabs.Tab>
                    )}
                  </Tabs.List>

                  <Button
                    size="xs"
                    variant="light"
                    leftSection={<RefreshCw size={14} />}
                    loading={leaderboardQuery.isFetching || fishTopQuery.isFetching}
                    onClick={handleRefreshAll}
                  >
                    Refresh
                  </Button>
                </Group>

                <Tabs.Panel value="seasons">
                  {activeTab === 'seasons' && <FishingSeasonsPanel />}
                </Tabs.Panel>

                <Tabs.Panel value="valuable">
                  {data.valuableCatches.length === 0 ? (
                    <Alert color="ptbInfo">No catches found yet. Start fishing!</Alert>
                  ) : (
                    <>
                      <Stack gap="xs" hiddenFrom="md">
                        {data.valuableCatches.map((row, idx) => (
                          <Paper key={`${row.userId}-${row.fishTypeId}-${row.caughtAtUtc}-${idx}`} withBorder className="ptb-surface" p="sm" radius="md">
                            <Stack gap={6}>
                              <Group justify="space-between" align="center" wrap="nowrap">
                                <Group gap="xs" wrap="nowrap">
                                  <LeaderboardRank rank={idx + 1} />
                                  <Text fw={600} size="sm" truncate>{row.username}</Text>
                                </Group>
                                <Text fw={700} size="sm" style={{ color: 'var(--ptb-warning)', flexShrink: 0 }}>
                                  {row.goldEarned.toLocaleString()}g
                                </Text>
                              </Group>
                              <Group gap="sm" align="center" wrap="nowrap">
                                {row.thumbnailUrl && (
                                  <Image src={row.thumbnailUrl} alt={row.fishName} w={44} h={44} fit="contain" radius="sm" style={{ flexShrink: 0 }} />
                                )}
                                <Stack gap={4} style={{ minWidth: 0 }}>
                                  <Group gap={6} wrap="wrap">
                                    <Text fw={600} size="sm">{row.fishName}</Text>
                                    <Badge size="xs" color={getRarityColor(row.fishRarity)} variant="light">
                                      {row.fishRarity}
                                    </Badge>
                                  </Group>
                                  <Group gap="sm" wrap="wrap">
                                    <StarsDisplay count={row.stars} />
                                    <Text size="xs">{row.weight} kg</Text>
                                    <Text size="xs" c="dimmed">{formatLocalDateTime(row.caughtAtUtc)}</Text>
                                  </Group>
                                </Stack>
                              </Group>
                            </Stack>
                          </Paper>
                        ))}
                      </Stack>

                      <Box visibleFrom="md">
                        <Table.ScrollContainer minWidth={720}>
                          <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                        <Table.Thead>
                          <Table.Tr>
                            <Table.Th>Rank</Table.Th>
                            <Table.Th>Player</Table.Th>
                            <Table.Th>Image</Table.Th>
                            <Table.Th>Fish</Table.Th>
                            <Table.Th>Rarity</Table.Th>
                            <Table.Th>Stars</Table.Th>
                            <Table.Th>Weight</Table.Th>
                            <Table.Th>Gold Earned</Table.Th>
                            <Table.Th>Caught At</Table.Th>
                          </Table.Tr>
                        </Table.Thead>
                        <Table.Tbody>
                          {data.valuableCatches.map((row, idx) => (
                            <Table.Tr key={`${row.userId}-${row.fishTypeId}-${row.caughtAtUtc}-${idx}`}>
                              <Table.Td><LeaderboardRank rank={idx + 1} /></Table.Td>
                              <Table.Td><Text fw={600} size="sm">{row.username}</Text></Table.Td>
                              <Table.Td>
                                {row.thumbnailUrl ? (
                                  <Image src={row.thumbnailUrl} alt={row.fishName} w={42} h={42} fit="contain" radius="sm" />
                                ) : (
                                  '-'
                                )}
                              </Table.Td>
                              <Table.Td>{row.fishName}</Table.Td>
                              <Table.Td>
                                <Badge size="sm" color={getRarityColor(row.fishRarity)} variant="light">
                                  {row.fishRarity}
                                </Badge>
                              </Table.Td>
                              <Table.Td><StarsDisplay count={row.stars} /></Table.Td>
                              <Table.Td>{row.weight} kg</Table.Td>
                              <Table.Td><Text fw={600} size="sm">{row.goldEarned.toLocaleString()}</Text></Table.Td>
                              <Table.Td><Text size="xs" c="dimmed">{formatLocalDateTime(row.caughtAtUtc)}</Text></Table.Td>
                            </Table.Tr>
                          ))}
                        </Table.Tbody>
                      </Table>
                    </Table.ScrollContainer>
                      </Box>
                    </>
                  )}
                </Tabs.Panel>

                <Tabs.Panel value="fish">
                  {data.fishTypesWithCatches.length === 0 ? (
                    <Alert color="ptbInfo">No fish have been caught yet. Be the first to catch one!</Alert>
                  ) : (
                    <Stack gap="md">
                      <Select
                        label="Select Fish Type"
                        maw={460}
                        value={effectiveFishId}
                        onChange={(val) => setSelectedFishTypeId(val)}
                        data={data.fishTypesWithCatches.map((f) => ({
                          value: f.id,
                          label: `[${f.rarity}] ${f.name}`,
                        }))}
                        searchable
                      />

                      {selectedFish && (
                        <Paper withBorder className="ptb-surface" p="md" radius="md">
                          <Stack align="center" gap="xs">
                            {selectedFish.mediumImageUrl && (
                              <Image
                                src={selectedFish.mediumImageUrl}
                                alt={selectedFish.name}
                                w={140}
                                h={140}
                                fit="contain"
                                radius="md"
                              />
                            )}
                            <Title order={3}>{selectedFish.name}</Title>
                            <Badge color={getRarityColor(selectedFish.rarity)} size="lg" variant="light">
                              {selectedFish.rarity}
                            </Badge>
                          </Stack>
                        </Paper>
                      )}

                      {fishTopQuery.isLoading ? (
                        <Skeleton height={180} />
                      ) : fishTopQuery.isError && !fishTopQuery.data ? (
                        <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load fish leaderboard">
                          <Group justify="space-between" align="center" gap="sm" wrap="wrap">
                            <Text size="sm">
                              {fishTopQuery.error instanceof Error ? fishTopQuery.error.message : 'Unexpected error'}
                            </Text>
                            <Button
                              size="xs"
                              variant="light"
                              color="ptbError"
                              onClick={() => void fishTopQuery.refetch()}
                            >
                              Retry
                            </Button>
                          </Group>
                        </Alert>
                      ) : (
                        <>
                          <Stack gap="xs" hiddenFrom="md">
                            {displayedFishCatches.map((row, idx) => (
                              <Paper key={`${row.userId}-${row.caughtAtUtc}-${idx}`} withBorder className="ptb-surface" p="sm" radius="md">
                                <Stack gap={4}>
                                  <Group justify="space-between" align="center" wrap="nowrap">
                                    <Group gap="xs" wrap="nowrap">
                                      <LeaderboardRank rank={idx + 1} />
                                      <Text fw={600} size="sm" truncate>{row.username}</Text>
                                    </Group>
                                    <Text fw={700} size="sm" style={{ color: 'var(--ptb-warning)', flexShrink: 0 }}>
                                      {row.goldEarned.toLocaleString()}g
                                    </Text>
                                  </Group>
                                  <Group gap="sm" wrap="wrap">
                                    <StarsDisplay count={row.stars} />
                                    <Text size="xs">{row.weight} kg</Text>
                                    <Text size="xs" c="dimmed">{formatLocalDateTime(row.caughtAtUtc)}</Text>
                                  </Group>
                                </Stack>
                              </Paper>
                            ))}
                          </Stack>

                          <Box visibleFrom="md">
                            <Table.ScrollContainer minWidth={560}>
                              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                            <Table.Thead>
                              <Table.Tr>
                                <Table.Th>Rank</Table.Th>
                                <Table.Th>Player</Table.Th>
                                <Table.Th>Stars</Table.Th>
                                <Table.Th>Weight</Table.Th>
                                <Table.Th>Gold Earned</Table.Th>
                                <Table.Th>Caught At</Table.Th>
                              </Table.Tr>
                            </Table.Thead>
                            <Table.Tbody>
                              {displayedFishCatches.map((row, idx) => (
                                <Table.Tr key={`${row.userId}-${row.caughtAtUtc}-${idx}`}>
                                  <Table.Td><LeaderboardRank rank={idx + 1} /></Table.Td>
                                  <Table.Td><Text fw={600} size="sm">{row.username}</Text></Table.Td>
                                  <Table.Td><StarsDisplay count={row.stars} /></Table.Td>
                                  <Table.Td>{row.weight} kg</Table.Td>
                                  <Table.Td>{row.goldEarned.toLocaleString()}</Table.Td>
                                  <Table.Td><Text size="xs" c="dimmed">{formatLocalDateTime(row.caughtAtUtc)}</Text></Table.Td>
                                </Table.Tr>
                              ))}
                            </Table.Tbody>
                          </Table>
                        </Table.ScrollContainer>
                          </Box>
                        </>
                      )}
                    </Stack>
                  )}
                </Tabs.Panel>

                <Tabs.Panel value="gold">
                  {data.goldLeaderboard.length === 0 ? (
                    <Alert color="ptbInfo">No players have earned gold yet. Be the first to fish!</Alert>
                  ) : (
                    <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                        <Table.Thead>
                          <Table.Tr>
                            <Table.Th>Rank</Table.Th>
                            <Table.Th>Player</Table.Th>
                            <Table.Th ta="right">Total Gold</Table.Th>
                          </Table.Tr>
                        </Table.Thead>
                        <Table.Tbody>
                          {data.goldLeaderboard.map((pos) => (
                            <Table.Tr key={`${pos.rank}-${pos.name}`}>
                              <Table.Td><LeaderboardRank rank={pos.rank} /></Table.Td>
                              <Table.Td><Text fw={600} size="sm">{pos.name}</Text></Table.Td>
                              <Table.Td ta="right">
                                <Text fw={600} size="sm" style={{ color: 'var(--ptb-warning)' }}>
                                  {pos.amount.toLocaleString()}
                                </Text>
                              </Table.Td>
                            </Table.Tr>
                          ))}
                        </Table.Tbody>
                      </Table>
                  )}
                </Tabs.Panel>

                <Tabs.Panel value="shame">
                  {data.snapLossLeaderboard.length === 0 ? (
                    <Alert color="ptbInfo">No snap losses recorded yet.</Alert>
                  ) : (
                    <>
                      <Stack gap="xs" hiddenFrom="md">
                        {data.snapLossLeaderboard.map((pos) => (
                          <Paper key={`${pos.rank}-${pos.name}`} withBorder className="ptb-surface" p="sm" radius="md">
                            <Group justify="space-between" align="center" wrap="nowrap" mb={4}>
                              <Group gap="xs" wrap="nowrap">
                                <LeaderboardRank rank={pos.rank} />
                                <Text fw={600} size="sm" truncate>{pos.name}</Text>
                              </Group>
                              <Text fw={700} size="sm" style={{ color: 'var(--ptb-error)', flexShrink: 0 }}>
                                -{pos.totalGoldLost.toLocaleString()}g
                              </Text>
                            </Group>
                            <Group gap="md" wrap="wrap">
                              <Text size="xs" c="dimmed">Items Lost: <strong>{pos.totalItemsLost.toLocaleString()}</strong></Text>
                              <Text size="xs" c="dimmed">Snaps: <strong>{pos.snapCount.toLocaleString()}</strong></Text>
                            </Group>
                          </Paper>
                        ))}
                      </Stack>

                      <Box visibleFrom="md">
                        <Table.ScrollContainer minWidth={520}>
                          <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                        <Table.Thead>
                          <Table.Tr>
                            <Table.Th>Rank</Table.Th>
                            <Table.Th>Player</Table.Th>
                            <Table.Th ta="right">Total Gold Lost</Table.Th>
                            <Table.Th ta="right">Items Lost</Table.Th>
                            <Table.Th ta="right">Snaps</Table.Th>
                          </Table.Tr>
                        </Table.Thead>
                        <Table.Tbody>
                          {data.snapLossLeaderboard.map((pos) => (
                            <Table.Tr key={`${pos.rank}-${pos.name}`}>
                              <Table.Td><LeaderboardRank rank={pos.rank} /></Table.Td>
                              <Table.Td><Text fw={600} size="sm">{pos.name}</Text></Table.Td>
                              <Table.Td ta="right" style={{ color: 'var(--ptb-error)' }}>
                                {pos.totalGoldLost.toLocaleString()}
                              </Table.Td>
                              <Table.Td ta="right">{pos.totalItemsLost.toLocaleString()}</Table.Td>
                              <Table.Td ta="right">{pos.snapCount.toLocaleString()}</Table.Td>
                            </Table.Tr>
                          ))}
                        </Table.Tbody>
                      </Table>
                    </Table.ScrollContainer>
                      </Box>
                    </>
                  )}
                </Tabs.Panel>

                <Tabs.Panel value="recent">
                  <Stack gap="sm">
                    {isAuthenticated && (
                      <Switch
                        checked={personalRecent}
                        onChange={(e) => setPersonalRecent(e.currentTarget.checked)}
                        label={personalRecent ? 'My Recent Catches' : 'Global Recent Catches'}
                      />
                    )}
                    {data.recentCatches.length === 0 ? (
                      <Alert color="ptbInfo">
                        {personalRecent
                          ? "You haven't caught any fish yet. Go fishing!"
                          : 'No catches found yet. Start fishing!'}
                      </Alert>
                    ) : (
                      <>
                        <Stack gap="xs" hiddenFrom="md">
                          {data.recentCatches.map((row, idx) => (
                            <Paper key={`${row.userId}-${row.fishTypeId}-${row.caughtAtUtc}-${idx}`} withBorder className="ptb-surface" p="sm" radius="md">
                              <Stack gap={6}>
                                <Group justify="space-between" align="center" wrap="nowrap">
                                  <Text fw={600} size="sm" truncate>{row.username}</Text>
                                  <Text fw={700} size="sm" style={{ color: 'var(--ptb-warning)', flexShrink: 0 }}>
                                    {row.goldEarned.toLocaleString()}g
                                  </Text>
                                </Group>
                                <Group gap="sm" align="center" wrap="nowrap">
                                  {row.thumbnailUrl && (
                                    <Image src={row.thumbnailUrl} alt={row.fishName} w={44} h={44} fit="contain" radius="sm" style={{ flexShrink: 0 }} />
                                  )}
                                  <Stack gap={4} style={{ minWidth: 0 }}>
                                    <Group gap={6} wrap="wrap">
                                      <Text fw={600} size="sm">{row.fishName}</Text>
                                      <Badge size="xs" color={getRarityColor(row.fishRarity)} variant="light">
                                        {row.fishRarity}
                                      </Badge>
                                    </Group>
                                    <Group gap="sm" wrap="wrap">
                                      <StarsDisplay count={row.stars} />
                                      <Text size="xs">{row.weight} kg</Text>
                                      <Text size="xs" c="dimmed">{formatLocalDateTime(row.caughtAtUtc)}</Text>
                                    </Group>
                                  </Stack>
                                </Group>
                              </Stack>
                            </Paper>
                          ))}
                        </Stack>

                        <Box visibleFrom="md">
                          <Table.ScrollContainer minWidth={680}>
                            <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                          <Table.Thead>
                            <Table.Tr>
                              <Table.Th>Player</Table.Th>
                              <Table.Th>Image</Table.Th>
                              <Table.Th>Fish</Table.Th>
                              <Table.Th>Rarity</Table.Th>
                              <Table.Th>Stars</Table.Th>
                              <Table.Th>Weight</Table.Th>
                              <Table.Th>Gold Earned</Table.Th>
                              <Table.Th>Caught At</Table.Th>
                            </Table.Tr>
                          </Table.Thead>
                          <Table.Tbody>
                            {data.recentCatches.map((row, idx) => (
                              <Table.Tr key={`${row.userId}-${row.fishTypeId}-${row.caughtAtUtc}-${idx}`}>
                                <Table.Td><Text fw={600} size="sm">{row.username}</Text></Table.Td>
                                <Table.Td>
                                  {row.thumbnailUrl ? (
                                    <Image src={row.thumbnailUrl} alt={row.fishName} w={42} h={42} fit="contain" radius="sm" />
                                  ) : (
                                    '-'
                                  )}
                                </Table.Td>
                                <Table.Td>{row.fishName}</Table.Td>
                                <Table.Td>
                                  <Badge size="sm" color={getRarityColor(row.fishRarity)} variant="light">
                                    {row.fishRarity}
                                  </Badge>
                                </Table.Td>
                                <Table.Td><StarsDisplay count={row.stars} /></Table.Td>
                                <Table.Td>{row.weight} kg</Table.Td>
                                <Table.Td>{row.goldEarned.toLocaleString()}</Table.Td>
                                <Table.Td><Text size="xs" c="dimmed">{formatLocalDateTime(row.caughtAtUtc)}</Text></Table.Td>
                              </Table.Tr>
                            ))}
                          </Table.Tbody>
                        </Table>
                      </Table.ScrollContainer>
                        </Box>
                      </>
                    )}
                  </Stack>
                </Tabs.Panel>

                {isAuthenticated && (
                  <Tabs.Panel value="dex">
                    {!data.dex || data.dex.entries.length === 0 ? (
                      <Alert color="ptbInfo">No fish types have been configured yet.</Alert>
                    ) : (
                      <Stack gap="md">
                        <Group gap="sm" align="flex-end" wrap="wrap">
                          <Select
                            label="Sort Dex By"
                            w={210}
                            value={dexSortField}
                            onChange={(v) => setDexSortField((v as DexSortField) ?? 'rarity')}
                            data={[
                              { value: 'rarity', label: 'Rarity' },
                              { value: 'caught', label: 'Caught Status' },
                              { value: 'stars', label: 'Stars' },
                              { value: 'weight', label: 'Weight' },
                            ]}
                          />
                          <Button
                            variant="outline"
                            leftSection={dexSortDesc ? <ArrowDown size={14} /> : <ArrowUp size={14} />}
                            onClick={() => setDexSortDesc((d) => !d)}
                          >
                            {dexSortDesc ? 'Descending' : 'Ascending'}
                          </Button>
                        </Group>

                        <SimpleGrid cols={{ base: 1, sm: 2, md: 3, lg: 4 }} spacing="md">
                          {sortedDexEntries.map((entry) => (
                            <Card
                              key={entry.fish.id}
                              withBorder
                              className="ptb-surface"
                              padding="sm"
                              style={{ opacity: entry.hasCaught ? 1 : 0.65 }}
                            >
                              <Stack gap="xs">
                                <div
                                  style={{
                                    height: 160,
                                    display: 'flex',
                                    alignItems: 'center',
                                    justifyContent: 'center',
                                    background: 'rgba(0,0,0,0.08)',
                                    borderRadius: 6,
                                  }}
                                >
                                  {entry.fish.mediumImageUrl ? (
                                    <Image
                                      src={entry.fish.mediumImageUrl}
                                      alt={entry.hasCaught ? entry.fish.name : 'Undiscovered fish'}
                                      mah={148}
                                      fit="contain"
                                      style={entry.hasCaught ? undefined : { filter: 'grayscale(100%) brightness(0.7)' }}
                                    />
                                  ) : (
                                    <Text size="xl" c="dimmed">?</Text>
                                  )}
                                </div>
                                <Group justify="space-between" wrap="nowrap">
                                  <Text fw={600} size="sm" truncate>
                                    {entry.hasCaught ? entry.fish.name : '???'}
                                  </Text>
                                  <Badge size="xs" color={getRarityColor(entry.fish.rarity)} variant="light">
                                    {entry.fish.rarity}
                                  </Badge>
                                </Group>
                                {entry.hasCaught && entry.fish.categories.length > 0 && (
                                  <Group gap={4} wrap="wrap">
                                    {entry.fish.categories.map((cat) => (
                                      <Badge key={cat} size="xs" variant="outline">
                                        {cat}
                                      </Badge>
                                    ))}
                                  </Group>
                                )}
                                <Divider color="var(--ptb-divider)" />
                                {entry.hasCaught && entry.userBest ? (
                                  <Stack gap={2}>
                                    <Group justify="space-between">
                                      <Text size="xs" fw={600} style={{ color: 'var(--ptb-success)' }}>
                                        Caught!
                                      </Text>
                                      <Badge size="xs" color="ptbInfo" variant="light">
                                        {entry.catchCount} {entry.catchCount === 1 ? 'catch' : 'catches'}
                                      </Badge>
                                    </Group>
                                    <Group gap={4}>
                                      <Text size="xs" fw={600}>Best:</Text>
                                      <StarsDisplay count={entry.userBest.stars} />
                                    </Group>
                                    <Text size="xs">{entry.userBest.weight} kg</Text>
                                    <Text size="xs" style={{ color: 'var(--ptb-warning)' }}>
                                      {entry.userBest.goldEarned.toLocaleString()} gold
                                    </Text>
                                    <Text size="xs" c="dimmed">
                                      {formatLocalDateTime(entry.userBest.caughtAtUtc)}
                                    </Text>
                                  </Stack>
                                ) : (
                                  <Stack gap={2}>
                                    <Text size="xs" c="dimmed">Not caught yet</Text>
                                    <Text size="xs" c="dimmed">Base Weight: {entry.fish.baseWeight} kg</Text>
                                  </Stack>
                                )}
                              </Stack>
                            </Card>
                          ))}
                        </SimpleGrid>

                        <Paper withBorder className="ptb-surface" p="md" radius="md">
                          <SimpleGrid cols={3} spacing="sm">
                            <Stack align="center" gap={0}>
                              <Title order={3}>{data.dex.caughtCount}</Title>
                              <Text size="xs" c="dimmed">Caught</Text>
                            </Stack>
                            <Stack align="center" gap={0}>
                              <Title order={3}>{data.dex.totalCount}</Title>
                              <Text size="xs" c="dimmed">Total Fish</Text>
                            </Stack>
                            <Stack align="center" gap={0}>
                              <Title order={3}>{data.dex.completionPercent}%</Title>
                              <Text size="xs" c="dimmed">Completion</Text>
                            </Stack>
                          </SimpleGrid>
                          <Progress value={data.dex.completionPercent} color="ptbSuccess" size="lg" mt="md" radius="xl" />
                          {data.dex.peopleGroups.length > 0 && (
                            <Stack gap={4} mt="md">
                              <PeopleDexLines groups={data.dex.peopleGroups} />
                            </Stack>
                          )}
                        </Paper>
                      </Stack>
                    )}
                  </Tabs.Panel>
                )}
              </Tabs>
            </Card>

            {!isAuthenticated && (
              <Card withBorder className="ptb-surface" padding="lg" style={{ borderColor: 'var(--ptb-primary)' }}>
                <Stack align="center" gap="sm">
                  <Lock size={28} color="var(--ptb-primary)" />
                  <Title order={4}>Unlock Your Personal Dex</Title>
                  <Text size="sm" ta="center" c="dimmed">
                    Sign in to track your personal fish collection, access the shop, and purchase boosts to improve your fishing odds!
                  </Text>
                  <Button
                    component="a"
                    href="/signin?r=%2Ffishing%2Fleaderboard"
                    leftSection={<LogIn size={16} />}
                    size="md"
                  >
                    Sign In with Twitch
                  </Button>
                </Stack>
              </Card>
            )}
          </>
        )}
      </Stack>
    </Container>
  );
}

function PeopleDexLines({ groups }: { groups: { category: string; caughtCount: number; totalCount: number }[] }) {
  return groups.map((group) => (
    <Group key={group.category} justify="space-between" gap="xs">
      <Text size="xs" c="dimmed">{group.category}</Text>
      <Text size="xs" fw={600}>
        {group.caughtCount} / {group.totalCount}
      </Text>
    </Group>
  ));
}
