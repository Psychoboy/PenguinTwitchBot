import { Alert, Button, Card, Divider, Group, Stack, Text } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, LogIn, PowerOff, Sparkles } from 'lucide-react';
import { useLocation } from 'react-router-dom';
import { claimGiveawayBonus } from '../../api/client';
import type { GiveawayBonusDto } from '../../api/types';
import { useAppBootstrap } from '../../hooks/useAppBootstrap';
import { useSignalR } from '../../realtime/SignalRProvider';

export function BonusClaimCard({ bonus }: { bonus: GiveawayBonusDto }) {
  const queryClient = useQueryClient();
  const location = useLocation();
  const { isAuthenticated } = useAppBootstrap();
  const { status: signalRStatus, streamOnlineOverride } = useSignalR();
  const streamOnline =
    signalRStatus === 'connected' ? (streamOnlineOverride ?? bonus.streamOnline) : bonus.streamOnline;

  const bonusMutation = useMutation({
    mutationFn: claimGiveawayBonus,
    onSuccess: () => {
      notifications.show({ title: 'Bonus Claimed', message: 'Bonus claimed for this stream!', color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['giveaway'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Could not claim bonus',
        message: err instanceof Error ? err.message : 'Unexpected error',
        color: 'ptbError',
      });
    },
  });

  const signInHref = `/signin?r=${encodeURIComponent(`${location.pathname}${location.search}`)}`;

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group gap="xs">
          <Sparkles size={20} color="var(--ptb-warning)" />
          <Text fw={600} size="lg">
            Bonus {bonus.pointTypeName}
          </Text>
        </Group>
        <Divider color="var(--ptb-divider)" />
        <Text size="sm">
          Click once per stream while LIVE to claim your bonus {bonus.pointTypeName.toLowerCase()}!
        </Text>
        {!isAuthenticated ? (
          <Button component="a" href={signInHref} leftSection={<LogIn size={16} />} fullWidth>
            Sign In to Claim Bonus
          </Button>
        ) : !streamOnline ? (
          <Alert color="ptbInfo" icon={<PowerOff size={16} />}>
            Stream is currently offline. Come back when live!
          </Alert>
        ) : bonus.alreadyClaimed ? (
          <Alert color="ptbSuccess" icon={<CheckCircle2 size={16} />}>
            Bonus claimed! Come back next stream for more.
          </Alert>
        ) : (
          <Button color="ptbSuccess" fullWidth loading={bonusMutation.isPending} onClick={() => bonusMutation.mutate()}>
            Claim Bonus {bonus.pointTypeName}
          </Button>
        )}
      </Stack>
    </Card>
  );
}
