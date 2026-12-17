import { MantineProvider } from '@mantine/core';
import { Notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { QuickCreateCommandForm } from './QuickCreateCommandForm';

function renderForm(kind: 'command' | 'keyword', onCreated = vi.fn()) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <Notifications />
        <QuickCreateCommandForm kind={kind} existingNames={['!hello', 'hi there']} onCreated={onCreated} onCancel={() => {}} />
      </MantineProvider>
    </QueryClientProvider>,
  );
  return onCreated;
}

function mockApi() {
  const posts: { url: string; body: Record<string, unknown> }[] = [];
  vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
    const url = typeof input === 'string' ? input : input.toString();
    if (init?.method === 'POST') {
      const body = JSON.parse(String(init.body)) as Record<string, unknown>;
      posts.push({ url, body });
      return Promise.resolve(new Response(JSON.stringify({ ...body, id: 'new-id' }), { status: 201 }));
    }
    return Promise.resolve(new Response(JSON.stringify([]), { status: 200 }));
  });
  return posts;
}

describe('QuickCreateCommandForm', () => {
  afterEach(() => vi.restoreAllMocks());

  it('creates an action command and hands back its display name', async () => {
    const posts = mockApi();
    const onCreated = renderForm('command');

    fireEvent.change(screen.getByLabelText(/Command Name/), { target: { value: '!newcmd' } });
    fireEvent.click(screen.getByRole('button', { name: 'Create' }));

    await waitFor(() => expect(onCreated).toHaveBeenCalledWith({ id: 'new-id', name: '!newcmd' }));
    expect(posts[0].url).toContain('/action-commands');
    expect(posts[0].body.commandName).toBe('newcmd');
  });

  it('creates a keyword with its matching options', async () => {
    const posts = mockApi();
    const onCreated = renderForm('keyword');

    fireEvent.change(screen.getByLabelText(/Keyword\/Pattern/), { target: { value: 'good morning' } });
    fireEvent.click(screen.getByLabelText('Case Sensitive'));
    fireEvent.click(screen.getByRole('button', { name: 'Create' }));

    await waitFor(() => expect(onCreated).toHaveBeenCalledWith({ id: 'new-id', name: 'good morning' }));
    expect(posts[0].url).toContain('/keywords');
    expect(posts[0].body).toMatchObject({ commandName: 'good morning', isCaseSensitive: true, isRegex: false });
  });

  it('blocks a name that already exists', () => {
    mockApi();
    renderForm('command');

    fireEvent.change(screen.getByLabelText(/Command Name/), { target: { value: 'Hello' } });

    expect(screen.getByText('!Hello already exists. Select it above instead.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Create' })).toBeDisabled();
  });
});
