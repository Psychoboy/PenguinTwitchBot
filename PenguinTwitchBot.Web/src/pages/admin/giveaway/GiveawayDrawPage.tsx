import {
  Accordion,
  Badge,
  Button,
  Card,
  Container,
  Divider,
  Group,
  Image,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Text,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Dices,
  Gift,
  Heart,
  History,
  Lock,
  LockOpen,
  RotateCcw,
  Star,
  Trophy,
  Undo2,
} from 'lucide-react';
import { useState } from 'react';
import {
  closeAndRefundGiveaway,
  closeGiveaway,
  drawGiveawayWinner,
  fetchGiveawayDrawState,
  openGiveaway,
  resetGiveaway,
  type GiveawayWinnerAdminDto,
} from '../../../api/liveToolsApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { HelpButton } from '../../../components/help/HelpButton';
import { useHubEvent } from '../../../realtime/SignalRProvider';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';

interface LiveWinnerPayload {
  username?: string;
  Username?: string;
  prize?: string;
  Prize?: string;
  prizeTier?: string;
  PrizeTier?: string;
  isFollowing?: boolean;
  IsFollowing?: boolean;
}

export function GiveawayDrawPage() {
  return (
    <AdminAccessGuard>
      <GiveawayDrawContent />
    </AdminAccessGuard>
  );
}

