import {
  Accordion,
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Divider,
  Group,
  Paper,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Text,
  Title,
} from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { AlertCircle, History, Radio, RefreshCw, TrendingUp, Trophy } from 'lucide-react';
import { useState } from 'react';
import { fetchFishingTournaments } from '../../api/client';
import type { FishingTournamentDto } from '../../api/types';
import { FishingNavBar } from './FishingNavBar';
import { formatLocalDateTime, formatScore } from './fishingHelpers';

const ELIGIBLE_FISH_COLLAPSED_COUNT = 5;

function TournamentCardList({
  tournaments,
  isPast,
  expandedIds,
  onToggleExpand,
}: {
  tournaments: FishingTournamentDto[];
  isPast: boolean;
  expandedIds: Set<string>;
  onToggleExpand: (id: string) => void;
}) {
  return (
    <Stack gap="md">
      {tournaments.map((t) => {
        const isExpanded = expandedIds.has(t.id);
        const hasOverflow = t.eligibleFishNames.length > ELIGIBLE_FISH_COLLAPSED_COUNT;
        const visibleFish =
          hasOverflow && !isExpanded
            ? t.eligibleFishNames.slice(0, ELIGIBLE_FISH_COLLAPSED_COUNT)
            : t.eligibleFishNames;
        const isSettled = t.status === 'Completed' || t.status === 'Cancelled';

        return (
          <Paper key={t.id} withBorder className="ptb-surface" p="md" radius="md">
            <Stack gap="sm">
              <Group justify="space-between" align="flex-start" wrap="wrap" gap="xs">
                <div style={{ minWidth: 0 }}>
                  <Group gap="xs" wrap="wrap">
                    <Title order={4}>{t.name}</Title>
                    <Badge
                      size="sm"
                      color={t.status === 'Active' ? 'ptbSuccess' : isPast ? 'gray' : 'ptbInfo'}
                      variant="light"
                      style={{ flexShrink: 0 }}
                    >
                      {t.status}
                    </Badge>
                    <Badge size="sm" variant="outline" style={{ flexShrink: 0 }}>
                      Scoring: {t.primaryScoreCategory}
                    </Badge>
                    {!isPast && (
                      <Badge size="sm" variant="light" color="ptbWarning" style={{ flexShrink: 0 }}>
                        {t.entryFeeAmount != null
                          ? `Entry: ${t.entryFeeAmount.toLocaleString()} ${t.entryFeePointTypeName ?? ''}`
                          : 'Free Entry'}
                      </Badge>
                    )}
                  </Group>
                  {t.description && (
                    <Text size="xs" c="dimmed" mt={4}>
                      {t.description}
                    </Text>
                  )}
                </div>

                <Stack gap={2} align="flex-end">
                  {isPast ? (
                    <Text size="xs" c="dimmed">
                      Ended: {formatLocalDateTime(t.endsAtUtc ?? t.startsAtUtc)}
                    </Text>
                  ) : (
                    <>
                      <Text size="xs" c="dimmed">Start: {formatLocalDateTime(t.startsAtUtc)}</Text>
                      <Text size="xs" c="dimmed">End: {formatLocalDateTime(t.endsAtUtc)}</Text>
                    </>
                  )}
                </Stack>
              </Group>

              {t.eligibleFishNames.length > 0 && (
                <Group gap="xs" align="center" wrap="wrap">
                  <Text size="xs" fw={600} c="dimmed">Eligible Fish:</Text>
                  <Text size="xs">{visibleFish.join(', ')}</Text>
                  {hasOverflow && (
                    <Button
                      size="compact-xs"
                      variant="subtle"
                      onClick={() => onToggleExpand(t.id)}
                    >
                      {isExpanded ? 'Show less' : `Show all (${t.eligibleFishNames.length})`}
                    </Button>
                  )}
                </Group>
              )}

              <Divider color="var(--ptb-divider)" />

              <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md">
                <Stack gap="xs">
                  <Text fw={600} size="sm">Standings</Text>
                  {t.standings.length === 0 ? (
                    <Text size="xs" c="dimmed">
                      {isPast
                        ? 'No final standings'
                        : t.status === 'Active'
                          ? 'No rankings yet'
                          : 'Standings appear when the tournament starts'}
                    </Text>
                  ) : (
                    <Table.ScrollContainer minWidth={300}>
                      <Table highlightOnHover striped verticalSpacing={4} fz="xs" className="ptb-table">
                        <Table.Thead>
                          <Table.Tr>
                            <Table.Th>#</Table.Th>
                            <Table.Th>Player</Table.Th>
                            <Table.Th ta="right">Score</Table.Th>
                            <Table.Th ta="right">Catches</Table.Th>
                          </Table.Tr>
                        </Table.Thead>
                        <Table.Tbody>
                          {t.standings.map((s) => (
                            <Table.Tr key={`${s.rank}-${s.username}`}>
                              <Table.Td>#{s.rank}</Table.Td>
                              <Table.Td><Text fw={600} size="xs">{s.username}</Text></Table.Td>
                              <Table.Td ta="right">{formatScore(s.score)}</Table.Td>
                              <Table.Td ta="right">{s.catchCount}</Table.Td>
                            </Table.Tr>
                          ))}
                        </Table.Tbody>
                      </Table>
                    </Table.ScrollContainer>
                  )}
                </Stack>

                <Stack gap="xs">
                  <Text fw={600} size="sm">Reward Breakdown</Text>
                  {t.rewardRules.length === 0 ? (
                    <Text size="xs" c="dimmed">No rewards configured</Text>
                  ) : (
                    <Stack gap="xs">
                      {t.rewardRules.map((rule) => (
                        <Stack key={rule.id} gap={3} align="flex-start">
                          <Badge
                            size="sm"
                            variant="outline"
                            color={isPast ? 'gray' : 'ptbPrimary'}
                            className="ptb-badge-wrap"
                          >
                            {rule.label}
                          </Badge>
                          {!rule.enabled ? (
                            <Text size="xs" c="dimmed">Disabled</Text>
                          ) : rule.holderUsername ? (
                            <Group gap={4} wrap="nowrap">
                              {isSettled ? (
                                <Trophy size={13} color="var(--ptb-warning)" style={{ flexShrink: 0 }} />
                              ) : (
                                <TrendingUp size={13} color="var(--ptb-success)" style={{ flexShrink: 0 }} />
                              )}
                              <Text size="xs">
                                {isSettled ? 'Won by' : 'Currently winning'}: <strong>{rule.holderUsername}</strong> (
                                {formatScore(rule.holderScore ?? 0)})
                              </Text>
                            </Group>
                          ) : (
                            <Text size="xs" c="dimmed">
                              {isSettled ? 'No winner' : 'No qualifying catches yet'}
                            </Text>
                          )}
                        </Stack>
                      ))}
                    </Stack>
                  )}
                </Stack>
              </SimpleGrid>
            </Stack>
          </Paper>
        );
      })}
    </Stack>
  );
}

