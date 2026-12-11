import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { AnnouncementBanners } from './AnnouncementBanners';

describe('AnnouncementBanners', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    window.localStorage.clear();
  });

  it('renders active announcement and dismisses it locally and via API', async () => {
    const revision = '11111111-1111-1111-1111-111111111111';
    const fetchSpy = vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.endsWith('/dismiss') && init?.method === 'POST') {
        return Promise.resolve(new Response(null, { status: 204 }));
      }
      return Promise.resolve(
        new Response(
          JSON.stringify({
            items: [
              {
                id: '22222222-2222-2222-2222-222222222222',
                revision,
                message: 'Stream starts at **7pm**! [Schedule](https://example.com/schedule)',
                messageHtml: '<p>Stream starts at <strong>7pm</strong>! <a href="https://example.com/schedule" target="_blank" rel="noopener noreferrer">Schedule</a></p>',
                severity: 'Info',
              },
            ],
            browserScope: 'user-99',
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
          <AnnouncementBanners />
        </MantineProvider>
      </QueryClientProvider>
    );

    await waitFor(() => {
      expect(screen.getByText('7pm')).toBeInTheDocument();
    });

    const scheduleLink = screen.getByRole('link', { name: 'Schedule' });
    expect(scheduleLink).toHaveAttribute('href', 'https://example.com/schedule');

    const dismissButton = screen.getByRole('button', { name: /dismiss announcement/i });
    await userEvent.click(dismissButton);

    await waitFor(() => {
      expect(screen.queryByText('7pm')).not.toBeInTheDocument();
    });

    expect(window.localStorage.getItem(`penguin.announcement.user-99.${revision}`)).toBe('dismissed');
    expect(fetchSpy).toHaveBeenCalledWith(
      `/api/v1/announcements/${revision}/dismiss`,
      expect.objectContaining({ method: 'POST' })
    );
  });
});
