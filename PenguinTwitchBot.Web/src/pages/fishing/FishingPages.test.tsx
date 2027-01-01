import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { FishingHelpPage } from './FishingHelpPage';
import { FishingInventoryPage } from './FishingInventoryPage';
import { FishingLeaderboardPage } from './FishingLeaderboardPage';
import { FishingNavBar } from './FishingNavBar';
import { FishingShopPage } from './FishingShopPage';
import { FishingTournamentsPage } from './FishingTournamentsPage';

function renderWithProviders(ui: React.ReactElement, initialPath = '/fishing/leaderboard') {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <MemoryRouter initialEntries={[initialPath]}>{ui}</MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>
  );
}

function mockBootstrapAndStatus(isAuthenticated = true) {
  return (url: string): Response | null => {
    if (url.includes('/api/v1/app/bootstrap')) {
      return new Response(
        JSON.stringify({
          applicationTitle: 'Test Bot',
          streamOnline: true,
          twitchServiceStatus: 'Connected',
          sessionRevoked: false,
          currentVersion: '1.0.0',
          upgradeAvailable: false,
          supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
          user: { isAuthenticated, userId: isAuthenticated ? 'u1' : null, username: isAuthenticated ? 'Angler1' : null, roles: ['Viewer'] },
          features: { Fishing: true },
          themePreference: { themeId: 'default', isDarkMode: true },
        }),
        { status: 200, headers: { 'Content-Type': 'application/json' } }
      );
    }
    if (url.includes('/api/v1/fishing/status')) {
      return new Response(
        JSON.stringify({
          featureEnabled: true,
          fishingEnabled: true,
          fishingCanCast: true,
          castCooldownRemaining: 0,
          userGold: 1200,
          repairCost: 0,
          hasBrokenGear: false,
          activeTournamentCount: 1,
          activeFrenzy: null,
        }),
        { status: 200, headers: { 'Content-Type': 'application/json' } }
      );
    }
    if (url.includes('/api/v1/fishing/goals')) {
      return Response.json({
        hasGoals: true,
        streak: 3,
        goals: [{ id: 'g1', name: 'Catch 5 fish', period: 'Stream', current: 2, target: 5, goldReward: 50, pointRewards: ['500 Tickets'], completed: false }],
        channelGoal: { enabled: true, name: 'Big Catch', current: 40, target: 100, reached: false, timesReached: 0, frenzyWaiting: false },
      });
    }
    if (url.includes('/api/v1/fishing/seasons/')) {
      return Response.json({
        season,
        boards: [
          { board: 'Gold', standings: [{ rank: 1, name: 'OldChamp', value: '9,000g', fishName: null, stars: null }] },
          { board: 'Heaviest', standings: [] },
        ],
      });
    }
    if (url.includes('/api/v1/fishing/seasons')) {
      return Response.json({
        seasons: [season],
        mine: [{ seasonId: 's1', name: 'Season One', goldRank: 4, gold: 100, catches: 7, species: 3, heaviestWeight: 2.5, heaviestFishName: 'Carp' }],
      });
    }
    return null;
  };
}

const season = {
  id: 's1',
  name: 'Season One',
  startedAtUtc: '2026-01-01T00:00:00Z',
  endedAtUtc: '2026-12-31T00:00:00Z',
  playerCount: 12,
  totalCatches: 300,
  totalGold: 50000,
  champions: [{ rank: 1, name: 'OldChamp', value: '9,000g', fishName: null, stars: null }],
};

