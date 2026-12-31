import { MantineProvider } from '@mantine/core';
import { Notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { useState } from 'react';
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

  it('keeps the category and description as they are typed', async () => {
    const posts = mockApi();
    const onCreated = renderForm('command');

    fireEvent.change(screen.getByLabelText(/Command Name/), { target: { value: 'newcmd' } });
    for (const label of ['Category', 'Description']) {
      for (const value of ['F', 'Fu', 'Fun']) {
        fireEvent.change(screen.getByLabelText(label), { target: { value } });
      }
    }
    fireEvent.click(screen.getByRole('button', { name: 'Create' }));

    await waitFor(() => expect(onCreated).toHaveBeenCalled());
    expect(posts[0].body).toMatchObject({ category: 'Fun', description: 'Fun' });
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

  it('does not select the new command if the form was cancelled while creating', async () => {
    let finish: (r: Response) => void = () => {};
    const created = new Promise<Response>((resolve) => { finish = resolve; });
    vi.spyOn(globalThis, 'fetch').mockImplementation((_input, init) =>
      init?.method === 'POST' ? created : Promise.resolve(new Response(JSON.stringify([]), { status: 200 })),
    );
    const onCreated = vi.fn();
    function Harness() {
      const [open, setOpen] = useState(true);
      return open
        ? <QuickCreateCommandForm kind="command" existingNames={[]} onCreated={onCreated} onCancel={() => setOpen(false)} />
        : <span>closed</span>;
    }
    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={queryClient}>
        <MantineProvider>
          <Notifications />
          <Harness />
        </MantineProvider>
      </QueryClientProvider>,
    );

    fireEvent.change(screen.getByLabelText(/Command Name/), { target: { value: 'late' } });
    fireEvent.click(screen.getByRole('button', { name: 'Create' }));
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }));
    finish(new Response(JSON.stringify({ id: 'late-id', commandName: 'late' }), { status: 201 }));

    expect(await screen.findByText('!late created.')).toBeInTheDocument();
    expect(onCreated).not.toHaveBeenCalled();
  });

  it('blocks a name that already exists', () => {
    mockApi();
    renderForm('command');

    fireEvent.change(screen.getByLabelText(/Command Name/), { target: { value: 'Hello' } });

    expect(screen.getByText('!Hello already exists. Select it above instead.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Create' })).toBeDisabled();
  });
});
