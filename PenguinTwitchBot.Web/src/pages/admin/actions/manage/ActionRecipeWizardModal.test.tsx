import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { ActionsWorkspaceBootstrapDto } from '../../../../api/actionsAdminApi';
import { ActionRecipeWizardModal } from './ActionRecipeWizardModal';

const bootstrap: ActionsWorkspaceBootstrapDto = {
  actions: [],
  queueNames: ['Default'],
  triggerTypes: ['Command', 'TwitchEvent'],
  subActionTypes: [],
  actionCommands: [],
  defaultCommands: [],
  keywords: [],
  timerGroups: [],
  pointTypes: [],
  audioFiles: [],
  counterNames: [],
  featureDisabledTriggerTypes: [],
};

const baseRecipe = {
  description: 'Recipe description',
  supportsVariables: false,
  recommendedQueueName: null,
  allowsAdditionalTriggers: false,
  requiresTrigger: false,
  triggerRequirementDescription: '',
  triggerButtonLabel: 'Add trigger',
  allowedTriggerTypes: null,
  allowedTwitchEventNames: null,
  variableParameterKeys: [],
};

const recipes = [
  {
    ...baseRecipe,
    id: 'chat-command-send-message',
    title: 'Send message',
    category: 'Chat',
    requiresCommand: true,
    suggestedGroupName: 'Recipes / Chat',
    kind: 'Standard',
    supportsCommandSettings: true,
    parameters: [{ key: 'MessageText', label: 'Message', helperText: '', type: 'Multiline', defaultValue: 'Hello!', required: true, replaceDefaultWhenInsertingVariable: false }],
  },
  {
    ...baseRecipe,
    id: 'twitch-event-reaction',
    title: 'Twitch event reaction',
    category: 'Twitch',
    requiresCommand: false,
    suggestedGroupName: 'Recipes / Twitch Events',
    kind: 'TwitchResponse',
    supportsCommandSettings: false,
    allowsAdditionalTriggers: true,
    requiresTrigger: true,
    triggerRequirementDescription: 'follow, subscription, gift, cheer, or raid event',
    triggerButtonLabel: 'Add Twitch event trigger',
    allowedTriggerTypes: ['TwitchEvent'],
    allowedTwitchEventNames: ['ChannelFollow'],
    parameters: [
      { key: 'MessageText', label: 'Chat message', helperText: '', type: 'Multiline', defaultValue: 'Thanks, %user%!', required: true, replaceDefaultWhenInsertingVariable: true },
      { key: 'AlertEnabled', label: 'Add an overlay alert', helperText: '', type: 'Text', defaultValue: 'false', required: true, replaceDefaultWhenInsertingVariable: false },
      { key: 'FireworksCount', label: 'Fireworks bursts', helperText: '', type: 'Text', defaultValue: '0', required: true, replaceDefaultWhenInsertingVariable: false },
    ],
  },
  {
    ...baseRecipe,
    id: 'fishing-frenzy',
    title: 'Fishing frenzy',
    category: 'Fishing',
    requiresCommand: false,
    suggestedGroupName: null,
    kind: 'Standard',
    supportsCommandSettings: false,
    parameters: [
      { key: 'FrenzyName', label: 'Event name', helperText: '', type: 'Text', defaultValue: 'Frenzy', required: true, replaceDefaultWhenInsertingVariable: false },
      { key: 'TargetCategory', label: 'Target', helperText: '', type: 'Text', defaultValue: '', required: false, replaceDefaultWhenInsertingVariable: false },
    ],
  },
];

const context = {
  queues: [{ name: 'Alerts', enabled: true }],
  groups: ['Chat'],
  commands: [],
  counterNames: [],
  featureDisabledTriggerTypes: [],
  pointTypes: [],
  fishingCategories: ['Legendary Pond'],
  fireworksWidgetPresent: false,
};

function mockApi() {
  const posts: { url: string; body: unknown }[] = [];
  vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
    const url = typeof input === 'string' ? input : input.toString();
    const json = (data: unknown, status = 200) => Promise.resolve(new Response(JSON.stringify(data), { status }));
    if (init?.method === 'POST' && url.endsWith('/create')) {
      posts.push({ url, body: JSON.parse(init.body as string) });
      return json({ action: { id: 'new1', name: 'Send message' }, message: 'Created action from Send message.', warnings: [] }, 201);
    }
    if (url.endsWith('/recipes/context')) return json(context);
    if (url.endsWith('/recipes')) return json(recipes);
    if (url.includes('available-variables')) return json([]);
    return json([]);
  });
  return posts;
}

function renderWizard(props: Partial<React.ComponentProps<typeof ActionRecipeWizardModal>> = {}) {
  const onCreated = vi.fn();
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <MemoryRouter>
          <ActionRecipeWizardModal opened bootstrap={bootstrap} onClose={vi.fn()} onCreated={onCreated} onPackCreated={vi.fn()} {...props} />
        </MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>,
  );
  return { onCreated };
}

describe('ActionRecipeWizardModal', () => {
  afterEach(() => vi.restoreAllMocks());

  it('walks through configure and review, sending command settings', async () => {
    const posts = mockApi();
    const { onCreated } = renderWizard();

    fireEvent.click(await screen.findByText('Send message'));
    const next = screen.getByRole('button', { name: 'Next' });
    expect(next).toBeDisabled();
    expect(screen.getByText('Enter a single command name without spaces.')).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText(/^Command/), { target: { value: '!Hello' } });
    fireEvent.change(screen.getByLabelText('User cooldown (seconds)'), { target: { value: '30' } });
    fireEvent.click(screen.getByRole('button', { name: 'Next' }));

    expect(await screen.findByText('Command: !hello')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Create action' }));

    await waitFor(() => expect(onCreated).toHaveBeenCalledWith(expect.objectContaining({ id: 'new1' })));
    expect(posts[0].url).toContain('/recipes/chat-command-send-message/create');
    expect(posts[0].body).toMatchObject({
      commandName: 'hello',
      groupName: 'Recipes / Chat',
      queueName: 'Default',
      commandUserCooldown: 30,
      commandMinimumRank: 'Viewer',
      parameters: { MessageText: 'Hello!' },
      newQueue: null,
    });
  });

  it('blocks a twitch reaction until a supported trigger is added', async () => {
    mockApi();
    renderWizard();

    fireEvent.click(await screen.findByText('Twitch event reaction'));

    expect(screen.getByRole('button', { name: 'Add Twitch event trigger' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Next' })).toBeDisabled();
    expect(screen.getAllByText(/follow, subscription, gift, cheer, or raid event/).length).toBeGreaterThan(0);
  });

  it('opens the initial recipe directly with fishing categories', async () => {
    mockApi();
    renderWizard({ initialRecipeId: 'fishing-frenzy' });

    expect(await screen.findByText('Recipe: Fishing frenzy')).toBeInTheDocument();
    expect(screen.getByLabelText(/^Event name/)).toHaveValue('Frenzy');
    fireEvent.click(screen.getAllByLabelText('Target Category')[0]);
    expect(await screen.findByText('Legendary Pond')).toBeInTheDocument();
  });
});
