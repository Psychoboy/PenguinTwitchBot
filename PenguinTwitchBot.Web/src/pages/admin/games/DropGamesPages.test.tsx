import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { BalloonAscentPage } from './BalloonAscentPage';
import { CurlingGamePage } from './CurlingGamePage';
import { GolfGamePage } from './GolfGamePage';
import { ParachuteDropPage } from './ParachuteDropPage';
import { PlatformRoulettePage } from './PlatformRoulettePage';
import { PlinkoBouncePage } from './PlinkoBouncePage';
import { RacingGamePage } from './RacingGamePage';
import { UfoClawPage } from './UfoClawPage';

const DEFAULT_SOUND = { enabled: false, audioFile: '', volume: 50, volumeDb: null };

vi.mock('../../../api/ufoClawApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api/ufoClawApi')>();
  return {
    ...actual,
    fetchUfoClawState: vi.fn(async () => ({
      defaultMessages: { prizeResult: 'Default {winner}' },
      dropGamesEnabled: true,
      overlayKey: 'test-key',
      busy: false,
      eligibleCount: 1,
      mode: 'prizes',
      prizeSetId: 'set1',
      visible: false,
      entriesOpen: false,
      viewers: [],
      completedGrab: null,
      settings: {
        enabled: true,
        removeWinners: false,
        tease: true,
        slipChancePercent: 20,
        maxSuspenseDrops: 3,
        durationSeconds: 20,
        revealSeconds: 4,
        movementSpeed: 1,
        volume: 0.5,
        soundEnabled: true,
        autoHide: false,
        pitBackgroundEnabled: true,
        leftSafeGapPixels: 0,
        rightSafeGapPixels: 0,
        vesselImageUrl: '',
        grabSoundUrl: '',
        revealSoundUrl: '',
        announceSessionStatusInChat: true,
        messages: {
          entriesOpen: 'Claw open',
          entriesClose: '',
          grabStart: '',
          prizeResult: 'Got {winner}',
          viewerResult: '',
          entriesClosedReply: '',
          entriesFullReply: '',
          joined: '',
          alreadyJoined: '',
          overlayPrizeResult: '{winner}',
          overlayViewerResult: '{winner}',
        },
        prizeSets: [
          {
            id: 'set1',
            name: 'Default Prizes',
            entries: [
              {
                id: 'e1',
                label: 'Mystery Box',
                value: '100',
                weight: 1,
                enabled: true,
                color: '#2ec4b6',
                imageUrl: '',
              },
            ],
          },
        ],
      },
    })),
  };
});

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

