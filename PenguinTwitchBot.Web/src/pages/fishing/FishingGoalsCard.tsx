import { Badge, Group, Paper, Progress, SimpleGrid, Stack, Text } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { CheckCircle2, Flame, Target } from 'lucide-react';
import { fetchMyFishingGoals } from '../../api/fishingProgressApi';
import { useAppBootstrap } from '../../hooks/useAppBootstrap';

const PERIOD_LABELS = { Stream: 'This stream', Week: 'This week', Season: 'This season' } as const;

function GoalProgress({ label, current, target, done, note }: { label: string; current: number; target: number; done: boolean; note: string }) {
  const shown = Math.min(current, target);
  return (
    <Stack gap={4}>
      <Group justify="space-between" gap="xs" wrap="nowrap">
        <Group gap={4} wrap="nowrap" style={{ minWidth: 0 }}>
          {done && <CheckCircle2 size={14} color="var(--ptb-success)" aria-label="Done" style={{ flexShrink: 0 }} />}
          <Text size="sm" fw={600} truncate title={label}>{label}</Text>
        </Group>
        <Text size="xs" style={{ flexShrink: 0 }}>
          {shown.toLocaleString(undefined, { maximumFractionDigits: 2 })} / {target.toLocaleString()}
        </Text>
      </Group>
      <Progress value={target > 0 ? (shown / target) * 100 : 0} color={done ? 'ptbSuccess' : 'ptbPrimary'} radius="xl" aria-label={label} />
      <Text size="xs" c="dimmed">{note}</Text>
    </Stack>
  );
}

export function FishingGoalsCard() {
  const { isAuthenticated } = useAppBootstrap();
  const query = useQuery({ queryKey: ['fishing-goals'], queryFn: ({ signal }) => fetchMyFishingGoals(signal) });
  const data = query.data;
  if (!data || (!data.hasGoals && !data.channelGoal.enabled)) return null;

  return (
    <Paper withBorder className="ptb-surface" p="sm" radius="md">
      <Stack gap="sm">
        <Group gap="xs">
          <Target size={16} />
          <Text fw={600} size="sm">Goals</Text>
          {data.streak > 1 && (
            <Badge color="ptbWarning" variant="light" leftSection={<Flame size={12} />}>
              {data.streak} streams in a row
            </Badge>
          )}
        </Group>
        <SimpleGrid cols={{ base: 1, sm: 2, lg: 4 }} spacing="md">
          {data.channelGoal.enabled && (
            <GoalProgress
              label={data.channelGoal.name}
              current={data.channelGoal.current}
              target={data.channelGoal.target}
              done={data.channelGoal.reached}
              note="Everyone together"
            />
          )}
          {data.goals.map((x) => (
            <GoalProgress
              key={x.id}
              label={x.name}
              current={x.current}
              target={x.target}
              done={x.completed}
              note={[PERIOD_LABELS[x.period], ...(x.goldReward > 0 ? [`${x.goldReward.toLocaleString()}g`] : []), ...x.pointRewards].join(' · ')}
            />
          ))}
        </SimpleGrid>
        {data.hasGoals && !isAuthenticated && <Text size="xs" c="dimmed">Sign in to see your own goals.</Text>}
      </Stack>
    </Paper>
  );
}
