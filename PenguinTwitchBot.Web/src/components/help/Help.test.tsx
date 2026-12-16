import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { HelpButton } from './HelpButton';
import { MarkdownHelpLink } from './MarkdownGuideDialog';

function renderWithProviders(ui: React.ReactElement) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>{ui}</MantineProvider>
    </QueryClientProvider>
  );
}

function json(body: unknown, status = 200) {
  return Promise.resolve(new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } }));
}

function mockFetch(handler: (url: string) => Promise<Response> | undefined) {
  return vi.spyOn(globalThis, 'fetch').mockImplementation((input) => handler(String(input)) ?? json({}, 404));
}

const backupsTopic = {
  id: 'backups',
  title: 'Backups Guide',
  icon: 'Backup',
  tabs: [
    { title: 'Backup & Restore', icon: 'Restore', html: '<p>Restore <strong>steps</strong></p>', docsPath: 'reference/features/backups/restore' },
    { title: 'Retention Policies', icon: 'Schedule', html: '<p>Keep 7 days</p>', docsPath: 'reference/features/backups/retention' },
  ],
};

afterEach(() => {
  vi.restoreAllMocks();
});

describe('HelpButton', () => {
  it('loads the topic only when opened and switches between tabs', async () => {
    const spy = mockFetch((url) => (url.endsWith('/api/v1/help/backups') ? json(backupsTopic) : undefined));
    renderWithProviders(<HelpButton topic="backups" />);

    expect(spy).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole('button', { name: 'Help' }));

    const dialog = await screen.findByRole('dialog');
    expect(await within(dialog).findByText('Backups Guide')).toBeInTheDocument();
    expect(within(dialog).getByText('steps')).toBeInTheDocument();

    fireEvent.click(within(dialog).getByRole('tab', { name: 'Retention Policies' }));
    expect(await within(dialog).findByText('Keep 7 days')).toBeInTheDocument();

    fireEvent.click(within(dialog).getByRole('button', { name: 'Close' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  });

  it('shows a single-tab topic without a tab list', async () => {
    mockFetch(() => json({ ...backupsTopic, tabs: [backupsTopic.tabs[1]] }));
    renderWithProviders(<HelpButton topic="backups" label="Backups Guide" />);

    fireEvent.click(screen.getByRole('button', { name: 'Backups Guide' }));

    const dialog = await screen.findByRole('dialog');
    expect(await within(dialog).findByText('Keep 7 days')).toBeInTheDocument();
    expect(within(dialog).queryByRole('tablist')).not.toBeInTheDocument();
  });

  it('offers Retry when the topic fails to load', async () => {
    let fail = true;
    mockFetch(() => (fail ? json({ title: 'Help topic not found', detail: 'missing', status: 404 }, 404) : json(backupsTopic)));
    renderWithProviders(<HelpButton topic="backups" />);

    fireEvent.click(screen.getByRole('button', { name: 'Help' }));
    const dialog = await screen.findByRole('dialog');
    expect(await within(dialog).findByText('Could not load this help guide')).toBeInTheDocument();

    fail = false;
    fireEvent.click(within(dialog).getByRole('button', { name: 'Retry' }));
    expect(await within(dialog).findByText('Backups Guide')).toBeInTheDocument();
  });
});

describe('MarkdownHelpLink', () => {
  it('opens the Markdown guide with syntax and rendered previews', async () => {
    mockFetch((url) =>
      url.endsWith('/api/v1/help/markdown-guide')
        ? json({
            title: 'Markdown Guide & Examples',
            icon: 'MenuBook',
            sections: [
              {
                title: 'Text & Headings',
                icon: 'FormatBold',
                intro: 'Format headings.',
                examples: [{ title: 'Bold', description: 'Basic font styles.', markdown: '**Bold text**', html: '<p><strong>Bold text</strong></p>' }],
              },
              { title: 'Lists & Tasks', icon: 'Checklist', intro: 'Lists.', examples: [] },
            ],
          })
        : undefined
    );
    renderWithProviders(<MarkdownHelpLink />);

    fireEvent.click(screen.getByRole('button', { name: 'Markdown formatting guide' }));

    const dialog = await screen.findByRole('dialog');
    expect(await within(dialog).findByText('Markdown Guide & Examples')).toBeInTheDocument();
    expect(within(dialog).getByText('**Bold text**')).toBeInTheDocument();
    expect(within(dialog).getByText('Bold text', { selector: 'strong' })).toBeInTheDocument();
    expect(within(dialog).getByRole('tab', { name: 'Lists & Tasks' })).toBeInTheDocument();
  });
});
