import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { clearStarshipCrewRole, fetchStarshipAdminState, triggerStarshipLiveControl } from '../../../api/starshipApi';
import { StarshipExpeditionPage } from './StarshipExpeditionPage';

const DEFAULT_SOUND = { enabled: false, audioFile: '', volume: 50, volumeDb: null };

vi.mock('../../../hooks/useAppBootstrap', () => ({
  useAppBootstrap: () => ({
    isLoading: false,
    isAuthenticated: true,
    isStreamer: true,
    isEditorOrStreamer: true,
    isModeratorOrStreamer: true,
    user: { isAuthenticated: true, username: 'Streamer', roles: ['Streamer'] },
  }),
}));

vi.mock('../../../api/starshipApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api/starshipApi')>();
  return {
    ...actual,
    clearStarshipCrewRole: vi.fn(),
    triggerStarshipLiveControl: vi.fn(),
    fetchStarshipAdminState: vi.fn(async () => ({
      dropGamesEnabled: true,
      overlayKey: 'test-key',
      liveSnapshot: null,
      pointTypes: [{ id: 'pt-1', name: 'Credits' }],
      actions: [{ id: 'act-1', name: 'Celebration' }],
      defaultMessages: {
        joinSuccess: 'Joined!',
        joinSuccessEventOpen: 'Joined!',
        alreadyAboard: 'Already aboard',
        alreadyAboardEventOpen: 'Already aboard',
        alreadyVotedEventOpen: 'Already voted',
        voteRecorded: 'Vote recorded',
        votePrompt: 'Vote prompt',
        startSuccess: 'Started',
        startNotAuthorized: 'Not authorized',
        stopAborted: 'Aborted',
        stopNoneActive: 'None active',
        stopNotAuthorized: 'Not authorized',
        advanceNotAuthorized: 'Not authorized',
        help: 'Help',
        eventOpened: 'Event opened',
        eventStepAdvanced: 'Step advanced',
      },
      metadata: {
        builtInRoutes: ['Core Route', 'Rim Route'],
        builtInSectors: ['Outer Rim', 'Nebula Belt'],
        rewardEventTypes: ['SalvageFound'],
        subjectStyles: ['', 'signal'],
        objectKinds: ['', 'beacon'],
        fontFamilies: ['System'],
        overlayDisplayModes: { AlwaysVisible: 'Always visible' },
        builtInEventTypes: ['RouteChoice', 'SalvageFound'],
        structuralEventTypes: ['RouteChoice'],
        allOutcomes: ['Success', 'Failure', 'Passed'],
        defaultShipFailureEffects: {},
        maximumLegCount: 20,
        maximumEventIntervalLimitMinutes: 60,
        maximumCustomRoutes: 10,
        maximumCustomSectors: 20,
        maximumChoices: 6,
        maximumTotalSteps: 12,
        maximumPathSteps: 8,
      },
      settings: {
        gameEnabled: true,
        legCount: 6,
        stationIntervalLegs: 3,
        minimumEventIntervalMinutes: 5,
        maximumEventIntervalMinutes: 10,
        eventVoteDurationSeconds: 60,
        boardingDurationSeconds: 45,
        activeCrewRewardsOnly: false,
        controlCommandMinimumRank: 5,
        shipSystems: {
          enabled: true,
          maximumHull: 80,
          startingHull: 80,
          startingSupplies: 55,
          travelSuppliesCost: 8,
          emptySuppliesSuccessPenaltyPercent: 15,
          stationResupplyAmount: 35,
          stationRepairAmount: 30,
          stationRepairSuppliesCost: 15,
          continueSuccessBonusPercent: 5,
          defaultEventSuccessChancePercent: 70,
          enableGraduatedOutcomes: true,
          criticalSuccessSharePercent: 15,
          criticalSuccessRewardMultiplierPercent: 150,
          criticalSuccessBoostsRarity: true,
          partialSuccessBandPercent: 10,
          partialSuccessRewardPercent: 50,
          partialSuccessPenaltyPercent: 50,
          criticalFailureSharePercent: 15,
          criticalFailurePenaltyMultiplierPercent: 150,
        },
        customRoutes: [],
        disabledBuiltInRoutes: [],
        eventOnlyRoutes: [],
        customSectors: [],
        disabledBuiltInSectors: [],
        eventCatalog: [
          {
            eventType: 'SalvageFound',
            title: 'Salvage Field',
            description: 'Debris near {subject}',
            choices: [],
            defaultChoiceId: '',
            successStory: 'Recovered {loot}',
            failureStory: 'Failed',
            enabled: true,
            weight: 3,
            sortOrder: 1,
            allowedRoutes: [],
            allowedSectors: [],
            subjectStyle: 'signal',
            subjectNames: [],
            objectKind: 'beacon',
            images: [],
            lootByTier: {},
            rewardProfileId: 'prof-1',
            startStepId: 'approach',
            defaultStepSuppliesCost: 0,
            steps: [],
            openSound: { override: false, enabled: false, audioFile: '', volume: 50, volumeDb: null },
          },
        ],
        rewardProfiles: [
          {
            id: 'prof-1',
            name: 'Standard Salvage',
            eventType: 'SalvageFound',
            enabled: true,
            successChancePercent: 70,
            tiers: [
              {
                id: 'common',
                name: 'Common',
                weight: 1,
                color: '#2ec4b6',
                enabled: true,
                rewards: [],
                actions: [],
              },
            ],
            failureActions: [],
            caps: [],
            lossRules: [],
          },
        ],
        eventRewardProfileIds: { SalvageFound: 'prof-1' },
        appearance: {
          panelColor: '#0e1726',
          textColor: '#edf2f7',
          mutedColor: '#9fb3c8',
          accentColor: '#38bdf8',
          highlightColor: '#34d399',
          warningColor: '#f59e0b',
          panelOpacityPercent: 88,
          cornerRadiusPx: 12,
          fontFamily: 'System',
          useShipAccent: true,
          animationsEnabled: true,
          showToasts: true,
          showRouteMap: true,
          overlayDisplayMode: 'AlwaysVisible',
          showEffectChips: true,
          showVoteBars: true,
          showOddsPanel: true,
          showPath: true,
          useBuiltInShipArt: true,
          shipImages: [],
          useBuiltInObjectArt: true,
          objectImages: {},
        },
        announceSessionStatusInChat: true,
        sessionStartChatMessageTemplate: '',
        sessionEndChatMessageTemplate: '',
        messages: {
          joinSuccess: 'Joined!',
          joinSuccessEventOpen: 'Joined!',
          alreadyAboard: 'Already aboard',
          alreadyAboardEventOpen: 'Already aboard',
          alreadyVotedEventOpen: 'Already voted',
          voteRecorded: 'Vote recorded',
          votePrompt: 'Vote prompt',
          startSuccess: 'Started',
          startNotAuthorized: 'Not authorized',
          stopAborted: 'Aborted',
          stopNoneActive: 'None active',
          stopNotAuthorized: 'Not authorized',
          advanceNotAuthorized: 'Not authorized',
          help: 'Help',
          eventOpened: 'Event opened',
          eventStepAdvanced: 'Step advanced',
        },
        boardingOpenSound: DEFAULT_SOUND,
        emergencyReturnSound: DEFAULT_SOUND,
        eventTypeOpenSounds: {},
      },
    })),
  };
});

