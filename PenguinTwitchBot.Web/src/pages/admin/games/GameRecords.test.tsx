import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { EndSeasonDialog } from '../fishing/EndSeasonDialog';
import { FishingGoalsTab } from '../fishing/FishingGoalsTab';
import { GameLeadersPanel } from '../../viewer/GameLeadersPanel';
import { GameNightPage } from './GameNightPage';
import { parsePlacePoints } from './gameNightHelpers';
import { PrizeWinnersPanel } from './shared/PrizeWinnersPanel';

const games = [
  { key: 'golf', name: 'Golf', hasBest: true, inGameNights: true },
  { key: 'platforms', name: 'Platforms', hasBest: false, inGameNights: true },
  { key: 'timetrial', name: 'Time Trial', hasBest: true, inGameNights: false },
];
const channelGoal = {
  enabled: true, name: 'Big Catch', target: 100, resetEachStream: true, whenReached: 'stop', raisePercent: 25,
  startFrenzy: true, frenzyMinutes: 10, frenzyMultiplier: 2, announceInChat: false,
};

const routes: Record<string, unknown> = {
  '/api/v1/app/bootstrap': { user: { isAuthenticated: true, roles: ['Streamer'] }, features: {} },
  '/api/v1/game-records/games': games,
  '/api/v1/game-records/leaders': { items: [{ rank: 1, name: 'Ace', best: '98', wins: 4, plays: 9 }] },
  '/api/v1/game-records/game-night': { current: null, history: [], defaultPlacePoints: [10, 7, 5] },
  '/api/v1/game-records/winners/wheel': {
    total: 1,
    items: [{ id: 'w1', sourceName: 'Friday Wheel', label: 'Jackpot', value: '500', isViewer: false, wonAtUtc: '2027-01-01T00:00:00Z' }],
  },
  '/api/v1/admin/fishing/goals': {
    goals: [], categories: ['Shark'], pointTypes: [{ id: 'p1', name: 'Points' }, { id: 'p2', name: 'Tickets' }], channelGoal, newStreamGapHours: 4,
    channelGoalStatus: { enabled: true, name: 'Big Catch', current: 40, target: 100, reached: false, timesReached: 0, frenzyWaiting: false },
  },
  '/api/v1/admin/fishing/season-preview': {
    season: { id: 's', name: '', startedAtUtc: '', endedAtUtc: '', playerCount: 12, totalCatches: 300, totalGold: 5, champions: [] },
    boards: [{ board: 'Gold', standings: [{ rank: 1, name: 'Ace', value: '900g', fishName: null, stars: null }] }],
  },
  '/api/v1/admin/fishing/end-season': { name: 'Season 1' },
};

function setup(ui: React.ReactElement) {
  const calls: Array<{ method: string; path: string; search: string; body: unknown }> = [];
  vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
    const url = new URL(String(input), 'http://localhost');
    calls.push({ method: init?.method ?? 'GET', path: url.pathname, search: url.search, body: init?.body ? JSON.parse(String(init.body)) : undefined });
    const hit = routes[url.pathname];
    return Promise.resolve(hit ? Response.json(hit) : new Response(null, { status: 204 }));
  });
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MantineProvider env="test">
        <MemoryRouter>{ui}</MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>
  );
  return calls;
}

describe('Game records and goals', () => {
  afterEach(() => vi.restoreAllMocks());

  it('sorts a game without scores by wins', async () => {
    const calls = setup(<GameLeadersPanel canClear />);
    expect(await screen.findByText('98')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('combobox', { name: 'Game' }));
    fireEvent.click(await screen.findByRole('option', { name: 'Platforms' }));

    await waitFor(() => expect(calls.at(-1)?.search).toBe('?game=platforms&period=all&sort=wins'));
    expect(screen.queryByRole('columnheader', { name: 'Best' })).not.toBeInTheDocument();
  });

  it('starts a game night with the chosen points', async () => {
    const calls = setup(<GameNightPage />);
    const points = await screen.findByLabelText('Points for each place');
    fireEvent.change(points, { target: { value: '5, oops' } });
    expect(screen.getByRole('button', { name: 'Start Game Night' })).toBeDisabled();

    fireEvent.change(points, { target: { value: '5, 3' } });
    fireEvent.click(screen.getByRole('button', { name: 'Start Game Night' }));

    await waitFor(() =>
      expect(calls.find((x) => x.method === 'POST')).toMatchObject({
        path: '/api/v1/game-records/game-night/start',
        body: { name: null, games: [], placePoints: [5, 3] },
      })
    );
  });

  it('reads place points', () => {
    expect(parsePlacePoints('10, 0')).toEqual([10, 0]);
    expect(parsePlacePoints('')).toBeNull();
    expect(parsePlacePoints('1001')).toBeNull();
    expect(parsePlacePoints('-1')).toBeNull();
  });

  it('lists past wheel results', async () => {
    setup(<PrizeWinnersPanel game="wheel" sourceLabel="Wheel" />);
    expect(await screen.findByText('Jackpot')).toBeInTheDocument();
    expect(await screen.findByRole('button', { name: 'Clear History' })).toBeEnabled();
  });

  it('adds a goal and saves the channel goal', async () => {
    const calls = setup(<FishingGoalsTab />);
    fireEvent.click(await screen.findByRole('button', { name: 'Add Goal' }));
    const dialog = await screen.findByRole('dialog');
    expect(screen.getByRole('button', { name: 'Save Goal' })).toBeDisabled();
    fireEvent.change(dialog.querySelector('input[maxlength="100"]')!, { target: { value: 'Catch 5 fish' } });
    fireEvent.click(screen.getByRole('button', { name: 'Add Points Reward' }));
    fireEvent.click(screen.getByRole('button', { name: 'Add Points Reward' }));
    expect(screen.queryByRole('button', { name: 'Add Points Reward' })).not.toBeInTheDocument();
    fireEvent.change(screen.getAllByLabelText('Points reward')[1], { target: { value: '5' } });
    fireEvent.click(screen.getByRole('button', { name: 'Save Goal' }));
    await waitFor(() =>
      expect(calls.find((x) => x.method === 'PUT')?.body).toMatchObject({ name: 'Catch 5 fish', type: 'Catches', period: 'Stream', target: 5,
        pointRewards: [{ pointTypeId: 'p1', amount: 100 }, { pointTypeId: 'p2', amount: 5 }] })
    );

    fireEvent.click(await screen.findByLabelText('Announce in chat'));
    fireEvent.click(screen.getByRole('button', { name: 'Save Channel Goal' }));
    await waitFor(() =>
      expect(calls.find((x) => x.path.endsWith('/goals/channel'))?.body).toEqual({ ...channelGoal, announceInChat: true })
    );
  });

  it('needs a name before the season can be ended', async () => {
    const calls = setup(<EndSeasonDialog onClose={() => {}} onEnded={() => {}} />);
    expect(await screen.findByText(/1. Ace \(900g\)/)).toBeInTheDocument();
    const end = screen.getByRole('button', { name: 'End Season & Reset' });
    expect(end).toBeDisabled();

    fireEvent.change(screen.getByLabelText('Season name'), { target: { value: ' Season 1 ' } });
    fireEvent.click(end);

    await waitFor(() => expect(calls.find((x) => x.method === 'POST')?.body).toEqual({ name: 'Season 1' }));
  });
});
