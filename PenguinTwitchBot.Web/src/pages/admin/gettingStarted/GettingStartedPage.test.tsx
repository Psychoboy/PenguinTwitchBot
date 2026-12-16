import { MantineProvider } from '@mantine/core';
import { Notifications, notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { StarterPackDto, StarterPackItemResultDto } from '../../../api/actionsAdminApi';
import type { GettingStartedDto } from '../../../api/gettingStartedApi';
import { GettingStartedCard } from '../../home/GettingStartedCard';
import { GettingStartedPage } from './GettingStartedPage';

const fresh: GettingStartedDto = {
  streamerConnected: true,
  botTested: false,
  botIsModerator: false,
  hasAction: false,
  overlayConnected: false,
  hasIntegration: false,
  overlayLayoutName: null,
  overlayKey: null,
  botUsername: 'helperbot',
  broadcasterName: 'streamer',
  completed: false,
  dismissed: false,
};

const field = (key: string, label: string, value: string, type = 'Text') => ({ key, label, type, value, placeholder: '', helperText: '', options: [] });

const pack: StarterPackDto = {
  id: 'chat-basics',
  title: 'Chat basics',
  description: 'Commands for chat.',
  items: [
    { id: 'discord', title: 'Discord command', description: 'Your invite.', actionName: 'Discord', alreadyAdded: false, fields: [field('CommandName', 'Command', 'discord', 'Command'), field('Invite', 'Discord invite link', '')] },
    { id: 'hug', title: 'Hug command', description: 'Hugs.', actionName: 'Hug', alreadyAdded: false, fields: [field('CommandName', 'Command', 'hug', 'Command')] },
    { id: 'reminder', title: 'Repeating reminder', description: 'Reminds.', actionName: 'Reminder', alreadyAdded: true, fields: [field('Message1', 'Message', 'Follow!', 'Multiline')] },
  ],
};

const json = (body: unknown, status = 200) =>
  Promise.resolve(new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } }));

function setup(ui: React.ReactElement, status: Partial<GettingStartedDto> = {}, packResults: StarterPackItemResultDto[][] = []) {
  let current = { ...fresh, ...status };
  const spy = vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
    const url = String(input);
    if (url.includes('/app/bootstrap')) return json({ user: { isAuthenticated: true, userId: '1', username: 'S', roles: ['Streamer'] }, features: {}, supportLinks: {} });
    if (url.endsWith('/getting-started')) return json(current);
    if (url.endsWith('/getting-started/overlay')) return json((current = { ...current, overlayLayoutName: 'Main overlay', overlayKey: 'k&y' }));
    if (url.endsWith('/getting-started/dismissed')) return json((current = { ...current, dismissed: JSON.parse(String(init?.body)).dismissed }));
    if (url.endsWith('/bot/ping')) {
      current = { ...current, botTested: true };
      return json({ success: true, message: 'Sent', status: {} });
    }
    if (url.endsWith('/starter-packs')) return json([pack]);
    if (url.endsWith('/chat-basics/create')) return json({ items: packResults.shift() });
    return json({}, 404);
  });
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MantineProvider>
        <Notifications />
        <MemoryRouter>{ui}</MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>,
  );
  return spy;
}

const createdItems = (spy: ReturnType<typeof setup>) =>
  spy.mock.calls.filter(([url]) => String(url).endsWith('/chat-basics/create')).map(([, init]) => JSON.parse(String(init?.body)).items);

afterEach(() => {
  vi.restoreAllMocks();
  notifications.clean();
});

describe('GettingStartedPage', () => {
  it('shows what is left and marks the test message step done once it is sent', async () => {
    setup(<GettingStartedPage />);

    expect(await screen.findByText(/1 of 5 steps done/)).toBeInTheDocument();
    expect(screen.getByText('/mod helperbot')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Send a test message' }));
    expect(await screen.findByText('helperbot sent a message to your chat.')).toBeInTheDocument();
    expect(screen.getByText(/2 of 5 steps done/)).toBeInTheDocument();
  });

  it('creates a starter overlay and copies its address', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    setup(<GettingStartedPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Create a starter overlay' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Copy address' }));

    await waitFor(() => expect(writeText).toHaveBeenCalledWith(expect.stringMatching(/\/overlay\.html\?key=k%26y&layout=Main%20overlay$/)));
  });
});

