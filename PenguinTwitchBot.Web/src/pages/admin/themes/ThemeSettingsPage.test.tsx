import { notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { PtbThemeProvider } from '../../../theme/ThemeProvider';
import { ThemeSettingsPage } from './ThemeSettingsPage';

function renderWithProviders(ui: React.ReactElement) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <PtbThemeProvider>
        <MemoryRouter initialEntries={['/settings/themes']}>{ui}</MemoryRouter>
      </PtbThemeProvider>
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

function adminTheme(id: string, overrides: Record<string, unknown> = {}) {
  return {
    id,
    name: `Theme ${id}`,
    description: `${id} description`,
    isDefault: false,
    isBuiltIn: false,
    isEnabled: true,
    canDelete: true,
    lightPalette: { primary: '#112233' },
    darkPalette: { primary: '#445566' },
    ...overrides,
  };
}

const resolvedPalette = {
  primary: '#445566',
  primaryContrastText: '#FFFFFF',
  secondaryContrastText: '#FFFFFF',
  tertiaryContrastText: '#FFFFFF',
  infoContrastText: '#FFFFFF',
  successContrastText: '#FFFFFF',
  warningContrastText: '#000000',
  errorContrastText: '#FFFFFF',
  darkContrastText: '#FFFFFF',
  background: '#1A1A27',
  surface: '#222233',
};

function previewResponse(lowContrast = false) {
  return json({
    theme: {
      id: 'preview',
      name: 'Preview',
      description: '',
      isDefault: false,
      isBuiltIn: false,
      isEnabled: true,
      lightPalette: resolvedPalette,
      darkPalette: resolvedPalette,
    },
    darkLowContrast: lowContrast,
    lightLowContrast: false,
  });
}

const themes = [
  adminTheme('default', { name: 'Default', isDefault: true, isBuiltIn: true, canDelete: false }),
  adminTheme('custom', { name: 'Neon' }),
  adminTheme('off', { name: 'Hidden', isEnabled: false }),
];

function mockFetch(extra?: Handler, roles: string[] = ['Streamer']) {
  return vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
    const url = typeof input === 'string' ? input : input.toString();
    if (url.includes('/api/v1/app/bootstrap')) return bootstrap(roles);
    if (url.endsWith('/api/v1/themes')) return json({ items: [], totalCount: 0, defaultThemeId: 'default' });
    if (url.includes('/theme-preference')) return json({ themeId: 'custom', isDarkMode: true });
    const custom = extra?.(url, init);
    if (custom) return custom;
    if (url.endsWith('/api/v1/admin/themes') && (init?.method ?? 'GET') === 'GET') return json(themes);
    if (url.endsWith('/api/v1/admin/themes/preview')) return previewResponse();
    return json({}, 404);
  });
}

function findCall(spy: ReturnType<typeof mockFetch>, method: string, suffix: string) {
  return spy.mock.calls.find(([input, init]) => String(input).endsWith(suffix) && (init?.method ?? 'GET') === method);
}

function bodyOf(call: ReturnType<typeof findCall>) {
  return JSON.parse(String(call?.[1]?.body ?? '{}'));
}

afterEach(() => {
  vi.restoreAllMocks();
  notifications.clean();
  notifications.cleanQueue();
});

