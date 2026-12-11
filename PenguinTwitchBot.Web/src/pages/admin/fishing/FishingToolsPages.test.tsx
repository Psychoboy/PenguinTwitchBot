import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { fetchFishingBalanceReport, previewFishingPricing } from '../../../api/fishingToolsApi';
import { FishingBalanceAnalysisPage } from './FishingBalanceAnalysisPage';
import { ImageProcessingPage } from './ImageProcessingPage';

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

vi.mock('../../../api/fishingToolsApi', () => ({
  fetchFishingBalanceReport: vi.fn(async () => ({
    generatedAt: '2026-12-09T00:00:00Z',
    topGearTotalCost: 5000,
    settingsSnapshot: {
      lineSnapChance: 0.02,
      rodSnapChance: 0.0005,
      reelJamChance: 0.01,
      tackleBoxLostChance: 0.005,
      netBreakChance: 0.01,
      repairCostMultiplier: 0.25,
      boostMode: false,
      boostModeRarityMultiplier: 2,
      combinedAccidentRatePercent: 4.55,
      theoreticalSuccessRatePercent: 95.45,
    },
    projectedEconomy: {
      baselineGrossGoldPerCatch: 25,
      baselineGrossGoldPerAttempt: 23.8,
      baselineSuccessRatePercent: 95.45,
      tierEconomics: [],
    },
    realEconomy: {
      totalCatches: 120,
      totalAttemptsRecorded: 130,
      uniqueFishers: 14,
      attemptDataSource: 'Catches + Accidents',
      durabilityDataSource: 'Wear Model',
      averageGoldPerCatch: 28.5,
      medianGoldPerCatch: 22,
      averageAccidentLossPerAttempt: 1.2,
      averageDurabilityUpkeepPerAttempt: 0.8,
      netGoldPerAttempt: 24.1,
      observedSuccessRatePercent: 92.3,
      totalAccidentsRecorded: 10,
      rodSnapsRecorded: 1,
      lineSnapsRecorded: 9,
      reelJamsRecorded: 0,
      tackleBoxLossesRecorded: 0,
      netBreaksRecorded: 0,
      totalGoldLostToAccidents: 156,
      totalRepairsRecorded: 0,
      totalGoldSpentOnRepairs: 0,
      averageRepairCostPerRepair: 0,
      repairsBySlot: {},
      repairGoldBySlot: {},
      casualAttemptsPerSession: 10,
      activeAttemptsPerSession: 30,
      hardcoreAttemptsPerSession: 60,
      streamsPerWeek: 3,
      heaviestFishName: 'Golden Carp',
      heaviestFishWeight: 42.5,
      heaviestFishStars: 3,
      heaviestFishCatcher: 'AnglerOne',
      observedThreeStarPercent: 8.5,
      observedTwoStarPercent: 25,
      observedOneStarPercent: 66.5,
      observedStarCounts: { '1': 80, '2': 30, '3': 10 },
      observedRarePlusPercent: 12.5,
      observedAverageWeight: 6.4,
      observedRarityPercentages: { Common: 70 },
      observedRarityCounts: { Common: 84 },
    },
    variance: {
      successRateVariancePercent: -3.15,
      grossGoldCatchVariancePercent: 14,
      accidentRateVariancePercent: 3.15,
      netGoldAttemptVariancePercent: 1.2,
    },
    itemAnalysis: [],
    progressionMilestones: [],
    diagnostics: [],
  })),
  simulateFishingBalance: vi.fn(async () => ({
    successRatePercent: 95.45,
    combinedAccidentRatePercent: 4.55,
    grossGoldPerCatch: 30,
    grossGoldPerAttempt: 28.6,
    durabilityUpkeepPerAttempt: 1.1,
    accidentSinkPerAttempt: 1.5,
    consumableSinkPerAttempt: 0,
    netGoldPerAttempt: 26,
    netGoldPerSession: 780,
    netGoldPerWeek: 2340,
    profitMarginPercent: 90.9,
    totalLoadoutCost: 1500,
    sessionsToAffordTopGear: 6.4,
    weeksToAffordTopGear: 2.1,
    financialStatus: 'Sustainable Growth',
    equippedItemNames: ['Mid Rod'],
    rarityBoostPercent: 10,
    starBoostPercent: 5,
    weightBoostPercent: 5,
    expectedRarePlusPercent: 10,
    expectedThreeStarPercent: 8,
    expectedAverageWeight: 5.2,
  })),
  previewFishingPricing: vi.fn(async () => ({
    targetWeeksForEndgame: 26,
    recommendedPrices: {},
    items: [],
  })),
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
  it('renders FishingBalanceAnalysisPage with live KPI cards', async () => {
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MantineProvider>
          <MemoryRouter>
            <FishingBalanceAnalysisPage />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>,
    );

    await waitFor(() => {
      expect(screen.getByText('Fishing Balance & Economy')).toBeInTheDocument();
      expect(screen.getByText('Economy Status: Balanced & Sustainable')).toBeInTheDocument();
      expect(screen.getByText('Golden Carp')).toBeInTheDocument();
    });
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
    fireEvent.click(screen.getByRole('button', { name: 'Calculate Prices' }));
    await waitFor(() => expect(previewFishingPricing).toHaveBeenCalledWith(26));
    fireEvent.click(screen.getByRole('combobox', { name: 'Target Endgame Pace' }));
    fireEvent.click(screen.getByText('12 Weeks (3 Months)'));
    await act(async () => finish({ targetWeeksForEndgame: 26, recommendedPrices: { item1: 100 }, items: [] }));
    expect(screen.queryByRole('button', { name: 'Apply Recommendations' })).not.toBeInTheDocument();
  });

  it('shows a persistent error and identifies the previous report after a failed analysis', async () => {
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MantineProvider><MemoryRouter><FishingBalanceAnalysisPage /></MemoryRouter></MantineProvider>
      </QueryClientProvider>,
    );
    await screen.findByText('Golden Carp');
    vi.mocked(fetchFishingBalanceReport).mockRejectedValueOnce(new Error('Analysis unavailable'));
    fireEvent.change(screen.getByLabelText('Start Date (optional)'), { target: { value: '2026-01-01' } });
    fireEvent.click(screen.getByRole('button', { name: 'Run Analysis' }));
    expect(await screen.findByText('Analysis unavailable')).toBeInTheDocument();
    expect(screen.getByText('The report below is from the last successful analysis.')).toBeInTheDocument();
    expect(screen.getByText('Golden Carp')).toBeInTheDocument();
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
