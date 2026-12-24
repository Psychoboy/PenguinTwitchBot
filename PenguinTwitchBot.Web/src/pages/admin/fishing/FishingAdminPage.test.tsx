import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import {
  fetchFishingAdminState,
  saveFishingCatchRewards,
  saveFishingCoreSettings,
  saveFishingMessages,
  startFishingTournament,
} from '../../../api/fishingAdminApi';
import { FishingAdminPage } from './FishingAdminPage';

const bootstrap = vi.hoisted(() => ({ isEditorOrStreamer: true }));

vi.mock('../../../hooks/useAppBootstrap', () => ({
  useAppBootstrap: () => ({
    isLoading: false,
    isAuthenticated: true,
    isStreamer: bootstrap.isEditorOrStreamer,
    isEditorOrStreamer: bootstrap.isEditorOrStreamer,
    isModeratorOrStreamer: bootstrap.isEditorOrStreamer,
    isStaff: bootstrap.isEditorOrStreamer,
  }),
}));

vi.mock('../../../api/fishingAdminApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api/fishingAdminApi')>();
  return {
    ...actual,
    saveFishingCoreSettings: vi.fn(),
    saveFishingCatchRewards: vi.fn(),
    saveFishingMessages: vi.fn(),
    startFishingTournament: vi.fn(),
    fetchFishingAdminState: vi.fn(async () => ({
      activeFishCommandName: 'fish',
      hasConflictingFishActionCommand: false,
      overlayKey: 'test-key',
      fishTypes: [
        {
          id: 'f1',
          name: 'Silver Trout',
          rarity: 0,
          baseWeight: 2.5,
          baseGold: 15,
          imageFileName: null,
          smallImageUrl: null,
          largeImageUrl: null,
          customSoundUrl: null,
          customSoundVolumeDb: null,
          enabled: true,
          categories: ['Freshwater'],
        },
      ],
      shopItems: [
        {
          id: 's1',
          name: 'Starter Rod',
          description: 'Basic rod',
          cost: 50,
          boostType: 0,
          boostAmount: 0.05,
          boostType2: null,
          boostAmount2: null,
          boostType3: null,
          boostAmount3: null,
          targetFishTypeId: null,
          targetCategory: null,
          equipmentSlot: 0,
          maxUses: null,
          disableBreaking: false,
          maxDurability: 100,
          durabilityLossPerUse: 1,
          isAdminOnly: false,
          enabled: true,
        },
      ],
      players: [{ userId: 'u1', username: 'AnglerOne', totalGold: 250 }],
      settings: {
        enabled: true,
        onlineOnly: false,
        boostMode: false,
        boostModeRarityMultiplier: 2,
        normalCooldownSeconds: 10,
        tournamentCooldownSeconds: 5,
        announceCooldownInChat: false,
        announceTournamentLeadChanges: true,
        announceTournamentCountdown: true,
        lineSnapChance: 0.02,
        rodSnapChance: 0.0005,
        reelJamChance: 0,
        tackleBoxLostChance: 0,
        netBreakChance: 0,
        repairCostMultiplier: 0.25,
        extraCatchChance: 0.01,
        predatorChance: 0.02,
        rarityUncommonThreshold: 35,
        rarityRareThreshold: 60,
        rarityEpicThreshold: 110,
        rarityLegendaryThreshold: 201,
        rarityMythicalThreshold: 300,
        displayDurationMs: 5000,
        enableCastAnimation: true,
        castAnimationMs: 1600,
        soundEnabled: true,
        soundVolume: 0.8,
      },
      catchRewards: [],
      quickTournamentRewards: [],
      overlayDisplay: {
        frenzyBannerMode: 'Auto',
        frenzyReminderIntervalMinutes: 5,
        frenzyReminderDurationSeconds: 12,
        tournamentOverlayMode: 'Auto',
        tournamentReminderIntervalMinutes: 5,
        tournamentReminderDurationSeconds: 15,
        autoAlwaysThresholdMinutes: 15,
      },
      messages: {
        frenzyStart: 'Start',
        frenzyEnd: 'End',
        frenzyStatusActive: 'Active',
        frenzyStatusNone: 'None',
        quickTournamentStart: 'Quick',
        tournamentFirstLeader: 'Leader',
        tournamentLeadChange: 'Change',
        tournamentTwoMinuteWarning: '2m',
        tournamentThirtySecondWarning: '30s',
        tournamentEnd: 'End',
        tournamentEndNoWinners: 'NoWin',
        tournamentEndTts: 'Tts',
        tournamentEndTtsNoWinners: 'TtsNo',
        statsResponse: 'Stats',
        gearResponse: 'Gear',
        gearEmptyResponse: 'Empty',
        repairSuccessResponse: 'Repaired',
        repairNoneNeededResponse: 'NoneNeeded',
        dexSummaryResponse: 'Dex',
        dexFishCaughtResponse: 'Caught',
        dexFishUncaughtResponse: 'Uncaught',
      },
      defaultMessages: {
        frenzyStart: 'Start',
        frenzyEnd: 'End',
        frenzyStatusActive: 'Active',
        frenzyStatusNone: 'None',
        quickTournamentStart: 'Quick',
        tournamentFirstLeader: 'Leader',
        tournamentLeadChange: 'Change',
        tournamentTwoMinuteWarning: '2m',
        tournamentThirtySecondWarning: '30s',
        tournamentEnd: 'End',
        tournamentEndNoWinners: 'NoWin',
        tournamentEndTts: 'Tts',
        tournamentEndTtsNoWinners: 'TtsNo',
        statsResponse: 'Stats',
        gearResponse: 'Gear',
        gearEmptyResponse: 'Empty',
        repairSuccessResponse: 'Repaired',
        repairNoneNeededResponse: 'NoneNeeded',
        dexSummaryResponse: 'Dex',
        dexFishCaughtResponse: 'Caught',
        dexFishUncaughtResponse: 'Uncaught',
      },
      activeFrenzy: null,
      tournaments: [],
      pointTypes: [{ id: 'pt1', name: 'Pasties' }],
    })),
  };
});

