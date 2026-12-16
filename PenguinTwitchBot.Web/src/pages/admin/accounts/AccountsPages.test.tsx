import { MantineProvider } from '@mantine/core';
import { Notifications, notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { BotAuthPage } from './BotAuthPage';
import { IntegrationSettingsPage } from './IntegrationSettingsPage';

function renderWithProviders(ui: React.ReactElement, path = '/') {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <Notifications />
        <MemoryRouter initialEntries={[path]}>{ui}</MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>
  );
}

function json(body: unknown, status = 200) {
  return Promise.resolve(new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } }));
}

function problem(status: number, detail: string) {
  return json({ title: 'Error', detail, status }, status);
}

function bootstrap(roles: string[]) {
  return json({
    applicationTitle: 'Test Bot',
    streamOnline: true,
    twitchServiceStatus: 'Connected',
    sessionRevoked: false,
    currentVersion: '1.0.0',
    upgradeAvailable: false,
    supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
    user: { isAuthenticated: true, userId: 'u1', username: 'Streamer1', roles },
    features: {},
    themePreference: { themeId: 'default', isDarkMode: true },
  });
}

type Handler = (url: string, init?: RequestInit) => Promise<Response> | undefined;

function mockFetch(handler: Handler, roles: string[] = ['Streamer']) {
  return vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
    const url = typeof input === 'string' ? input : input.toString();
    if (url.includes('/api/v1/app/bootstrap')) return bootstrap(roles);
    return handler(url, init) ?? json({}, 404);
  });
}

function findCall(spy: ReturnType<typeof mockFetch>, method: string, fragment: string) {
  return spy.mock.calls.find(([input, init]) => String(input).includes(fragment) && (init?.method ?? 'GET') === method);
}

function bodyOf(call: ReturnType<typeof findCall>) {
  return JSON.parse(String(call?.[1]?.body ?? '{}'));
}

function authStatus(overrides: Record<string, unknown> = {}) {
  return {
    broadcasterName: 'streamer',
    broadcasterUserId: '1234',
    streamerConnected: true,
    streamerStatus: 'Connected',
    botUsername: 'helperbot',
    botTokenValid: true,
    clientId: 'client123',
    hasClientSecret: true,
    hasExtensionSecret: true,
    ...overrides,
  };
}

function integrationSettings(overrides: Record<string, unknown> = {}) {
  return {
    youtube: {
      hasApiKey: true,
      songLookupUrl: '',
      songLookupJsonPath: '',
      songLookupApiFallback: false,
      defaultSongLookupUrl: 'https://lookup.example/?q={0}',
    },
    discord: {
      hasToken: true,
      serverId: '1234567890123456789',
      broadcastChannelId: '0',
      pingRoleId: '0',
      memberRoleId: '0',
      connected: false,
    },
    weather: { hasApiKey: true, defaultLocation: 'Paris' },
    openAi: { hasApiKey: false },
    ...overrides,
  };
}

afterEach(() => {
  vi.restoreAllMocks();
  notifications.clean();
  notifications.cleanQueue();
});

