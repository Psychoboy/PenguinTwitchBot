import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it } from 'vitest';
import { AdminNavSection } from './AdminNavSection';

describe('AdminNavSection', () => {
  it('keeps fishing administration outside the overlay games menu', async () => {
    const queryClient = new QueryClient();
    render(
      <QueryClientProvider client={queryClient}>
        <MantineProvider>
          <MemoryRouter initialEntries={['/fishing/admin']}>
            <AdminNavSection
              isStreamer
              isEditorOrStreamer
              isModeratorOrStreamer
              isFeatureEnabled={() => true}
            />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>,
    );

    expect(screen.getByRole('link', { name: 'Manage Fish & Shop' })).toHaveAttribute('href', '/fishing/admin');
    fireEvent.click(screen.getByRole('button', { name: 'Games' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Overlay Games' }));
    expect(await screen.findByRole('link', { name: 'Parachute Drop' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Fishing' })).not.toBeInTheDocument();
  });
});
