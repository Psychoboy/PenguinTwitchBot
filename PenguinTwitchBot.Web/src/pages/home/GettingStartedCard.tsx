import { Button, Card, Group, Progress, Stack, Text } from '@mantine/core';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Rocket } from 'lucide-react';
import { Link } from 'react-router-dom';
import { fetchGettingStarted, GETTING_STARTED_KEY, setGettingStartedDismissed } from '../../api/gettingStartedApi';
import { finishedSteps, REQUIRED_STEPS } from '../admin/gettingStarted/steps';

export function GettingStartedCard() {
  const queryClient = useQueryClient();
  const { data: status } = useQuery({ queryKey: GETTING_STARTED_KEY, queryFn: ({ signal }) => fetchGettingStarted(signal) });
  const hide = useMutation({
    mutationFn: () => setGettingStartedDismissed(true),
    onSuccess: (next) => queryClient.setQueryData(GETTING_STARTED_KEY, next),
  });

  if (!status || status.completed || status.dismissed) return null;
  const done = finishedSteps(status);

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Group justify="space-between" gap="md">
        <Group gap="sm" wrap="nowrap" style={{ flex: 1, minWidth: 220 }}>
          <Rocket size={24} color="var(--ptb-primary)" />
          <Stack gap={4} style={{ flex: 1 }}>
            <Text fw={600}>Finish setting up your bot</Text>
            <Text size="xs" c="dimmed">{done} of {REQUIRED_STEPS} steps done</Text>
            <Progress value={(done / REQUIRED_STEPS) * 100} size="sm" aria-label="Steps done" />
          </Stack>
        </Group>
        <Group gap="xs">
          <Button variant="subtle" size="xs" loading={hide.isPending} onClick={() => hide.mutate()}>Hide</Button>
          <Button component={Link} to="/getting-started" size="xs">Continue</Button>
        </Group>
      </Group>
    </Card>
  );
}
