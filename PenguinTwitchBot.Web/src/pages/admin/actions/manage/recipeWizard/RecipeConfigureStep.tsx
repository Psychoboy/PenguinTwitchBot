import {
  ActionIcon,
  Alert,
  Autocomplete,
  Badge,
  Button,
  Divider,
  Group,
  Modal,
  NumberInput,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Text,
  TextInput,
} from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { Plus, X } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  fetchAvailableVariables,
  type ActionRecipeDto,
  type ActionsWorkspaceBootstrapDto,
  type RecipeWizardContextDto,
  type SaveTriggerPayload,
} from '../../../../../api/actionsAdminApi';
import { RANK_OPTIONS } from '../../../../../api/commandsAdminApi';
import { TriggerEditorModal } from '../TriggerEditorModal';
import { RecipeSpecificFields } from './RecipeSpecificFields';
import {
  DEFAULT_QUEUE,
  isRequiredTrigger,
  recipeCommandName,
  usesAlertEditor,
  type RecipeDraft,
  type RecipeNewQueue,
} from './recipeWizardModel';

interface RecipeConfigureStepProps {
  recipe: ActionRecipeDto;
  draft: RecipeDraft;
  context: RecipeWizardContextDto;
  bootstrap: ActionsWorkspaceBootstrapDto;
  onChange: (patch: Partial<RecipeDraft>) => void;
}

export function RecipeConfigureStep({ recipe, draft, context, bootstrap, onChange }: RecipeConfigureStepProps) {
  const [triggerModalOpen, setTriggerModalOpen] = useState(false);
  const groups = useMemo(
    () => Array.from(new Set([...context.groups, ...(recipe.suggestedGroupName ? [recipe.suggestedGroupName] : [])])).sort((a, b) => a.localeCompare(b)),
    [context.groups, recipe.suggestedGroupName],
  );

  return (
    <Stack gap="sm">
      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
        <TextInput label="Action name" required value={draft.actionName} onChange={(e) => onChange({ actionName: e.currentTarget.value })} />
        <Autocomplete
          label="Group (optional)"
          description="Suggested group is preselected; choose an existing group or enter a new one."
          data={groups}
          value={draft.groupName}
          onChange={(v) => onChange({ groupName: v })}
        />
        {recipe.requiresCommand && (
          <TextInput
            label="Command"
            required
            leftSection="!"
            description="Enter the name without !; an existing custom command will be reused."
            value={draft.commandName}
            onChange={(e) => onChange({ commandName: e.currentTarget.value })}
          />
        )}
      </SimpleGrid>

      {recipe.supportsCommandSettings && (
        <>
          <Divider label="New command settings" labelPosition="left" />
          <Text size="xs" c="dimmed">
            These settings apply only when the wizard creates a new command. Reused commands keep their current settings.
          </Text>
          <Group grow>
            <NumberInput
              label="User cooldown (seconds)"
              min={0}
              max={86400}
              allowDecimal={false}
              value={draft.commandUserCooldown}
              onChange={(v) => onChange({ commandUserCooldown: typeof v === 'number' ? v : 0 })}
            />
            <NumberInput
              label="Global cooldown (seconds)"
              min={0}
              max={86400}
              allowDecimal={false}
              value={draft.commandGlobalCooldown}
              onChange={(v) => onChange({ commandGlobalCooldown: typeof v === 'number' ? v : 0 })}
            />
            <Select
              label="Minimum rank"
              data={[...RANK_OPTIONS]}
              value={draft.commandMinimumRank}
              onChange={(v) => v && onChange({ commandMinimumRank: v })}
            />
          </Group>
        </>
      )}

      <Divider label="Recipe settings" labelPosition="left" />
      <RecipeSpecificFields recipe={recipe} draft={draft} context={context} onChange={onChange} />

      {recipe.supportsVariables && (recipe.variableParameterKeys?.length ?? 0) > 0 && (
        <VariableInserter recipe={recipe} draft={draft} onChange={onChange} />
      )}

      {recipe.allowsAdditionalTriggers && (
        <>
          <Divider label={recipe.requiresTrigger ? 'Required trigger' : 'Additional triggers'} labelPosition="left" />
          {recipe.requiresTrigger && !draft.triggers.some((t) => isRequiredTrigger(recipe, t)) && (
            <Alert color="ptbWarning" variant="light">
              Add a {recipe.triggerRequirementDescription} to continue. Filters are available in the trigger setup.
            </Alert>
          )}
          {draft.triggers.length > 0 && (
            <Group gap="xs">
              {draft.triggers.map((trigger, index) => (
                <Badge
                  key={`${trigger.name}-${index}`}
                  color="ptbInfo"
                  variant="light"
                  rightSection={
                    <ActionIcon
                      size="xs"
                      variant="transparent"
                      aria-label={`Remove trigger ${trigger.name}`}
                      onClick={() => onChange({ triggers: draft.triggers.filter((_, i) => i !== index) })}
                    >
                      <X size={12} />
                    </ActionIcon>
                  }
                >
                  {trigger.name}
                </Badge>
              ))}
            </Group>
          )}
          <Group>
            <Button size="xs" variant="light" leftSection={<Plus size={14} />} onClick={() => setTriggerModalOpen(true)}>
              {recipe.requiresTrigger ? recipe.triggerButtonLabel : 'Add trigger'}
            </Button>
          </Group>
          {triggerModalOpen && (
            <TriggerEditorModal
              opened
              bootstrap={bootstrap}
              saving={false}
              allowedTriggerTypes={recipe.allowedTriggerTypes}
              allowedTwitchEventNames={recipe.allowedTwitchEventNames}
              onClose={() => setTriggerModalOpen(false)}
              onSave={(payload) => {
                onChange({ triggers: [...draft.triggers, { ...payload, enabled: true }] });
                setTriggerModalOpen(false);
              }}
            />
          )}
        </>
      )}

      <QueueFields recipe={recipe} draft={draft} context={context} onChange={onChange} />
    </Stack>
  );
}