vi.mock('../../../api/dropGamesApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api/dropGamesApi')>();
  return {
    ...actual,
    fetchParachuteState: vi.fn(async () => ({
      dropGamesEnabled: true,
      overlayKey: 'test-key',
      themes: [{ id: 'spring', name: 'Spring', isStock: true }],
      settings: {
        gameEnabled: true,
        activeThemeId: 'spring',
        targetWidthPercent: 20,
        targetCenterX: 0.5,
        gravity: 1,
        bounciness: 0.8,
        mass: 1,
        defaultDropletCount: 5,
        defaultKnockbackMultiplier: 1,
        defaultDropletSize: 'Medium',
        defaultDropletRandomSizes: ['Small', 'Medium', 'Large', 'Giant'],
        defaultDropletSpeed: 'Normal',
        defaultDropletPattern: 'Targeted',
        enableRockets: true,
        rocketLaunchPattern: 'Targeted',
        crashLandingScoreMode: 0,
        rocketKnockbackMultiplier: 1,
        directHitKillsParachute: true,
        canopyKillChance: 1,
        sessionModeEnabled: true,
        controlCommandMinimumRank: 5,
        autoStartOnCommand: true,
        defaultSessionDurationSeconds: 100,
        maxDropsPerUserPerSession: 0,
        showHeaderBanner: true,
        headerPosition: 'TopCenter',
        headerCustomYOffset: 18,
        showTimer: true,
        showDropCount: true,
        showFreePlayCounter: true,
        maxConcurrentSounds: 3,
        announceSessionStatusInChat: true,
        sessionStartChatMessageTemplate: '',
        sessionEndChatMessageTemplate: '',
        startSound: DEFAULT_SOUND,
        endSound: DEFAULT_SOUND,
        dropSound: DEFAULT_SOUND,
        parachuteFlapSound: DEFAULT_SOUND,
        winSound: DEFAULT_SOUND,
        rocketLaunchSound: DEFAULT_SOUND,
        rocketExplodeSound: DEFAULT_SOUND,
        parachutePopSound: DEFAULT_SOUND,
        cannonballSound: DEFAULT_SOUND,
        crashLandSound: DEFAULT_SOUND,
      },
    })),
    fetchPlinkoState: vi.fn(async () => ({
      dropGamesEnabled: true,
      overlayKey: 'test-key',
      themes: [{ id: 'spring', name: 'Spring', isStock: true }],
      settings: {
        gameEnabled: true,
        activeThemeId: 'spring',
        rowCount: 4,
        pegRadius: 12,
        pegTransparency: 15,
        puckRadius: 36,
        bucketHeight: 120,
        gravity: 1,
        bounciness: 0.8,
        mass: 1,
        buckets: [
          { label: 'WIN', score: 100, isWin: true, color: '#22C55E', weight: 50 },
          { label: 'MISS', score: 0, isWin: false, color: '#64748B', weight: 50 },
        ],
        autoAvoidOverlap: true,
        nameFontSize: 18,
        sessionModeEnabled: true,
        controlCommandMinimumRank: 5,
        autoStartOnCommand: true,
        defaultSessionDurationSeconds: 100,
        maxDropsPerUserPerSession: 0,
        showHeaderBanner: true,
        headerPosition: 'TopCenter',
        headerCustomYOffset: 18,
        showTimer: true,
        showTokenCount: true,
        showFreePlayCounter: true,
        maxConcurrentSounds: 3,
        announceSessionStatusInChat: true,
        sessionStartChatMessageTemplate: '',
        sessionEndChatMessageTemplate: '',
        startSound: DEFAULT_SOUND,
        endSound: DEFAULT_SOUND,
        dropSound: DEFAULT_SOUND,
        winSound: DEFAULT_SOUND,
        pegCollisionSound: DEFAULT_SOUND,
      },
    })),
    fetchBalloonState: vi.fn(async () => ({
      dropGamesEnabled: true,
      overlayKey: 'test-key',
      themes: [{ id: 'spring', name: 'Spring', isStock: true }],
      settings: {
        gameEnabled: true,
        activeThemeId: 'spring',
        targetWidthPercent: 20,
        targetCenterX: 0.5,
        targetSpeed: 0.5,
        targetAlpha: 1,
        buoyancy: 1,
        swayAmount: 1,
        bounciness: 0.8,
        mass: 1,
        enableHazards: true,
        defaultHazardEmote: '',
        enableDarts: true,
        dartPopChance: 1,
        defaultDartEmote: '',
        enableAnvils: true,
        anvilKnockbackMultiplier: 1,
        defaultAnvilEmote: '',
        enableNudges: true,
        defaultNudgeEmote: '',
        enableWindGusts: true,
        defaultWindGustEmote: '',
        poppedScoreMode: 1,
        sessionModeEnabled: true,
        controlCommandMinimumRank: 5,
        autoStartOnCommand: true,
        defaultSessionDurationSeconds: 100,
        maxDropsPerUserPerSession: 0,
        showHeaderBanner: true,
        headerPosition: 'TopCenter',
        headerCustomYOffset: 18,
        showTimer: true,
        showDropCount: true,
        showFreePlayCounter: true,
        maxConcurrentSounds: 3,
        announceSessionStatusInChat: true,
        sessionStartChatMessageTemplate: '',
        sessionEndChatMessageTemplate: '',
        startSound: DEFAULT_SOUND,
        endSound: DEFAULT_SOUND,
        launchSound: DEFAULT_SOUND,
        popSound: DEFAULT_SOUND,
        bonkSound: DEFAULT_SOUND,
        nudgeSound: DEFAULT_SOUND,
        winSound: DEFAULT_SOUND,
      },
    })),
    fetchPlatformState: vi.fn(async () => ({
      dropGamesEnabled: true,
      overlayKey: 'test-key',
      themes: [{ id: 'spring', name: 'Spring', isStock: true }],
      settings: {
        gameEnabled: true,
        activeThemeId: 'spring',
        stripPosition: 0,
        trackThicknessPercent: 14,
        padAlpha: 1,
        padCount: 5,
        secondsBetweenFalls: 4,
        enableSuspense: true,
        allowPadChoice: true,
        winScore: 25,
        scorePerPadOutlasted: 2,
        maxPlayers: 100,
        controlCommandMinimumRank: 5,
        autoStartOnCommand: true,
        defaultSessionDurationSeconds: 45,
        autoAvoidOverlap: true,
        showHeaderBanner: true,
        headerPosition: 'TopCenter',
        headerCustomYOffset: 18,
        showTimer: true,
        showDropCount: true,
        nameFontSize: 16,
        maxConcurrentSounds: 3,
        announceSessionStatusInChat: true,
        sessionStartChatMessageTemplate: '',
        sessionEndChatMessageTemplate: '',
        startSound: DEFAULT_SOUND,
        endSound: DEFAULT_SOUND,
        landSound: DEFAULT_SOUND,
        wobbleSound: DEFAULT_SOUND,
        fakeOutSound: DEFAULT_SOUND,
        drumrollSound: DEFAULT_SOUND,
        fallSound: DEFAULT_SOUND,
        winSound: DEFAULT_SOUND,
      },
    })),
    fetchCurlingState: vi.fn(async () => ({
      dropGamesEnabled: true,
      overlayKey: 'test-key',
      themes: [{ id: 'spring', name: 'Spring', isStock: true }],
      settings: {
        gameEnabled: true,
        activeThemeId: 'spring',
        stripPosition: 0,
        slideDirection: 0,
        trackThicknessPercent: 8,
        boardAlpha: 0.72,
        targetAlpha: 0.9,
        showBoardBorders: true,
        scoringType: 0,
        maxScore: 100,
        collisionMode: 0,
        enableDynamicIceConditions: false,
        iceCondition: 0,
        targetDistanceMode: 0,
        targetDistancePercent: 84,
        enableViewerPowerControl: true,
        powerVariancePercent: 10,
        defaultPowerMin: 35,
        defaultPowerMax: 85,
        lastCallCutoffSeconds: 10,
        sessionModeEnabled: true,
        controlCommandMinimumRank: 5,
        autoStartOnCommand: true,
        defaultSessionDurationSeconds: 100,
        maxDropsPerUserPerSession: 0,
        showHeaderBanner: true,
        headerPosition: 'TopCenter',
        headerCustomYOffset: 18,
        showTimer: true,
        showDropCount: true,
        showFreePlayCounter: true,
        maxConcurrentSounds: 3,
        announceSessionStatusInChat: true,
        sessionStartChatMessageTemplate: '',
        sessionEndChatMessageTemplate: '',
        startSound: DEFAULT_SOUND,
        endSound: DEFAULT_SOUND,
        slideSound: DEFAULT_SOUND,
        sweepSound: DEFAULT_SOUND,
        hitSound: DEFAULT_SOUND,
        scoreSound: DEFAULT_SOUND,
        winSound: DEFAULT_SOUND,
        foulSound: DEFAULT_SOUND,
      },
    })),
    fetchGolfState: vi.fn(async () => ({
      dropGamesEnabled: true,
      overlayKey: 'test-key',
      themes: [{ id: 'spring', name: 'Spring', isStock: true }],
      settings: {
        gameEnabled: true,
        activeThemeId: 'spring',
        stripPosition: 0,
        slideDirection: 0,
        trackThicknessPercent: 8,
        boardAlpha: 0.72,
        targetAlpha: 0.9,
        showBoardBorders: true,
        maxStrokesPerPlayer: 3,
        strokePenaltyPoints: 15,
        maxScore: 100,
        collisionMode: 0,
        enableDynamicGreenConditions: false,
        greenCondition: 0,
        targetDistanceMode: 0,
        targetDistancePercent: 82,
        pinDistanceMinPercent: 60,
        pinDistanceMaxPercent: 88,
        driverPowerMultiplier: 1.25,
        wedgePowerMultiplier: 0.8,
        putterPowerMultiplier: 0.45,
        enableViewerPowerControl: true,
        powerVariancePercent: 8,
        defaultPowerMin: 50,
        defaultPowerMax: 85,
        lastCallCutoffSeconds: 10,
        sessionModeEnabled: true,
        controlCommandMinimumRank: 5,
        autoStartOnCommand: true,
        defaultSessionDurationSeconds: 100,
        maxDropsPerUserPerSession: 0,
        showHeaderBanner: true,
        headerPosition: 'TopCenter',
        headerCustomYOffset: 18,
        showTimer: true,
        showDropCount: true,
        showFreePlayCounter: true,
        maxConcurrentSounds: 3,
        announceSessionStatusInChat: true,
        sessionStartChatMessageTemplate: '',
        sessionEndChatMessageTemplate: '',
        startSound: DEFAULT_SOUND,
        endSound: DEFAULT_SOUND,
        strikeSound: DEFAULT_SOUND,
        bounceSound: DEFAULT_SOUND,
        cupSound: DEFAULT_SOUND,
        lipOutSound: DEFAULT_SOUND,
        winSound: DEFAULT_SOUND,
      },
    })),
    fetchRacingState: vi.fn(async () => ({
      dropGamesEnabled: true,
      overlayKey: 'test-key',
      themes: [{ id: 'spring', name: 'Spring', isStock: true }],
      defaultMessages: {
        sessionStart: 'Lobby open!',
        sessionEnd: 'Race finished!',
        raceStart: 'Green flag!',
        heatComplete: 'Heat complete!',
        championshipFinalStart: 'Final start!',
        championshipFinalComplete: 'Final complete!',
        derbyFinalComplete: 'Derby complete!',
        raceComplete: 'Race complete!',
        raceWin: '{user} wins!',
        derbyChampion: '{user} is derby champ!',
        derbyKnockout: '{attacker} KO {victim}',
        timeTrialComplete: '{user} {time}',
        raceInProgress: 'In progress',
        noLobbyOpen: 'No lobby',
        gridFull: 'Grid full',
        userJoined: '',
        alreadyJoined: '',
        overlayLobbyTitle: 'RACE LOBBY',
        overlayLobbySubtitle: '{seconds}s',
        overlayPodiumTitle: 'PODIUM',
        overlayDerbyPodiumTitle: 'DERBY PODIUM',
        overlayTimeTrialTitle: 'TIME TRIAL',
        overlayNewRecord: 'NEW RECORD!',
      },
      settings: {
        gameEnabled: true,
        activeThemeId: 'spring',
        trackType: 0,
        stripPosition: 0,
        trackAlpha: 0.72,
        trackThicknessPercent: 4.2,
        showTrackBorders: true,
        defaultGameMode: 0,
        lobbyDurationSeconds: 60,
        totalLaps: 3,
        maxRacersPerHeat: 12,
        maxLobbyRacers: 0,
        baseSpeed: 0.5,
        autoStartOnCommand: true,
        controlCommandMinimumRank: 5,
        enableVehicleCollisions: true,
        enableDrafting: true,
        enableDebrisHazards: true,
        debrisDensity: 6,
        enableRubberBanding: true,
        rubberBandStrength: 0.2,
        enableVehicleDamage: false,
        enableItemPickups: true,
        startingHealth: 100,
        ramDamageMultiplier: 1.0,
        derbyKnockoutPoints: 25,
        winPointsFirst: 100,
        winPointsSecond: 50,
        winPointsThird: 25,
        participationPoints: 10,
        maxConcurrentSounds: 4,
        announceSessionStatusInChat: true,
        messages: {
          sessionStart: 'Lobby open!',
          sessionEnd: 'Race finished!',
          raceStart: 'Green flag!',
          heatComplete: 'Heat complete!',
          championshipFinalStart: 'Final start!',
          championshipFinalComplete: 'Final complete!',
          derbyFinalComplete: 'Derby complete!',
          raceComplete: 'Race complete!',
          raceWin: '{user} wins!',
          derbyChampion: '{user} is derby champ!',
          derbyKnockout: '{attacker} KO {victim}',
          timeTrialComplete: '{user} {time}',
          raceInProgress: 'In progress',
          noLobbyOpen: 'No lobby',
          gridFull: 'Grid full',
          userJoined: '',
          alreadyJoined: '',
          overlayLobbyTitle: 'RACE LOBBY',
          overlayLobbySubtitle: '{seconds}s',
          overlayPodiumTitle: 'PODIUM',
          overlayDerbyPodiumTitle: 'DERBY PODIUM',
          overlayTimeTrialTitle: 'TIME TRIAL',
          overlayNewRecord: 'NEW RECORD!',
        },
        startSound: DEFAULT_SOUND,
        countdownSound: DEFAULT_SOUND,
        endSound: DEFAULT_SOUND,
        engineSound: DEFAULT_SOUND,
        screechSound: DEFAULT_SOUND,
        crashSound: DEFAULT_SOUND,
        boostSound: DEFAULT_SOUND,
        winSound: DEFAULT_SOUND,
      },
    })),
  };
});

