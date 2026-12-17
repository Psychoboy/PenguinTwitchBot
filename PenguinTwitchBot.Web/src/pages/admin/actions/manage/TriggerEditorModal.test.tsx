import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { ActionsWorkspaceBootstrapDto } from '../../../../api/actionsAdminApi';
import { TriggerEditorModal } from './TriggerEditorModal';

const item = (id: string, defaultCommandName: string, defaultCommandEventType: string, displayName: string, minigameGroupId: string) => ({
  id,
  type: 'DefaultCommand',
  categoryId: 'minigames',
  categoryName: 'Minigames',
  displayName,
  description: '',
  defaultCommandName,
  defaultCommandEventType,
  twitchEventName: null,
  minigameGroupId,
});

const metadata = {
  categories: [{ id: 'minigames', name: 'Minigames', description: 'Games', order: 1 }],
  items: [
    item('race-start', 'race', 'Racing.Start', 'Race Started', 'racing'),
    item('race-end', 'race', 'Racing.End', 'Race End', 'racing'),
    item('race-knockout', 'race', 'Racing.DerbyKnockout', 'Derby Knockout', 'racing'),
    item('wheel-result', 'wheel', 'WheelSpin.Result', 'Wheel Result', 'wheel'),
  ],
  twitchEvents: [],
  channelPointRewards: [],
  streamTimerNames: ['Default'],
  streamTimerZeroPrefix: '',
  creditProfileNames: [],
  creditsCompletedPrefix: '',
  fishTypes: [],
  fishRarities: [],
  equipmentSlots: [],
  accidentTypes: [],
  minigameTriggerGroups: [
    { id: 'racing', title: 'Racing (!race)', description: 'Race your car' },
    { id: 'wheel', title: 'Wheel Spin (!wheel)', description: 'Spin the wheel' },
    { id: 'golf', title: 'Golf (!golf)', description: 'No triggers here' },
  ],
  prizeLabels: { 'WheelSpin.Result': ['Jackpot', 'Try Again'], 'UfoClaw.Result': [] },
};

const bootstrap: ActionsWorkspaceBootstrapDto = {
  actions: [],
  queueNames: ['Default'],
  triggerTypes: [],
  subActionTypes: [],
  actionCommands: [],
  defaultCommands: [
    { id: 'dc-race', name: '!race', canonicalName: 'race', featureDisabled: false },
    { id: 'dc-wheel', name: '!wheel', canonicalName: 'wheel', featureDisabled: false },
  ],
  keywords: [],
  timerGroups: [],
  pointTypes: [],
  audioFiles: [],
  counterNames: [],
  featureDisabledTriggerTypes: [],
};

function renderModal(onSave = vi.fn()) {
  vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(JSON.stringify(metadata), { status: 200 }));
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <TriggerEditorModal opened bootstrap={bootstrap} saving={false} onClose={() => {}} onSave={onSave} />
      </MantineProvider>
    </QueryClientProvider>,
  );
  return onSave;
}

const hasField = (label: string) => screen.queryAllByLabelText(label).length > 0;

async function openTrigger(game: string, trigger: string) {
  fireEvent.click(await screen.findByText('Minigames'));
  fireEvent.click(screen.getByText(game));
  fireEvent.click(screen.getByText(trigger));
}

describe('TriggerEditorModal', () => {
  afterEach(() => vi.restoreAllMocks());

  it('asks for the game before listing minigame triggers', async () => {
    renderModal();
    fireEvent.click(await screen.findByText('Minigames'));

    expect(screen.getByText('Racing (!race)')).toBeInTheDocument();
    expect(screen.queryByText('Golf (!golf)')).not.toBeInTheDocument();
    expect(screen.queryByText('Race End')).not.toBeInTheDocument();

    fireEvent.click(screen.getByText('Racing (!race)'));
    expect(screen.getByText('Race End')).toBeInTheDocument();
    expect(screen.queryByText('Wheel Result')).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Back' }));
    expect(screen.getByText('Wheel Spin (!wheel)')).toBeInTheDocument();
  });

  it('only offers racing filters the event can match', async () => {
    renderModal();
    await openTrigger('Racing (!race)', 'Race Started');
    expect(hasField('Game Mode Filter')).toBe(true);
    expect(hasField('Specific Placements')).toBe(false);
    expect(hasField('Outcome Status')).toBe(false);
    expect(hasField('Min Knockouts Required')).toBe(false);
  });

  it('offers placement and outcome filters on Race End', async () => {
    renderModal();
    await openTrigger('Racing (!race)', 'Race End');
    expect(hasField('Specific Placements')).toBe(true);
    expect(hasField('Outcome Status')).toBe(true);
    expect(hasField('Min Knockouts Required')).toBe(false);
  });

  it('offers only knockouts and game mode on Derby Knockout', async () => {
    renderModal();
    await openTrigger('Racing (!race)', 'Derby Knockout');
    expect(hasField('Min Knockouts Required')).toBe(true);
    expect(hasField('Specific Placements')).toBe(false);
  });

  it('flags a prize label no saved prize uses', async () => {
    const onSave = renderModal();
    await openTrigger('Wheel Spin (!wheel)', 'Wheel Result');

    const prize = screen.getAllByLabelText(/Prize Filter/).find((el) => el.tagName === 'INPUT')!;
    fireEvent.change(prize, { target: { value: 'Jackpto' } });
    expect(screen.getByText('No saved prize has this label.')).toBeInTheDocument();

    fireEvent.change(prize, { target: { value: 'jackpot' } });
    expect(screen.queryByText('No saved prize has this label.')).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Add Trigger' }));
    expect(JSON.parse(onSave.mock.calls[0][0].configuration)).toMatchObject({ EventType: 'WheelSpin.Result', PrizeLabel: 'jackpot' });
  });
});
