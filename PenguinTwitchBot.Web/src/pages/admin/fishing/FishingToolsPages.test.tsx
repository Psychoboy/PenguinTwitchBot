import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { previewFishingPricing, tryFishingOdds } from '../../../api/fishingToolsApi';
import { FishingBalanceAnalysisPage } from './FishingBalanceAnalysisPage';
import { ImageProcessingPage } from './ImageProcessingPage';

const bootstrap = vi.hoisted(() => ({ isEditorOrStreamer: true }));

const pricing = vi.hoisted(() => {
  const settings = {
    targetWeeks: 26,
    playerGroup: 'Regular',
    historyDays: 90,
    bonusTimePercent: null,
    bonusLuckMultiplier: 2,
  };
  const preview = {
    settings,
    habitsSource: 'Saved',
    habits: {
      from: '2026-10-01T00:00:00Z',
      to: '2026-12-31T00:00:00Z',
      streams: 24,
      streamsPerWeek: 2,
      players: 30,
      bonusTimePercent: null,
      groups: [{ group: 'Regular', castsPerStream: 18, attendancePercent: 60, castsPerWeek: 21.6 }],
    },
    bonusTimePercent: 0,
    recommendedPrices: { 'Test Rod': 100 },
    items: [{ itemName: 'Test Rod', slot: 'Rod', currentPrice: 80, recommendedPrice: 100, delta: 20 }],
    sets: [{ set: 1, items: ['Test Rod'], weeks: [{ group: 'Regular', currentWeeks: null, recommendedWeeks: 12.5 }] }],
  };
  return { settings, preview };
});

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

vi.mock('../../../api/fishingToolsApi', () => ({
  fetchFishingCheckup: vi.fn(async () => ({
    historyDays: 90,
    streams: 24,
    players: 30,
    gold: { status: 'Problem', answer: 'Losing, for casual players.', suggestion: 'Lower the line snap chance.' },
    goldByGroup: [{ group: 'Casual', players: 10, earnedPerStream: 100, repairsPerStream: 20, accidentsPerStream: 130, netPerStream: -50 }],
    upgrades: { status: 'Good', answer: 'About 3 weeks for regular players who are saving.', suggestion: null },
    upgradesByGroup: [{ group: 'Regular', players: 10, canBuyNow: 2, saving: 8, cannotEarn: 0, ownsEverything: 0, weeksToNext: 3 }],
    boards: { status: 'Unknown', answer: 'Not enough history yet.', suggestion: null },
    boardWeeks: [],
    luckyCasts: { casts: 400, doubleCatches: 5, predators: 3, extraCatchChance: 0.01, predatorChance: 0.01 },
  })),
  tryFishingOdds: vi.fn(async (odds: { lineSnapChance: number } | null) => ({
    current: {
      lineSnapChance: 0.02,
      rodSnapChance: 0.0005,
      reelJamChance: 0,
      tackleBoxLostChance: 0,
      netBreakChance: 0,
      repairCostMultiplier: 0.25,
    },
    sets: [{ set: 0, items: [], currentNet: 20, changed: { earned: odds ? 18 : 20, repairs: 0, accidents: 0, net: odds ? 18 : 20 } }],
    weeks: [{ group: 'Regular', currentWeeks: 26, changedWeeks: odds ? 29 : 26 }],
  })),
  fetchFishingPricingSettings: vi.fn(async () => ({ settings: pricing.settings, savedHabits: null })),
  saveFishingHabits: vi.fn(async () => pricing.preview.habits),
  previewFishingPricing: vi.fn(async () => pricing.preview),
  applyFishingPricing: vi.fn(async () => ({ updatedCount: 0 })),
  fetchFishingImageStats: vi.fn(async () => ({
    directoryPath: 'wwwroot/fishes',
    totalFiles: 40,
    originalImageCount: 8,
  })),
  processAllFishingImages: vi.fn(async () => ({
    processedCount: 8,
    failedCount: 0,
    processedImages: [],
    failedImages: [],
    stats: { directoryPath: 'wwwroot/fishes', totalFiles: 40, originalImageCount: 8 },
  })),
}));

