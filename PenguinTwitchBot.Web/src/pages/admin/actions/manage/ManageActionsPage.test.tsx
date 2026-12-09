import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ManageActionsPage } from './ManageActionsPage';

function renderWithProviders(ui: React.ReactElement, initialEntries: string[] = ['/actions/manage']) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <MemoryRouter initialEntries={initialEntries}>{ui}</MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>
  );
}

describe('ManageActionsPage (CP-3.2 / 3.3 / 3.4)', () => {
  afterEach(() => vi.restoreAllMocks());

  it('renders actions list, triggers, and sub-actions', async () => {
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
              user: { isAuthenticated: true, userId: 'u1', username: 'Streamer1', roles: ['Streamer'] },
              features: {},
              themePreference: { themeId: 'default', isDarkMode: true },
            }),
            { status: 200 }
          )
        );
      }
      return Promise.resolve(
        new Response(
          JSON.stringify({
            actions: [
              {
                id: 'a1',
                name: 'Welcome Chat',
                group: 'Chat',
                enabled: true,
                randomAction: false,
                concurrentAction: false,
                onlineOnly: false,
                queueName: 'default',
                triggers: [{ id: 't1', name: '!hello', type: 'Command', configuration: '', enabled: true }],
                subActions: [{ id: 's1', index: 0, subActionType: 'SendMessage', text: 'Welcome %user%!', enabled: true }],
                catchSubActions: [],
              },
            ],
            queueNames: ['default'],
            triggerTypes: ['Command', 'Timer', 'Manual'],
            subActionTypes: ['SendMessage', 'PlaySound', 'Delay'],
            actionCommands: [],
            defaultCommands: [],
            keywords: [],
            timerGroups: [],
            pointTypes: [],
            audioFiles: [],
            counterNames: [],
          }),
          { status: 200 }
        )
      );
    });

    renderWithProviders(<ManageActionsPage />, ['/actions/manage?actionId=a1']);
    await waitFor(() => {
      expect(screen.getByText('Manage Actions')).toBeInTheDocument();
      expect(screen.getAllByText('Welcome Chat').length).toBeGreaterThan(0);
      expect(screen.getByText('Welcome %user%!')).toBeInTheDocument();
    });
  });
});
