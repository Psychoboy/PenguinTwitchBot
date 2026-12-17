import {
  Alert,
  Badge,
  Button,
  Card,
  Code,
  Container,
  Grid,
  Group,
  NumberInput,
  Paper,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Text,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertCircle,
  ChevronRight,
  Gamepad2,
  Palette,
  Scale,
  Settings,
  SlidersHorizontal,
  Ticket,
  VolumeX,
  Zap,
} from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  fetchGamesHub,
  resetGamePacingGap,
  updateGamePacing,
  type GameHubItemDto,
  type GamePacingDto,
} from '../../../api/gamesAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { HelpButton } from '../../../components/help/HelpButton';

const SPA_GAME_ROUTES = new Set([
  '/games',
  '/games/chat-settings',
  '/games/raffles',
  '/games/themes',
  '/games/parachute',
  '/games/plinko',
  '/games/balloon',
  '/games/curling',
  '/games/golf',
  '/games/racing',
  '/games/platform',
  '/games/ufoclaw',
  '/games/starship',
  '/wheelspin',
]);

function isSpaRoute(route: string): boolean {
  const path = route.split('?')[0].toLowerCase();
  return SPA_GAME_ROUTES.has(path);
}

export function GamesHubPage() {
  const queryClient = useQueryClient();
  const [countdownOffset, setCountdownOffset] = useState(0);
  const desiredPacingRef = useRef<Omit<GamePacingDto, 'remainingGapSeconds'> | null>(null);
  const pacingInFlightRef = useRef(false);
  const pacingNeedsFlushRef = useRef(false);
  const modeChangedNoticeRef = useRef<string | null>(null);

  const hubQuery = useQuery({
    queryKey: ['admin-games-hub'],
    queryFn: ({ signal }) => fetchGamesHub(signal),
    refetchInterval: (query) =>
      (query.state.data?.pacing.remainingGapSeconds ?? 0) > 0 ? 5000 : 15000,
  });

  const data = hubQuery.data;
  const serverRemaining = data?.pacing.remainingGapSeconds ?? 0;
  const dataUpdatedAt = hubQuery.dataUpdatedAt;

  useEffect(() => {
    const resetTimer = window.setTimeout(() => setCountdownOffset(0), 0);
    if (serverRemaining <= 0) {
      return () => window.clearTimeout(resetTimer);
    }
    const interval = window.setInterval(() => {
      setCountdownOffset((prev) => prev + 1);
    }, 1000);
    return () => {
      window.clearTimeout(resetTimer);
      window.clearInterval(interval);
    };
  }, [serverRemaining, dataUpdatedAt]);

  const effectiveRemaining = Math.max(0, serverRemaining - countdownOffset);

  const pacingMutation = useMutation({
    mutationFn: (next: Omit<GamePacingDto, 'remainingGapSeconds'>) => updateGamePacing(next),
    onSuccess: (updated) => {
      if (!pacingNeedsFlushRef.current) {
        desiredPacingRef.current = null;
        queryClient.setQueryData(['admin-games-hub'], (prev: typeof data) =>
          prev ? { ...prev, pacing: updated } : prev,
        );
      }
      if (modeChangedNoticeRef.current) {
        const modeLabel = modeChangedNoticeRef.current;
        modeChangedNoticeRef.current = null;
        notifications.show({
          color: 'ptbSuccess',
          message: `Stream Chat Mode set to ${modeLabel}.`,
        });
      }
    },
    onError: (err) => {
      desiredPacingRef.current = null;
      pacingNeedsFlushRef.current = false;
      modeChangedNoticeRef.current = null;
      void queryClient.invalidateQueries({ queryKey: ['admin-games-hub'] });
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to update pacing settings.',
      });
    },
    onSettled: () => {
      pacingInFlightRef.current = false;
      if (pacingNeedsFlushRef.current && desiredPacingRef.current) {
        pacingNeedsFlushRef.current = false;
        pacingInFlightRef.current = true;
        pacingMutation.mutate(desiredPacingRef.current);
      }
    },
  });

  const resetGapMutation = useMutation({
    mutationFn: resetGamePacingGap,
    onSuccess: (updated) => {
      queryClient.setQueryData(['admin-games-hub'], (prev: typeof data) =>
        prev ? { ...prev, pacing: updated } : prev,
      );
      notifications.show({ color: 'ptbInfo', message: 'Global quiet gap reset.' });
    },
    onError: (err) => {
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to reset gap.',
      });
    },
  });

  const applyPacingPatch = (patch: Partial<Omit<GamePacingDto, 'remainingGapSeconds'>>) => {
    if (!data) return;
    const base = desiredPacingRef.current ?? {
      pacingMode: data.pacing.pacingMode,
      globalMinigameGapSeconds: data.pacing.globalMinigameGapSeconds,
      suppressCooldownChatMessages: data.pacing.suppressCooldownChatMessages,
      suppressAutomatedPointAddChatMessages: data.pacing.suppressAutomatedPointAddChatMessages,
    };
    const next: Omit<GamePacingDto, 'remainingGapSeconds'> = {
      pacingMode: patch.pacingMode ?? base.pacingMode,
      globalMinigameGapSeconds: patch.globalMinigameGapSeconds ?? base.globalMinigameGapSeconds,
      suppressCooldownChatMessages:
        patch.suppressCooldownChatMessages ?? base.suppressCooldownChatMessages,
      suppressAutomatedPointAddChatMessages:
        patch.suppressAutomatedPointAddChatMessages ?? base.suppressAutomatedPointAddChatMessages,
    };
    if (patch.pacingMode && patch.pacingMode !== base.pacingMode) {
      modeChangedNoticeRef.current = patch.pacingMode;
    }
    desiredPacingRef.current = next;
    queryClient.setQueryData(['admin-games-hub'], (prev: typeof data) =>
      prev ? { ...prev, pacing: { ...prev.pacing, ...next } } : prev,
    );
    if (pacingInFlightRef.current) {
      pacingNeedsFlushRef.current = true;
    } else {
      pacingInFlightRef.current = true;
      pacingMutation.mutate(next);
    }
  };

  const renderGameCard = (game: GameHubItemDto, buttonLabel: string) => {
    const spa = isSpaRoute(game.route);
    return (
      <Card
        key={game.id}
        withBorder
        padding="md"
        radius="sm"
        className="ptb-surface"
        style={{ display: 'flex', flexDirection: 'column', height: '100%' }}
      >
        <Stack gap="xs" style={{ flex: 1 }}>
          <Group justify="space-between" align="center" wrap="nowrap" gap="xs">
            <Text fw={700} size="sm" truncate>
              {game.title}
            </Text>
            <Badge size="xs" variant="outline" color={game.enabled ? 'ptbSuccess' : 'gray'}>
              {game.enabled ? 'Enabled' : 'Disabled'}
            </Badge>
          </Group>
          <Text size="xs" c="dimmed" style={{ flex: 1 }}>
            {game.description}
          </Text>
          <Text size="xs">
            Command: <Code>{game.commandLabel}</Code>
          </Text>
          {spa ? (
            <Button
              component={Link}
              to={game.route}
              variant="outline"
              size="xs"
              leftSection={<Settings size={13} />}
              fullWidth
            >
              {buttonLabel}
            </Button>
          ) : (
            <Button
              component="a"
              href={game.route}
              variant="outline"
              size="xs"
              leftSection={<Settings size={13} />}
              fullWidth
            >
              {buttonLabel}
            </Button>
          )}
        </Stack>
      </Card>
    );
  };

  const overlayGames = data?.games.filter((g) => g.kind === 'Overlay') ?? [];
  const chatGames = data?.games.filter((g) => g.kind === 'Chat') ?? [];

  return (
    <AdminAccessGuard>
      <Container fluid px="md" py="sm">
        <Stack gap="lg">
          <Group gap="sm" align="center">
            <Gamepad2 size={28} color="var(--ptb-primary)" />
            <div>
              <Title order={2}>Games</Title>
              <Text size="xs" c="dimmed">
                Manage overlay games, chat games, and stream chat pacing.
              </Text>
            </div>
            <HelpButton topic="games-hub" />
          </Group>

          {hubQuery.isLoading ? (
            <Stack gap="sm">
              <Skeleton height={130} />
              <Skeleton height={240} />
            </Stack>
          ) : !data ? (
            <Alert color="ptbError" icon={<AlertCircle size={16} />}>
              <Group justify="space-between" gap="xs">
                <Text size="sm">
                  {hubQuery.error instanceof Error
                    ? hubQuery.error.message
                    : 'Failed to load Games Hub.'}
                </Text>
                <Button size="xs" variant="light" color="ptbError" onClick={() => void hubQuery.refetch()}>
                  Retry
                </Button>
              </Group>
            </Alert>
          ) : (
            <>
              <Paper withBorder p="md" radius="sm" className="ptb-surface">
                <Stack gap="md">
                  <Group justify="space-between" align="center" wrap="wrap" gap="sm">
                    <Group gap="xs">
                      <SlidersHorizontal size={20} color="var(--ptb-primary)" />
                      <div>
                        <Text fw={700} size="md">Chat Noise &amp; Game Pacing</Text>
                        <Text size="xs" c="dimmed">
                          Control automated game pacing and bot chat replies.
                        </Text>
                      </div>
                    </Group>

                    <Button.Group>
                      <Button
                        size="xs"
                        color={data.pacing.pacingMode === 'Quiet' ? 'ptbWarning' : 'gray'}
                        variant={data.pacing.pacingMode === 'Quiet' ? 'filled' : 'outline'}
                        leftSection={<VolumeX size={13} />}
                        onClick={() => applyPacingPatch({ pacingMode: 'Quiet' })}
                      >
                        Quiet
                      </Button>
                      <Button
                        size="xs"
                        color={data.pacing.pacingMode === 'Normal' ? 'ptbPrimary' : 'gray'}
                        variant={data.pacing.pacingMode === 'Normal' ? 'filled' : 'outline'}
                        leftSection={<Scale size={13} />}
                        onClick={() => applyPacingPatch({ pacingMode: 'Normal' })}
                      >
                        Normal
                      </Button>
                      <Button
                        size="xs"
                        color={data.pacing.pacingMode === 'Blitz' ? 'ptbSuccess' : 'gray'}
                        variant={data.pacing.pacingMode === 'Blitz' ? 'filled' : 'outline'}
                        leftSection={<Zap size={13} />}
                        onClick={() => applyPacingPatch({ pacingMode: 'Blitz' })}
                      >
                        Blitz (BRB)
                      </Button>
                    </Button.Group>
                  </Group>

                  <Grid align="center" gap="md">
                    <Grid.Col span={{ base: 12, sm: 4, md: 3 }}>
                      <NumberInput
                        size="xs"
                        label="Global Quiet Gap (seconds)"
                        description="Minimum gap between timed games in Normal mode (0 = off)"
                        min={0}
                        max={7200}
                        allowDecimal={false}
                        value={data.pacing.globalMinigameGapSeconds}
                        onChange={(v) => {
                          if (typeof v === 'number' && Number.isFinite(v)) {
                            applyPacingPatch({ globalMinigameGapSeconds: Math.max(0, Math.min(7200, Math.round(v))) });
                          }
                        }}
                      />
                    </Grid.Col>
                    <Grid.Col span={{ base: 12, sm: 4, md: 3 }}>
                      <Stack gap={4}>
                        <Switch
                          size="xs"
                          label="Suppress Built-in / Game Cooldown Replies"
                          checked={data.pacing.suppressCooldownChatMessages}
                          onChange={(e) =>
                            applyPacingPatch({ suppressCooldownChatMessages: e.currentTarget.checked })
                          }
                        />
                        <Text size="11px" c="dimmed">
                          Action commands still use their own Say Cooldown setting.
                        </Text>
                      </Stack>
                    </Grid.Col>
                    <Grid.Col span={{ base: 12, sm: 4, md: 3 }}>
                      <Switch
                        size="xs"
                        label="Suppress Automated Point-Add Replies"
                        checked={data.pacing.suppressAutomatedPointAddChatMessages}
                        onChange={(e) =>
                          applyPacingPatch({
                            suppressAutomatedPointAddChatMessages: e.currentTarget.checked,
                          })
                        }
                      />
                    </Grid.Col>
                    <Grid.Col span={{ base: 12, md: 3 }}>
                      <Group gap="xs" wrap="wrap">
                        {effectiveRemaining > 0 ? (
                          <>
                            <Badge variant="outline" color="ptbInfo">
                              Next auto game in {effectiveRemaining}s
                            </Badge>
                            <Button
                              size="compact-xs"
                              variant="subtle"
                              loading={resetGapMutation.isPending}
                              onClick={() => resetGapMutation.mutate()}
                            >
                              Reset Gap
                            </Button>
                          </>
                        ) : (
                          <Badge variant="outline" color="ptbSuccess">
                            Ready ({data.pacing.pacingMode})
                          </Badge>
                        )}
                      </Group>
                    </Grid.Col>
                  </Grid>
                </Stack>
              </Paper>

              <Stack gap="xs">
                <Group gap="xs">
                  <Title order={4}>Overlay Games</Title>
                  <Badge variant="outline" size="sm">{overlayGames.length}</Badge>
                </Group>
                <SimpleGrid cols={{ base: 1, sm: 2, lg: 3, xl: 4 }} spacing="sm">
                  {overlayGames.map((g) => renderGameCard(g, 'Manage game'))}
                </SimpleGrid>
              </Stack>

              <Stack gap="xs">
                <Group gap="xs">
                  <Title order={4}>Chat Games</Title>
                  <Badge variant="outline" size="sm">{chatGames.length}</Badge>
                </Group>
                <SimpleGrid cols={{ base: 1, sm: 2, lg: 3, xl: 4 }} spacing="sm">
                  {chatGames.map((g) => renderGameCard(g, 'Game settings'))}
                </SimpleGrid>

                <Paper withBorder p="md" radius="sm" mt="xs" className="ptb-surface">
                  <Group justify="space-between" align="center" wrap="wrap" gap="sm">
                    <Group gap="sm">
                      <Ticket size={20} color="var(--ptb-primary)" />
                      <div>
                        <Text fw={700} size="sm">Raffle Defaults</Text>
                        <Text size="xs" c="dimmed">
                          Set default point types for saved raffle actions.
                        </Text>
                      </div>
                    </Group>
                    <Button
                      component={Link}
                      to="/games/raffles"
                      variant="outline"
                      size="xs"
                      leftSection={<Settings size={13} />}
                    >
                      Manage raffle defaults
                    </Button>
                  </Group>
                </Paper>
              </Stack>

              {data.dropGamesEnabled && (
                <Paper withBorder p="sm" radius="sm" className="ptb-surface">
                  <Group justify="space-between" align="center">
                    <Group gap="xs">
                      <Palette size={18} color="var(--ptb-secondary)" />
                      <Text fw={600} size="sm">Themes &amp; Assets</Text>
                    </Group>
                    <Button
                      component={Link}
                      to="/games/themes"
                      variant="subtle"
                      size="xs"
                      rightSection={<ChevronRight size={14} />}
                    >
                      Manage themes
                    </Button>
                  </Group>
                </Paper>
              )}
            </>
          )}
        </Stack>
      </Container>
    </AdminAccessGuard>
  );
}
