import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import type { ComponentType } from 'react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { GlobalVariablesPage } from './actions/GlobalVariablesPage';
import { QueuesPage } from './actions/QueuesPage';
import { TimersPage } from './actions/TimersPage';
import { ActionCommandsPage } from './commands/ActionCommandsPage';
import { AudioCommandsAdminPage } from './commands/AudioCommandsAdminPage';
import { CommandCooldownsPage } from './commands/CommandCooldownsPage';
import { ExternalCommandsPage } from './commands/ExternalCommandsPage';
import { KeywordsPage } from './commands/KeywordsPage';
import { GiveawayHistoryPage } from './giveaway/GiveawayHistoryPage';
import { GiveawaySettingsPage } from './giveaway/GiveawaySettingsPage';
import { OverlayEditorPage } from './overlay/OverlayEditorPage';

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } });
}

function bootstrap() {
  return json({
    applicationTitle: 'Test Bot',
    streamOnline: true,
    twitchServiceStatus: 'Connected',
    sessionRevoked: false,
    currentVersion: '1.0.0',
    frontendBuildId: '',
    upgradeAvailable: false,
    supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
    user: { isAuthenticated: true, userId: 'u1', username: 'Streamer1', roles: ['Streamer'] },
    features: {},
    themePreference: { themeId: 'default', isDarkMode: true },
  });
}

const pages: [string, ComponentType][] = [
  ['GlobalVariablesPage', GlobalVariablesPage],
  ['QueuesPage', QueuesPage],
  ['TimersPage', TimersPage],
  ['ActionCommandsPage', ActionCommandsPage],
  ['AudioCommandsAdminPage', AudioCommandsAdminPage],
  ['CommandCooldownsPage', CommandCooldownsPage],
  ['ExternalCommandsPage', ExternalCommandsPage],
  ['KeywordsPage', KeywordsPage],
  ['GiveawayHistoryPage', GiveawayHistoryPage],
  ['GiveawaySettingsPage', GiveawaySettingsPage],
  ['OverlayEditorPage', OverlayEditorPage],
];

describe('admin pages load errors', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it.each(pages)('%s shows a load error with Retry', async (_name, Page) => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(bootstrap());
      return Promise.resolve(json({ title: 'Boom' }, 500));
    });
    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });

    render(
      <QueryClientProvider client={queryClient}>
        <MantineProvider>
          <MemoryRouter>
            <Page />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>
    );

    expect((await screen.findAllByRole('button', { name: /retry/i })).length).toBeGreaterThan(0);
  });
});
