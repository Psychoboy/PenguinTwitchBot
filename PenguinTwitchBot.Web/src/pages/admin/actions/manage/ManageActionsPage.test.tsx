import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { createMemoryRouter, Link, RouterProvider, useLocation } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ActionApiInfoModal } from './ActionApiInfoModal';
import { AvailableVariablesModal } from './AvailableVariablesModal';
import { LogicIfElseEditorModal } from './LogicIfElseEditorModal';
import { ManageActionsPage } from './ManageActionsPage';
import { SubActionEditorModal } from './SubActionEditorModal';
import { ValidationResultsModal } from './ValidationResultsModal';

function renderWithProviders(ui: React.ReactElement, initialEntries: string[] = ['/actions/manage']) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <RouterProvider router={createMemoryRouter([{ path: '*', element: ui }], { initialEntries })} />
      </MantineProvider>
    </QueryClientProvider>
  );
}

function LocationProbe() {
  const location = useLocation();
  return (
    <>
      <span data-testid="location-search">{location.search}</span>
      <span data-testid="location-path">{location.pathname}</span>
      <Link to="/actions/manage?actionId=a2">Jump to a2</Link>
      <Link to="/actions/history">Leave page</Link>
    </>
  );
}

function actionFixture(id: string, name: string) {
  return {
    id,
    name,
    group: 'Chat',
    enabled: true,
    randomAction: false,
    concurrentAction: false,
    onlineOnly: false,
    queueName: 'default',
    triggers: [],
    subActions: [],
    catchSubActions: [],
  };
}

