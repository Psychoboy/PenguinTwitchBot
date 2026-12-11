import { Alert, Button, Card, Divider, Group, Image, Skeleton, Stack, Text } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { ArrowRight, Gift, ImageOff } from 'lucide-react';
import { Link } from 'react-router-dom';
import { fetchGiveawayState } from '../../../api/client';
import type { GiveawayStateDto } from '../../../api/types';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { BonusClaimCard } from '../../viewer/BonusClaimCard';

function GiveawayPreviewCard({ data }: { data: GiveawayStateDto }) {
  const prize = data.prize.trim();
  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group justify="space-between" wrap="nowrap">
          <Group gap="xs">
            <Gift size={20} color="var(--ptb-primary)" />
            <Text fw={600} size="lg">
              Current Giveaway
            </Text>
          </Group>
          <Button component={Link} to="/giveaway" variant="subtle" size="xs" rightSection={<ArrowRight size={14} />}>
            View Details
          </Button>
        </Group>
        <Divider color="var(--ptb-divider)" />
        {!prize ? (
          <Alert color="ptbInfo" icon={<Gift size={16} />}>
            No giveaway prize is currently listed.
          </Alert>
        ) : (
          <Stack align="center" gap="sm">
            <Text fw={700} size="lg" ta="center">
              {prize}
            </Text>
            {data.imageUrl ? (
              <Image src={data.imageUrl} alt={prize} radius="md" />
            ) : (
              <Alert color="ptbInfo" icon={<ImageOff size={16} />} w="100%">
                No image for this prize.
              </Alert>
            )}
          </Stack>
        )}
      </Stack>
    </Card>
  );
}

export function GiveawayWidget() {
  const query = useQuery({
    queryKey: ['giveaway'],
    queryFn: ({ signal }) => fetchGiveawayState(signal),
    refetchInterval: 30 * 1000,
  });

  if (query.isError) {
    return <QueryErrorAlert title="Could not load the giveaway" error={query.error} onRetry={() => void query.refetch()} />;
  }

  if (query.isLoading || !query.data) {
    return <Skeleton height={260} />;
  }

  const data = query.data;
  return (
    <Stack gap="md">
      {data.bonus.enabled && <BonusClaimCard bonus={data.bonus} />}
      {data.featureEnabled && <GiveawayPreviewCard data={data} />}
    </Stack>
  );
}