describe('CP-3.6A FishingAdminPage', () => {
  it('renders Fish Types tab and allows switching to Shop Items and Settings', async () => {
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MantineProvider>
          <MemoryRouter>
            <FishingAdminPage />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>,
    );

    await waitFor(() => {
      expect(screen.getByText('Manage Fish & Shop')).toBeInTheDocument();
      expect(screen.getByText('Silver Trout')).toBeInTheDocument();
    });

    fireEvent.click(screen.getByText('Shop Items (1)'));
    await waitFor(() => {
      expect(screen.getByText('Starter Rod')).toBeInTheDocument();
    });

    fireEvent.click(screen.getByText('Settings'));
    await waitFor(() => {
      expect(screen.getByText('Core Fishing Settings')).toBeInTheDocument();
    });
  });

  it('preserves settings edits made while a save is pending', async () => {
    let finish!: (value: Awaited<ReturnType<typeof saveFishingCoreSettings>>) => void;
    vi.mocked(saveFishingCoreSettings).mockImplementationOnce(() => new Promise((resolve) => { finish = resolve; }));
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MantineProvider><MemoryRouter><FishingAdminPage /></MemoryRouter></MantineProvider>
      </QueryClientProvider>,
    );
    fireEvent.click(await screen.findByText('Settings'));
    const enabled = screen.getByRole('switch', { name: 'Enable Fishing' });
    fireEvent.click(screen.getByRole('button', { name: 'Save Settings' }));
    await waitFor(() => expect(saveFishingCoreSettings).toHaveBeenCalled());
    fireEvent.click(enabled);
    const initial = await fetchFishingAdminState();
    await act(async () => finish(initial.settings));
    expect(enabled).not.toBeChecked();
  });

  it('saves the lucky cast chances', async () => {
    const initial = await fetchFishingAdminState();
    vi.mocked(saveFishingCoreSettings).mockResolvedValueOnce(initial.settings);
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MantineProvider><MemoryRouter><FishingAdminPage /></MemoryRouter></MantineProvider>
      </QueryClientProvider>,
    );
    fireEvent.click(await screen.findByText('Settings'));
    const extra = screen.getByRole('textbox', { name: /Extra Catch/ });
    expect(extra).toHaveValue('0.01');
    expect(screen.getByRole('textbox', { name: /Predator/ })).toHaveValue('0.02');
    fireEvent.change(extra, { target: { value: '0.05' } });
    fireEvent.click(screen.getByRole('button', { name: 'Save Settings' }));
    await waitFor(() =>
      expect(saveFishingCoreSettings).toHaveBeenLastCalledWith(expect.objectContaining({ extraCatchChance: 0.05, predatorChance: 0.02 })),
    );
  });

  it('preserves message and reward edits made while saves are pending', async () => {
    let finishMessages!: (value: Awaited<ReturnType<typeof saveFishingMessages>>) => void;
    let finishRewards!: (value: Awaited<ReturnType<typeof saveFishingCatchRewards>>) => void;
    vi.mocked(saveFishingMessages).mockImplementationOnce(() => new Promise((resolve) => { finishMessages = resolve; }));
    vi.mocked(saveFishingCatchRewards).mockImplementationOnce(() => new Promise((resolve) => { finishRewards = resolve; }));
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MantineProvider><MemoryRouter><FishingAdminPage /></MemoryRouter></MantineProvider>
      </QueryClientProvider>,
    );
    fireEvent.click(await screen.findByText('Rewards & Messages'));
    expect(screen.getByRole('link', { name: 'Open Actions Manager' })).toHaveAttribute('href', '/actions/manage');
    fireEvent.click(screen.getByRole('button', { name: 'Save Messages' }));
    fireEvent.click(screen.getByRole('button', { name: 'Save Catch Reward Rules' }));
    await waitFor(() => expect(saveFishingMessages).toHaveBeenCalled());
    await waitFor(() => expect(saveFishingCatchRewards).toHaveBeenCalled());
    fireEvent.change(screen.getByLabelText('Frenzy Start'), { target: { value: 'New message' } });
    fireEvent.click(screen.getByRole('button', { name: 'Add Blank Rule' }));
    const initial = await fetchFishingAdminState();
    await act(async () => { finishMessages(initial.messages); finishRewards([]); });
    expect(screen.getByLabelText('Frenzy Start')).toHaveValue('New message');
    expect(screen.getByText('Sample Payouts:')).toBeInTheDocument();
  });

  it('shows only the new tournament system and starts a draft from the table', async () => {
    const initial = await fetchFishingAdminState();
    const tournament = {
      id: 't1', name: 'Test Tournament', description: '', status: 0, primaryScoreCategory: 1,
      runDurationMinutes: 60, startsAtUtc: null, endsAtUtc: null, enabled: true,
      entryFeeAmount: null, entryFeePointTypeId: null, eligibleFishTypeIds: [],
      eligibleCategories: [], effectiveEligibleFishCount: 0,
      rewardRules: [{ id: 'r1', scoreCategory: 1, targetFishTypeId: null, placement: 1,
        rewardKind: 0, points: 100, entryFeePercentage: null, pointTypeId: 'pt1', goldAmount: null, enabled: true }],
    };
    vi.mocked(fetchFishingAdminState).mockResolvedValueOnce({ ...initial, tournaments: [tournament] });
    vi.mocked(startFishingTournament).mockResolvedValueOnce({ ...tournament, status: 2 });
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MantineProvider><MemoryRouter><FishingAdminPage /></MemoryRouter></MantineProvider>
      </QueryClientProvider>,
    );
    fireEvent.click(await screen.findByText('Tournaments (1)'));
    expect(screen.queryByText(/Legacy Manual Tournament Editor/)).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'New Legacy Draft' })).not.toBeInTheDocument();
    const row = screen.getByText('Test Tournament').closest('tr')!;
    // Clone & Launch, Duplicate, Start, Delete
    fireEvent.click(within(row).getAllByRole('button')[2]);
    await waitFor(() => expect(startFishingTournament).toHaveBeenCalledWith('t1'));
  });

  it('shows the access message to users who are not Streamers or Editors', () => {
    bootstrap.isEditorOrStreamer = false;
    vi.mocked(fetchFishingAdminState).mockClear();
    try {
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MantineProvider>
          <MemoryRouter>
            <FishingAdminPage />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>,
    );
      expect(screen.getByText('Only Streamers and Editors can access this page.')).toBeInTheDocument();
      expect(fetchFishingAdminState).not.toHaveBeenCalled();
    } finally {
      bootstrap.isEditorOrStreamer = true;
    }
  });
});
