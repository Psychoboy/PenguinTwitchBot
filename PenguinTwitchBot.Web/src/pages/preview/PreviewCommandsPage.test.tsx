import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { PreviewCommandsPage } from './PreviewCommandsPage';

describe('PreviewCommandsPage', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('renders commands returned from /api/v1/commands', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response(
        JSON.stringify({
          items: [
            {
              command: '!so',
              category: 'Community',
              description: 'Shoutout a streamer',
              rank: 'Viewer',
              cost: 0,
              userCooldown: 10,
              globalCooldown: 30,
              isAlias: false,
            },
          ],
          totalCount: 1,
          page: 1,
          pageSize: 25,
          categories: ['Community'],
          aliasesEnabled: true,
        }),
        { status: 200, headers: { 'Content-Type': 'application/json' } }
      )
    );

    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });

    render(
      <QueryClientProvider client={queryClient}>
        <MantineProvider>
          <PreviewCommandsPage />
        </MantineProvider>
      </QueryClientProvider>
    );

    await waitFor(() => {
      expect(screen.getByText('!so')).toBeInTheDocument();
    });
    expect(screen.getByText('Shoutout a streamer')).toBeInTheDocument();
    expect(screen.getByText('1 total')).toBeInTheDocument();
  });
});
