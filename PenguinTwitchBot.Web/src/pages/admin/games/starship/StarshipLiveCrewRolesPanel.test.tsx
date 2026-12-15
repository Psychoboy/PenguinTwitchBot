import { MantineProvider } from '@mantine/core';
import { fireEvent, render, screen, within } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import type { StarshipExpeditionSnapshotDto } from '../../../../api/starshipApi';
import { StarshipLiveCrewRolesPanel } from './StarshipLiveCrewRolesPanel';

const snapshot = {
  crew: [
    { userId: 'u1', userName: 'psy', displayName: 'Psy' },
    { userId: 'u2', userName: 'kat', displayName: 'Kat' },
  ],
  shipSystems: null,
  crewRoles: {
    rules: { roleNames: { captain: 'Skipper' }, roleShortTags: {}, disabledRoles: [] },
    assignments: [
      { roleId: 'captain', userId: 'u1', assignedAtSequence: 1, consecutiveMissedEvents: 1, endedAtSequence: null, manuallyAssigned: true },
    ],
    heldVacantRoles: ['scienceOfficer'],
  },
} as unknown as StarshipExpeditionSnapshotDto;

function renderPanel(onClear = vi.fn()) {
  render(
    <MantineProvider>
      <StarshipLiveCrewRolesPanel snapshot={snapshot} busy={false} onAssign={vi.fn()} onClear={onClear} />
    </MantineProvider>,
  );
  return onClear;
}

describe('StarshipLiveCrewRolesPanel', () => {
  it('shows holders, pinned and missed markers, and hides ship-only roles without ship systems', () => {
    renderPanel();
    const captainRow = screen.getByText('Skipper').closest('tr')!;
    expect(within(captainRow).getByText('Psy')).toBeInTheDocument();
    expect(screen.getByText('Pinned')).toBeInTheDocument();
    expect(screen.getByText('Missed 1')).toBeInTheDocument();
    expect(screen.getByText('Kept empty')).toBeInTheDocument();
    expect(screen.queryByText('Engineer')).not.toBeInTheDocument();
  });

  it('clears a role with the keep empty choice', () => {
    const onClear = renderPanel();
    fireEvent.click(screen.getAllByLabelText('Keep empty')[0]);
    fireEvent.click(screen.getAllByRole('button', { name: 'Clear' })[0]);
    expect(onClear).toHaveBeenCalledWith('captain', true);
  });

  it('releases a role that was kept empty', () => {
    const onClear = renderPanel();
    fireEvent.click(screen.getByRole('button', { name: 'Allow refill' }));
    expect(onClear).toHaveBeenCalledWith('scienceOfficer', false);
  });
});