describe('ThemeSettingsPage', () => {
  it('blocks editors', async () => {
    const spy = mockFetch(undefined, ['Editor']);
    renderWithProviders(<ThemeSettingsPage />);
    expect(await screen.findByText('Only the Streamer can access this page.')).toBeInTheDocument();
    expect(findCall(spy, 'GET', '/api/v1/admin/themes')).toBeUndefined();
  });

  it('lists themes with locked default actions and export links', async () => {
    mockFetch();
    renderWithProviders(<ThemeSettingsPage />);

    expect(await screen.findByText('Neon')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Delete Default' })).toBeDisabled();
    expect(screen.getByRole('switch', { name: 'Enable Default' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Use Hidden on my session' })).toBeDisabled();
    expect(screen.getByRole('link', { name: 'Export Neon' })).toHaveAttribute('href', '/api/v1/admin/themes/custom/export');
    expect(screen.getByRole('link', { name: /Export All/ })).toHaveAttribute('href', '/api/v1/admin/themes/export');
  });

  it('shows retry when themes fail to load', async () => {
    mockFetch((url, init) => (url.endsWith('/api/v1/admin/themes') && (init?.method ?? 'GET') === 'GET' ? problem(500, 'boom') : undefined));
    renderWithProviders(<ThemeSettingsPage />);
    expect(await screen.findByText('Could not load themes')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Retry/ })).toBeInTheDocument();
  });

  it('toggles enabled state and sets the default theme', async () => {
    const spy = mockFetch((url, init) =>
      (url.endsWith('/custom/enabled') || url.endsWith('/custom/default')) && init?.method === 'PUT' ? json(adminTheme('custom')) : undefined
    );
    renderWithProviders(<ThemeSettingsPage />);

    fireEvent.click(await screen.findByRole('switch', { name: 'Enable Neon' }));
    await waitFor(() => expect(bodyOf(findCall(spy, 'PUT', '/custom/enabled'))).toEqual({ enabled: false }));

    await waitFor(() => expect(screen.getByRole('button', { name: 'Set Neon as default' })).toBeEnabled());
    fireEvent.click(screen.getByRole('button', { name: 'Set Neon as default' }));
    expect(await screen.findByText("'Neon' is now the default theme.")).toBeInTheDocument();
  });

  it('confirms before deleting and reports conflicts', async () => {
    const spy = mockFetch((url, init) => (url.endsWith('/admin/themes/custom') && init?.method === 'DELETE' ? problem(409, 'Theme is in use.') : undefined));
    renderWithProviders(<ThemeSettingsPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Delete Neon' }));
    expect(findCall(spy, 'DELETE', '/admin/themes/custom')).toBeUndefined();
    fireEvent.click(await screen.findByRole('button', { name: 'Delete' }));

    expect(await screen.findByText('Theme is in use.')).toBeInTheDocument();
    expect(findCall(spy, 'DELETE', '/admin/themes/custom')).toBeDefined();
  });

  it('edits a theme with live preview and saves the draft', async () => {
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/admin/themes/preview')) return previewResponse(true);
      if (url.endsWith('/admin/themes/custom') && init?.method === 'PUT') return json(adminTheme('custom', { name: 'Neon Two' }));
      return undefined;
    });
    renderWithProviders(<ThemeSettingsPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Edit Neon' }));
    expect(await screen.findByText('Edit Theme: Neon')).toBeInTheDocument();
    expect(await screen.findByLabelText('Dark palette preview')).toBeInTheDocument();
    expect(screen.getByText('One or more overrides are below 4.5:1 contrast.')).toBeInTheDocument();

    const save = screen.getByRole('button', { name: 'Save Theme' });
    expect(save).toBeDisabled();
    fireEvent.change(screen.getByLabelText(/Theme Name/), { target: { value: 'Neon Two' } });
    fireEvent.click(save);

    await waitFor(() => {
      const body = bodyOf(findCall(spy, 'PUT', '/admin/themes/custom'));
      expect(body.name).toBe('Neon Two');
      expect(body.darkPalette).toEqual({ primary: '#445566' });
    });
    expect(await screen.findByText("Theme 'Neon Two' saved.")).toBeInTheDocument();
    expect(await screen.findByText('Neon')).toBeInTheDocument();
  });

  it('lets the app preview be turned off after the draft stops resolving', async () => {
    let previewFails = false;
    mockFetch((url) => {
      if (url.endsWith('/admin/themes/preview')) return previewFails ? problem(400, 'Invalid color') : previewResponse();
      return undefined;
    });
    renderWithProviders(<ThemeSettingsPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Edit Neon' }));
    expect(await screen.findByLabelText('Dark palette preview')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Preview Across App' }));
    expect(screen.getByText(/The whole app is showing this draft/)).toBeInTheDocument();

    previewFails = true;
    fireEvent.change(screen.getByLabelText(/Theme Name/), { target: { value: 'Neon Broken' } });

    await waitFor(() => expect(screen.queryByText(/The whole app is showing this draft/)).not.toBeInTheDocument());
    const stop = screen.getByRole('button', { name: 'Stop Previewing App' });
    expect(stop).toBeEnabled();
    fireEvent.click(stop);
    expect(screen.getByRole('button', { name: 'Preview Across App' })).toBeDisabled();
  });

  it('requires a theme name before saving', async () => {
    mockFetch();
    renderWithProviders(<ThemeSettingsPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Edit Neon' }));
    fireEvent.change(await screen.findByLabelText(/Theme Name/), { target: { value: ' ' } });

    expect(screen.getByText('Theme name is required.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Save Theme' })).toBeDisabled();
  });

  it('starts a new theme from the server template', async () => {
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/admin/themes/template')) return json(adminTheme('', { name: 'New Custom Theme' }));
      if (url.endsWith('/api/v1/admin/themes') && init?.method === 'POST') return json(adminTheme('created', { name: 'New Custom Theme' }), 201);
      return undefined;
    });
    renderWithProviders(<ThemeSettingsPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'New Theme' }));
    expect(await screen.findByText('Create New Theme')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Save Theme' }));

    await waitFor(() => expect(bodyOf(findCall(spy, 'POST', '/api/v1/admin/themes')).name).toBe('New Custom Theme'));
  });

  it('parses pasted JSON and imports reviewed themes', async () => {
    const spy = mockFetch((url) => {
      if (url.endsWith('/import/parse')) return json([adminTheme('', { name: 'Imported' })]);
      if (url.endsWith('/admin/themes/import')) return json([adminTheme('imported-id', { name: 'Imported Renamed' })]);
      return undefined;
    });
    renderWithProviders(<ThemeSettingsPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Import' }));
    fireEvent.change(await screen.findByLabelText('Theme JSON'), { target: { value: '{"name":"Imported"}' } });
    fireEvent.click(screen.getByRole('button', { name: 'Parse JSON' }));

    expect(await screen.findByText(/Found 1 theme/)).toBeInTheDocument();
    expect(bodyOf(findCall(spy, 'POST', '/import/parse'))).toEqual({ json: '{"name":"Imported"}' });

    fireEvent.change(within(screen.getByRole('dialog')).getByLabelText(/Theme Name/), { target: { value: 'Imported Renamed' } });
    fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Import' }));

    await waitFor(() => {
      const body = bodyOf(findCall(spy, 'POST', '/admin/themes/import'));
      expect(body.themes[0]).toMatchObject({ name: 'Imported Renamed', isDefault: false });
    });
    expect(await screen.findByText('Imported 1 theme(s).')).toBeInTheDocument();
    await waitFor(() => expect(findCall(spy, 'PUT', '/theme-preference')).toBeDefined());
  });

  it('drops parsed themes when the JSON is edited afterwards', async () => {
    mockFetch((url) => (url.endsWith('/import/parse') ? json([adminTheme('', { name: 'Imported' })]) : undefined));
    renderWithProviders(<ThemeSettingsPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Import' }));
    const textarea = await screen.findByLabelText('Theme JSON');
    fireEvent.change(textarea, { target: { value: '{"name":"Imported"}' } });
    fireEvent.click(screen.getByRole('button', { name: 'Parse JSON' }));
    expect(await screen.findByText(/Found 1 theme/)).toBeInTheDocument();

    fireEvent.change(textarea, { target: { value: '{"name":"Other"}' } });

    expect(screen.queryByText(/Found 1 theme/)).not.toBeInTheDocument();
    expect(within(screen.getByRole('dialog')).getByRole('button', { name: 'Import' })).toBeDisabled();
  });

  it('shows parse errors from the server', async () => {
    mockFetch((url) => (url.endsWith('/import/parse') ? problem(400, 'Failed to parse theme JSON: broken') : undefined));
    renderWithProviders(<ThemeSettingsPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Import' }));
    fireEvent.change(await screen.findByLabelText('Theme JSON'), { target: { value: 'nope' } });
    fireEvent.click(screen.getByRole('button', { name: 'Parse JSON' }));

    expect(await screen.findByText('Failed to parse theme JSON: broken')).toBeInTheDocument();
  });
});
