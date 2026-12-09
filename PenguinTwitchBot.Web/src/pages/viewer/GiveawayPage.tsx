import {
  Alert,
  Anchor,
  Button,
  Card,
  Container,
  Divider,
  Group,
  Image,
  NumberInput,
  Paper,
  SimpleGrid,
  Skeleton,
  Stack,
  Text,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertCircle,
  CheckCircle2,
  FileText,
  Gavel,
  Gem,
  Gift,
  Lock,
  LogIn,
  PowerOff,
  Send,
  Sparkles,
  Ticket,
  Trophy,
  Tv,
  Users,
} from 'lucide-react';
import { useEffect, useState } from 'react';
import {
  claimGiveawayBonus,
  enterGiveaway,
  fetchGiveawayState,
} from '../../api/client';
import { MarkdownContent } from '../../components/MarkdownContent';
import { useAppBootstrap } from '../../hooks/useAppBootstrap';
import { useSignalR } from '../../realtime/SignalRProvider';

export function GiveawayPage() {
  const queryClient = useQueryClient();
  const { status: signalRStatus, streamOnlineOverride } = useSignalR();
  const [enterAmount, setEnterAmount] = useState<number>(1);
  const [entryMessage, setEntryMessage] = useState<{ text: string; isError: boolean } | null>(null);

  const { isAuthenticated } = useAppBootstrap();

  const giveawayQuery = useQuery({
    queryKey: ['giveaway'],
    queryFn: ({ signal }) => fetchGiveawayState(signal),
    refetchInterval: 30 * 1000,
  });

  const data = giveawayQuery.data;
  const streamOnline =
    signalRStatus === 'connected'
      ? (streamOnlineOverride ?? data?.bonus.streamOnline ?? false)
      : (data?.bonus.streamOnline ?? false);

  useEffect(() => {
    if (data?.viewerEntry?.staleSession) {
      window.location.assign('/signout');
    }
  }, [data?.viewerEntry?.staleSession]);

  const enterMutation = useMutation({
    mutationFn: (amount: number) => enterGiveaway(amount),
    onSuccess: (res) => {
      setEntryMessage({ text: res.message, isError: false });
      notifications.show({ title: 'Entered Giveaway', message: res.message, color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['giveaway'] });
    },
    onError: (err) => {
      const msg = err instanceof Error ? err.message : 'Unable to enter giveaway.';
      setEntryMessage({ text: msg, isError: true });
    },
  });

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

  if (giveawayQuery.isLoading) {
    return (
      <Container size="xl" py="sm">
        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="md">
          <Skeleton height={320} />
          <Skeleton height={320} />
        </SimpleGrid>
      </Container>
    );
  }

  if (giveawayQuery.isError || !data) {
    return (
      <Container size="md" py="md">
        <Alert color="ptbError" icon={<AlertCircle size={18} />} title="Could not load giveaway">
          {giveawayQuery.error instanceof Error ? giveawayQuery.error.message : 'Unexpected error'}
        </Alert>
      </Container>
    );
  }

  if (!data.featureEnabled) {
    return (
      <Container size="md" py="md">
        <Alert color="ptbWarning" icon={<PowerOff size={18} />} title="Giveaways Disabled">
          Giveaways are currently disabled by the streamer.
        </Alert>
      </Container>
    );
  }

  const viewer = data.viewerEntry;
  const maxEntries = viewer ? Math.min(viewer.maxAffordableEntries, 1_000_000) : 0;

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="md">
          <Stack gap="md">
            {data.bonus.enabled && (
              <Card withBorder className="ptb-surface" padding="md">
                <Stack gap="sm">
                  <Group gap="xs">
                    <Sparkles size={20} color="var(--ptb-warning)" />
                    <Text fw={600} size="lg">
                      Bonus {data.bonus.pointTypeName}
                    </Text>
                  </Group>
                  <Divider color="var(--ptb-divider)" />
                  <Text size="sm">
                    Click once per stream while LIVE to claim your bonus {data.bonus.pointTypeName.toLowerCase()}!
                  </Text>
                  {!isAuthenticated ? (
                    <Button component="a" href="/signin?r=%2Fgiveaway" leftSection={<LogIn size={16} />} fullWidth>
                      Sign In to Claim Bonus
                    </Button>
                  ) : !streamOnline ? (
                    <Alert color="ptbInfo" icon={<PowerOff size={16} />}>
                      Stream is currently offline. Come back when live!
                    </Alert>
                  ) : data.bonus.alreadyClaimed ? (
                    <Alert color="ptbSuccess" icon={<CheckCircle2 size={16} />}>
                      Bonus claimed! Come back next stream for more.
                    </Alert>
                  ) : (
                    <Button
                      color="ptbSuccess"
                      fullWidth
                      loading={bonusMutation.isPending}
                      onClick={() => bonusMutation.mutate()}
                    >
                      Claim Bonus {data.bonus.pointTypeName}
                    </Button>
                  )}
                </Stack>
              </Card>
            )}

            <SimpleGrid cols={2} spacing="sm">
              <Card withBorder className="ptb-surface ptb-stat-card" padding="md">
                <Stack align="center" gap={4}>
                  <Users size={22} color="var(--ptb-info)" />
                  <Title order={2} style={{ color: 'var(--ptb-info)' }}>
                    {data.entrantsCount.toLocaleString()}
                  </Title>
                  <Text size="xs" c="dimmed" ta="center">
                    Participants
                  </Text>
                </Stack>
              </Card>
              <Card withBorder className="ptb-surface ptb-stat-card" padding="md">
                <Stack align="center" gap={4}>
                  <Ticket size={22} color="var(--ptb-success)" />
                  <Title order={2} style={{ color: 'var(--ptb-success)' }}>
                    {data.entriesCount.toLocaleString()}
                  </Title>
                  <Text size="xs" c="dimmed" ta="center">
                    Total {data.pointTypeName} Entered
                  </Text>
                </Stack>
              </Card>
            </SimpleGrid>

            {isAuthenticated && viewer ? (
              <>
                <Card withBorder className="ptb-surface" padding="md">
                  <SimpleGrid cols={viewer.pointsPerEntry > 1 ? 3 : 2} spacing="xs">
                    <Stack align="center" gap={2}>
                      <Text fw={700} size="xl">
                        {viewer.availablePoints.toLocaleString()}
                      </Text>
                      <Text size="xs" c="dimmed" ta="center">
                        {data.pointTypeName} Available
                      </Text>
                    </Stack>
                    {viewer.pointsPerEntry > 1 && (
                      <Stack align="center" gap={2}>
                        <Text fw={700} size="xl">
                          {viewer.maxAffordableEntries.toLocaleString()}
                        </Text>
                        <Text size="xs" c="dimmed" ta="center">
                          Max Entries ({viewer.pointsPerEntry} each)
                        </Text>
                      </Stack>
                    )}
                    <Stack align="center" gap={2}>
                      <Text fw={700} size="xl">
                        {viewer.userEntries.toLocaleString()}
                      </Text>
                      <Text size="xs" c="dimmed" ta="center">
                        Already Entered
                      </Text>
                    </Stack>
                  </SimpleGrid>
                </Card>

                <Card withBorder className="ptb-surface" padding="md">
                  <Stack gap="sm">
                    <Text fw={600} size="lg">
                      Enter Giveaway
                    </Text>
                    {data.isClosed ? (
                      <Alert color="ptbWarning" icon={<Lock size={16} />}>
                        Giveaway is currently closed. Please wait for the next giveaway to open.
                      </Alert>
                    ) : (
                      <>
                        <NumberInput
                          label={
                            viewer.pointsPerEntry > 1
                              ? `Entries (${viewer.pointsPerEntry} ${data.pointTypeName} each)`
                              : `Number of ${data.pointTypeName} to Enter`
                          }
                          min={1}
                          max={Math.max(1, maxEntries)}
                          allowDecimal={false}
                          value={enterAmount}
                          onChange={(v) => {
                            if (typeof v === 'number' && Number.isFinite(v)) {
                              setEnterAmount(Math.trunc(v));
                            } else {
                              setEnterAmount(1);
                            }
                          }}
                          disabled={enterMutation.isPending || maxEntries <= 0}
                        />
                        {maxEntries > 0 ? (
                          <Group gap="xs">
                            <Text size="xs" c="dimmed">
                              Quick Select:
                            </Text>
                            <Button size="compact-xs" variant="outline" onClick={() => setEnterAmount(1)}>
                              1
                            </Button>
                            {maxEntries > 2 && (
                              <Button
                                size="compact-xs"
                                variant="outline"
                                onClick={() => setEnterAmount(Math.ceil(maxEntries / 2))}
                              >
                                Half
                              </Button>
                            )}
                            <Button size="compact-xs" variant="light" onClick={() => setEnterAmount(maxEntries)}>
                              Max
                            </Button>
                          </Group>
                        ) : (
                          <Alert color="ptbInfo">
                            You need {viewer.pointsPerEntry} {data.pointTypeName} for your first entry.
                          </Alert>
                        )}
                        <Text size="xs" c="dimmed">
                          Total cost: {(enterAmount * viewer.pointsPerEntry).toLocaleString()} {data.pointTypeName}
                        </Text>
                        <Button
                          fullWidth
                          leftSection={<Send size={16} />}
                          loading={enterMutation.isPending}
                          disabled={maxEntries <= 0 || !Number.isInteger(enterAmount) || enterAmount < 1}
                          onClick={() => {
                            if (!Number.isInteger(enterAmount) || enterAmount < 1) {
                              setEntryMessage({ text: 'Please enter a valid whole number of entries.', isError: true });
                              return;
                            }
                            enterMutation.mutate(enterAmount);
                          }}
                        >
                          Enter Giveaway
                        </Button>
                      </>
                    )}
                    {entryMessage && (
                      <Alert color={entryMessage.isError ? 'ptbError' : 'ptbSuccess'}>
                        {entryMessage.text}
                      </Alert>
                    )}
                  </Stack>
                </Card>
              </>
            ) : (
              <Card withBorder className="ptb-surface" padding="lg">
                <Stack align="center" gap="sm">
                  <Text fw={600} size="lg">
                    Sign in to participate
                  </Text>
                  <Button component="a" href="/signin?r=%2Fgiveaway" leftSection={<LogIn size={16} />} fullWidth>
                    Sign In with Twitch
                  </Button>
                  {data.broadcasterName && (
                    <Anchor href={`https://twitch.tv/subs/${data.broadcasterName}`} target="_blank" rel="noreferrer" size="sm">
                      Subscribe to earn more {data.pointTypeName}
                    </Anchor>
                  )}
                  <Anchor href="#howtoearn" size="sm">
                    How to earn {data.pointTypeName}
                  </Anchor>
                </Stack>
              </Card>
            )}
          </Stack>

          <Card withBorder className="ptb-surface" padding="lg">
            <Stack align="center" gap="md">
              <Gift size={32} color="var(--ptb-primary)" />
              <Title order={2} ta="center">
                Current Giveaway
              </Title>
              <Divider w="100%" color="var(--ptb-divider)" />
              {data.prize ? (
                <>
                  <Title order={3} ta="center">
                    {data.prize}
                  </Title>
                  {data.imageUrl && (
                    <Image src={data.imageUrl} alt={data.prize} radius="md" mah={340} fit="contain" />
                  )}
                </>
              ) : (
                <Text size="sm" c="dimmed">
                  No giveaway prize is currently listed.
                </Text>
              )}
              {data.prizeAdditionalDetailsHtml && (
                <Paper
                  p="sm"
                  radius="sm"
                  w="100%"
                  style={{ backgroundColor: 'rgba(255, 255, 255, 0.05)' }}
                >
                  <MarkdownContent html={data.prizeAdditionalDetailsHtml} style={{ width: '100%' }} />
                </Paper>
              )}
            </Stack>
          </Card>
        </SimpleGrid>

        <Card id="howtoearn" withBorder className="ptb-surface" padding="lg">
          <Stack gap="sm">
            <Group gap="xs">
              <Trophy size={22} color="var(--ptb-success)" />
              <Title order={4}>How to Earn {data.pointTypeName}</Title>
            </Group>
            {data.twitchEventsBonusEnabled && (
              <>
                <Divider color="var(--ptb-divider)" />
                <Text fw={600} size="md" style={{ color: 'var(--ptb-primary)' }}>
                  Instant Rewards
                </Text>
                <Stack gap={6}>
                  <Group gap="xs" wrap="nowrap">
                    <Tv size={16} color="var(--ptb-secondary)" />
                    <Text size="sm">
                      <strong>{data.ticketsPerSub} {data.pointTypeName}</strong> for every subscription
                    </Text>
                  </Group>
                  <Group gap="xs" wrap="nowrap">
                    <Gift size={16} color="var(--ptb-secondary)" />
                    <Text size="sm">
                      <strong>{data.ticketsPerSub} {data.pointTypeName}</strong> for every gifted sub
                    </Text>
                  </Group>
                  <Group gap="xs" wrap="nowrap">
                    <Gem size={16} color="var(--ptb-secondary)" />
                    <Text size="sm">
                      <strong>{data.bitsPer100} {data.pointTypeName}</strong> per 100 bits cheered
                    </Text>
                  </Group>
                </Stack>
              </>
            )}
            {data.passiveEarningsHtml && (
              <>
                <Text fw={600} size="md" mt="xs" style={{ color: 'var(--ptb-primary)' }}>
                  Passive Earnings
                </Text>
                <MarkdownContent html={data.passiveEarningsHtml} />
              </>
            )}
          </Stack>
        </Card>

        {(data.rulesHtml || data.cooldownsHtml) && (
          <Card withBorder className="ptb-surface" padding="lg">
            <Stack gap="sm">
              <Group gap="xs">
                <Gavel size={22} color="var(--ptb-warning)" />
                <Title order={4}>Giveaway Rules</Title>
              </Group>
              <Divider color="var(--ptb-divider)" />
              {data.rulesHtml && <MarkdownContent html={data.rulesHtml} />}
              {data.cooldownsHtml && (
                <>
                  <Text fw={600} size="md" mt="xs" style={{ color: 'var(--ptb-primary)' }}>
                    Prize Tiers &amp; Cooldowns
                  </Text>
                  <MarkdownContent html={data.cooldownsHtml} />
                </>
              )}
            </Stack>
          </Card>
        )}

        {data.termsHtml && (
          <Card withBorder className="ptb-surface" padding="lg">
            <Stack gap="sm">
              <Group gap="xs">
                <FileText size={22} color="var(--ptb-info)" />
                <Title order={4}>Terms &amp; Conditions</Title>
              </Group>
              <Divider color="var(--ptb-divider)" />
              <MarkdownContent html={data.termsHtml} />
            </Stack>
          </Card>
        )}
      </Stack>
    </Container>
  );
}
