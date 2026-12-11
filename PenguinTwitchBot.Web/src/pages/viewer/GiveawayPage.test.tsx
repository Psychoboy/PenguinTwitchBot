import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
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
      expect(screen.getByText('Winner chosen live!')).toBeInTheDocument();
    });
  });
});