function GiveawayDrawContent() {
  const queryClient = useQueryClient();
  const [liveWinners, setLiveWinners] = useState<LiveWinnerPayload[]>([]);
  const [livePrize, setLivePrize] = useState<string | null>(null);
  const [confirmResetOpen, setConfirmResetOpen] = useState(false);
  const [confirmRefundOpen, setConfirmRefundOpen] = useState(false);
  const [openingRefund, setOpeningRefund] = useState(false);

  const query = useQuery({
    queryKey: ['giveaway-admin-draw'],
    queryFn: ({ signal }) => fetchGiveawayDrawState(signal),
  });

  useHubEvent('Winners', (payload) => {
    if (Array.isArray(payload)) {
      setLiveWinners(payload as LiveWinnerPayload[]);
      void queryClient.invalidateQueries({ queryKey: ['giveaway-admin-draw'] });
    }
  });

  useHubEvent('Prize', (prize) => {
    if (typeof prize === 'string') {
      setLivePrize(prize);
    }
  });

  const drawMutation = useMutation({
    mutationFn: drawGiveawayWinner,
    onSuccess: () => {
      notifications.show({ title: 'Drawing', message: 'Giveaway winner drawn.', color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['giveaway-admin-draw'] });
    },
    onError: (err) => {
      notifications.show({ title: 'Draw Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
    },
  });

  const closeMutation = useMutation({
    mutationFn: closeGiveaway,
    onSuccess: () => notifications.show({ title: 'Closed', message: 'Giveaway closed.', color: 'ptbInfo' }),
    onError: (err) => notifications.show({ title: 'Close Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const openMutation = useMutation({
    mutationFn: openGiveaway,
    onSuccess: () => notifications.show({ title: 'Re-opened', message: 'Giveaway re-opened.', color: 'ptbSuccess' }),
    onError: (err) => notifications.show({ title: 'Re-open Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const refundMutation = useMutation({
    mutationFn: closeAndRefundGiveaway,
    onSuccess: ({ refundedViewers, refundedPoints, failedUsernames }) => {
      setConfirmRefundOpen(false);
      notifications.show({
        title: 'Closed and refunded',
        message: `Returned ${refundedPoints.toLocaleString()} points to ${refundedViewers.toLocaleString()} viewers.`,
        color: 'ptbSuccess',
      });
      if (failedUsernames.length > 0) {
        notifications.show({
          title: 'Some refunds failed',
          message: `These viewers kept their entries: ${failedUsernames.join(', ')}. You can try again.`,
          color: 'ptbError',
          autoClose: false,
        });
      }
      void queryClient.invalidateQueries({ queryKey: ['giveaway-admin-draw'] });
    },
    onError: (err) => notifications.show({ title: 'Refund Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const handleRefundClick = async () => {
    setOpeningRefund(true);
    const { isSuccess } = await query.refetch();
    setOpeningRefund(false);
    if (isSuccess) {
      setConfirmRefundOpen(true);
    } else {
      notifications.show({ title: 'Refund unavailable', message: 'Could not load the current price and entries. Try again.', color: 'ptbError' });
    }
  };

  const resetMutation = useMutation({
    mutationFn: () => resetGiveaway(false),
    onSuccess: () => {
      setConfirmResetOpen(false);
      setLiveWinners([]);
      notifications.show({ title: 'Reset', message: 'Giveaway reset.', color: 'ptbInfo' });
      void queryClient.invalidateQueries({ queryKey: ['giveaway-admin-draw'] });
    },
    onError: (err) => notifications.show({ title: 'Reset Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  if (query.isLoading) {
    return (
      <Container fluid py="md">
        <Skeleton height={300} />
      </Container>
    );
  }

  if (!query.data) {
    return (
      <Container fluid py="md">
        <QueryErrorAlert title="Could not load giveaway draw state" error={query.error} onRetry={() => void query.refetch()} />
      </Container>
    );
  }

  const prize = livePrize ?? query.data.prize;
  const imageUrl = query.data.imageUrl;
  const pastWinners: GiveawayWinnerAdminDto[] = query.data.pastWinners;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group gap="xs">
          <Gift size={26} color="var(--ptb-primary)" />
          <Title order={2}>Draw Giveaway</Title>
          <HelpButton topic="giveaway-draw" />
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          <Group justify="center" gap="sm" wrap="wrap">
            <Button
              size="md"
              color="ptbSuccess"
              leftSection={<Dices size={18} />}
              loading={drawMutation.isPending}
              onClick={() => drawMutation.mutate()}
            >
              Draw Winner
            </Button>
            <Button
              size="md"
              leftSection={<Lock size={18} />}
              loading={closeMutation.isPending}
              onClick={() => closeMutation.mutate()}
            >
              Close Giveaway
            </Button>
            <Button
              size="md"
              color="ptbWarning"
              leftSection={<LockOpen size={18} />}
              loading={openMutation.isPending}
              onClick={() => openMutation.mutate()}
            >
              Re-open Giveaway
            </Button>
            <Button
              size="md"
              variant="default"
              leftSection={<Undo2 size={18} />}
              loading={openingRefund}
              onClick={() => void handleRefundClick()}
            >
              Close & Refund
            </Button>
            <Button
              size="md"
              color="ptbError"
              leftSection={<RotateCcw size={18} />}
              onClick={() => setConfirmResetOpen(true)}
            >
              Reset Giveaway
            </Button>
          </Group>
        </Card>

        {liveWinners.length > 0 && (
          <Card withBorder className="ptb-surface" padding="lg" style={{ border: '3px solid var(--ptb-success)' }}>
            <Stack gap="md">
              <Group justify="center" gap="xs">
                <Trophy size={26} color="var(--ptb-warning)" />
                <Title order={2} c="ptbSuccess">
                  WINNERS!
                </Title>
              </Group>
              <SimpleGrid cols={{ base: 1, sm: liveWinners.length === 1 ? 1 : 2, md: Math.min(3, liveWinners.length) }} spacing="md">
                {liveWinners.map((w, idx) => {
                  const username = w.username ?? w.Username ?? 'Winner';
                  const wPrize = w.prize ?? w.Prize ?? '';
                  const wTier = w.prizeTier ?? w.PrizeTier ?? '';
                  const following = Boolean(w.isFollowing ?? w.IsFollowing);
                  return (
                    <Card key={`${username}-${idx}`} withBorder padding="md" style={{ borderColor: 'var(--ptb-success)' }}>
                      <Stack gap="xs" align="center">
                        <Title order={3} c="ptbSuccess">{username}</Title>
                        <Divider w="100%" color="var(--ptb-divider)" />
                        <Group gap="xs"><Gift size={16} /><Text size="sm"><strong>Prize:</strong> {wPrize}</Text></Group>
                        <Group gap="xs"><Star size={16} /><Text size="sm"><strong>Tier:</strong> {wTier || '-'}</Text></Group>
                        <Group gap="xs"><Heart size={16} color={following ? 'var(--ptb-error)' : undefined} /><Text size="sm"><strong>Following:</strong> {following ? 'Yes' : 'No'}</Text></Group>
                      </Stack>
                    </Card>
                  );
                })}
              </SimpleGrid>
            </Stack>
          </Card>
        )}

        <Card withBorder className="ptb-surface" padding="lg">
          <Stack gap="sm" align="center">
            <Group gap="xs">
              <Trophy size={22} color="var(--ptb-warning)" />
              <Title order={4}>Current Prize</Title>
            </Group>
            <Title order={2} ta="center" style={{ color: 'var(--ptb-primary)' }}>
              {prize || 'No prize configured'}
            </Title>
            {imageUrl && (
              <Image src={imageUrl} alt={prize || 'Prize'} maw={560} mah={360} fit="contain" radius="md" />
            )}
          </Stack>
        </Card>

        <Accordion variant="contained">
          <Accordion.Item value="past">
            <Accordion.Control icon={<History size={16} />}>
              <Group gap="xs">
                <Text fw={600}>Past Winners</Text>
                <Badge size="xs" color="ptbInfo">{pastWinners.length}</Badge>
              </Group>
            </Accordion.Control>
            <Accordion.Panel>
              {pastWinners.length === 0 ? (
                <Text size="sm" c="dimmed">No past winners yet.</Text>
              ) : (
                <Table.ScrollContainer minWidth={480}>
                  <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <Table.Th>Winner</Table.Th>
                        <Table.Th>Prize</Table.Th>
                        <Table.Th>Date</Table.Th>
                        <Table.Th>Tier</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {pastWinners.map((w) => (
                        <Table.Tr key={w.id}>
                          <Table.Td><Text size="xs" fw={600}>{w.username}</Text></Table.Td>
                          <Table.Td><Text size="xs">{w.prize}</Text></Table.Td>
                          <Table.Td><Text size="xs">{new Date(w.winningDateUtc).toLocaleDateString()}</Text></Table.Td>
                          <Table.Td><Text size="xs">{w.prizeTier || '-'}</Text></Table.Td>
                        </Table.Tr>
                      ))}
                    </Table.Tbody>
                  </Table>
                </Table.ScrollContainer>
              )}
            </Accordion.Panel>
          </Accordion.Item>
        </Accordion>
      </Stack>

      <ConfirmDialog
        opened={confirmRefundOpen}
        title="Close & Refund"
        message={<>This closes the giveaway, removes all <strong>{query.data.entriesCount.toLocaleString()}</strong> entries from <strong>{query.data.entrantsCount.toLocaleString()}</strong> viewers and gives back <strong>{query.data.pointsPerEntry.toLocaleString()} {query.data.pointTypeName || 'points'}</strong> for each entry. If you changed the price or point type since people entered, set it back first.</>}
        confirmLabel="Close & Refund"
        confirmColor="ptbWarning"
        pending={refundMutation.isPending}
        onConfirm={() => refundMutation.mutate()}
        onClose={() => setConfirmRefundOpen(false)}
      />

      <ConfirmDialog
        opened={confirmResetOpen}
        title="Reset Giveaway"
        message={<>Are you sure you want to reset the giveaway? This clears all giveaway ticket entries and deletes all viewer balances for <strong>{query.data.pointTypeName || 'the selected giveaway currency'}</strong>, including balances shared with other games.</>}
        confirmLabel="Reset Giveaway"
        pending={resetMutation.isPending}
        onConfirm={() => resetMutation.mutate()}
        onClose={() => setConfirmResetOpen(false)}
      />
    </Container>
  );
}