describe('ManageActionsPage (CP-3.2 / 3.3 / 3.4)', () => {
  afterEach(() => vi.restoreAllMocks());

  it('renders actions list, triggers, and sub-actions', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              applicationTitle: 'Test Bot',
              streamOnline: true,
              twitchServiceStatus: 'Connected',
              sessionRevoked: false,
              currentVersion: '1.0.0',
              upgradeAvailable: false,
              supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
              user: { isAuthenticated: true, userId: 'u1', username: 'Streamer1', roles: ['Streamer'] },
              features: {},
              themePreference: { themeId: 'default', isDarkMode: true },
            }),
            { status: 200 }
          )
        );
      }
      return Promise.resolve(
        new Response(
          JSON.stringify({
            actions: [
              {
                id: 'a1',
                name: 'Welcome Chat',
                group: 'Chat',
                enabled: true,
                randomAction: false,
                concurrentAction: false,
                onlineOnly: false,
                queueName: 'default',
                triggers: [
                  { id: 't1', name: '!hello', type: 'Command', configuration: '', enabled: true },
                  { id: 't2', name: 'ChannelCheer', type: 'TwitchEvent', configuration: '{"EventName":"ChannelCheer","MinAmount":100}', enabled: true },
                ],
                subActions: [
                  { id: 's1', index: 0, subActionType: 'SendMessage', text: 'Welcome %user%!', enabled: true },
                  { id: 's2', index: 1, subActionType: 'Delay', text: '', enabled: true, properties: { Duration: '2000' } },
                ],
                catchSubActions: [],
              },
            ],
            queueNames: ['default'],
            triggerTypes: ['Command', 'Timer', 'Manual'],
            subActionTypes: ['SendMessage', 'PlaySound', 'Delay'],
            actionCommands: [],
            defaultCommands: [],
            keywords: [],
            timerGroups: [],
            pointTypes: [],
            audioFiles: [],
            counterNames: [],
            featureDisabledTriggerTypes: [],
          }),
          { status: 200 }
        )
      );
    });

    renderWithProviders(<ManageActionsPage />, ['/actions/manage?actionId=a1']);
    await waitFor(() => {
      expect(screen.getByText('Manage Actions')).toBeInTheDocument();
      expect(screen.getAllByText('Welcome Chat').length).toBeGreaterThan(0);
      expect(screen.getByText('"Welcome %user%!"')).toBeInTheDocument();
    });
    expect(screen.getByText('Cheer of 100+ bits')).toBeInTheDocument();
    expect(screen.getByText('Wait 2s')).toBeInTheDocument();
  });

  it('renders AvailableVariablesModal, ValidationResultsModal, ActionApiInfoModal, and LogicIfElseEditorModal (CP-3.4B)', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/available-variables')) {
        return Promise.resolve(
          new Response(
            JSON.stringify([
              { name: 'user', category: 'Trigger', description: 'Triggering viewer username', source: 'Command', exampleValue: 'PenguinFan' },
            ]),
            { status: 200 },
          ),
        );
      }
      if (url.includes('/validate')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              hasIssues: false,
              errorCount: 0,
              warningCount: 0,
              validationDateUtc: new Date().toISOString(),
              issues: [],
            }),
            { status: 200 },
          ),
        );
      }
      if (url.includes('/api-info')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              actionId: 'a1',
              actionName: 'Welcome Chat',
              isStreamer: true,
              hasWebAuth: true,
              webAuth: 'secret123',
            }),
            { status: 200 },
          ),
        );
      }
      return Promise.resolve(new Response(JSON.stringify({}), { status: 200 }));
    });

    const onChange = vi.fn();
    renderWithProviders(
      <>
        <AvailableVariablesModal opened actionId="a1" actionName="Welcome Chat" onClose={vi.fn()} />
        <ValidationResultsModal opened onClose={vi.fn()} />
        <ActionApiInfoModal opened actionId="a1" actionName="Welcome Chat" onClose={vi.fn()} />
        <LogicIfElseEditorModal
          opened
          subAction={{
            index: 0,
            subActionType: 'LogicIfElse',
            text: '%user% == Streamer',
            enabled: true,
            trueSubActions: [{ index: 0, subActionType: 'SendMessage', text: 'Hi boss!', enabled: true }],
            falseSubActions: [],
          }}
          bootstrap={{
            actions: [],
            queueNames: ['Default'],
            triggerTypes: [],
            subActionTypes: ['SendMessage'],
            actionCommands: [],
            defaultCommands: [],
            keywords: [],
            timerGroups: [],
            pointTypes: [],
            audioFiles: [],
            counterNames: [],
            featureDisabledTriggerTypes: [],
          }}
          onChange={onChange}
          onClose={vi.fn()}
        />
      </>,
    );

    await waitFor(() => {
      expect(screen.getByText('%user%')).toBeInTheDocument();
      expect(screen.getByText(/No validation issues found!/i)).toBeInTheDocument();
      expect(screen.getByText(/API: Welcome Chat/i)).toBeInTheDocument();
      expect(screen.getByText('"Hi boss!"')).toBeInTheDocument();
    });

    fireEvent.click(screen.getByLabelText('Remove sub-action'));
    expect(onChange).toHaveBeenCalled();
  });

  it('SubActionEditorModal shows an error and blocks saving when the field schema fails to load', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('subaction-schema')) {
        return Promise.resolve(new Response(JSON.stringify({ title: 'Boom', detail: 'Schema unavailable' }), { status: 500 }));
      }
      return Promise.resolve(new Response(JSON.stringify([]), { status: 200 }));
    });

    renderWithProviders(
      <SubActionEditorModal
        opened
        initial={{ id: null, index: 0, subActionType: 'SendMessage', text: 'hi', enabled: true }}
        onClose={() => {}}
        onSave={() => {}}
      />
    );

    expect(await screen.findByText('Could not load sub-action fields')).toBeInTheDocument();
    expect(screen.getByText('Schema unavailable')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Update SubAction' })).toBeDisabled();
  });

  it('shows a load error with Retry when the actions bootstrap fails', async () => {
    let actionsCalls = 0;
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              applicationTitle: 'Test Bot',
              streamOnline: true,
              twitchServiceStatus: 'Connected',
              sessionRevoked: false,
              currentVersion: '1.0.0',
              upgradeAvailable: false,
              supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
              user: { isAuthenticated: true, userId: 'u1', username: 'Streamer1', roles: ['Streamer'] },
              features: {},
              themePreference: { themeId: 'default', isDarkMode: true },
            }),
            { status: 200 }
          )
        );
      }
      actionsCalls += 1;
      return Promise.resolve(new Response(JSON.stringify({ title: 'Boom' }), { status: 500 }));
    });

    renderWithProviders(<ManageActionsPage />);
    expect(await screen.findByText('Failed to load actions')).toBeInTheDocument();
    const before = actionsCalls;
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }));
    await waitFor(() => expect(actionsCalls).toBeGreaterThan(before));
  });

  it('asks before a Quick Jump or leaving the page with unsaved changes', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/executions')) return Promise.resolve(new Response('[]', { status: 200 }));
      if (url.includes('/api/v1/app/bootstrap')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              applicationTitle: 'Test Bot',
              streamOnline: true,
              twitchServiceStatus: 'Connected',
              sessionRevoked: false,
              currentVersion: '1.0.0',
              upgradeAvailable: false,
              supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
              user: { isAuthenticated: true, userId: 'u1', username: 'Streamer1', roles: ['Streamer'] },
              features: {},
              themePreference: { themeId: 'default', isDarkMode: true },
            }),
            { status: 200 }
          )
        );
      }
      return Promise.resolve(
        new Response(
          JSON.stringify({
            actions: [actionFixture('a1', 'First Action'), actionFixture('a2', 'Second Action')],
            queueNames: ['default'],
            triggerTypes: [],
            subActionTypes: [],
            actionCommands: [],
            defaultCommands: [],
            keywords: [],
            timerGroups: [],
            pointTypes: [],
            audioFiles: [],
            counterNames: [],
            featureDisabledTriggerTypes: [],
          }),
          { status: 200 }
        )
      );
    });

    renderWithProviders(
      <>
        <ManageActionsPage />
        <LocationProbe />
      </>,
      ['/actions/manage?actionId=a1']
    );

    const name = await screen.findByLabelText(/Action Name/);
    fireEvent.change(name, { target: { value: 'First Action edited' } });
    fireEvent.click(screen.getByText('Jump to a2'));

    fireEvent.click(await screen.findByRole('button', { name: 'Stay' }));

    await waitFor(() => expect(screen.getByTestId('location-search')).toHaveTextContent('?actionId=a1'));
    expect(screen.getByLabelText(/Action Name/)).toHaveValue('First Action edited');

    fireEvent.click(screen.getByText('Leave page'));
    fireEvent.click(await screen.findByRole('button', { name: 'Stay' }));
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Stay' })).not.toBeInTheDocument());
    expect(screen.getByTestId('location-path')).toHaveTextContent('/actions/manage');

    fireEvent.click(screen.getByText('Leave page'));
    fireEvent.click(await screen.findByRole('button', { name: 'Discard' }));
    await waitFor(() => expect(screen.getByTestId('location-path')).toHaveTextContent('/actions/history'));
  });

  it('keeps groups open after saving, including the one opened by selecting an action', async () => {
    const games = { ...actionFixture('a2', 'Second Action'), group: 'Games' };
    vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/executions')) return Promise.resolve(new Response('[]', { status: 200 }));
      if (init?.method === 'PUT') return Promise.resolve(new Response(String(init.body), { status: 200 }));
      if (url.includes('/api/v1/app/bootstrap')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              applicationTitle: 'Test Bot',
              streamOnline: true,
              twitchServiceStatus: 'Connected',
              sessionRevoked: false,
              currentVersion: '1.0.0',
              upgradeAvailable: false,
              supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
              user: { isAuthenticated: true, userId: 'u1', username: 'Streamer1', roles: ['Streamer'] },
              features: {},
              themePreference: { themeId: 'default', isDarkMode: true },
            }),
            { status: 200 }
          )
        );
      }
      return Promise.resolve(
        new Response(
          JSON.stringify({
            actions: [actionFixture('a1', 'First Action'), games],
            queueNames: ['default'],
            triggerTypes: [],
            subActionTypes: [],
            actionCommands: [],
            defaultCommands: [],
            keywords: [],
            timerGroups: [],
            pointTypes: [],
            audioFiles: [],
            counterNames: [],
            featureDisabledTriggerTypes: [],
          }),
          { status: 200 }
        )
      );
    });

    renderWithProviders(<ManageActionsPage />, ['/actions/manage?actionId=a1']);

    const groupHeader = async (name: string) => (await screen.findAllByText(name)).find((el) => el.closest('button'))!;
    fireEvent.click(await groupHeader('Games'));
    fireEvent.change(await screen.findByLabelText(/Action Name/), { target: { value: 'First Action edited' } });
    fireEvent.click(screen.getByRole('button', { name: 'Save' }));

    await waitFor(() => expect(screen.queryByLabelText(/Action Name/)).not.toBeInTheDocument());
    expect(screen.getByText('First Action')).toBeInTheDocument();
    expect(screen.getByText('Second Action')).toBeInTheDocument();
  });
});
