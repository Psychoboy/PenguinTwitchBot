import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { resetPeopleFish, type FishingSettingsDto, type FishTypeAdminDto } from '../../../api/fishingAdminApi';
import { FishingFishTypesTab } from './FishingFishTypesTab';

vi.mock('../../../api/fishingAdminApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api/fishingAdminApi')>();
  return { ...actual, resetPeopleFish: vi.fn() };
});

const fish = (overrides: Partial<FishTypeAdminDto>): FishTypeAdminDto => ({
  id: 'f1',
  name: 'Bass',
  rarity: 0,
  baseWeight: 2,
  baseGold: 10,
  imageFileName: null,
  smallImageUrl: null,
  largeImageUrl: null,
  customSoundUrl: null,
  customSoundVolumeDb: null,
  enabled: true,
  categories: [],
  personUserId: null,
  personRole: null,
  personOverrides: 0,
  ...overrides,
});

function renderTab(fishTypes: FishTypeAdminDto[]) {
  render(
    <MantineProvider>
      <QueryClientProvider client={new QueryClient()}>
        <FishingFishTypesTab fishTypes={fishTypes} settings={{} as FishingSettingsDto} onRefresh={() => {}} />
      </QueryClientProvider>
    </MantineProvider>,
  );
}

describe('FishingFishTypesTab people fish', () => {
  it('shows the role, offers Link only on normal fish and never Delete on people fish', () => {
    renderTab([fish({}), fish({ id: 'p1', name: 'SomeVip', personUserId: '1', personRole: 'vip' })]);

    expect(screen.getByText('VIP')).toBeInTheDocument();
    expect(screen.getByLabelText('Link Bass to a person')).toBeInTheDocument();
    expect(screen.queryByLabelText('Link SomeVip to a person')).not.toBeInTheDocument();
    expect(screen.queryByLabelText('Delete SomeVip')).not.toBeInTheDocument();
  });

  it('resets an edited field to the role default', async () => {
    vi.mocked(resetPeopleFish).mockResolvedValue({
      settings: {} as never,
      people: [],
      suggestions: [],
    });
    renderTab([fish({ id: 'p1', name: 'SomeVip', baseGold: 5, personUserId: '1', personRole: 'vip', personOverrides: 8 })]);

    fireEvent.click(screen.getByLabelText('Edit SomeVip'));
    fireEvent.click(await screen.findByRole('button', { name: 'Reset' }));

    await waitFor(() => expect(resetPeopleFish).toHaveBeenCalledWith('p1', 8));
    expect(screen.queryByText(/Enabled \(can be caught/)).not.toBeInTheDocument();
  });

  it('keeps other unsaved edits when one field is reset', async () => {
    const saved = fish({ id: 'p1', name: 'SomeVip', baseGold: 600, personUserId: '1', personRole: 'vip', personOverrides: 0 });
    vi.mocked(resetPeopleFish).mockResolvedValue({
      settings: {} as never,
      people: [
        {
          userId: '1', username: 'somevip', displayName: 'SomeVip', lastSeen: '', isMod: false, isVip: true, isSub: false,
          role: 'vip', exclusion: null, fish: saved,
        },
      ],
      suggestions: [],
    });
    renderTab([fish({ id: 'p1', name: 'SomeVip', baseGold: 5, personUserId: '1', personRole: 'vip', personOverrides: 8 })]);

    fireEvent.click(screen.getByLabelText('Edit SomeVip'));
    const name = await screen.findByDisplayValue('SomeVip');
    fireEvent.change(name, { target: { value: 'Renamed' } });
    fireEvent.click(screen.getByRole('button', { name: 'Reset' }));

    expect(await screen.findByDisplayValue('600')).toBeInTheDocument();
    expect(screen.getByDisplayValue('Renamed')).toBeInTheDocument();
  });
});
