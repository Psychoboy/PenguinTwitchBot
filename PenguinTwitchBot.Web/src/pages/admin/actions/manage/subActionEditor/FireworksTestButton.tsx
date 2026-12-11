import { Button, Group, Text } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import { Rocket } from 'lucide-react';
import { testRecipeFireworks } from '../../../../../api/actionsAdminApi';
import { ApiError } from '../../../../../api/client';

function toWholeNumber(value: string, fallback: number): number {
  const n = Number(value.trim());
  return Number.isFinite(n) ? Math.round(n) : fallback;
}

interface FireworksTestButtonProps {
  count: string;
  delayMilliseconds: string;
  shell: string;
  size: string;
}

export function FireworksTestButton({ count, delayMilliseconds, shell, size }: FireworksTestButtonProps) {
  const burstCount = Math.min(100, Math.max(1, toWholeNumber(count, 1)));
  const delay = Math.min(60000, Math.max(0, toWholeNumber(delayMilliseconds, 100)));

  const mutation = useMutation({
    mutationFn: () =>
      testRecipeFireworks({
        burstCount,
        delayMilliseconds: delay,
        shell: shell.trim() && !shell.includes('%') ? shell.trim() : null,
        size: size.trim() && !size.includes('%') ? size.trim() : null,
      }),
    onSuccess: () => notifications.show({ color: 'ptbSuccess', message: 'Fireworks sent to the overlay.' }),
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        title: 'Test failed',
        message:
          err instanceof ApiError && err.status === 409
            ? 'No enabled Fireworks widget is set up in an overlay layout.'
            : err instanceof Error
              ? err.message
              : 'Could not send fireworks.',
      }),
  });

  return (
    <Group gap="xs" wrap="nowrap">
      <Button
        size="xs"
        variant="light"
        leftSection={<Rocket size={14} />}
        loading={mutation.isPending}
        onClick={() => mutation.mutate()}
      >
        Test fire on overlay
      </Button>
      <Text size="xs" c="dimmed">
        Fires {burstCount} {burstCount === 1 ? 'burst' : 'bursts'} now. Variables use sample values.
      </Text>
    </Group>
  );
}
