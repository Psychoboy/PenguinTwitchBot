import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { GiveawayPage } from './GiveawayPage';

describe('GiveawayPage', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('renders current giveaway prize and participant counts', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              applicationTitle: 'Test Bot',
              streamOnline: true,
              twitchServiceStatus: 'Connected',
              sessionRevoked: false,
              currentVersion: '1.0.0',
              upgradeAvailable: false,
              supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
              user: { isAuthenticated: false, roles: [] },
              features: {},
              themePreference: { themeId: 'default', isDarkMode: true },
            }),
            { status: 200, headers: { 'Content-Type': 'application/json' } }
          )
        );
      }
      return Promise.resolve(
        new Response(
          JSON.stringify({
            featureEnabled: true,
            isClosed: false,
            pointTypeName: 'Tickets',
            broadcasterName: 'TestChannel',
            prize: 'Steam Gift Card',
            imageUrl: null,
            prizeAdditionalDetailsHtml: '<p>Winner chosen live!</p>',
            entrantsCount: 42,
            entriesCount: 1500,
            twitchEventsBonusEnabled: true,
            ticketsPerSub: 100,
            bitsPer100: 25,
            passiveEarningsHtml: '',
            rulesHtml: '<p>Must be following</p>',
            cooldownsHtml: '',
            termsHtml: '',
            bonus: { enabled: true, pointTypeName: 'Tickets', streamOnline: true, alreadyClaimed: false },
            viewerEntry: null,
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } }
        )
      );
    });

    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });

    render(
      <QueryClientProvider client={queryClient}>
        <MantineProvider>
          <MemoryRouter>
            <GiveawayPage />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>
    );

    await waitFor(() => {
      expect(screen.getByText('Steam Gift Card')).toBeInTheDocument();
      expect(screen.getByText('42')).toBeInTheDocument();
      expect(screen.getByText('1,500')).toBeInTheDocument();
      expect(screen.getByText('Total Entries')).toBeInTheDocument();
      expect(screen.getByText('Winner chosen live!')).toBeInTheDocument();
    });
  });

  it('keeps the entry form and typed amount when a background refresh fails', async () => {
    let failGiveaway = false;
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      const json = (data: unknown, status = 200) =>
        Promise.resolve(new Response(JSON.stringify(data), { status, headers: { 'Content-Type': 'application/json' } }));
      if (url.includes('/api/v1/app/bootstrap')) {
        return json({
          applicationTitle: 'Test Bot',
          streamOnline: true,
          twitchServiceStatus: 'Connected',
          sessionRevoked: false,
          currentVersion: '1.0.0',
          upgradeAvailable: false,
          supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
          user: { isAuthenticated: true, userId: 'u1', username: 'Viewer1', roles: ['Viewer'] },
          features: {},
          themePreference: { themeId: 'default', isDarkMode: true },
        });
      }
      if (failGiveaway) return json({ title: 'Server error' }, 500);
      return json({
        featureEnabled: true,
        isClosed: false,
        pointTypeName: 'Tickets',
        broadcasterName: 'TestChannel',
        prize: 'Steam Gift Card',
        imageUrl: null,
        prizeAdditionalDetailsHtml: '',
        entrantsCount: 42,
        entriesCount: 1500,
        twitchEventsBonusEnabled: false,
        ticketsPerSub: 0,
        bitsPer100: 0,
        passiveEarningsHtml: '',
        rulesHtml: '',
        cooldownsHtml: '',
        termsHtml: '',
        bonus: { enabled: false, pointTypeName: 'Tickets', streamOnline: true, alreadyClaimed: false },
        viewerEntry: { availablePoints: 500, userEntries: 0, pointsPerEntry: 1, maxAffordableEntries: 500, staleSession: false },
      });
    });

    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={queryClient}>
        <MantineProvider>
          <MemoryRouter>
            <GiveawayPage />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>
    );

    const input = await screen.findByLabelText('Number of Tickets to Enter');
    fireEvent.change(input, { target: { value: '25' } });

    failGiveaway = true;
    await act(() => queryClient.refetchQueries({ queryKey: ['giveaway'] }));

    expect(await screen.findByText(/Could not refresh the giveaway/)).toBeInTheDocument();
    expect(screen.getByLabelText('Number of Tickets to Enter')).toHaveValue('25');
    expect(screen.queryByText('Could not load giveaway')).not.toBeInTheDocument();
  });
});
