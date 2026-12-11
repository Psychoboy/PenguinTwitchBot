import type {
  ActionRecipeDto,
  RecipeChannelPointRewardDto,
  RecipeWizardContextDto,
  SaveTriggerPayload,
} from '../../../../../api/actionsAdminApi';
import { defaultAlertCss } from '../AlertCssGenerator';
import type { AlertSubActionValues } from '../AlertSubActionEditor';

export const DEFAULT_QUEUE = 'Default';
export const POINTS_OPERATIONS = ['Add', 'Remove', 'Set', 'AddActive'] as const;

export interface RecipeNewQueue {
  name: string;
  isBlocking: boolean;
  enabled: boolean;
  maxConcurrentActions: number;
}

export interface RecipeDraft {
  actionName: string;
  groupName: string;
  commandName: string;
  queueName: string;
  newQueue: RecipeNewQueue | null;
  commandMinimumRank: string;
  commandUserCooldown: number;
  commandGlobalCooldown: number;
  params: Record<string, string>;
  triggers: SaveTriggerPayload[];
  alert: AlertSubActionValues;
}

export const normalizeCommandName = (name: string | null | undefined) =>
  (name ?? '').trim().replace(/^!+/, '').toLowerCase();

export const defaultActionName = (recipe: ActionRecipeDto) =>
  recipe.id === 'chat-command-reply' ? 'Chat Reply' : recipe.title;

export const usesAlertEditor = (recipe: ActionRecipeDto) =>
  recipe.id === 'alert' || recipe.kind === 'TwitchResponse' || recipe.kind === 'ChannelPoint';

export function createDefaultAlert(): AlertSubActionValues {
  return { Text: '', File: '', AudioFile: '', Duration: 6, Volume: 0.8, CSS: defaultAlertCss(), AlertChannel: '', Enabled: true };
}

export function createDraft(recipe: ActionRecipeDto, context: RecipeWizardContextDto | undefined): RecipeDraft {
  const params: Record<string, string> = {};
  for (const p of recipe.parameters) params[p.key] = p.defaultValue ?? '';

  let queueName = DEFAULT_QUEUE;
  let newQueue: RecipeNewQueue | null = null;
  const recommended = recipe.recommendedQueueName;
  if (recommended) {
    const existing = context?.queues.find((q) => q.name.toLowerCase() === recommended.toLowerCase());
    if (existing?.enabled) {
      queueName = existing.name;
    } else if (!existing) {
      newQueue = { name: recommended, isBlocking: true, enabled: true, maxConcurrentActions: 1 };
      queueName = recommended;
    }
  }

  return {
    actionName: defaultActionName(recipe),
    groupName: recipe.suggestedGroupName ?? '',
    commandName: '',
    queueName,
    newQueue,
    commandMinimumRank: 'Viewer',
    commandUserCooldown: 0,
    commandGlobalCooldown: 0,
    params,
    triggers: [],
    alert: createDefaultAlert(),
  };
}

export const recipeCommandName = (recipe: ActionRecipeDto, draft: RecipeDraft) =>
  normalizeCommandName(recipe.requiresCommand ? draft.commandName : draft.params.CommandName);

export const isCreatingReward = (draft: RecipeDraft) => (draft.params.RewardMode ?? '').toLowerCase() === 'createnew';

export const isTwitchAlertEnabled = (draft: RecipeDraft) => (draft.params.AlertEnabled ?? '').toLowerCase() === 'true';

export function parseCommandList(json: string | undefined): string[] {
  try {
    const parsed: unknown = JSON.parse(json || '[]');
    return Array.isArray(parsed) ? parsed.filter((v): v is string => typeof v === 'string' && v.trim() !== '') : [];
  } catch {
    return [];
  }
}

