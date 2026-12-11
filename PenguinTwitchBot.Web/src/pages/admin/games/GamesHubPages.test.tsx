import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { ChatGameSettingsPage } from './ChatGameSettingsPage';
import { GamesHubPage } from './GamesHubPage';
import { GameThemesPage } from './GameThemesPage';
import { RaffleDefaultsPage } from './RaffleDefaultsPage';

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

vi.mock('../../../api/gamesAdminApi', () => ({
  fetchGamesHub: vi.fn(async () => ({
    pacing: {
      pacingMode: 'Normal',
      globalMinigameGapSeconds: 480,
      suppressCooldownChatMessages: false,
      suppressAutomatedPointAddChatMessages: false,
      remainingGapSeconds: 0,
    },
    dropGamesEnabled: true,
    games: [
      {
        id: 'parachute',
        title: 'Parachute Drop',
        kind: 'Overlay',
        route: '/games/parachute',
        defaultCommandName: 'drop',
        commandLabel: '!drop',
        featureKey: 'DropGames',
        enabled: true,
        hasFeature: true,
        description: 'Drop through hazards and land for a prize.',
        helpTopic: null,
        hasOutcomeAutomations: true,
      },
      {
        id: 'defuse',
        title: 'Defuse',
        kind: 'Chat',
        route: '/games/chat-settings?game=defuse',
        defaultCommandName: 'defuse',
        commandLabel: '!defuse',
        featureKey: 'Defuse',
        enabled: true,
        hasFeature: true,
        description: 'Choose a wire and try to defuse the bomb.',
        helpTopic: 'game-settings',
        hasOutcomeAutomations: true,
      },
    ],
  })),
  updateGamePacing: vi.fn(),
  resetGamePacingGap: vi.fn(),
  setGameFeatureEnabled: vi.fn(),
  fetchRaffleDefaults: vi.fn(async () => ({
    pointTypes: [{ id: 'pt-1', name: 'Points' }],
    entries: [
      {
        raffleNames: ['Stream Raffle'],
        pointGameName: 'Raffle:Stream Raffle',
        hasExplicitPointTypeOverride: false,
        isDynamic: false,
        isOwnedByOtherSettingsSurface: false,
        pointTypeId: 'pt-1',
      },
    ],
  })),
  saveRaffleDefault: vi.fn(),
  fetchChatGameSettings: vi.fn(async () => ({
    id: 'defuse',
    title: 'Defuse',
    description: 'Choose a wire and try to defuse the bomb.',
    defaultCommandName: 'defuse',
    featureKey: 'Defuse',
    enabled: true,
    hasFeature: true,
    helpTopic: 'game-settings',
    hasOutcomeAutomations: true,
    commands: [
      {
        id: 'cmd-1',
        commandName: 'defuse',
        customCommandName: 'defuse',
        cooldowns: 'None',
        disabled: false,
        disabledByFeature: false,
      },
    ],
    pointsGameName: 'Defuse',
    pointTypes: [{ id: 'pt-1', name: 'Points' }],
    selectedPointTypeId: 'pt-1',
    sections: [
      {
        title: 'General',
        description: 'Core defuse configuration',
        columns: 2,
        fields: [
          {
            key: 'WireCount',
            label: 'Wire Count',
            fieldType: 'Int',
            helperText: 'Number of wires',
            min: 2,
            max: 10,
            required: true,
          },
        ],
      },
    ],
    values: { WireCount: 4 },
    extraActions: [],
  })),
  saveChatGameSettings: vi.fn(),
  runChatGameExtraAction: vi.fn(),
  fetchGameAutomations: vi.fn(async () => ({
    defaultCommandName: 'defuse',
    hasWinAndBullseyeWarning: false,
    outcomes: [],
    allActions: [],
    pointTypes: ['Points'],
    operations: ['Add', 'Subtract', 'Set', 'AddActive'],
    prizeLabels: [],
  })),
  previewAutomationAmount: vi.fn(),
  createGameAutomation: vi.fn(),
  fetchGameThemes: vi.fn(async () => ({
    dropGamesEnabled: true,
    themes: [
      {
        id: 'spring',
        name: 'Spring (Cherry Blossoms)',
        isStock: true,
        seasonPreset: 'spring',
        enableBackgroundParticles: true,
        particleType: 'petals',
        particleDensity: 40,
        enableLandingParticles: true,
        landingParticleType: 'petals',
        landingParticleDensity: 36,
        primaryColor: '#FF8FA3',
        secondaryColor: '#FFB7C5',
        accentColor: '#FFE066',
        targetColor: '#6BCB77',
        textColor: '#FFFFFF',
        defaultCharacterImageUrl: '',
        defaultDropletImageUrl: '',
        parachuteCanopyImageUrl: '',
        targetPlatformImageUrl: '',
        plinkoBoardBackgroundImageUrl: '',
        plinkoPegImageUrl: '',
        plinkoWinningSlotImageUrl: '',
        plinkoDividerImageUrl: '',
        balloonCanopyImageUrl: '',
        balloonCloudPlatformImageUrl: '',
        balloonDebrisImageUrl: '',
        balloonDartImageUrl: '',
        balloonAnvilImageUrl: '',
        balloonNudgeImageUrl: '',
        balloonWindGustImageUrl: '',
        curlingStoneImageUrl: '',
        curlingHouseImageUrl: '',
        golfBallImageUrl: '',
        golfFlagPinImageUrl: '',
        golfGreenImageUrl: '',
        racingVehicleImageUrl: '',
        racingTrackImageUrl: '',
        racingHazardImageUrl: '',
        racingBoostImageUrl: '',
      },
    ],
    soundFallbacks: {},
  })),
  saveGameThemes: vi.fn(),
  restoreStockGameThemes: vi.fn(),
}));