export function FishingTournamentsPage() {
  const [expandedIds, setExpandedIds] = useState<Set<string>>(() => new Set());

  const query = useQuery({
    queryKey: ['fishing-tournaments'],
    queryFn: ({ signal }) => fetchFishingTournaments(signal),
  });

  const toggleExpand = (id: string) => {
    setExpandedIds((prev) => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  };

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <FishingNavBar
          activeTab="tournaments"
          onDataChanged={() => {
            void query.refetch();
          }}
        />

        <Stack align="center" gap={2}>
          <Group gap="xs">
            <Trophy size={28} color="var(--ptb-warning)" />
            <Title order={2}>Fishing Tournaments</Title>
          </Group>
          <Text size="sm" c="dimmed" ta="center">
            View the current active tournaments and browse the recent archive.
          </Text>
        </Stack>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="md">
            <Group justify="space-between" align="center" wrap="wrap" gap="xs">
              <div>
                <Title order={4}>Tournament Overview</Title>
                <Text size="xs" c="dimmed">Current and past fishing tournaments.</Text>
              </div>
              <Button
                size="xs"
                variant="outline"
                leftSection={<RefreshCw size={14} />}
                loading={query.isFetching}
                onClick={() => void query.refetch()}
              >
                Refresh
              </Button>
            </Group>

            {query.isLoading ? (
              <Skeleton height={220} />
            ) : query.isError ? (
              <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load tournaments">
                {query.error instanceof Error ? query.error.message : 'Unexpected error'}
              </Alert>
            ) : !query.data?.featureEnabled ? (
              <Alert color="ptbWarning">Fishing is currently disabled by the streamer.</Alert>
            ) : (
              <Accordion multiple defaultValue={['current']}>
                <Accordion.Item value="current">
                  <Accordion.Control icon={<Radio size={16} />}>Current Tournaments</Accordion.Control>
                  <Accordion.Panel>
                    {query.data.currentTournaments.length === 0 ? (
                      <Alert color="ptbInfo">No active or scheduled tournaments right now.</Alert>
                    ) : (
                      <TournamentCardList
                        tournaments={query.data.currentTournaments}
                        isPast={false}
                        expandedIds={expandedIds}
                        onToggleExpand={toggleExpand}
                      />
                    )}
                  </Accordion.Panel>
                </Accordion.Item>

                <Accordion.Item value="past">
                  <Accordion.Control icon={<History size={16} />}>Past Tournaments</Accordion.Control>
                  <Accordion.Panel>
                    {query.data.pastTournaments.length === 0 ? (
                      <Alert color="ptbInfo">No completed tournaments yet.</Alert>
                    ) : (
                      <TournamentCardList
                        tournaments={query.data.pastTournaments}
                        isPast
                        expandedIds={expandedIds}
                        onToggleExpand={toggleExpand}
                      />
                    )}
                  </Accordion.Panel>
                </Accordion.Item>
              </Accordion>
            )}
          </Stack>
        </Card>
      </Stack>
    </Container>
  );
}