describe('BotAuthPage', () => {
  function handler(status: unknown, extra?: Handler): Handler {
    return (url, init) => extra?.(url, init) ?? (url.endsWith('/api/v1/admin/bot-auth') ? json(status) : undefined);
  }

  it('explains when the bot sign-in used the wrong account', async () => {
    mockFetch((url) => (url.includes('/bot-auth') ? json(authStatus()) : undefined));

    renderWithProviders(<BotAuthPage />, '/settings/bot-auth?wrongBotAccount=someone_else');

    expect(await screen.findByText(/You signed in as someone_else/)).toBeInTheDocument();
  });

  it('shows account status and sign-in links without exposing secrets', async () => {
    mockFetch(handler(authStatus({ botTokenValid: false })));

    renderWithProviders(<BotAuthPage />);

    expect(await screen.findByText('Token Disconnected')).toBeInTheDocument();
    expect(screen.getByText('1234')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Sign In as Streamer/ })).toHaveAttribute('href', '/streamersignin');
    expect(screen.getByRole('link', { name: /Sign In as Bot/ })).toHaveAttribute('href', '/botsignin');
    expect(screen.getByRole('button', { name: 'Test Ping' })).toBeDisabled();
    expect(screen.getByLabelText('Twitch Application Client Secret')).toHaveValue('');
    expect(screen.getByText('Client Secret Configured')).toBeInTheDocument();
  });

  it('saves channel settings and keeps secrets that were left blank', async () => {
    const spy = mockFetch(
      handler(authStatus(), (url, init) => (url.endsWith('/app-config') && init?.method === 'PUT' ? json(authStatus({ broadcasterName: 'newname' })) : undefined))
    );

    renderWithProviders(<BotAuthPage />);
    const name = await screen.findByLabelText('Broadcaster Channel Name');
    fireEvent.change(name, { target: { value: ' newname ' } });
    fireEvent.click(screen.getByRole('button', { name: 'Save Configuration' }));

    expect(await screen.findByText('Twitch application and extension settings saved.')).toBeInTheDocument();
    expect(bodyOf(findCall(spy, 'PUT', '/app-config'))).toEqual({
      broadcasterName: 'newname',
      botUsername: 'helperbot',
      clientId: 'client123',
      clientSecret: null,
      extensionSecret: null,
    });
  });

  it('blocks saving an invalid extension secret and can remove the saved one', async () => {
    const spy = mockFetch(
      handler(authStatus(), (url, init) => (url.endsWith('/app-config') && init?.method === 'PUT' ? json(authStatus({ hasExtensionSecret: false })) : undefined))
    );

    renderWithProviders(<BotAuthPage />);
    const extension = await screen.findByLabelText('Twitch Extension Shared Secret');
    expect(extension).toHaveValue('');
    expect(extension).toHaveAttribute('placeholder', '••••••••••••');
    expect(screen.getByLabelText('Twitch Application Client Secret')).toHaveAttribute('placeholder', '••••••••••••');
    fireEvent.change(extension, { target: { value: 'not base64!' } });
    expect(await screen.findByText('Extension secret must be a valid Base64 string.')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Save Configuration' }));
    expect(findCall(spy, 'PUT', '/app-config')).toBeUndefined();

    fireEvent.click(screen.getByLabelText('Remove the saved extension secret'));
    expect(screen.getByLabelText('Twitch Extension Shared Secret')).not.toHaveAttribute('placeholder');
    fireEvent.click(screen.getByRole('button', { name: 'Save Configuration' }));

    await waitFor(() => expect(findCall(spy, 'PUT', '/app-config')).toBeDefined());
    expect(bodyOf(findCall(spy, 'PUT', '/app-config')).extensionSecret).toBe('');
  });

  it('reports token actions that did not succeed', async () => {
    mockFetch(
      handler(authStatus(), (url, init) =>
        url.endsWith('/bot/ping') && init?.method === 'POST'
          ? json({ success: false, message: 'Test message was not sent: Duplicate message.', status: authStatus() })
          : undefined
      )
    );

    renderWithProviders(<BotAuthPage />);
    fireEvent.click(await screen.findByRole('button', { name: 'Test Ping' }));

    expect(await screen.findByText('Test message was not sent: Duplicate message.')).toBeInTheDocument();
  });

  it('shows a retry option when the status fails to load', async () => {
    mockFetch(handler(null, (url) => (url.endsWith('/api/v1/admin/bot-auth') ? problem(500, 'boom') : undefined)));

    renderWithProviders(<BotAuthPage />);

    expect(await screen.findByText('Could not load authentication status')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument();
  });

  it('is limited to the streamer', async () => {
    const spy = mockFetch(handler(authStatus()), ['Editor']);

    renderWithProviders(<BotAuthPage />);

    expect(await screen.findByText('Only the Streamer can access this page.')).toBeInTheDocument();
    expect(findCall(spy, 'GET', '/api/v1/admin/bot-auth')).toBeUndefined();
  });
});