function renderPage(ui: React.ReactElement) {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={qc}>
      <MantineProvider>
        <MemoryRouter>{ui}</MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>,
  );
}

describe('CP-3.5B Drop Games (Parachute, Plinko, Balloon)', () => {
  it('renders ParachuteDropPage with gameplay settings and live tester', async () => {
    renderPage(<ParachuteDropPage />);
    await waitFor(() => {
      expect(screen.getByText('Parachute Drop')).toBeInTheDocument();
      expect(screen.getByText('Gameplay & Target Configuration')).toBeInTheDocument();
      expect(screen.getAllByText('Test Parachute Drop Live').length).toBeGreaterThan(0);
    });
  });

  it('renders PlinkoBouncePage with board settings and prize buckets', async () => {
    renderPage(<PlinkoBouncePage />);
    await waitFor(() => {
      expect(screen.getByText('Plinko Bounce')).toBeInTheDocument();
      expect(screen.getByText('Prize Buckets (2)')).toBeInTheDocument();
      expect(screen.getAllByText('Test Plinko Bounce Live').length).toBeGreaterThan(0);
    });
  });

  it('renders BalloonAscentPage with cloud settings and live tester', async () => {
    renderPage(<BalloonAscentPage />);
    await waitFor(() => {
      expect(screen.getByText('Balloon Ascent')).toBeInTheDocument();
      expect(screen.getByText('Cloud Platform & Flight Settings')).toBeInTheDocument();
      expect(screen.getAllByText('Live Balloon Ascent Tester').length).toBeGreaterThan(0);
    });
  });
});