function VariableInserter({ recipe, draft, onChange }: Pick<RecipeConfigureStepProps, 'recipe' | 'draft' | 'onChange'>) {
  const keys = recipe.variableParameterKeys ?? [];
  const [target, setTarget] = useState(keys[0] ?? '');
  const [variable, setVariable] = useState<string | null>(null);
  const commandName = recipeCommandName(recipe, draft);
  const triggers = useMemo<SaveTriggerPayload[]>(
    () => [
      ...(commandName
        ? [{ name: `!${commandName}`, type: 'Command', configuration: JSON.stringify({ CommandName: commandName }), enabled: true }]
        : []),
      ...draft.triggers,
    ],
    [commandName, draft.triggers],
  );
  const variablesQuery = useQuery({
    queryKey: ['admin-recipe-variables', triggers],
    queryFn: ({ signal }) => fetchAvailableVariables(null, false, triggers, null, signal),
  });
  const variables = variablesQuery.data ?? [];
  if (variables.length === 0) return null;

  const labelFor = (key: string) =>
    recipe.parameters.find((p) => p.key.toLowerCase() === key.toLowerCase())?.label ?? (key === 'AlertText' ? 'Alert text' : key);
  const tokenFor = (name: string) => (name === '$math' ? '$math()$' : name.startsWith('$') ? name : `%${name}%`);

  const insert = () => {
    if (!variable || !target) return;
    const token = tokenFor(variable);
    if (target === 'AlertText' && usesAlertEditor(recipe)) {
      onChange({ alert: { ...draft.alert, Text: draft.alert.Text + token } });
      return;
    }
    const param = recipe.parameters.find((p) => p.key.toLowerCase() === target.toLowerCase());
    if (!param) return;
    const current = draft.params[param.key] ?? '';
    const next = param.replaceDefaultWhenInsertingVariable && current === param.defaultValue ? token : current + token;
    onChange({ params: { ...draft.params, [param.key]: next } });
  };

  return (
    <>
      <Divider label={`Insert Variables (${variables.length})`} labelPosition="left" />
      <Group align="flex-end" grow>
        <Select label="Insert into" data={keys.map((k) => ({ value: k, label: labelFor(k) }))} value={target} onChange={(v) => v && setTarget(v)} />
        <Select
          label="Variable"
          searchable
          data={variables.map((v) => ({ value: v.name, label: `${tokenFor(v.name)} - ${v.description}` }))}
          value={variable}
          onChange={setVariable}
        />
        <Button variant="light" disabled={!variable} onClick={insert} style={{ flexGrow: 0 }}>
          Insert
        </Button>
      </Group>
    </>
  );
}

