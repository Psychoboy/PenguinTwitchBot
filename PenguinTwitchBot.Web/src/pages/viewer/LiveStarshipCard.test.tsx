import { MantineProvider } from '@mantine/core';
import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import type { LiveStarshipSnapshotDto } from '../../api/liveGamesApi';
import { LiveStarshipCard } from './LiveStarshipCard';

const baseShip = {
  isActive: true,
  isCompleted: false,
  status: 'Traveling',
  shipName: 'Icebreaker',
  currentSector: 'Frost Belt',
  currentRoute: 'Comet Lane',
  currentLeg: 2,
  legCount: 5,
  crewCount: 4,
  canBoard: false,
  boardingRemainingSeconds: 0,
  hasJoined: true,
  hasActiveVote: true,
  eventTitle: 'Asteroid Field',
  eventDescription: 'Rocks ahead.',
  eventStepNumber: 2,
  eventPathSummary: 'Left > Right',
  voteRemainingSeconds: 30,
  nextEventRemainingSeconds: 0,
  closeRemainingSeconds: 0,
  hasVoted: false,
  votedChoiceId: null,
  hasPendingRisk: true,
  pendingRiskChoiceId: 'B',
  maximumRiskLoss: 250,
  riskPointTypeName: 'Pasties',
  hull: 2,
  maxHull: 10,
  supplies: 50,
  viewerUnbankedSummary: '120 Pasties',
  persistentModifiers: ['Shield upgrade'],
  revealedRarity: 'Rare',
  activeEventModifiers: ['Double loot'],
  choices: [{ choiceId: 'A', label: 'Dodge', isRisky: false, hint: null, shipEffectSummary: null, voteCount: 1 }],
} as unknown as LiveStarshipSnapshotDto;

function renderCard(ship: LiveStarshipSnapshotDto, onVote = vi.fn()) {
  render(
    <MantineProvider>
      <LiveStarshipCard ship={ship} elapsedSeconds={0} isAuthenticated isBusy={false} joinPending={false} onJoin={vi.fn()} onVote={onVote} />
    </MantineProvider>
  );
  return onVote;
}

describe('LiveStarshipCard', () => {
  it('shows active vote details and confirms a pending risky choice', () => {
    const onVote = renderCard(baseShip);
    expect(screen.getByText('Frost Belt | Comet Lane')).toBeInTheDocument();
    expect(screen.getByText('Vote: 30s left')).toBeInTheDocument();
    expect(screen.getByText('Hull 2/10')).toBeInTheDocument();
    expect(screen.getByText('Aboard Crew')).toBeInTheDocument();
    expect(screen.getByText('Unbanked: 120 Pasties')).toBeInTheDocument();
    expect(screen.getByText('Shield upgrade')).toBeInTheDocument();
    expect(screen.getByText('Path: Left > Right')).toBeInTheDocument();
    expect(screen.getByText('Rarity: Rare')).toBeInTheDocument();
    expect(screen.getByText('Double loot')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: /Confirm Risky Choice B/ }));
    expect(onVote).toHaveBeenCalledWith('B', true);
  });

  it('lists crew roles with vacant roles', () => {
    renderCard({
      ...baseShip,
      crewRoles: [
        { roleId: 'captain', name: 'Skipper', shortTag: 'SKI', holderDisplayName: 'Psy', isViewer: true },
        { roleId: 'navigator', name: 'Navigator', shortTag: 'NAV', holderDisplayName: null, isViewer: false },
      ],
    } as LiveStarshipSnapshotDto);
    expect(screen.getByText('Skipper: Psy')).toBeInTheDocument();
    expect(screen.getByText('Navigator: Vacant')).toBeInTheDocument();
  });

  it('shows the voyage outcome and payout when completed', () => {
    renderCard({
      ...baseShip,
      isCompleted: true,
      hasActiveVote: false,
      status: 'Completed',
      returnReason: 'All legs cleared',
      voyageOutcome: 'Big haul',
      viewerBankedSummary: '300 Pasties',
      totalBankedSummary: '1,200 Pasties',
      lastEventSummary: 'Docked',
      closeRemainingSeconds: 90,
    } as LiveStarshipSnapshotDto);
    expect(screen.getAllByText('Voyage Complete').length).toBeGreaterThan(0);
    expect(screen.getByText('Closing in 1m 30s')).toBeInTheDocument();
    expect(screen.getByText('Big haul')).toBeInTheDocument();
    expect(screen.getByText('Total Crew Banked: 1,200 Pasties')).toBeInTheDocument();
    expect(screen.getByText('Docked')).toBeInTheDocument();
  });
});