vi.mock('../../../api/liveToolsApi', () => ({
  fetchMediaFiles: vi.fn(async () => []),
  fetchMediaEmotes: vi.fn(async () => ({})),
  uploadMediaFile: vi.fn(),
  deleteMediaFile: vi.fn(),
}));

function renderPage(ui: React.ReactElement, initialRoute = '/games') {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={qc}>
      <MantineProvider>
        <MemoryRouter initialEntries={[initialRoute]}>{ui}</MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>,
  );
}

describe('CP-3.5A Games Hub, Chat Games, Raffles, & Themes', () => {
  it('renders GamesHubPage with pacing controls and game cards', async () => {
    renderPage(<GamesHubPage />, '/games');
    await waitFor(() => {
      expect(screen.getByText('Chat Noise & Game Pacing')).toBeInTheDocument();
      expect(screen.getByText('Parachute Drop')).toBeInTheDocument();
      expect(screen.getByText('Defuse')).toBeInTheDocument();
    });
  });

  it('renders ChatGameSettingsPage for a selected chat game', async () => {
    renderPage(<ChatGameSettingsPage />, '/games/chat-settings?game=defuse');
    await waitFor(() => {
      expect(screen.getByText('Defuse')).toBeInTheDocument();
      expect(screen.getByText('Wire Count')).toBeInTheDocument();
      expect(screen.getByRole('button', { name: 'Save Settings' })).toBeInTheDocument();
    });
  });

  it('renders RaffleDefaultsPage with discovered raffle entries', async () => {
    renderPage(<RaffleDefaultsPage />, '/games/raffles');
    await waitFor(() => {
      expect(screen.getByText('Raffle Defaults')).toBeInTheDocument();
      expect(screen.getByText('Stream Raffle')).toBeInTheDocument();
    });
  });

  it('renders GameThemesPage with stock theme editor', async () => {
    renderPage(<GameThemesPage />, '/games/themes');
    await waitFor(() => {
      expect(screen.getByText('Minigame Themes & Assets')).toBeInTheDocument();
      expect(screen.getByText(/Editing Theme: Spring/)).toBeInTheDocument();
    });
  });
});