describe('CP-3.5C Drop Games (Curling, Golf, Racing)', () => {
  it('renders CurlingGamePage with sheet settings and live tester', async () => {
    renderPage(<CurlingGamePage />);
    await waitFor(() => {
      expect(screen.getByText('Curling / Shuffleboard')).toBeInTheDocument();
      expect(screen.getByText('Sheet Track & Screen Placement')).toBeInTheDocument();
      expect(screen.getAllByText('Live Curling Tester').length).toBeGreaterThan(0);
    });
  });

  it('renders PlatformRoulettePage with pad settings, points and live tester', async () => {
    renderPage(<PlatformRoulettePage />);
    await waitFor(() => {
      expect(screen.getByText('Platforms Roulette')).toBeInTheDocument();
      expect(screen.getByText('Pads & Screen Placement')).toBeInTheDocument();
      expect(screen.getByText(/A winner scores 33 with 5 pads/)).toBeInTheDocument();
      expect(screen.getAllByText('Live Platforms Roulette Tester').length).toBeGreaterThan(0);
    });
  });

  it('renders GolfGamePage with green settings and live tester', async () => {
    renderPage(<GolfGamePage />);
    await waitFor(() => {
      expect(screen.getByText('Golf (Chip & Putt)')).toBeInTheDocument();
      expect(screen.getByText('Putting Green & Non-Intrusive Strip Layout')).toBeInTheDocument();
      expect(screen.getAllByText('Live Golf Tester').length).toBeGreaterThan(0);
    });
  });

  it('renders RacingGamePage with track layout and live tester', async () => {
    renderPage(<RacingGamePage />);
    await waitFor(() => {
      expect(screen.getByText('Racing Minigame')).toBeInTheDocument();
      expect(screen.getByText('Circuit Geometry & Screen Placement')).toBeInTheDocument();
      expect(screen.getByText('Live Racing Tester')).toBeInTheDocument();
    });
  });
});

describe('CP-3.5D UFO Claw', () => {
  it('renders UfoClawPage with control bar and prize set editor', async () => {
    renderPage(<UfoClawPage />);
    await waitFor(() => {
      expect(screen.getByText('UFO Claw')).toBeInTheDocument();
      expect(screen.getAllByDisplayValue('Default Prizes').length).toBeGreaterThan(0);
      expect(screen.getByDisplayValue('Mystery Box')).toBeInTheDocument();
    });
    fireEvent.click(screen.getByRole('tab', { name: 'Messages & Chat' }));
    expect(await screen.findByDisplayValue('Got {winner}')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Reset Prize Result Announcement to default' }));
    expect(await screen.findByDisplayValue('Default {winner}')).toBeInTheDocument();
  });
});