describe('starter packs', () => {
  it('ticks only what is ready and new, and sends the streamer’s values', async () => {
    const spy = setup(<GettingStartedPage />, {}, [[
      { itemId: 'discord', status: 'Created', message: 'ok', warnings: [] },
      { itemId: 'hug', status: 'Created', message: 'ok', warnings: [] },
    ]]);
    fireEvent.click(await screen.findByRole('button', { name: 'Choose from Chat basics' }));
    const dialog = await screen.findByRole('dialog');

    const discord = within(dialog).getByRole('checkbox', { name: 'Discord command' });
    expect(discord).toBeDisabled();
    expect(within(dialog).getByRole('checkbox', { name: 'Hug command' })).toBeChecked();
    expect(within(dialog).getByRole('checkbox', { name: 'Repeating reminder' })).not.toBeChecked();
    expect(within(dialog).getByText('Already added')).toBeInTheDocument();

    fireEvent.change(within(dialog).getByLabelText('Discord invite link'), { target: { value: 'https://discord.gg/x' } });
    expect(discord).toBeEnabled();
    expect(discord).toBeChecked();

    fireEvent.click(within(dialog).getByRole('button', { name: 'Create' }));
    expect(await within(dialog).findByRole('button', { name: 'Done' })).toBeInTheDocument();
    expect(createdItems(spy)).toEqual([[
      { itemId: 'discord', values: { ActionName: 'Discord', CommandName: 'discord', Invite: 'https://discord.gg/x' } },
      { itemId: 'hug', values: { ActionName: 'Hug', CommandName: 'hug' } },
    ]]);
  });

  it('keeps what was created and retries only the rest', async () => {
    const spy = setup(<GettingStartedPage />, {}, [
      [
        { itemId: 'hug', status: 'Created', message: 'ok', warnings: [] },
        { itemId: 'reminder', status: 'Failed', message: 'Timer trouble.', warnings: [] },
      ],
      [{ itemId: 'reminder', status: 'Created', message: 'ok', warnings: [] }],
    ]);
    fireEvent.click(await screen.findByRole('button', { name: 'Choose from Chat basics' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.click(within(dialog).getByRole('checkbox', { name: 'Repeating reminder' }));
    fireEvent.click(within(dialog).getByRole('button', { name: 'Create' }));

    expect(await within(dialog).findByText('Timer trouble.')).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole('button', { name: 'Try again' }));

    expect(await within(dialog).findByRole('button', { name: 'Done' })).toBeInTheDocument();
    expect(createdItems(spy).map((items) => items.map((item: { itemId: string }) => item.itemId))).toEqual([['hug', 'reminder'], ['reminder']]);
  });
});

describe('a starter pack item with a problem', () => {
  it('is forgotten once it is unticked', async () => {
    setup(<GettingStartedPage />, {}, [
      [
        { itemId: 'reminder', status: 'NeedsChanges', message: 'Name taken.', warnings: [] },
        { itemId: 'hug', status: 'NotCreated', message: 'Ready.', warnings: [] },
      ],
      [{ itemId: 'hug', status: 'Created', message: 'ok', warnings: [] }],
    ]);
    fireEvent.click(await screen.findByRole('button', { name: 'Choose from Chat basics' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.click(within(dialog).getByRole('checkbox', { name: 'Repeating reminder' }));
    fireEvent.click(within(dialog).getByRole('button', { name: 'Create' }));

    expect(await within(dialog).findByText('Name taken.')).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole('checkbox', { name: 'Repeating reminder' }));
    fireEvent.click(within(dialog).getByRole('button', { name: 'Create' }));

    expect(await within(dialog).findByRole('button', { name: 'Done' })).toBeInTheDocument();
    expect(within(dialog).queryByText('Name taken.')).not.toBeInTheDocument();
    expect(within(dialog).queryByText(/message in red/)).not.toBeInTheDocument();
  });
});

describe('GettingStartedCard', () => {
  it('can be hidden from the home page', async () => {
    setup(<GettingStartedCard />);

    expect(await screen.findByRole('link', { name: 'Continue' })).toHaveAttribute('href', '/getting-started');
    fireEvent.click(screen.getByRole('button', { name: 'Hide' }));
    await waitFor(() => expect(screen.queryByText('Finish setting up your bot')).not.toBeInTheDocument());
  });

  it.each([{ completed: true }, { dismissed: true }])('stays away when %o', async (status) => {
    const spy = setup(<GettingStartedCard />, status);

    await waitFor(() => expect(spy).toHaveBeenCalled());
    await spy.mock.results[0].value;
    expect(screen.queryByText('Finish setting up your bot')).not.toBeInTheDocument();
  });
});
