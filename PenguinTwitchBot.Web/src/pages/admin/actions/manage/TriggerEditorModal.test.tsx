import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { ActionTriggerDto, ActionsWorkspaceBootstrapDto } from '../../../../api/actionsAdminApi';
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
  categories: [
    { id: 'chat', name: 'Chat', description: 'Chat triggers', order: 0 },
    { id: 'minigames', name: 'Minigames', description: 'Games', order: 1 },
  ],
  items: [
    { ...item('chat-command', '', '', 'Chat Command', ''), type: 'Command', categoryId: 'chat', defaultCommandName: null, defaultCommandEventType: null, minigameGroupId: null },
    { ...item('chat-keyword', '', '', 'Chat Keyword', ''), type: 'Keyword', categoryId: 'chat', defaultCommandName: null, defaultCommandEventType: null, minigameGroupId: null },
    item('race-start', 'race', 'Racing.Start', 'Race Started', 'racing'),
    item('race-end', 'race', 'Racing.End', 'Race End', 'racing'),
    item('race-wreck', 'race', 'Racing.Wreck', 'Crash / Wreck', 'racing'),
    item('race-tt', 'timetrial', 'Racing.TimeTrialComplete', 'Time Trial Completed', 'racing'),
    item('wheel-result', 'wheel', 'WheelSpin.Result', 'Wheel Result', 'wheel'),
  ],
  twitchEvents: [],
  channelPointRewards: [],
  customPowerUps: [],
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

function renderModal(onSave = vi.fn(), initial?: ActionTriggerDto) {
  vi.spyOn(globalThis, 'fetch').mockImplementation((_input, init) => {
    const body = init?.method === 'POST' ? { ...JSON.parse(String(init.body)), id: 'created-id' } : metadata;
    return Promise.resolve(new Response(JSON.stringify(body), { status: 200 }));
  });
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <TriggerEditorModal opened initial={initial} bootstrap={bootstrap} saving={false} onClose={() => {}} onSave={onSave} />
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

  it.each(['Race End', 'Crash / Wreck'])('offers every racer filter on %s', async (trigger) => {
    renderModal();
    await openTrigger('Racing (!race)', trigger);
    expect(hasField('Specific Placements')).toBe(true);
    expect(hasField('Outcome Status')).toBe(true);
    expect(hasField('Min Knockouts Required')).toBe(true);
  });

  it('offers only the clean race outcome on time trials', async () => {
    renderModal();
    await openTrigger('Racing (!race)', 'Time Trial Completed');
    expect(hasField('Specific Placements')).toBe(false);
    expect(hasField('Min Knockouts Required')).toBe(false);
    fireEvent.click(screen.getAllByLabelText('Outcome Status').find((el) => el.tagName === 'INPUT')!);
    expect(screen.getByRole('option', { name: 'Clean Race Only (0 Wrecks)' })).toBeInTheDocument();
    expect(screen.queryByRole('option', { name: 'Survived Only' })).not.toBeInTheDocument();
  });

  it('keeps a new command out of the keyword list', async () => {
    renderModal();
    fireEvent.click(await screen.findByText('Chat'));
    fireEvent.click(screen.getByText('Chat Command'));
    fireEvent.click(screen.getByRole('button', { name: 'Create New' }));
    fireEvent.change(screen.getByLabelText(/Command Name/), { target: { value: 'hydrate' } });
    fireEvent.click(screen.getByRole('button', { name: 'Create' }));
    expect(await screen.findAllByDisplayValue('!hydrate')).not.toHaveLength(0);

    fireEvent.click(screen.getByRole('button', { name: 'Back' }));
    fireEvent.click(screen.getByText('Chat Keyword'));
    fireEvent.click(screen.getAllByLabelText(/Select Keyword/).find((el) => el.tagName === 'INPUT')!);
    expect(screen.queryByRole('option', { name: '!hydrate' })).not.toBeInTheDocument();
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

  it('keeps the saved lucky cast filter and adds to it', async () => {
    const onSave = renderModal(vi.fn(), {
      id: 't1',
      type: 'FishCatch',
      name: 'Fishing.FishCaught',
      enabled: true,
      configuration: '{"LuckyCasts":["Predator"]}',
    } as ActionTriggerDto);

    fireEvent.click((await screen.findAllByLabelText('Lucky Cast Filter')).find((el) => el.tagName === 'INPUT')!);
    fireEvent.click(await screen.findByText(/Double Catch/));
    fireEvent.click(screen.getByRole('button', { name: 'Update Trigger' }));

    expect(JSON.parse(onSave.mock.calls[0][0].configuration).LuckyCasts).toEqual(['Predator', 'DoubleCatch']);
  });
});