export function submitParameters(recipe: ActionRecipeDto, draft: RecipeDraft): Record<string, string> {
  const params = { ...draft.params };
  const a = draft.alert;
  if (recipe.id === 'alert') {
    Object.assign(params, {
      AlertText: a.Text,
      File: a.File,
      AudioFile: a.AudioFile,
      Duration: String(a.Duration),
      Volume: String(a.Volume),
      CSS: a.CSS,
      AlertChannel: a.AlertChannel,
      Enabled: String(a.Enabled),
    });
  } else if (recipe.kind === 'TwitchResponse' || recipe.kind === 'ChannelPoint') {
    Object.assign(params, {
      AlertText: a.Text,
      AlertFile: a.File,
      AlertAudioFile: a.AudioFile,
      AlertDuration: String(a.Duration),
      AlertVolume: String(a.Volume),
      AlertCss: a.CSS,
    });
  }
  return params;
}

const intInRange = (value: string | undefined, min: number, max: number) => {
  if (!/^-?\d+$/.test((value ?? '').trim())) return false;
  const n = Number(value);
  return n >= min && n <= max;
};

const alertValid = (alert: AlertSubActionValues) =>
  alert.Text.trim() !== '' && alert.Duration >= 1 && alert.Duration <= 60 && alert.Volume >= 0 && alert.Volume <= 1;

export function isRequiredTrigger(recipe: ActionRecipeDto, trigger: SaveTriggerPayload): boolean {
  if (recipe.allowedTriggerTypes && !recipe.allowedTriggerTypes.includes(trigger.type)) return false;
  if (trigger.type === 'TwitchEvent' && recipe.allowedTwitchEventNames) {
    try {
      const config = JSON.parse(trigger.configuration || '{}') as { EventName?: string };
      return recipe.allowedTwitchEventNames.some((e) => e.toLowerCase() === (config.EventName ?? '').toLowerCase());
    } catch {
      return false;
    }
  }
  return true;
}

export interface ValidationInputs {
  context?: RecipeWizardContextDto;
  rewards?: RecipeChannelPointRewardDto[];
}