describe('Viewer Fishing Pages', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('renders FishingLeaderboardPage with valuable catches and dex summary', async () => {
    const base = mockBootstrapAndStatus(true);
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      const hit = base(url);
      if (hit) return Promise.resolve(hit);
      return Promise.resolve(
        new Response(
          JSON.stringify({
            featureEnabled: true,
            myDexSummary: {
              caughtSpeciesCount: 5,
              totalSpeciesCount: 10,
              completionPercent: 50,
              totalCatches: 20,
              totalGold: 1200,
              bestCatchFishName: 'Golden Trout',
              bestCatchStars: 3,
              bestCatchGold: 500,
              peopleGroups: [{ category: 'Mods & VIPs', caughtCount: 2, totalCount: 9 }],
            },
            fishTypesWithCatches: [],
            selectedFishTypeId: null,
            selectedFishTopCatches: [],
            valuableCatches: [
              {
                userId: 'u1',
                username: 'Angler1',
                fishTypeId: 'f1',
                fishName: 'Golden Trout',
                fishRarity: 'Legendary',
                thumbnailUrl: null,
                stars: 3,
                weight: 12.5,
                goldEarned: 500,
                caughtAtUtc: '2026-12-08T12:00:00Z',
              },
            ],
            goldLeaderboard: [{ rank: 1, name: 'Angler1', amount: 1200 }],
            snapLossLeaderboard: [],
            recentCatches: [],
            dex: { caughtCount: 5, totalCount: 10, completionPercent: 50, entries: [], peopleGroups: [] },
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } }
        )
      );
    });

    renderWithProviders(<FishingLeaderboardPage />, '/fishing/leaderboard');
    expect(await screen.findByText('Catch 5 fish')).toBeInTheDocument();
    expect(screen.getByText('This stream · 50g · 500 Tickets')).toBeInTheDocument();
    expect(screen.getByText('3 streams in a row')).toBeInTheDocument();
    fireEvent.click(await screen.findByRole('tab', { name: 'Past Seasons' }));
    expect(await screen.findByText('Most Gold')).toBeInTheDocument();
    expect(screen.getByText('#4')).toBeInTheDocument();
    expect(screen.queryByText('Heaviest Catch')).not.toBeInTheDocument();
    await waitFor(() => {
      expect(screen.getByText('Fishing Leaderboard')).toBeInTheDocument();
      expect(screen.getAllByText('Golden Trout').length).toBeGreaterThan(0);
      expect(screen.getByText('Your Fish Dex')).toBeInTheDocument();
      expect(screen.getByText('Mods & VIPs')).toBeInTheDocument();
      expect(screen.getByText('2 / 9')).toBeInTheDocument();
    });
  });

  it('renders FishingTournamentsPage with active tournament', async () => {
    const base = mockBootstrapAndStatus(true);
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      const hit = base(url);
      if (hit) return Promise.resolve(hit);
      return Promise.resolve(
        new Response(
          JSON.stringify({
            featureEnabled: true,
            currentTournaments: [
              {
                id: 't1',
                name: 'Weekend Bass Cup',
                description: 'Biggest bass wins',
                status: 'Active',
                primaryScoreCategory: 'HeaviestFish',
                eligibleFishNames: ['Largemouth Bass'],
                standings: [{ rank: 1, username: 'Angler1', score: 15.2, catchCount: 3 }],
                rewardRules: [],
                entryFeeAmount: null,
                entryFeePointTypeName: null,
                startsAtUtc: '2026-12-08T10:00:00Z',
                endsAtUtc: '2026-12-09T10:00:00Z',
              },
            ],
            pastTournaments: [],
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } }
        )
      );
    });

    renderWithProviders(<FishingTournamentsPage />, '/fishing/tournaments');
    await waitFor(() => {
      expect(screen.getByText('Fishing Tournaments')).toBeInTheDocument();
      expect(screen.getByText('Weekend Bass Cup')).toBeInTheDocument();
    });
  });

  it('renders FishingHelpPage with dynamic fish command name and rarity guide', async () => {
    const base = mockBootstrapAndStatus(false);
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      const hit = base(url);
      if (hit) return Promise.resolve(hit);
      return Promise.resolve(
        new Response(
          JSON.stringify({
            featureEnabled: true,
            fishCommandName: '!cast',
            data: {
              rarityGuide: {
                baselinePercentages: { Common: 50, Legendary: 2 },
                boostModeEnabled: false,
                boostModeMultiplier: null,
                rarityBoostExamples: [],
                effectsNoteHtml: '',
              },
              starWeight: {
                starDistribution: {},
                weightMultiplierPerStar: { '3': 1.5 },
                goldMultiplierPerStar: {},
                starBoostExamples: [],
              },
              gold: {
                goldRangePerStar: { '3': '1.25-1.41x base gold' },
                weightMultiplierNote: 'Heavier fish pay more.',
                valueExamples: ['3-star Trout: 300g'],
              },
              equipmentMeta: { slotDescriptions: { Rod: 'Primary fishing rod.' } },
              consumableRoster: { consumableNote: '', consumableItems: [] },
              metaBuilds: { builds: [] },
              luckyCasts: { extraCatchPercent: 1, predatorPercent: 1, items: [] },
            },
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } }
        )
      );
    });

    renderWithProviders(<FishingHelpPage />, '/fishing/help');
    await waitFor(() => {
      expect(screen.getByText('Fishing Guide')).toBeInTheDocument();
      expect(screen.getByText('!cast')).toBeInTheDocument();
    });
  });

  it('renders FishingShopPage with available items', async () => {
    const base = mockBootstrapAndStatus(true);
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      const hit = base(url);
      if (hit) return Promise.resolve(hit);
      return Promise.resolve(
        new Response(
          JSON.stringify({
            featureEnabled: true,
            userGold: 1200,
            repairCostMultiplier: 0.5,
            items: [
              {
                id: 'item-1',
                name: 'Carbon Fiber Rod',
                description: 'Lightweight pro rod',
                cost: 500,
                equipmentSlot: 'Rod',
                tier: 'Mid',
                tierValue: 1,
                isConsumable: false,
                maxUses: null,
                maxDurability: 100,
                durabilityLossPerUse: 1,
                disableBreaking: false,
                targetFishTypeId: null,
                targetFishName: null,
                targetCategory: null,
                boosts: [
                  {
                    boostType: 'GeneralRarityBoost',
                    boostTypeDisplay: 'Rarity Boost',
                    amount: 0.25,
                    formattedPercent: '+25%',
                  },
                ],
              },
            ],
            ownedItems: [],
            equippedItemIds: [],
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } }
        )
      );
    });

    renderWithProviders(<FishingShopPage />, '/fishing/shop');
    await waitFor(() => {
      expect(screen.getByText('Fishing Shop')).toBeInTheDocument();
      expect(screen.getAllByText('Carbon Fiber Rod').length).toBeGreaterThan(0);
    });
  });

  it('renders FishingInventoryPage with equipped slots and loadouts', async () => {
    const base = mockBootstrapAndStatus(true);
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      const hit = base(url);
      if (hit) return Promise.resolve(hit);
      return Promise.resolve(
        new Response(
          JSON.stringify({
            featureEnabled: true,
            userGold: 1200,
            repairCostMultiplier: 0.5,
            allSlots: ['Rod', 'Reel'],
            equippedBySlot: {
              Rod: {
                id: 'owned-1',
                shopItemId: 'item-1',
                name: 'Carbon Fiber Rod',
                description: 'Lightweight pro rod',
                equipmentSlot: 'Rod',
                tier: 'Mid',
                tierValue: 1,
                isEquipped: true,
                isBroken: false,
                remainingUses: -1,
                maxUses: null,
                currentDurability: 80,
                maxDurability: 100,
                disableBreaking: false,
                targetFishName: null,
                targetCategory: null,
                purchasedAtUtc: '2026-12-08T10:00:00Z',
                canSell: false,
                sellPrice: 0,
                repairCost: 50,
                boosts: [],
              },
            },
            allItems: [],
            loadouts: [{ id: 'l1', name: 'Deep Sea' }],
            equippedItemIds: ['item-1'],
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } }
        )
      );
    });

    renderWithProviders(<FishingInventoryPage />, '/fishing/inventory');
    await waitFor(() => {
      expect(screen.getByText('Fishing Inventory')).toBeInTheDocument();
      expect(screen.getByText('Carbon Fiber Rod')).toBeInTheDocument();
      expect(screen.getByText('Deep Sea')).toBeInTheDocument();
    });
  });

  it('repairs all gear from the fishing action bar next to Cast Line', async () => {
    const base = mockBootstrapAndStatus(true);
    const repairCalls: string[] = [];
    vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/fishing/status')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              featureEnabled: true,
              fishingEnabled: true,
              fishingCanCast: true,
              castCooldownRemaining: 0,
              userGold: 1200,
              repairCost: 75,
              hasBrokenGear: false,
              activeTournamentCount: 0,
              activeFrenzy: null,
            }),
            { status: 200, headers: { 'Content-Type': 'application/json' } }
          )
        );
      }
      if (url.includes('/api/v1/fishing/inventory/repair-all')) {
        repairCalls.push(String(init?.method));
        return Promise.resolve(new Response(JSON.stringify({ success: true, message: 'Repaired.' }), { status: 200 }));
      }
      const hit = base(url);
      return Promise.resolve(hit ?? new Response('{}', { status: 404 }));
    });

    renderWithProviders(<FishingNavBar activeTab="shop" />, '/fishing/shop');

    expect(await screen.findByRole('button', { name: /Cast Line/ })).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Repair All (75g)' }));
    await waitFor(() => expect(repairCalls).toEqual(['POST']));
  });
});
