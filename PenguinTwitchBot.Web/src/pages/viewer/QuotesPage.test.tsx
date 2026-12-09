import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { QuotesPage } from './QuotesPage';

describe('QuotesPage', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('shows disabled banner when QuoteSystem feature is disabled', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response(
        JSON.stringify({
          items: [],
          totalCount: 0,
          page: 1,
          pageSize: 25,
          featureEnabled: false,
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
          <QuotesPage />
        </MantineProvider>
      </QueryClientProvider>
    );

    await waitFor(() => {
      expect(screen.getByText(/Quotes are currently disabled/i)).toBeInTheDocument();
    });
  });
});
