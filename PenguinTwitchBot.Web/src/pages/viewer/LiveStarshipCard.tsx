import { Alert, Badge, Button, Card, Group, Paper, Stack, Text } from '@mantine/core';
import { Flag, PiggyBank, Rocket, Shield, Timer, UserPlus } from 'lucide-react';
import type { LiveStarshipSnapshotDto } from '../../api/liveGamesApi';
import { formatDuration } from '../../utils/format';

function hullColor(hull: number, maxHull: number): string {
  if (maxHull <= 0) return 'gray';
  const ratio = hull / maxHull;
  return ratio <= 0.3 ? 'ptbError' : ratio <= 0.6 ? 'ptbWarning' : 'ptbSuccess';
}

function suppliesColor(supplies: number): string {
  return supplies <= 15 ? 'ptbError' : supplies <= 35 ? 'ptbWarning' : 'ptbInfo';
}

function isPenaltyModifier(mod: string): boolean {
  const lower = mod.toLowerCase();
  return (
    lower.includes('empty supplies') ||
    (mod.includes('-') && !lower.includes('hull damage') && !lower.includes('point loss') && !lower.includes('travel supplies'))
  );
}

function EventStory({ label, summary, story }: { label: string; summary?: string | null; story?: string | null }) {
  if (!summary) return null;
  return (
    <Paper withBorder p="xs">
      <Text size="xs">
        <strong>{label}:</strong> {summary}
      </Text>
      {story && (
        <Text size="xs" c="dimmed">
          {story}
        </Text>
      )}
    </Paper>
  );
}

