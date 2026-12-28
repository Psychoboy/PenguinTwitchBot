import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import { Bot } from 'lucide-react';
import type { ComponentProps } from 'react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it } from 'vitest';
import { PageHeader } from './PageHeader';

function renderHeader(props: Partial<ComponentProps<typeof PageHeader>> = {}) {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MantineProvider>
        <MemoryRouter>
          <PageHeader icon={Bot} title="Known Bots" {...props} />
        </MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>,
  );
}

describe('PageHeader', () => {
  it('shows only the title when nothing else is given', () => {
    renderHeader();
    expect(screen.getByRole('heading', { level: 2, name: 'Known Bots' })).toBeInTheDocument();
    expect(screen.queryByRole('button')).not.toBeInTheDocument();
    expect(screen.queryByRole('link')).not.toBeInTheDocument();
  });

  it('shows the description, help, badge, actions and back link', () => {
    renderHeader({
      description: 'Accounts to ignore.',
      helpTopic: 'known-bots',
      badge: <span>Enabled</span>,
      actions: <button>Add Bot</button>,
      back: { to: '/games', label: 'All Games' },
    });
    expect(screen.getByText('Accounts to ignore.')).toBeInTheDocument();
    expect(screen.getByText('Enabled')).toBeInTheDocument();
    expect(screen.getAllByRole('button')).toHaveLength(2);
    expect(screen.getByRole('link', { name: 'All Games' })).toHaveAttribute('href', '/games');
  });
});
