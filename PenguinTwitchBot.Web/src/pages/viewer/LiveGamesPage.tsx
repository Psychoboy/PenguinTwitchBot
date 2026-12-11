import {
  ActionIcon,
  Alert,
  Autocomplete,
  Badge,
  Button,
  Card,
  Container,
  Group,
  Modal,
  SimpleGrid,
  Skeleton,
  Stack,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertCircle,
  ExternalLink,
  Fish,
  Gamepad2,
  LogIn,
  RefreshCw,
  Rocket,
  Smile,
  Ticket,
} from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import { Link, useLocation } from 'react-router-dom';
import {
  castFishingLine,
  enterRaffle,
  fetchLiveGameEmotes,
  fetchLiveGamesSnapshot,
  joinDropGame,
  joinStarship,
  syncLiveGameEmotes,
  voteStarship,
} from '../../api/liveGamesApi';
import { useAppBootstrap } from '../../hooks/useAppBootstrap';

const EMOTE_STORAGE_KEY = 'ptb_live_game_emotes';

function loadSavedEmotes(): Record<string, string> {
  try {
    const raw = window.localStorage.getItem(EMOTE_STORAGE_KEY);
    if (!raw) return {};
    const parsed = JSON.parse(raw);
    if (parsed && typeof parsed === 'object' && !Array.isArray(parsed)) {
      const result: Record<string, string> = {};
      for (const [key, val] of Object.entries(parsed)) {
        if (typeof val === 'string') {
          result[key] = val;
        }
      }
      return result;
    }
  } catch {
    // Ignore storage read errors
  }
  return {};
}

function saveEmotePreference(gameType: string, value: string): void {
  try {
    const current = loadSavedEmotes();
    if (value.trim()) {
      current[gameType] = value;
    } else {
      delete current[gameType];
    }
    window.localStorage.setItem(EMOTE_STORAGE_KEY, JSON.stringify(current));
  } catch {
    // Ignore storage write errors
  }
}

function formatSeconds(sec: number): string {
  const s = Math.max(0, Math.floor(sec));
  if (s < 60) return `${s}s`;
  const m = Math.floor(s / 60);
  const rem = s % 60;
  return `${m}m ${rem}s`;
}

function EmotePickerInput({
  value,
  onChange,
  disabled,
}: {
  value: string;
  onChange: (next: string) => void;
  disabled: boolean;
}) {
  const [debounced] = useDebouncedValue(value, 120);
  const emotesQuery = useQuery({
    queryKey: ['live-games-emotes', debounced],
    queryFn: ({ signal }) => fetchLiveGameEmotes(debounced, 100, signal),
    staleTime: 60 * 1000,
    placeholderData: (prev) => prev,
  });

  const emoteMap = useMemo(() => {
    const map = new Map<string, string>();
    for (const item of emotesQuery.data?.items ?? []) {
      map.set(item.name, item.url);
    }
    return map;
  }, [emotesQuery.data?.items]);

  const options = useMemo(
    () => (emotesQuery.data?.items ?? []).map((e) => e.name),
    [emotesQuery.data?.items]
  );

  const selectedUrl = emoteMap.get(value);

  return (
    <Autocomplete
      size="xs"
      placeholder="Search emote (optional)"
      value={value}
      onChange={onChange}
      data={options}
      limit={100}
      maxDropdownHeight={320}
      clearable
      disabled={disabled}
      leftSection={
        selectedUrl ? (
          <img src={selectedUrl} alt={value} style={{ width: 18, height: 18, objectFit: 'contain' }} />
        ) : undefined
      }
      renderOption={({ option }) => {
        const url = emoteMap.get(option.value);
        return (
          <Group gap="xs" wrap="nowrap">
            {url && (
              <img src={url} alt={option.value} style={{ width: 20, height: 20, objectFit: 'contain' }} />
            )}
            <Text size="sm">{option.value}</Text>
          </Group>
        );
      }}
    />
  );
}

export function LiveGamesPage() {
  return (
    <Container fluid py="sm">
      <LiveGamesPanel />
    </Container>
  );
}