export function LiveStarshipCard({
  ship: rawShip,
  elapsedSeconds,
  isAuthenticated,
  isBusy,
  joinPending,
  onJoin,
  onVote,
}: {
  ship: LiveStarshipSnapshotDto;
  elapsedSeconds: number;
  isAuthenticated: boolean;
  isBusy: boolean;
  joinPending: boolean;
  onJoin: () => void;
  onVote: (choiceId: string, confirmRisk: boolean) => void;
}) {
  const tick = (sec: number) => Math.max(0, sec - elapsedSeconds);
  const ship = {
    ...rawShip,
    boardingRemainingSeconds: tick(rawShip.boardingRemainingSeconds),
    voteRemainingSeconds: tick(rawShip.voteRemainingSeconds),
    nextEventRemainingSeconds: tick(rawShip.nextEventRemainingSeconds),
    closeRemainingSeconds: tick(rawShip.closeRemainingSeconds),
  };
  const aborted = ship.status?.toLowerCase() === 'aborted';
  const location = [ship.currentSector, ship.currentRoute].filter((s) => s && s.trim()).join(' | ');
  const actionsDisabled = !isAuthenticated || isBusy;

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group justify="space-between" wrap="wrap" gap="xs">
          <Group gap="xs" wrap="nowrap">
            <Rocket size={20} color="var(--ptb-secondary)" />
            <div>
              <Text fw={600}>{ship.shipName || 'Starship Expedition'}</Text>
              {location && (
                <Text size="xs" c="dimmed">
                  {location}
                </Text>
              )}
            </div>
          </Group>
          <Badge color="ptbSecondary" variant="outline">
            Leg {ship.currentLeg}/{ship.legCount} | {ship.crewCount} Crew
          </Badge>
        </Group>

        <Group gap="xs" wrap="wrap">
          {ship.isCompleted ? (
            <>
              <Badge color={aborted ? 'ptbError' : 'ptbSuccess'} variant="filled" leftSection={<Flag size={12} />}>
                {aborted ? 'Voyage Aborted' : 'Voyage Complete'}
              </Badge>
              {ship.closeRemainingSeconds > 0 && (
                <Badge color="gray" variant="outline" leftSection={<Timer size={12} />}>
                  Closing in {formatDuration(ship.closeRemainingSeconds)}
                </Badge>
              )}
            </>
          ) : ship.hasActiveVote ? (
            <Badge color="ptbPrimary" variant="filled" leftSection={<Timer size={12} />}>
              Vote: {formatDuration(ship.voteRemainingSeconds)} left
            </Badge>
          ) : ship.nextEventRemainingSeconds > 0 ? (
            <Badge color="ptbInfo" variant="outline" leftSection={<Timer size={12} />}>
              Next event in {formatDuration(ship.nextEventRemainingSeconds)}
            </Badge>
          ) : ship.canBoard && ship.boardingRemainingSeconds > 0 ? (
            <Badge color="ptbSecondary" variant="outline" leftSection={<Timer size={12} />}>
              Boarding: {formatDuration(ship.boardingRemainingSeconds)} left
            </Badge>
          ) : null}
          {ship.hull != null && ship.maxHull != null && (
            <Badge color={hullColor(ship.hull, ship.maxHull)} variant="outline" leftSection={<Shield size={12} />}>
              Hull {ship.hull}/{ship.maxHull}
            </Badge>
          )}
          {ship.supplies != null && (
            <Badge color={suppliesColor(ship.supplies)} variant="outline">
              Supplies {ship.supplies}/100
            </Badge>
          )}
          {ship.hasJoined && (
            <Badge color="ptbSuccess" variant="light">
              Aboard Crew
            </Badge>
          )}
          {ship.viewerUnbankedSummary && (
            <Badge color="ptbWarning" variant="outline" leftSection={<PiggyBank size={12} />}>
              Unbanked: {ship.viewerUnbankedSummary}
            </Badge>
          )}
        </Group>

        {ship.persistentModifiers && ship.persistentModifiers.length > 0 && (
          <Stack gap={4}>
            <Text size="xs" c="dimmed" fw={700}>
              Ship Modifiers &amp; Upgrades
            </Text>
            <Group gap={4} wrap="wrap">
              {ship.persistentModifiers.map((mod) => (
                <Badge key={mod} size="sm" variant="light" color={isPenaltyModifier(mod) ? 'ptbError' : 'ptbInfo'} tt="none">
                  {mod}
                </Badge>
              ))}
            </Group>
          </Stack>
        )}

        {ship.crewRoles && ship.crewRoles.length > 0 && (
          <Stack gap={4}>
            <Text size="xs" c="dimmed" fw={700}>
              Crew Roles
            </Text>
            <Group gap={4} wrap="wrap">
              {ship.crewRoles.map((role) => (
                <Badge
                  key={role.roleId}
                  size="sm"
                  variant={role.isViewer ? 'filled' : 'light'}
                  color={role.holderDisplayName ? 'ptbPrimary' : 'gray'}
                  tt="none"
                >
                  {role.name}: {role.holderDisplayName ?? 'Vacant'}
                </Badge>
              ))}
            </Group>
          </Stack>
        )}

        {ship.canBoard && !ship.hasJoined && (
          <Button
            fullWidth
            color="ptbSecondary"
            leftSection={<UserPlus size={16} />}
            disabled={actionsDisabled}
            loading={joinPending}
            onClick={onJoin}
          >
            Join Crew{ship.boardingRemainingSeconds > 0 ? ` (${formatDuration(ship.boardingRemainingSeconds)})` : ''}
          </Button>
        )}

        {ship.isCompleted ? (
          <>
            <Alert color={aborted ? 'ptbError' : 'ptbSuccess'} py="xs">
              <Stack gap={4}>
                <Text size="sm">
                  <strong>{aborted ? 'Voyage Aborted' : 'Voyage Returned Safely'}</strong>
                  {ship.returnReason ? ` - ${ship.returnReason}` : ''}
                </Text>
                {ship.voyageOutcome && <Text size="sm">{ship.voyageOutcome}</Text>}
                {ship.viewerBankedSummary && (
                  <Text size="sm">
                    <strong>Your Payout:</strong> {ship.viewerBankedSummary}
                  </Text>
                )}
                {ship.totalBankedSummary && (
                  <Text size="xs" c="dimmed">
                    Total Crew Banked: {ship.totalBankedSummary}
                  </Text>
                )}
              </Stack>
            </Alert>
            <EventStory label="Final Event" summary={ship.lastEventSummary} story={ship.lastEventStory} />
          </>
        ) : ship.hasActiveVote ? (
          <>
            <Alert color="ptbInfo" py="xs">
              <Stack gap={4}>
                <Text size="sm">
                  <strong>{ship.eventTitle}</strong>
                  {ship.eventStepNumber > 1 ? ` (Step ${ship.eventStepNumber})` : ''}
                  {` - ${formatDuration(ship.voteRemainingSeconds)} left`}
                </Text>
                {ship.eventDescription && <Text size="sm">{ship.eventDescription}</Text>}
                {ship.eventPathSummary && (
                  <Text size="xs" c="dimmed">
                    Path: {ship.eventPathSummary}
                  </Text>
                )}
              </Stack>
            </Alert>
            {(ship.revealedRarity || (ship.activeEventModifiers && ship.activeEventModifiers.length > 0)) && (
              <Group gap={4} wrap="wrap">
                {ship.revealedRarity && (
                  <Badge size="sm" color="ptbSecondary" variant="filled">
                    Rarity: {ship.revealedRarity}
                  </Badge>
                )}
                {ship.activeEventModifiers?.map((mod) => (
                  <Badge key={mod} size="sm" color="ptbPrimary" variant="outline" tt="none">
                    {mod}
                  </Badge>
                ))}
              </Group>
            )}
            {ship.hasPendingRisk && ship.pendingRiskChoiceId && (
              <Button color="ptbWarning" disabled={actionsDisabled} onClick={() => onVote(ship.pendingRiskChoiceId!, true)}>
                Confirm Risky Choice {ship.pendingRiskChoiceId}
                {ship.maximumRiskLoss != null
                  ? ` (up to ${ship.maximumRiskLoss.toLocaleString()} ${ship.riskPointTypeName ?? ''})`
                  : ''}
              </Button>
            )}
            <Stack gap="xs">
              {ship.choices.map((choice) => (
                <Button
                  key={choice.choiceId}
                  variant={ship.votedChoiceId?.toLowerCase() === choice.choiceId.toLowerCase() ? 'filled' : 'outline'}
                  color={choice.isRisky ? 'ptbWarning' : 'ptbPrimary'}
                  disabled={actionsDisabled}
                  onClick={() => onVote(choice.choiceId, false)}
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
          </>
        ) : (
          <>
            <Text size="xs" c="dimmed">
              {ship.nextEventRemainingSeconds > 0
                ? `Status: ${ship.status}. Next vote opens in ${formatDuration(ship.nextEventRemainingSeconds)}.`
                : `Status: ${ship.status}. Voting buttons will appear here automatically when an event opens.`}
            </Text>
            <EventStory label="Last Event" summary={ship.lastEventSummary} story={ship.lastEventStory} />
          </>
        )}
      </Stack>
    </Card>
  );
}
