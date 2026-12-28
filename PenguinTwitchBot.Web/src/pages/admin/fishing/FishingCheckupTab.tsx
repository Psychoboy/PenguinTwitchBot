import { Alert, Badge, Group, Paper, Skeleton, Stack, Table, Text } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { fetchFishingCheckup, type FishingCheckupAnswerDto, type FishingCheckupDto } from '../../../api/fishingToolsApi';

export const CHECKUP_KEY = ['fishing-checkup'];

const STATUS: Record<string, { label: string; color: string }> = {
  Good: { label: 'Good', color: 'ptbSuccess' },
  Watch: { label: 'Keep an eye on it', color: 'ptbWarning' },
  Problem: { label: 'Needs a change', color: 'ptbError' },
  Unknown: { label: 'Not enough data', color: 'gray' },
};

const gold = (value: number) => `${Math.round(value).toLocaleString()}g`;
const percent = (value: number) => `${(value * 100).toFixed(2)}%`;

export function FishingCheckupTab() {
  const query = useQuery({
    queryKey: CHECKUP_KEY,
    queryFn: ({ signal }) => fetchFishingCheckup(signal),
    refetchOnWindowFocus: false,
  });

  if (query.isError) {
    return (
      <Alert color="ptbError" title="Couldn't check the balance">
        {query.error instanceof Error ? query.error.message : 'Try again.'}
      </Alert>
    );
  }
  if (!query.data) return <Skeleton height={320} />;

  const checkup = query.data;
  return (
    <Stack gap="md">
      <Text size="xs" c="dimmed">
        Last {checkup.historyDays} days: {checkup.streams} streams, {checkup.players} players.
        Casual, regular and heavy are three equal groups, by how much people fish. Change the number of days under
        Dynamic Pricing.
      </Text>

      <Question title="Are players gaining or losing gold?" answer={checkup.gold}>
        {checkup.goldByGroup.length > 0 && (
          <CheckupTable head={['Players', 'Earned per Stream', 'Repairs', 'Accidents', 'Kept per Stream']}>
            {checkup.goldByGroup.map((row) => (
              <Table.Tr key={row.group}>
                <Table.Td>{row.group} ({row.players})</Table.Td>
                <Table.Td>{gold(row.earnedPerStream)}</Table.Td>
                <Table.Td>{gold(row.repairsPerStream)}</Table.Td>
                <Table.Td>{gold(row.accidentsPerStream)}</Table.Td>
                <Table.Td>
                  <Text size="sm" fw={700} c={row.netPerStream > 0 ? 'ptbSuccess' : 'ptbError'}>
                    {gold(row.netPerStream)}
                  </Text>
                </Table.Td>
              </Table.Tr>
            ))}
          </CheckupTable>
        )}
      </Question>

      <Question title="How long until the next upgrade?" answer={checkup.upgrades}>
        {checkup.upgradesByGroup.length > 0 && (
          <CheckupTable head={['Players', 'Can Buy Now', 'Saving', 'Typical Wait', "Can't Earn It", 'Own Everything']}>
            {checkup.upgradesByGroup.map((row) => (
              <Table.Tr key={row.group}>
                <Table.Td>{row.group} ({row.players})</Table.Td>
                <Table.Td>{row.canBuyNow}</Table.Td>
                <Table.Td>{row.saving}</Table.Td>
                <Table.Td>{row.weeksToNext == null ? '-' : `${row.weeksToNext.toFixed(1)} weeks`}</Table.Td>
                <Table.Td>{row.cannotEarn}</Table.Td>
                <Table.Td>{row.ownsEverything}</Table.Td>
              </Table.Tr>
            ))}
          </CheckupTable>
        )}
      </Question>

      <Question title="Are the boards still moving?" answer={checkup.boards}>
        {checkup.boardWeeks.length > 0 && (
          <CheckupTable head={['Week From', 'Weight Records', 'New Top 10 Catches', 'Moves Up the Gold Board']}>
            {checkup.boardWeeks.map((week) => (
              <Table.Tr key={week.from}>
                <Table.Td>{new Date(week.from).toLocaleDateString()}</Table.Td>
                <Table.Td>{week.weightRecords}</Table.Td>
                <Table.Td>{week.valuableCatches}</Table.Td>
                <Table.Td>{week.goldMoves}</Table.Td>
              </Table.Tr>
            ))}
          </CheckupTable>
        )}
      </Question>

      <LuckyCasts lucky={checkup.luckyCasts} />
    </Stack>
  );
}

function LuckyCasts({ lucky }: { lucky: FishingCheckupDto['luckyCasts'] }) {
  const rows = [
    { name: 'Double Catch', count: lucky.doubleCatches, rolls: lucky.casts, chance: lucky.extraCatchChance },
    { name: 'Predator', count: lucky.predators, rolls: lucky.casts + lucky.doubleCatches, chance: lucky.predatorChance },
  ];
  return (
    <Paper withBorder p="md" radius="sm" className="ptb-surface">
      <Stack gap="xs">
        <Text fw={700}>How often do casts get lucky?</Text>
        {lucky.casts === 0 ? (
          <Text size="sm">Nothing recorded yet. New catches are counted from now on.</Text>
        ) : (
          <>
            <Text size="sm">From {lucky.casts.toLocaleString()} casts that landed a fish.</Text>
            <CheckupTable head={['Lucky Cast', 'Times', 'Actual', 'Chance in Settings']}>
              {rows.map((row) => (
                <Table.Tr key={row.name}>
                  <Table.Td>{row.name}</Table.Td>
                  <Table.Td>{row.count.toLocaleString()}</Table.Td>
                  <Table.Td>{percent(row.count / row.rolls)}</Table.Td>
                  <Table.Td>{percent(row.chance)}</Table.Td>
                </Table.Tr>
              ))}
            </CheckupTable>
          </>
        )}
      </Stack>
    </Paper>
  );
}

function Question({
  title,
  answer,
  children,
}: {
  title: string;
  answer: FishingCheckupAnswerDto;
  children: ReactNode;
}) {
  const status = STATUS[answer.status] ?? STATUS.Unknown;
  return (
    <Paper withBorder p="md" radius="sm" className="ptb-surface">
      <Stack gap="xs">
        <Group justify="space-between" wrap="wrap">
          <Text fw={700}>{title}</Text>
          <Badge variant="light" color={status.color}>{status.label}</Badge>
        </Group>
        <Text size="sm">{answer.answer}</Text>
        {answer.suggestion && (
          <Text size="sm"><b>Try this:</b> {answer.suggestion}</Text>
        )}
        {children}
      </Stack>
    </Paper>
  );
}

function CheckupTable({ head, children }: { head: string[]; children: ReactNode }) {
  return (
    <Table.ScrollContainer minWidth={560}>
      <Table striped verticalSpacing="xs" className="ptb-table">
        <Table.Thead>
          <Table.Tr>
            {head.map((x) => <Table.Th key={x}>{x}</Table.Th>)}
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>{children}</Table.Tbody>
      </Table>
    </Table.ScrollContainer>
  );
}
