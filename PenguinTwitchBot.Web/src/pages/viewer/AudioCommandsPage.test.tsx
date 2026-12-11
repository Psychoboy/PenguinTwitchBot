import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { AudioCommandsPage } from './AudioCommandsPage';

describe('AudioCommandsPage', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('renders audio commands and toggles preview play/pause state', async () => {
    const playMock = vi.fn().mockResolvedValue(undefined);
    const pauseMock = vi.fn();
    class MockAudio {
      play = playMock;
      pause = pauseMock;
      currentTime = 0;
      src = '';
      onended: (() => void) | null = null;
      onerror: (() => void) | null = null;
    }
    vi.stubGlobal('Audio', MockAudio);

    vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response(
        JSON.stringify({
          items: [
            {
              command: '!airhorn',
              category: 'Sounds',
              description: 'Classic airhorn',
              audioUrl: '/audio/airhorn.mp3',
              rank: 'Viewer',
              cost: 0,
              userCooldown: 5,
              globalCooldown: 10,
            },
          ],
          totalCount: 1,
          page: 1,
          pageSize: 25,
          categories: ['Sounds'],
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
          <AudioCommandsPage />
        </MantineProvider>
      </QueryClientProvider>
    );

    await waitFor(() => {
      expect(screen.getByText('!airhorn')).toBeInTheDocument();
    });

    const playButton = screen.getByRole('button', { name: /play preview of !airhorn/i });
    await userEvent.click(playButton);
    expect(playMock).toHaveBeenCalledTimes(1);

    const pauseButton = screen.getByRole('button', { name: /pause preview of !airhorn/i });
    await userEvent.click(pauseButton);
    expect(pauseMock).toHaveBeenCalledTimes(1);
  });
});