describe('CP-3.5E StarshipExpeditionPage', () => {
  it('renders Starship Expedition with live control bar and voyage configuration', async () => {
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MantineProvider>
          <MemoryRouter>
            <StarshipExpeditionPage />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>,
    );

    await waitFor(() => {
      expect(screen.getByText('Starship Expedition')).toBeInTheDocument();
      expect(screen.getByText('Expedition Configuration')).toBeInTheDocument();
      expect(screen.getByText('Ship Systems')).toBeInTheDocument();
      expect(screen.getByText('No Active Voyage')).toBeInTheDocument();
    });
  });

  it('opens a blank event dialog and allows converting to a multi-step flow', async () => {
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MantineProvider>
          <MemoryRouter>
            <StarshipExpeditionPage />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>,
    );

    await waitFor(() => {
      expect(screen.getByText('Event Catalog (1)')).toBeInTheDocument();
    });

    fireEvent.click(screen.getByText('Event Catalog (1)'));
    await waitFor(() => {
      expect(screen.getByText('New Blank Event')).toBeInTheDocument();
    });

    fireEvent.click(screen.getByText('New Blank Event'));
    await waitFor(() => {
      expect(screen.getByText('2. Flow & Choices')).toBeInTheDocument();
    });

    fireEvent.click(screen.getByText('2. Flow & Choices'));
    await waitFor(() => {
      expect(screen.getByText('Convert to Multi-Step Flow')).toBeInTheDocument();
    });

    fireEvent.click(screen.getByText('Convert to Multi-Step Flow'));
    await waitFor(() => {
      expect(screen.getByText('Event Flow Map')).toBeInTheDocument();
    });
  });

  it('shows ship bonuses, upgrades, outcome and the active event reward odds while a voyage is live', async () => {
    const mocked = vi.mocked(fetchStarshipAdminState);
    const base = await mocked.getMockImplementation()!();
    mocked.mockResolvedValueOnce({
      ...base,
      liveEventRewardPreview: 'Success 70% / failure 30%. Common 100%: 5-10 Credits (100%). Unbanked loss: None.',
      liveSnapshot: {
        status: 2,
        currentLeg: 2,
        legCount: 5,
        crew: [{}, {}],
        ship: { name: 'Penguin One' },
        voyageOutcome: 'Rich haul',
        returnReason: 'Hull critical',
        shipSystems: {
          integrationEnabled: true,
          hull: 40,
          supplies: 60,
          pendingSuccessBonusPercent: 5,
          activeSuccessBonusPercent: 10,
          rules: { maximumHull: 100 },
          activeUpgrades: [
            { id: 'u1', name: 'Shield Booster', successChanceBonusPercent: 0, travelSuppliesDiscount: 0, hullDamageReductionPercent: 20, pointLossReductionPercent: 0, rewardBonusPercent: 0 },
          ],
        },
        currentEvent: { title: 'Asteroid Field', sector: 'Outer Belt', description: 'Rocks ahead', votes: [{}] },
      },
    } as unknown as Awaited<ReturnType<typeof fetchStarshipAdminState>>);

    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MantineProvider>
          <MemoryRouter>
            <StarshipExpeditionPage />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>,
    );

    expect(await screen.findByText(/Pending bonus \+5 pp \| Active bonus \+\s*10 pp/)).toBeInTheDocument();
    expect(screen.getByText('Upgrades: Shield Booster (-20% hull damage)')).toBeInTheDocument();
    expect(screen.getByText('Voyage: Rich haul')).toBeInTheDocument();
    expect(screen.getByText('Return reason: Hull critical')).toBeInTheDocument();
    expect(screen.getByText(/Success 70% \/ failure 30%/)).toBeInTheDocument();
  });

  it('keeps the stopped voyage when an older crew role response arrives late', async () => {
    const live = {
      status: 0,
      updatedAtUtc: '2026-12-14T10:00:00Z',
      currentLeg: 1,
      legCount: 5,
      crew: [{ userId: 'u1', userName: 'psy', displayName: 'Psy' }],
      ship: { name: 'Penguin One' },
      crewRoles: {
        rules: { roleNames: {}, roleShortTags: {}, disabledRoles: [] },
        assignments: [{ roleId: 'captain', userId: 'u1', consecutiveMissedEvents: 0, endedAtSequence: null }],
        heldVacantRoles: [],
      },
    };
    type Snapshot = Awaited<ReturnType<typeof clearStarshipCrewRole>>;
    const mocked = vi.mocked(fetchStarshipAdminState);
    const base = await mocked.getMockImplementation()!();
    mocked.mockResolvedValueOnce({ ...base, liveSnapshot: live as unknown as Snapshot });
    let finishClear: (snapshot: Snapshot) => void = () => {};
    vi.mocked(clearStarshipCrewRole).mockReturnValueOnce(new Promise((resolve) => (finishClear = resolve)));
    vi.mocked(triggerStarshipLiveControl).mockResolvedValueOnce({
      ...live,
      status: 3,
      updatedAtUtc: '2026-12-14T10:00:02Z',
    } as unknown as Snapshot);

    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MantineProvider>
          <MemoryRouter>
            <StarshipExpeditionPage />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>,
    );

    fireEvent.click((await screen.findAllByRole('button', { name: 'Clear' }))[0]);
    await waitFor(() => expect(clearStarshipCrewRole).toHaveBeenCalled());
    fireEvent.click(screen.getByRole('button', { name: 'Stop' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Stop Expedition' }));
    expect(await screen.findByText('Penguin One: Aborted')).toBeInTheDocument();

    finishClear({ ...live, updatedAtUtc: '2026-12-14T10:00:01Z' } as unknown as Snapshot);
    await waitFor(() => expect(qc.isMutating()).toBe(0));
    expect(screen.getByText('Penguin One: Aborted')).toBeInTheDocument();
  });
});