describe('CP-3.6B Fishing Tools Pages', () => {
  const renderPage = () => {
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MantineProvider><MemoryRouter><FishingBalanceAnalysisPage /></MemoryRouter></MantineProvider>
      </QueryClientProvider>,
    );
  };

  it('answers the three questions first', async () => {
    renderPage();

    expect(await screen.findByText('Are players gaining or losing gold?')).toBeInTheDocument();
    expect(screen.getByText('Losing, for casual players.')).toBeInTheDocument();
    expect(screen.getByText('Lower the line snap chance.')).toBeInTheDocument();
    expect(screen.getByText('-50g')).toBeInTheDocument();
    expect(screen.getByText('How long until the next upgrade?')).toBeInTheDocument();
    expect(screen.getByText('Are the boards still moving?')).toBeInTheDocument();
    expect(screen.getAllByText('Try this:')).toHaveLength(1);
  });

  it('compares other odds with the current settings', async () => {
    renderPage();
    fireEvent.click(await screen.findByRole('tab', { name: 'What If' }));
    const reset = await screen.findByRole('button', { name: 'Back to Current Settings' });
    expect(reset).toBeDisabled();
    expect(tryFishingOdds).toHaveBeenLastCalledWith(null, expect.anything());

    fireEvent.keyDown(screen.getByRole('slider', { name: 'Line Snap' }), { key: 'ArrowRight' });

    expect(await screen.findByText('29.0')).toBeInTheDocument();
    expect(vi.mocked(tryFishingOdds).mock.lastCall?.[0]).toMatchObject({ lineSnapChance: 0.021, rodSnapChance: 0.0005 });
    fireEvent.click(reset);
    await waitFor(() => expect(screen.queryByText('29.0')).not.toBeInTheDocument());
  });

  it('renders ImageProcessingPage with directory stats', async () => {
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MantineProvider>
          <MemoryRouter>
            <ImageProcessingPage />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>,
    );

    await waitFor(() => {
      expect(screen.getByText('Manage Images')).toBeInTheDocument();
      expect(screen.getByText('wwwroot/fishes')).toBeInTheDocument();
      expect(screen.getByText('40')).toBeInTheDocument();
    });
  });

  it('does not show pricing recommendations from an obsolete target', async () => {
    let finish!: (value: Awaited<ReturnType<typeof previewFishingPricing>>) => void;
    vi.mocked(previewFishingPricing).mockImplementationOnce(() => new Promise((resolve) => { finish = resolve; }));
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MantineProvider><MemoryRouter><FishingBalanceAnalysisPage /></MemoryRouter></MantineProvider>
      </QueryClientProvider>,
    );
    fireEvent.click(await screen.findByRole('tab', { name: /Dynamic Pricing/ }));
    fireEvent.click(await screen.findByRole('button', { name: 'Calculate Prices' }));
    await waitFor(() => expect(previewFishingPricing).toHaveBeenCalledWith(pricing.settings));
    fireEvent.change(screen.getByLabelText('Weeks to Earn Every Set'), { target: { value: '12' } });
    await act(async () => finish(pricing.preview));
    expect(screen.queryByRole('button', { name: 'Apply Recommendations' })).not.toBeInTheDocument();
  });

  it('shows whose habits were used and how long each set takes', async () => {
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MantineProvider><MemoryRouter><FishingBalanceAnalysisPage /></MemoryRouter></MantineProvider>
      </QueryClientProvider>,
    );
    fireEvent.click(await screen.findByRole('tab', { name: /Dynamic Pricing/ }));
    fireEvent.change(await screen.findByLabelText('Bonus Time'), { target: { value: '15' } });
    fireEvent.click(screen.getByRole('button', { name: 'Calculate Prices' }));
    expect(await screen.findByText(/Saved habits.*24 streams/)).toBeInTheDocument();
    expect(previewFishingPricing).toHaveBeenLastCalledWith({ ...pricing.settings, bonusTimePercent: 15 });
    expect(screen.getByText('12.5').closest('td')).toHaveTextContent('Never → 12.5');
    expect(screen.getByRole('button', { name: 'Apply Recommendations' })).toBeInTheDocument();
  });

  it.each([
    ['FishingBalanceAnalysisPage', FishingBalanceAnalysisPage],
    ['ImageProcessingPage', ImageProcessingPage],
  ])('shows the access message on %s to users who are not Streamers or Editors', (_name, Page) => {
    bootstrap.isEditorOrStreamer = false;
    try {
      const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
      render(
        <QueryClientProvider client={qc}>
          <MantineProvider>
            <MemoryRouter>
              <Page />
            </MemoryRouter>
          </MantineProvider>
        </QueryClientProvider>,
      );
      expect(screen.getByText('Only Streamers and Editors can access this page.')).toBeInTheDocument();
    } finally {
      bootstrap.isEditorOrStreamer = true;
    }
  });
});
