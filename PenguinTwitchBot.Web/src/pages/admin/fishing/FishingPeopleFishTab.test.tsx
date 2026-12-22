import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import {
  fetchPeopleFishState,
  linkFishToPerson,
  savePeopleFishSettings,
  type PeopleFishStateDto,
} from '../../../api/fishingAdminApi';
import { FishingPeopleFishTab } from './FishingPeopleFishTab';

const role = (rarity: number, category: string) => ({
  enabled: true,
  rarity,
  category,
  sharePercent: 25,
  baseGold: 100,
  baseWeight: 180,
  seenWithinDays: 30,
});

const state: PeopleFishStateDto = {
  settings: {
    version: 1,
    enabled: true,
    rolePriority: ['moderator', 'vip', 'subscriber'],
    roles: {
      moderator: role(5, 'Mods & VIPs'),
      vip: role(4, 'Mods & VIPs'),
      subscriber: role(3, 'Subscribers'),
    },
    optedOut: [],
    avatarRefreshHours: 24,
  },
  people: [
    {
      userId: '1',
      username: 'modperson',
      displayName: 'ModPerson',
      lastSeen: new Date().toISOString(),
      isMod: true,
      isVip: false,
      isSub: true,
      role: 'moderator',
      exclusion: null,
      fish: {
        id: 'f1',
        name: 'ModPerson',
        rarity: 5,
        baseWeight: 180,
        baseGold: 1150,
        imageFileName: null,
        smallImageUrl: null,
        largeImageUrl: null,
        customSoundUrl: null,
        customSoundVolumeDb: null,
        enabled: true,
        categories: ['Mods & VIPs'],
        personUserId: '1',
        personRole: 'moderator',
        personOverrides: 8,
      },
    },
    {
      userId: '2',
      username: 'oldvip',
      displayName: 'OldVip',
      lastSeen: '2025-01-01T00:00:00Z',
      isMod: false,
      isVip: true,
      isSub: false,
      role: 'vip',
      exclusion: 'not-seen-recently',
      fish: null,
    },
  ],
  suggestions: [{ fishId: 'f9', fishName: 'Pesty', userId: '2', displayName: 'OldVip' }],
};

vi.mock('../../../api/fishingAdminApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api/fishingAdminApi')>();
  return {
    ...actual,
    fetchPeopleFishState: vi.fn(),
    savePeopleFishSettings: vi.fn(),
    linkFishToPerson: vi.fn(),
  };
});

function renderTab() {
  vi.mocked(fetchPeopleFishState).mockResolvedValue(structuredClone(state));
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <MantineProvider>
      <QueryClientProvider client={client}>
        <FishingPeopleFishTab onRefresh={() => {}} />
      </QueryClientProvider>
    </MantineProvider>,
  );
}

describe('FishingPeopleFishTab', () => {
  it('lists people with why they are left out and marks edited fish', async () => {
    renderTab();

    expect(await screen.findByText('People (1 of 2 are fish)')).toBeInTheDocument();
    expect(screen.getByText('Not seen recently')).toBeInTheDocument();
    expect(screen.getByText('Edited')).toBeInTheDocument();
  });

  it('saves changed settings, with the role order moved', async () => {
    vi.mocked(savePeopleFishSettings).mockResolvedValue(state);
    renderTab();

    const save = await screen.findByRole('button', { name: 'Save' });
    expect(save).toBeDisabled();
    fireEvent.click(screen.getByRole('button', { name: 'Move VIP up' }));
    fireEvent.click(save);

    await waitFor(() => expect(savePeopleFishSettings).toHaveBeenCalled());
    expect(vi.mocked(savePeopleFishSettings).mock.calls[0][0].rolePriority).toEqual(['vip', 'moderator', 'subscriber']);
  });

  it('links a suggested fish', async () => {
    vi.mocked(linkFishToPerson).mockResolvedValue(state);
    renderTab();

    fireEvent.click(await screen.findByRole('button', { name: 'Link' }));

    await waitFor(() => expect(linkFishToPerson).toHaveBeenCalledWith('f9', '2'));
  });
});