export function LiveGamesPanel({ compact = false, title }: { compact?: boolean; title?: string | null }) {
  const location = useLocation();
  const queryClient = useQueryClient();
  const [now, setNow] = useState(() => Date.now());
  const [lastFishMessage, setLastFishMessage] = useState<string | null>(null);
  const [gameInputs, setGameInputs] = useState<Record<string, string>>(() => loadSavedEmotes());
  const [pendingRisk, setPendingRisk] = useState<{
    choiceId: string;
    message: string;
  } | null>(null);

  const { isAuthenticated } = useAppBootstrap();

  const snapshotQuery = useQuery({
    queryKey: ['live-games'],
    queryFn: ({ signal }) => fetchLiveGamesSnapshot(signal),
    refetchInterval: 3000,
    refetchIntervalInBackground: true,
  });

  const snapshot = snapshotQuery.data;
  const elapsedSeconds = snapshot ? Math.max(0, Math.floor((now - snapshotQuery.dataUpdatedAt) / 1000)) : 0;

  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(timer);
  }, []);

  // Trigger an immediate refresh when any active countdown hits zero
  useEffect(() => {
    if (!snapshot || elapsedSeconds <= 0) return;
    const fishingExpired =
      (snapshot.fishingCooldown?.remainingSeconds ?? 0) > 0 &&
      (snapshot.fishingCooldown?.remainingSeconds ?? 0) - elapsedSeconds === 0;
    const dropExpired = snapshot.activeDropGames.some(
      (g) =>
        (g.remainingSeconds > 0 && g.remainingSeconds - elapsedSeconds === 0) ||
        (g.closeRemainingSeconds > 0 && g.closeRemainingSeconds - elapsedSeconds === 0)
    );
    const raffleExpired = snapshot.activeRaffles.some(
      (r) => r.closeRemainingSeconds > 0 && r.closeRemainingSeconds - elapsedSeconds === 0
    );
    const ship = snapshot.starship;
    const shipExpired =
      !!ship?.isActive &&
      ((ship.boardingRemainingSeconds > 0 && ship.boardingRemainingSeconds - elapsedSeconds === 0) ||
        (ship.voteRemainingSeconds > 0 && ship.voteRemainingSeconds - elapsedSeconds === 0) ||
        (ship.nextEventRemainingSeconds > 0 && ship.nextEventRemainingSeconds - elapsedSeconds === 0));

    if (fishingExpired || dropExpired || raffleExpired || shipExpired) {
      void queryClient.invalidateQueries({ queryKey: ['live-games'] });
    }
  }, [elapsedSeconds, snapshot, queryClient]);

  const syncEmotesMutation = useMutation({
    mutationFn: syncLiveGameEmotes,
    onSuccess: (res) => {
      notifications.show({
        title: 'Emote Sync',
        message: res.message,
        color: res.success ? 'ptbSuccess' : 'ptbInfo',
      });
      void queryClient.invalidateQueries({ queryKey: ['live-games-emotes'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Emote Sync Failed',
        message: err instanceof Error ? err.message : 'Could not sync emotes right now.',
        color: 'ptbError',
      });
    },
  });

  const castMutation = useMutation({
    mutationFn: castFishingLine,
    onSuccess: (res) => {
      setLastFishMessage(res.message);
      notifications.show({
        title: res.success ? 'Cast Result' : 'Fishing',
        message: res.message,
        color: res.success ? 'ptbSuccess' : 'ptbWarning',
      });
      void queryClient.invalidateQueries({ queryKey: ['live-games'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Fishing Error',
        message: err instanceof Error ? err.message : 'Unable to cast line.',
        color: 'ptbError',
      });
    },
  });

  const joinDropMutation = useMutation({
    mutationFn: ({
      gameType,
      inputParam,
    }: {
      gameType: string;
      inputParam?: string;
      supportsEmoteInput?: boolean;
    }) => joinDropGame(gameType, inputParam),
    onSuccess: (res, vars) => {
      if (res.success && !vars.supportsEmoteInput) {
        setGameInputs((prev) => ({ ...prev, [vars.gameType]: '' }));
      }
      notifications.show({
        title: res.success ? 'Joined Game' : 'Game Entry',
        message: res.message,
        color: res.success ? 'ptbSuccess' : 'ptbWarning',
      });
      void queryClient.invalidateQueries({ queryKey: ['live-games'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Game Entry Error',
        message: err instanceof Error ? err.message : 'Unable to join game.',
        color: 'ptbError',
      });
    },
  });

  const enterRaffleMutation = useMutation({
    mutationFn: (raffleKey: string) => enterRaffle(raffleKey),
    onSuccess: (res) => {
      notifications.show({
        title: res.success ? 'Entered Raffle' : 'Raffle',
        message: res.message,
        color: res.success ? 'ptbSuccess' : 'ptbWarning',
      });
      void queryClient.invalidateQueries({ queryKey: ['live-games'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Raffle Error',
        message: err instanceof Error ? err.message : 'Unable to enter raffle.',
        color: 'ptbError',
      });
    },
  });

  const joinStarshipMutation = useMutation({
    mutationFn: joinStarship,
    onSuccess: (res) => {
      notifications.show({
        title: res.success ? 'Starship Crew' : 'Starship',
        message: res.message,
        color: res.success ? 'ptbSuccess' : 'ptbWarning',
      });
      void queryClient.invalidateQueries({ queryKey: ['live-games'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Starship Error',
        message: err instanceof Error ? err.message : 'Unable to board Starship.',
        color: 'ptbError',
      });
    },
  });

  const voteStarshipMutation = useMutation({
    mutationFn: ({ choiceId, confirmRisk }: { choiceId: string; confirmRisk?: boolean }) =>
      voteStarship(choiceId, confirmRisk),
    onSuccess: (res, vars) => {
      if (res.requiresRiskConfirmation && !vars.confirmRisk) {
        setPendingRisk({ choiceId: vars.choiceId, message: res.message });
        return;
      }
      setPendingRisk(null);
      notifications.show({
        title: res.success ? 'Vote Recorded' : 'Starship Vote',
        message: res.message,
        color: res.success ? 'ptbSuccess' : 'ptbWarning',
      });
      void queryClient.invalidateQueries({ queryKey: ['live-games'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Starship Vote Error',
        message: err instanceof Error ? err.message : 'Unable to submit vote.',
        color: 'ptbError',
      });
    },
  });

  const isBusy =
    joinDropMutation.isPending ||
    enterRaffleMutation.isPending ||
    joinStarshipMutation.isPending ||
    voteStarshipMutation.isPending;

  const fishingCooldown = Math.max(0, (snapshot?.fishingCooldown?.remainingSeconds ?? 0) - elapsedSeconds);

  const heading = title?.trim() || 'Live Stream Games';
  const signInHref = `/signin?r=${encodeURIComponent(`${location.pathname}${location.search}`)}`;
  const gridCols = compact ? 1 : { base: 1, sm: 2 };

  const content = (
    <>
      <Stack gap="md">
        <Group justify="space-between" align="center" wrap="wrap">
          <Group gap="xs">
            <Gamepad2 size={compact ? 20 : 24} />
            <div>
              <Title order={compact ? 4 : 2}>{heading}</Title>
              <Text size="xs" c="dimmed">
                Play active stream games right here. Updates automatically.
              </Text>
            </div>
          </Group>
          <Group gap="xs">
            {compact && (
              <Button component={Link} to="/play" variant="subtle" size="xs" rightSection={<ExternalLink size={14} />}>
                Open Full Page
              </Button>
            )}
            {isAuthenticated && (
              <Button
                variant="subtle"
                size="xs"
                leftSection={<Smile size={16} />}
                loading={syncEmotesMutation.isPending}
                onClick={() => syncEmotesMutation.mutate()}
              >
                Sync Emotes
              </Button>
            )}
            <ActionIcon
              variant="subtle"
              onClick={() => void snapshotQuery.refetch()}
              aria-label="Refresh live games"
            >
              <RefreshCw size={18} />
            </ActionIcon>
          </Group>
        </Group>

        {!isAuthenticated && (
          <Alert color="ptbInfo" title="Sign in to play">
            <Group justify="space-between" align="center" wrap="wrap" gap="sm">
              <Text size="sm">
                Log in with Twitch to cast your fishing line, join active minigames, enter raffles, or vote in Starship Expedition.
              </Text>
              <Button component="a" href={signInHref} size="xs" leftSection={<LogIn size={14} />}>
                Sign In with Twitch
              </Button>
            </Group>
          </Alert>
        )}

        {snapshotQuery.isError && (
          <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load live games">
            {snapshotQuery.error instanceof Error ? snapshotQuery.error.message : 'Unexpected error'}
          </Alert>
        )}

        {snapshotQuery.isLoading ? (
          <SimpleGrid cols={gridCols} spacing="md">
            <Skeleton height={200} />
            <Skeleton height={200} />
          </SimpleGrid>
        ) : !snapshot?.anyInteractiveFeatureEnabled ? (
          <Alert color="ptbInfo">No interactive stream games are currently enabled.</Alert>
        ) : (
          <>
            <SimpleGrid cols={gridCols} spacing="md">
              {snapshot.fishingEnabled && (
                <Card withBorder className="ptb-surface" padding="md">
                  <Stack gap="sm">
                    <Group justify="space-between">
                      <Group gap="xs">
                        <Fish size={20} color="var(--ptb-primary)" />
                        <Text fw={600}>Fishing</Text>
                      </Group>
                      {snapshot.fishingCooldown?.isTournamentActive && (
                        <Badge color="ptbWarning" variant="light">
                          Tournament Active
                        </Badge>
                      )}
                    </Group>
                    {snapshot.fishingUnavailableReason ? (
                      <Text size="sm" c="dimmed">
                        {snapshot.fishingUnavailableReason}
                      </Text>
                    ) : (
                      <Button
                        fullWidth
                        disabled={!isAuthenticated || !snapshot.fishingCanCast || fishingCooldown > 0}
                        loading={castMutation.isPending}
                        onClick={() => castMutation.mutate()}
                      >
                        {fishingCooldown > 0 ? `Cooldown (${formatSeconds(fishingCooldown)})` : 'Cast Line'}
                      </Button>
                    )}
                    {lastFishMessage && (
                      <Alert color="ptbInfo" variant="light" py="xs">
                        <Text size="xs">{lastFishMessage}</Text>
                      </Alert>
                    )}
                  </Stack>
                </Card>
              )}

              {snapshot.dropGamesEnabled && snapshot.starship?.isActive && (
                <Card withBorder className="ptb-surface" padding="md">
                  <Stack gap="sm">
                    <Group justify="space-between">
                      <Group gap="xs">
                        <Rocket size={20} color="var(--ptb-secondary)" />
                        <Text fw={600}>{snapshot.starship.shipName || 'Starship Expedition'}</Text>
                      </Group>
                      <Badge color="ptbInfo" variant="light">
                        {snapshot.starship.status}
                      </Badge>
                    </Group>
                    <Group gap="xs" wrap="wrap">
                      <Badge variant="outline">
                        Leg {snapshot.starship.currentLeg}/{snapshot.starship.legCount}
                      </Badge>
                      <Badge variant="outline">Crew: {snapshot.starship.crewCount}</Badge>
                      {snapshot.starship.hull != null && (
                        <Badge variant="outline">
                          Hull: {snapshot.starship.hull}/{snapshot.starship.maxHull ?? snapshot.starship.hull}
                        </Badge>
                      )}
                      {snapshot.starship.supplies != null && (
                        <Badge variant="outline">Supplies: {snapshot.starship.supplies}</Badge>
                      )}
                    </Group>
                    {snapshot.starship.canBoard && !snapshot.starship.hasJoined && (
                      <Button
                        fullWidth
                        disabled={!isAuthenticated || isBusy}
                        loading={joinStarshipMutation.isPending}
                        onClick={() => joinStarshipMutation.mutate()}
                      >
                        Join Crew ({formatSeconds(Math.max(0, snapshot.starship.boardingRemainingSeconds - elapsedSeconds))})
                      </Button>
                    )}
                    {snapshot.starship.hasActiveVote && (
                      <Stack gap="xs">
                        <Text fw={600} size="sm">
                          {snapshot.starship.eventTitle}
                        </Text>
                        {snapshot.starship.eventDescription && (
                          <Text size="xs" c="dimmed">
                            {snapshot.starship.eventDescription}
                          </Text>
                        )}
                        {snapshot.starship.choices.map((choice) => (
                          <Button
                            key={choice.choiceId}
                            variant={snapshot.starship?.votedChoiceId === choice.choiceId ? 'filled' : 'outline'}
                            color={choice.isRisky ? 'ptbWarning' : 'ptbPrimary'}
                            disabled={!isAuthenticated || isBusy}
                            onClick={() => voteStarshipMutation.mutate({ choiceId: choice.choiceId })}
                            justify="space-between"
                            fullWidth
                            h="auto"
                            py="xs"
                          >
                            <Stack gap={2} align="flex-start" style={{ textAlign: 'left', whiteSpace: 'normal' }}>
                              <span>
                                <strong>[{choice.choiceId}]</strong> {choice.label}
                                {choice.isRisky ? ' (Risky)' : ''}
                              </span>
                              {choice.hint && (
                                <Text size="xs" c="dimmed" fw={400}>
                                  {choice.hint}
                                </Text>
                              )}
                              {choice.shipEffectSummary && (
                                <Text size="xs" c="dimmed" fw={400}>
                                  {choice.shipEffectSummary}
                                </Text>
                              )}
                            </Stack>
                            <Badge size="xs" variant="light" ml="xs" style={{ flexShrink: 0 }}>
                              {choice.voteCount}
                            </Badge>
                          </Button>
                        ))}
                      </Stack>
                    )}
                    {snapshot.starship.lastEventSummary && (
                      <Text size="xs" c="dimmed">
                        {snapshot.starship.lastEventSummary}
                      </Text>
                    )}
                  </Stack>
                </Card>
              )}

              {snapshot.dropGamesEnabled &&
                snapshot.activeDropGames.map((game) => {
                  const remaining = Math.max(0, game.remainingSeconds - elapsedSeconds);
                  const closeRemaining = Math.max(0, game.closeRemainingSeconds - elapsedSeconds);
                  return (
                    <Card key={game.gameType} withBorder className="ptb-surface" padding="md">
                      <Stack gap="sm">
                        <Group justify="space-between">
                          <Text fw={600}>{game.displayName}</Text>
                          <Badge color={game.isClosed ? 'ptbWarning' : 'ptbSuccess'} variant="light">
                            {game.isClosed
                              ? closeRemaining > 0
                                ? `Closed (${formatSeconds(closeRemaining)})`
                                : 'Closed'
                              : formatSeconds(remaining)}
                          </Badge>
                        </Group>
                        {game.contextSummary && (
                          <Text size="xs" c="dimmed">
                            {game.contextSummary}
                          </Text>
                        )}
                        {game.isClosed ? (
                          <Alert color="ptbInfo" variant="light" py="xs">
                            <Text size="xs">
                              Entries closed with {game.totalEntries} total {game.totalEntries === 1 ? 'entry' : 'entries'}. Watch the stream for the results!
                            </Text>
                          </Alert>
                        ) : (
                          <>
                            <Group gap="xs">
                              <Badge variant="outline">Entries: {game.totalEntries}</Badge>
                              <Badge variant="outline">
                                Yours: {game.userEntries}/{game.maxEntriesPerUser}
                              </Badge>
                            </Group>
                            {game.supportsEmoteInput ? (
                              <EmotePickerInput
                                value={gameInputs[game.gameType] ?? ''}
                                onChange={(val) => {
                                  setGameInputs((prev) => ({ ...prev, [game.gameType]: val }));
                                  saveEmotePreference(game.gameType, val);
                                }}
                                disabled={!isAuthenticated || isBusy}
                              />
                            ) : game.supportsPowerInput ? (
                              <TextInput
                                size="xs"
                                placeholder="Power 1-100 (optional)"
                                value={gameInputs[game.gameType] ?? ''}
                                onChange={(e) => {
                                  const val = e.currentTarget.value;
                                  setGameInputs((prev) => ({ ...prev, [game.gameType]: val }));
                                }}
                                onKeyDown={(e) => {
                                  if (e.key === 'Enter' && isAuthenticated && !isBusy && game.canEnter) {
                                    joinDropMutation.mutate({
                                      gameType: game.gameType,
                                      inputParam: gameInputs[game.gameType],
                                      supportsEmoteInput: false,
                                    });
                                  }
                                }}
                                disabled={!isAuthenticated || isBusy}
                              />
                            ) : null}
                            <Button
                              fullWidth
                              disabled={!isAuthenticated || !game.canEnter || isBusy}
                              loading={joinDropMutation.isPending}
                              onClick={() =>
                                joinDropMutation.mutate({
                                  gameType: game.gameType,
                                  inputParam: gameInputs[game.gameType],
                                  supportsEmoteInput: game.supportsEmoteInput,
                                })
                              }
                            >
                              {!game.canEnter && game.maxEntriesPerUser > 0 && game.userEntries >= game.maxEntriesPerUser
                                ? game.maxEntriesPerUser === 1
                                  ? 'Joined'
                                  : `Done (${game.userEntries}/${game.maxEntriesPerUser})`
                                : `Join ${game.displayName}`}
                            </Button>
                          </>
                        )}
                      </Stack>
                    </Card>
                  );
                })}

              {snapshot.activeRaffles.map((raffle) => {
                const closeRemaining = Math.max(0, raffle.closeRemainingSeconds - elapsedSeconds);
                return (
                  <Card key={raffle.raffleKey} withBorder className="ptb-surface" padding="md">
                    <Stack gap="sm">
                      <Group justify="space-between" wrap="wrap" gap="xs">
                        <Group gap="xs">
                          <Ticket size={18} color="var(--ptb-warning)" />
                          <Text fw={600}>{raffle.raffleName}</Text>
                        </Group>
                        {raffle.isCompleted ? (
                          <Badge color="ptbSuccess" variant="filled">
                            Ended {closeRemaining > 0 ? `(${formatSeconds(closeRemaining)})` : ''}
                          </Badge>
                        ) : (
                          <Badge color="ptbWarning" variant="outline">
                            {raffle.totalAward.toLocaleString()} {raffle.pointTypeName} | {raffle.winnerCount} winner(s)
                          </Badge>
                        )}
                      </Group>
                      {raffle.isCompleted ? (
                        <>
                          {raffle.winners && raffle.winners.length > 0 ? (
                            <Alert color={raffle.userWon ? 'ptbSuccess' : 'ptbInfo'} py="xs">
                              {raffle.userWon && (
                                <Text size="sm" fw={700}>
                                  You won!
                                </Text>
                              )}
                              <Text size="xs">
                                <strong>Winner(s):</strong> {raffle.winners.join(', ')}
                                {raffle.eachAward > 0 &&
                                  ` (+${raffle.eachAward.toLocaleString()} ${raffle.pointTypeName} each)`}
                              </Text>
                            </Alert>
                          ) : (
                            <Text size="xs" c="dimmed">
                              Raffle ended with no entries.
                            </Text>
                          )}
                          <Text size="xs" c="dimmed">
                            {raffle.entryCount} total entries
                          </Text>
                        </>
                      ) : (
                        <Group justify="space-between" align="center">
                          <Text size="xs" c="dimmed">
                            {raffle.entryCount} entered
                          </Text>
                          {raffle.hasUserEntered ? (
                            <Badge color="ptbSuccess" variant="filled">
                              Entered
                            </Badge>
                          ) : (
                            <Button
                              size="xs"
                              color="ptbWarning"
                              disabled={!isAuthenticated || isBusy}
                              loading={enterRaffleMutation.isPending}
                              onClick={() => enterRaffleMutation.mutate(raffle.raffleKey)}
                            >
                              Enter Raffle
                            </Button>
                          )}
                        </Group>
                      )}
                    </Stack>
                  </Card>
                );
              })}
            </SimpleGrid>

            {snapshot.activeDropGames.length === 0 &&
              snapshot.activeRaffles.length === 0 &&
              !snapshot.starship?.isActive && (
                <Text size="xs" c="dimmed">
                  No timed games open right now. This updates automatically.
                </Text>
              )}
          </>
        )}
      </Stack>

      <Modal
        closeOnClickOutside={!voteStarshipMutation.isPending}
        closeOnEscape={!voteStarshipMutation.isPending}
        withCloseButton={!voteStarshipMutation.isPending}
        opened={pendingRisk !== null}
        onClose={() => setPendingRisk(null)}
        title="Confirm Risky Starship Choice"
        centered
      >
        <Stack gap="md">
          <Text size="sm">{pendingRisk?.message}</Text>
          <Group justify="flex-end" gap="xs">
            <Button disabled={voteStarshipMutation.isPending} variant="outline" onClick={() => setPendingRisk(null)}>
              Cancel
            </Button>
            <Button
              color="ptbWarning"
              loading={voteStarshipMutation.isPending}
              onClick={() =>
                pendingRisk &&
                voteStarshipMutation.mutate({ choiceId: pendingRisk.choiceId, confirmRisk: true })
              }
            >
              Confirm Risk
            </Button>
          </Group>
        </Stack>
      </Modal>
    </>
  );

  if (!compact) {
    return content;
  }

  return (
    <Card withBorder className="ptb-surface" padding="md">
      {content}
    </Card>
  );
}
