import { describe, expect, it } from 'vitest';
import type { ActionRecipeDto, RecipeWizardContextDto } from '../../../../../api/actionsAdminApi';
import { buildCreateRequest, createDraft, submitParameters, validateDraft } from './recipeWizardModel';

const recipe = (overrides: Partial<ActionRecipeDto>): ActionRecipeDto => ({
  id: 'chat-command-send-message',
  title: 'Send message',
  category: 'Chat',
  description: '',
  requiresCommand: true,
  supportsVariables: false,
  recommendedQueueName: null,
  suggestedGroupName: 'Recipes / Chat',
  parameters: [{ key: 'MessageText', label: 'Message', helperText: '', type: 'Multiline', defaultValue: 'Hi', required: true, replaceDefaultWhenInsertingVariable: false }],
  kind: 'Standard',
  supportsCommandSettings: true,
  allowsAdditionalTriggers: false,
  requiresTrigger: false,
  triggerRequirementDescription: '',
  triggerButtonLabel: 'Add trigger',
  allowedTriggerTypes: null,
  allowedTwitchEventNames: null,
  variableParameterKeys: [],
  ...overrides,
});

const context: RecipeWizardContextDto = {
  queues: [{ name: 'Raffles', enabled: false }, { name: 'Alerts', enabled: true }],
  groups: [],
  commands: [{ name: 'lurk', enabled: true }],
  counterNames: ['deaths'],
  pointTypes: [{ id: 'p1', name: 'Coins', canonicalName: null, featureDisabled: false }],
  fishingCategories: [],
  fireworksWidgetPresent: false,
};

describe('recipeWizardModel', () => {
  it('creates a draft with defaults and picks or plans the recommended queue', () => {
    const draft = createDraft(recipe({}), context);
    expect(draft.params.MessageText).toBe('Hi');
    expect(draft.groupName).toBe('Recipes / Chat');
    expect(draft.queueName).toBe('Default');

    expect(createDraft(recipe({ recommendedQueueName: 'Alerts' }), context).queueName).toBe('Alerts');
    expect(createDraft(recipe({ recommendedQueueName: 'Raffles' }), context).queueName).toBe('Default');
    const planned = createDraft(recipe({ recommendedQueueName: 'Serial' }), context);
    expect(planned.queueName).toBe('Serial');
    expect(planned.newQueue).toMatchObject({ name: 'Serial', enabled: true, isBlocking: true });
  });

  it('validates commands, queues and recipe pickers', () => {
    const send = recipe({});
    const draft = createDraft(send, context);
    expect(validateDraft(send, draft, { context })).toBe('Enter a single command name without spaces.');
    expect(validateDraft(send, { ...draft, commandName: '!Hello' }, { context })).toBeNull();
    expect(validateDraft(send, { ...draft, commandName: 'hello', queueName: 'Raffles' }, { context })).toContain('disabled');

    const counter = recipe({ id: 'counter-command', parameters: [] });
    const counterDraft = { ...createDraft(counter, context), commandName: 'd', params: { CounterName: 'wins', Step: '1' } };
    expect(validateDraft(counter, counterDraft, { context })).toContain('existing counter');
    expect(validateDraft(counter, { ...counterDraft, params: { CounterName: 'Deaths', Step: '2' } }, { context })).toBeNull();
  });

  it('requires a supported trigger for twitch reactions and maps alert settings', () => {
    const twitch = recipe({
      id: 'twitch-event-reaction',
      kind: 'TwitchResponse',
      requiresCommand: false,
      requiresTrigger: true,
      triggerRequirementDescription: 'follow event',
      allowedTriggerTypes: ['TwitchEvent'],
      allowedTwitchEventNames: ['ChannelFollow'],
      parameters: [],
    });
    const draft = { ...createDraft(twitch, context), params: { MessageText: 'Thanks', FireworksCount: '0', AlertEnabled: 'true' } };
    draft.alert = { ...draft.alert, Text: 'New follower' };

    expect(validateDraft(twitch, draft, { context })).toContain('follow event');
    const follow = { name: 'ChannelFollow', type: 'TwitchEvent', configuration: JSON.stringify({ EventName: 'ChannelFollow' }), enabled: true };
    const raid = { ...follow, configuration: JSON.stringify({ EventName: 'ChannelRaid' }) };
    expect(validateDraft(twitch, { ...draft, triggers: [raid] }, { context })).toContain('follow event');
    expect(validateDraft(twitch, { ...draft, triggers: [follow] }, { context })).toBeNull();

    const params = submitParameters(twitch, draft);
    expect(params.AlertText).toBe('New follower');
    expect(params.AlertDuration).toBe('6');
    expect(params.AlertCss).toContain('font-size');
  });

  it('only sends a new queue when it is the selected queue', () => {
    const send = recipe({ recommendedQueueName: 'Serial' });
    const draft = { ...createDraft(send, context), commandName: '!Hi' };
    expect(buildCreateRequest(send, draft)).toMatchObject({ commandName: 'hi', queueName: 'Serial', newQueue: { name: 'Serial' } });
    expect(buildCreateRequest(send, { ...draft, queueName: 'Default' }).newQueue).toBeNull();
  });
});