function QueueFields({ recipe, draft, context, onChange }: Omit<RecipeConfigureStepProps, 'bootstrap'>) {
  const [queueModal, setQueueModal] = useState<RecipeNewQueue | null>(null);
  const [queueError, setQueueError] = useState<string | null>(null);
  const pending = draft.newQueue;
  const selected = draft.queueName;
  const savedQueue = context.queues.find((q) => q.name.toLowerCase() === selected.toLowerCase());
  const recommended = recipe.recommendedQueueName;
  const recommendedExists = recommended ? context.queues.some((q) => q.name.toLowerCase() === recommended.toLowerCase()) : true;
  const recommendedDisabled =
    recommended && selected === DEFAULT_QUEUE && context.queues.some((q) => !q.enabled && q.name.toLowerCase() === recommended.toLowerCase());

  const data = [
    { value: DEFAULT_QUEUE, label: DEFAULT_QUEUE },
    ...(pending ? [{ value: pending.name, label: `${pending.name} (new)` }] : []),
    ...context.queues.map((q) => ({ value: q.name, label: q.enabled ? q.name : `${q.name} (disabled)` })),
  ];

  const openQueueModal = (name: string) => {
    setQueueError(null);
    setQueueModal({ name, isBlocking: true, enabled: true, maxConcurrentActions: 1 });
  };

  const confirmQueue = () => {
    if (!queueModal) return;
    const name = queueModal.name.trim();
    if (!name) return setQueueError('Queue name is required.');
    if (name.toLowerCase() === DEFAULT_QUEUE.toLowerCase()) return setQueueError('Default is reserved. Choose another queue name.');
    if (context.queues.some((q) => q.name.toLowerCase() === name.toLowerCase()))
      return setQueueError(`Queue '${name}' already exists. Select it from the queue list.`);
    onChange({ newQueue: { ...queueModal, name }, queueName: name });
    setQueueModal(null);
  };

  return (
    <>
      <Divider label="Queue" labelPosition="left" />
      <Select
        label="Queue"
        data={data}
        value={selected}
        onChange={(v) => {
          const next = v ?? DEFAULT_QUEUE;
          onChange({ queueName: next, newQueue: pending && pending.name === next ? pending : null });
        }}
      />
      <Text size="xs" c="dimmed">
        Default is shared across actions. Keep alerts and messages on Default; create a dedicated blocking queue only when execution must be serialized.
      </Text>
      <Group gap="xs">
        <Button size="xs" variant="light" leftSection={<Plus size={14} />} onClick={() => openQueueModal('')}>
          Create queue
        </Button>
        {recommended && !recommendedExists && !pending && (
          <Button size="xs" variant="subtle" leftSection={<Plus size={14} />} onClick={() => openQueueModal(recommended)}>
            Create recommended &apos;{recommended}&apos;
          </Button>
        )}
      </Group>
      {pending && <Alert color="ptbInfo" variant="light">Queue &apos;{pending.name}&apos; will be created when you confirm this action.</Alert>}
      {!pending && savedQueue && !savedQueue.enabled && (
        <Alert color="ptbWarning" variant="light">This queue is disabled. Choose an enabled queue or enable it in Actions &gt; Queues.</Alert>
      )}
      {recommendedDisabled && (
        <Alert color="ptbWarning" variant="light">
          The recommended queue &apos;{recommended}&apos; is disabled. Default is selected; enable the recommended queue in Actions &gt; Queues if desired.
        </Alert>
      )}

      <Modal opened={Boolean(queueModal)} onClose={() => setQueueModal(null)} title="Create Action Queue" centered size="sm">
        {queueModal && (
          <Stack gap="sm">
            <TextInput label="Queue name" required value={queueModal.name} onChange={(e) => setQueueModal({ ...queueModal, name: e.currentTarget.value })} />
            <Switch label="Blocking (run one action at a time)" checked={queueModal.isBlocking} onChange={(e) => setQueueModal({ ...queueModal, isBlocking: e.currentTarget.checked })} />
            <NumberInput
              label="Max concurrent actions"
              min={1}
              allowDecimal={false}
              value={queueModal.maxConcurrentActions}
              onChange={(v) => setQueueModal({ ...queueModal, maxConcurrentActions: typeof v === 'number' ? Math.max(1, v) : 1 })}
            />
            {queueError && <Alert color="ptbError" variant="light">{queueError}</Alert>}
            <Text size="xs" c="dimmed">The queue is created when you confirm the recipe.</Text>
            <Group justify="flex-end">
              <Button variant="default" onClick={() => setQueueModal(null)}>Cancel</Button>
              <Button onClick={confirmQueue}>Use this queue</Button>
            </Group>
          </Stack>
        )}
      </Modal>
    </>
  );
}