export function validateDraft(recipe: ActionRecipeDto, draft: RecipeDraft, { context, rewards }: ValidationInputs): string | null {
  const p = draft.params;
  const commandName = recipeCommandName(recipe, draft);

  if (!draft.actionName.trim()) return 'Action name is required.';
  if (recipe.requiresCommand && (!commandName || /\s/.test(commandName))) return 'Enter a single command name without spaces.';
  if (!recipe.requiresCommand && /\s/.test(commandName)) return 'Enter a single command name without spaces, or leave it blank.';

  if (recipe.id === 'alert' && !alertValid(draft.alert))
    return 'Enter alert text, a duration from 1 to 60 seconds, and a volume from 0 to 100%.';
  if (recipe.kind === 'TwitchResponse' || recipe.kind === 'ChannelPoint') {
    if (!intInRange(p.FireworksCount, 0, 100)) return 'Fireworks bursts must be between 0 and 100.';
    if (isTwitchAlertEnabled(draft) && !alertValid(draft.alert))
      return 'Enter alert text, a valid alert duration and volume, and fireworks bursts from 0 to 100.';
  }
  if (recipe.kind === 'ChannelPoint') {
    const titles = (rewards ?? []).map((r) => r.title.toLowerCase());
    if (isCreatingReward(draft)) {
      if (!(p.NewRewardTitle ?? '').trim()) return 'Reward title is required.';
      if (!intInRange(p.RewardCost, 1, Number.MAX_SAFE_INTEGER)) return 'Reward cost must be at least 1 point.';
      if (titles.includes((p.NewRewardTitle ?? '').trim().toLowerCase()))
        return 'A reward with that title already exists. Select it from the existing reward list instead.';
    } else if (!titles.includes((p.RewardTitle ?? '').toLowerCase())) {
      return 'Choose an existing reward or switch to Create new reward.';
    }
  }
  if (recipe.id === 'points-reward-command') {
    const pointTypes = (context?.pointTypes ?? []).map((t) => t.name.toLowerCase());
    if (
      !pointTypes.includes((p.PointTypeName ?? '').toLowerCase()) ||
      !POINTS_OPERATIONS.some((o) => o.toLowerCase() === (p.Operation ?? '').toLowerCase()) ||
      !(p.Amount ?? '').trim() ||
      ((p.Operation ?? '').toLowerCase() !== 'addactive' && !(p.TargetUser ?? '').trim())
    )
      return 'Choose an existing point type, a valid operation, and its required amount and target user.';
  }
  if (recipe.id === 'command-alias') {
    const target = normalizeCommandName(p.TargetCommand);
    const enabled = (context?.commands ?? []).filter((c) => c.enabled).map((c) => normalizeCommandName(c.name));
    if (!enabled.includes(target)) return 'Choose an existing enabled command to alias.';
    if (target === commandName) return 'Choose an enabled target command that differs from the alias command.';
  }
  if (recipe.id === 'command-group-toggle') {
    const selected = parseCommandList(p.CommandNamesJson);
    const all = (context?.commands ?? []).map((c) => c.name.toLowerCase());
    if (selected.length === 0 || selected.some((c) => !all.includes(c.toLowerCase())) || !['enable', 'disable'].includes((p.Operation ?? '').toLowerCase()))
      return 'Choose at least one existing command and select Enable or Disable.';
  }
  if (recipe.id === 'counter-command') {
    const counters = (context?.counterNames ?? []).map((c) => c.toLowerCase());
    if (!counters.includes((p.CounterName ?? '').toLowerCase()) || !intInRange(p.Step, 1, Number.MAX_SAFE_INTEGER))
      return 'Choose an existing counter and enter a positive increment amount.';
  }
  if (recipe.id === 'timed-announcements') {
    const hasMessage = [1, 2, 3, 4, 5].some((i) => (p[`Message${i}`] ?? '').trim() !== '');
    if (!(p.TimerName ?? '').trim() || !intInRange(p.IntervalSeconds, 30, 86400) || !intInRange(p.MinimumMessages, 0, 10000) || !hasMessage)
      return 'Enter a unique timer name, interval from 30 to 86400 seconds, a valid chat activity threshold, and at least one message.';
  }
  if (recipe.id === 'obs-source-visibility') {
    if (!(p.OBSConnectionId ?? '').trim() || !(p.SceneName ?? '').trim() || !(p.SourceName ?? '').trim() || !intInRange(p.DurationSeconds, 1, 3600))
      return 'Choose an OBS connection, scene, source, and a visibility duration from 1 to 3600 seconds.';
  }
  if (recipe.requiresTrigger && !draft.triggers.some((t) => isRequiredTrigger(recipe, t)))
    return `Add a ${recipe.triggerRequirementDescription} for ${recipe.title}.`;

  if (!draft.queueName.trim()) return 'Select or enter a queue name.';
  if (draft.newQueue && draft.newQueue.name.toLowerCase() === draft.queueName.toLowerCase() && !draft.newQueue.enabled)
    return 'The new queue is disabled. Select another queue or create a new enabled queue.';
  if (!draft.newQueue && context?.queues.some((q) => q.name.toLowerCase() === draft.queueName.toLowerCase() && !q.enabled))
    return 'The selected queue is disabled. Choose an enabled queue or enable it in Actions > Queues.';

  const missing = recipe.parameters.find((param) => param.required && !(submitParameters(recipe, draft)[param.key] ?? '').trim());
  return missing ? `${missing.label} is required.` : null;
}

export function buildCreateRequest(recipe: ActionRecipeDto, draft: RecipeDraft) {
  const newQueue = draft.newQueue && draft.newQueue.name.toLowerCase() === draft.queueName.toLowerCase() ? draft.newQueue : null;
  return {
    actionName: draft.actionName.trim(),
    groupName: draft.groupName.trim(),
    queueName: draft.queueName.trim(),
    commandName: recipe.requiresCommand ? normalizeCommandName(draft.commandName) : '',
    parameters: submitParameters(recipe, draft),
    commandMinimumRank: draft.commandMinimumRank,
    commandUserCooldown: draft.commandUserCooldown,
    commandGlobalCooldown: draft.commandGlobalCooldown,
    triggers: draft.triggers,
    newQueue,
  };
}