describe('IntegrationSettingsPage', () => {
  function handler(settings: unknown, extra?: Handler): Handler {
    return (url, init) => extra?.(url, init) ?? (url.endsWith('/api/v1/admin/integrations') ? json(settings) : undefined);
  }

  it('saves YouTube settings without resending the stored key, or clears it on request', async () => {
    const spy = mockFetch(
      handler(integrationSettings(), (url, init) => (url.endsWith('/youtube') && init?.method === 'PUT' ? json(integrationSettings()) : undefined))
    );

    renderWithProviders(<IntegrationSettingsPage />);
    const url = await screen.findByLabelText('Song Search Lookup URL');
    expect(screen.getByLabelText('YouTube API Key')).toHaveAttribute('placeholder', '••••••••••••');
    fireEvent.change(url, { target: { value: 'https://example.com/search' } });
    expect(await screen.findByText('Lookup URL must be an http(s) URL containing {0}.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Save YouTube Settings' })).toBeDisabled();

    fireEvent.change(url, { target: { value: 'https://example.com/search?q={0}' } });
    fireEvent.click(screen.getByLabelText('Remove the saved youtube api key'));
    fireEvent.click(screen.getByRole('button', { name: 'Save YouTube Settings' }));

    expect(await screen.findByText('YouTube settings saved.')).toBeInTheDocument();
    expect(bodyOf(findCall(spy, 'PUT', '/youtube'))).toEqual({
      apiKey: '',
      songLookupUrl: 'https://example.com/search?q={0}',
      songLookupJsonPath: '',
      songLookupApiFallback: false,
    });
  });

  it('tests a typed key and shows the probe result', async () => {
    const spy = mockFetch(
      handler(integrationSettings(), (url, init) =>
        url.endsWith('/test/youtube') && init?.method === 'POST'
          ? json({ success: false, statusCode: 403, summary: 'Key rejected', details: null, errorMessage: 'quotaExceeded', latencyMs: 42 })
          : undefined
      )
    );

    renderWithProviders(<IntegrationSettingsPage />);
    fireEvent.change(await screen.findByLabelText('YouTube API Key'), { target: { value: ' typed-key ' } });
    fireEvent.click(screen.getByRole('button', { name: 'Test Connection' }));

    expect(await screen.findByText('Key rejected')).toBeInTheDocument();
    expect(screen.getByText('HTTP 403')).toBeInTheDocument();
    expect(bodyOf(findCall(spy, 'POST', '/test/youtube'))).toEqual({ apiKey: 'typed-key', location: null });
  });

  it('loads Discord servers from the running bot and saves ids as strings', async () => {
    const settings = integrationSettings({
      discord: { ...integrationSettings().discord, connected: true },
    });
    const spy = mockFetch(
      handler(settings, (url, init) => {
        if (url.endsWith('/discord/lookup')) {
          return json({
            guilds: [{ id: '1234567890123456789', name: 'Penguin Guild' }],
            channels: [{ id: '2234567890123456789', name: 'announcements' }],
            roles: [{ id: '3234567890123456789', name: 'Live' }],
          });
        }
        if (url.endsWith('/discord') && init?.method === 'PUT') return json({ restarted: false, settings });
        return undefined;
      })
    );

    renderWithProviders(<IntegrationSettingsPage />, '/settings/integrations?tab=discord');

    expect(await screen.findByText('Bot Connected')).toBeInTheDocument();
    await waitFor(() => expect(findCall(spy, 'POST', '/discord/lookup')).toBeDefined());
    expect(bodyOf(findCall(spy, 'POST', '/discord/lookup'))).toEqual({ token: null, serverId: '1234567890123456789' });

    const channel = (await screen.findAllByLabelText('Broadcast Channel', { selector: 'input' }))[0];
    fireEvent.change(channel, { target: { value: 'announce' } });
    fireEvent.click(await screen.findByRole('option', { name: '#announcements', hidden: true }));
    fireEvent.click(screen.getByRole('button', { name: 'Save Discord Settings' }));

    expect(await screen.findByText('Discord settings saved and applied.')).toBeInTheDocument();
    expect(bodyOf(findCall(spy, 'PUT', '/discord'))).toEqual({
      token: null,
      serverId: '1234567890123456789',
      broadcastChannelId: '2234567890123456789',
      pingRoleId: '0',
      memberRoleId: '0',
      restartService: false,
    });
  });

  it('resets channel and role ids when switching servers', async () => {
    const settings = integrationSettings({
      discord: { ...integrationSettings().discord, connected: true, broadcastChannelId: '2234567890123456789' },
    });
    const spy = mockFetch(
      handler(settings, (url, init) => {
        if (url.endsWith('/discord') && init?.method === 'PUT') return json({ restarted: false, settings });
        if (!url.endsWith('/discord/lookup')) return undefined;
        const other = JSON.parse(String(init?.body ?? '{}')).serverId === '9234567890123456789';
        return json({
          guilds: [
            { id: '1234567890123456789', name: 'Penguin Guild' },
            { id: '9234567890123456789', name: 'Other Guild' },
          ],
          channels: [other ? { id: '8234567890123456789', name: 'other-chat' } : { id: '2234567890123456789', name: 'announcements' }],
          roles: [],
        });
      })
    );

    renderWithProviders(<IntegrationSettingsPage />, '/settings/integrations?tab=discord');

    const server = (await screen.findAllByLabelText('Server', { selector: 'input' }))[0];
    await waitFor(() => expect(server).toHaveValue('Penguin Guild'));
    fireEvent.change(server, { target: { value: 'Other' } });
    fireEvent.click(await screen.findByRole('option', { name: 'Other Guild', hidden: true }));
    await screen.findByText('#other-chat');

    fireEvent.click(screen.getByRole('button', { name: 'Save Discord Settings' }));
    await waitFor(() => expect(findCall(spy, 'PUT', '/discord')).toBeDefined());
    expect(bodyOf(findCall(spy, 'PUT', '/discord'))).toMatchObject({ serverId: '9234567890123456789', broadcastChannelId: '0' });
  });

  it('reloads the saved server channels when discarding a server switch', async () => {
    const settings = integrationSettings({ discord: { ...integrationSettings().discord, connected: true } });
    const spy = mockFetch(
      handler(settings, (url) =>
        url.endsWith('/discord/lookup')
          ? json({
              guilds: [
                { id: '1234567890123456789', name: 'Penguin Guild' },
                { id: '9234567890123456789', name: 'Other Guild' },
              ],
              channels: [],
              roles: [],
            })
          : undefined
      )
    );

    renderWithProviders(<IntegrationSettingsPage />, '/settings/integrations?tab=discord');

    const server = (await screen.findAllByLabelText('Server', { selector: 'input' }))[0];
    await waitFor(() => expect(server).toHaveValue('Penguin Guild'));
    fireEvent.change(server, { target: { value: 'Other' } });
    fireEvent.click(await screen.findByRole('option', { name: 'Other Guild', hidden: true }));
    fireEvent.click(await screen.findByRole('button', { name: 'Discard Changes' }));

    await waitFor(() => expect(server).toHaveValue('Penguin Guild'));
    const lookups = spy.mock.calls.filter(([url]) => String(url).endsWith('/discord/lookup'));
    expect(lookups.map((call) => JSON.parse(String((call[1] as RequestInit).body)).serverId)).toEqual([
      '1234567890123456789',
      '9234567890123456789',
      '1234567890123456789',
    ]);
  });

  it('clears the weather key when the integration is turned off', async () => {
    const spy = mockFetch(
      handler(integrationSettings(), (url, init) => (url.endsWith('/weather') && init?.method === 'PUT' ? json(integrationSettings()) : undefined))
    );

    renderWithProviders(<IntegrationSettingsPage />, '/settings/integrations?tab=weather');
    fireEvent.click(await screen.findByLabelText('Enable weather commands'));
    fireEvent.click(screen.getByRole('button', { name: 'Save Weather Settings' }));

    await waitFor(() => expect(findCall(spy, 'PUT', '/weather')).toBeDefined());
    expect(bodyOf(findCall(spy, 'PUT', '/weather'))).toEqual({ apiKey: '', defaultLocation: 'Paris' });
  });

  it('requires a key before enabling OpenAI', async () => {
    mockFetch(handler(integrationSettings()));

    renderWithProviders(<IntegrationSettingsPage />, '/settings/integrations?tab=openai');
    fireEvent.click(await screen.findByLabelText('Enable AI-powered features'));

    expect(await screen.findByText('Enter an API key or turn the integration off.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Save OpenAI Settings' })).toBeDisabled();
    expect(screen.getByLabelText('OpenAI API Key')).not.toHaveAttribute('placeholder');
    fireEvent.change(screen.getByLabelText('OpenAI API Key'), { target: { value: 'sk-test' } });
    expect(screen.getByRole('button', { name: 'Save OpenAI Settings' })).toBeEnabled();
  });

  it('shows a retry option when settings fail to load', async () => {
    mockFetch(handler(null, (url) => (url.endsWith('/api/v1/admin/integrations') ? problem(500, 'boom') : undefined)));

    renderWithProviders(<IntegrationSettingsPage />);

    expect(await screen.findByText('Could not load integration settings')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument();
  });
});
