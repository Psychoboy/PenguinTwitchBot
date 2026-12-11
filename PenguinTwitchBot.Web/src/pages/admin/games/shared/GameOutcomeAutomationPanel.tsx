import {
  ActionIcon,
  Alert,
  Autocomplete,
  Badge,
  Button,
  Divider,
  Group,
  Modal,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Text,
  Textarea,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, Plus, RefreshCw } from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  createGameAutomation,
  fetchGameAutomations,
  previewAutomationAmount,
  type GameOutcomeItemDto,
} from '../../../../api/gamesAdminApi';

interface GameOutcomeAutomationPanelProps {
  defaultCommandName: string;
  gameTitle: string;
  enabled?: boolean;
}

function previewMessageWithSamples(template: string, outcome?: GameOutcomeItemDto): string {
  if (!template) return '';
  if (!outcome) return template;
  let result = template;
  for (const v of outcome.variables) {
    const escaped = v.name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
    result = result.replace(new RegExp(`%${escaped}%`, 'gi'), v.exampleValue || v.name);
  }
  return result;
}

export function GameOutcomeAutomationPanel({
  defaultCommandName,
  gameTitle,
  enabled = true,
}: GameOutcomeAutomationPanelProps) {
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  const [wizardOpen, setWizardOpen] = useState(false);
  const [selectedEventType, setSelectedEventType] = useState('');
  const [prizeLabel, setPrizeLabel] = useState('');
  const [createNewAction, setCreateNewAction] = useState(true);
  const [newActionName, setNewActionName] = useState('');
  const [addPointsSubAction, setAddPointsSubAction] = useState(true);
  const [addMessageSubAction, setAddMessageSubAction] = useState(true);
  const [pointTypeName, setPointTypeName] = useState('');
  const [operation, setOperation] = useState('Add');
  const [targetUser, setTargetUser] = useState('%UserId%');
  const [amountExpression, setAmountExpression] = useState('%Score%');
  const [messageTemplate, setMessageTemplate] = useState('');
  const [existingActionId, setExistingActionId] = useState<string | null>(null);
  const [wizardError, setWizardError] = useState<string | null>(null);
  const [amountPreview, setAmountPreview] = useState<{ key: string; valid: boolean; message: string } | null>(null);
  const wizardSessionRef = useRef(0);

  const automationsQuery = useQuery({
    queryKey: ['admin-game-automations', defaultCommandName],
    queryFn: ({ signal }) => fetchGameAutomations(defaultCommandName, gameTitle, signal),
    enabled: enabled && Boolean(defaultCommandName),
  });

  const data = automationsQuery.data;
  const selectedOutcome = useMemo(
    () => data?.outcomes.find((o) => o.eventType === selectedEventType),
    [data, selectedEventType],
  );

  const buildAutoActionName = (outcome?: GameOutcomeItemDto, prize?: string) => {
    if (!outcome) return '';
    const base = `${gameTitle} ${outcome.displayName}`;
    return outcome.supportsPrizeFilter && prize?.trim() ? `${base} - ${prize.trim()}` : base;
  };

  const applyOutcomeDefaults = (outcome?: GameOutcomeItemDto, nextPrize = '') => {
    if (!outcome) return;
    setSelectedEventType(outcome.eventType);
    setPrizeLabel(nextPrize);
    setNewActionName(buildAutoActionName(outcome, nextPrize));
    setAddPointsSubAction(outcome.defaultAddPoints);
    setAddMessageSubAction(outcome.defaultAddMessage);
    setAmountExpression(outcome.defaultAmountExpression);
    setMessageTemplate(outcome.suggestedMessage);
    setTargetUser('%UserId%');
    setOperation('Add');
    setPointTypeName((prev) => prev || data?.pointTypes[0] || '');
    setWizardError(null);
  };

  const openWizard = (initialEventType?: string) => {
    if (!data) return;
    wizardSessionRef.current += 1;
    const chosen =
      data.outcomes.find((o) => o.eventType === initialEventType) ??
      data.outcomes.find((o) => o.eventType.toLowerCase().endsWith('.win')) ??
      data.outcomes[0];
    setCreateNewAction(true);
    setExistingActionId(null);
    setAmountPreview(null);
    applyOutcomeDefaults(chosen, '');
    setWizardOpen(true);
  };

  const closeWizard = () => {
    wizardSessionRef.current += 1;
    setWizardOpen(false);
  };

  const currentPreviewKey = `${defaultCommandName}|${selectedEventType}|${operation}|${pointTypeName}|${amountExpression}`;

  // Live server-backed amount preview
  useEffect(() => {
    if (!wizardOpen || !createNewAction || !addPointsSubAction || !selectedEventType) {
      return;
    }
    let cancelled = false;
    const keyAtRequest = currentPreviewKey;
    const handle = window.setTimeout(() => {
      void previewAutomationAmount({
        defaultCommandName,
        eventType: selectedEventType,
        operation,
        pointTypeName,
        amountExpression,
      })
        .then((res) => {
          if (!cancelled) setAmountPreview({ key: keyAtRequest, ...res });
        })
        .catch(() => {
          if (!cancelled) setAmountPreview(null);
        });
    }, 150);

    return () => {
      cancelled = true;
      window.clearTimeout(handle);
    };
  }, [wizardOpen, createNewAction, addPointsSubAction, defaultCommandName, selectedEventType, operation, pointTypeName, amountExpression, currentPreviewKey]);

  const activeAmountPreview =
    amountPreview && amountPreview.key === currentPreviewKey ? amountPreview : null;

  const createMutation = useMutation({
    mutationFn: (vars: {
      payload: Parameters<typeof createGameAutomation>[0];
      sessionId: number;
    }) => createGameAutomation(vars.payload),
    onSuccess: (res, vars) => {
      if (wizardSessionRef.current === vars.sessionId) {
        setWizardOpen(false);
      }
      void queryClient.invalidateQueries({ queryKey: ['admin-game-automations', defaultCommandName] });
      notifications.show({
        color: 'ptbSuccess',
        message: `Automation linked to '${res.actionName}'. Select the action link to add or edit sub-actions.`,
      });
    },
    onError: (err, vars) => {
      if (wizardSessionRef.current === vars.sessionId) {
        setWizardError(err instanceof Error ? err.message : 'Failed to create automation.');
      }
    },
  });

  const isUnknownPrize =
    Boolean(selectedOutcome?.supportsPrizeFilter) &&
    Boolean(prizeLabel.trim()) &&
    (data?.prizeLabels.length ?? 0) > 0 &&
    !data!.prizeLabels.some((l) => l.toLowerCase() === prizeLabel.trim().toLowerCase());

  const canSave =
    Boolean(selectedOutcome) &&
    (createNewAction
      ? Boolean(newActionName.trim()) &&
        (!addPointsSubAction || (Boolean(pointTypeName) && Boolean(activeAmountPreview?.valid))) &&
        (!addMessageSubAction || Boolean(messageTemplate.trim()))
      : Boolean(existingActionId));

  return (
    <Stack gap="sm">
      <Group justify="space-between" align="center">
        <div>
          <Text fw={700} size="sm">Outcome Automations</Text>
          <Text size="xs" c="dimmed">Actions run from the regular trigger system.</Text>
        </div>
        <Tooltip label="Refresh automations">
          <ActionIcon
            variant="subtle"
            onClick={() => void automationsQuery.refetch()}
            loading={automationsQuery.isFetching}
            aria-label="Refresh automations"
          >
            <RefreshCw size={15} />
          </ActionIcon>
        </Tooltip>
      </Group>

      {automationsQuery.isLoading ? (
        <Stack gap="xs">
          <Skeleton height={34} />
          <Skeleton height={34} />
          <Skeleton height={34} />
        </Stack>
      ) : automationsQuery.isError && !automationsQuery.data ? (
        <Alert color="ptbError" icon={<AlertCircle size={16} />}>
          <Group justify="space-between" gap="xs">
            <Text size="xs">
              {automationsQuery.error instanceof Error
                ? automationsQuery.error.message
                : 'Failed to load automations.'}
            </Text>
            <Button size="compact-xs" variant="light" color="ptbError" onClick={() => void automationsQuery.refetch()}>
              Retry
            </Button>
          </Group>
        </Alert>
      ) : !data || data.outcomes.length === 0 ? (
        <Text size="xs" c="dimmed">No outcome triggers are registered for this game.</Text>
      ) : (
        <Stack gap="xs">
          {data.outcomes.map((outcome) => (
            <Group
              key={outcome.eventType}
              justify="space-between"
              align="center"
              wrap="wrap"
              gap="xs"
              py={4}
              style={{ borderBottom: '1px solid var(--mantine-color-default-border)' }}
            >
              <Group gap="sm" wrap="wrap" style={{ flex: 1, minWidth: 200 }}>
                <Text size="sm" fw={500} style={{ minWidth: 180 }}>
                  {outcome.displayName}
                </Text>
                {outcome.linkedActions.length === 0 ? (
                  <Text size="xs" c="dimmed">Not configured</Text>
                ) : (
                  <Group gap={6} wrap="wrap">
                    {outcome.linkedActions.map((act) => {
                      const active = act.enabled && act.triggerEnabled;
                      return (
                        <Badge
                          key={act.id}
                          variant="outline"
                          color={active ? 'ptbSuccess' : 'ptbWarning'}
                          style={{ cursor: 'pointer' }}
                          onClick={() => navigate(`/actions/manage?actionId=${act.id}`)}
                        >
                          {act.name}
                          {!active ? ' (Disabled)' : ''}
                        </Badge>
                      );
                    })}
                  </Group>
                )}
              </Group>

              <Button
                size="compact-xs"
                variant="outline"
                leftSection={<Plus size={13} />}
                onClick={() => openWizard(outcome.eventType)}
              >
                Set Up
              </Button>
            </Group>
          ))}
        </Stack>
      )}

      <Modal
        closeOnClickOutside={!createMutation.isPending}
        closeOnEscape={!createMutation.isPending}
        withCloseButton={!createMutation.isPending}
        opened={wizardOpen}
        onClose={closeWizard}
        title={`Set Up ${gameTitle} Automation`}
        size="lg"
        centered
      >
        {data && (
          <Stack gap="sm">
            <Text size="xs" c="dimmed">
              Choose an outcome and link an action, or create a points reward action.
            </Text>

            {data.hasWinAndBullseyeWarning && (
              <Alert color="ptbWarning" variant="light">
                Choose Win for all successful results, including bullseyes; choose Bullseye for center-only rewards. To add a bullseye bonus, create a separate Bullseye action. Linking the same action to both events runs it twice on a bullseye.
              </Alert>
            )}

            {wizardError && (
              <Alert color="ptbError" icon={<AlertCircle size={15} />}>
                {wizardError}
              </Alert>
            )}

            <Select
              label="Outcome"
              data={data.outcomes.map((o) => ({ value: o.eventType, label: o.displayName }))}
              value={selectedEventType}
              onChange={(val) => {
                const next = data.outcomes.find((o) => o.eventType === val);
                if (next) applyOutcomeDefaults(next, '');
              }}
            />

            {selectedOutcome?.supportsPrizeFilter && (
              <Autocomplete
                label="Prize Filter (Optional)"
                data={data.prizeLabels}
                value={prizeLabel}
                onChange={(val) => {
                  const prevAuto = buildAutoActionName(selectedOutcome, prizeLabel);
                  setPrizeLabel(val);
                  if (newActionName === prevAuto) {
                    setNewActionName(buildAutoActionName(selectedOutcome, val));
                  }
                }}
                description={
                  data.prizeLabels.length === 0
                    ? 'Only run for this exact prize label (case-insensitive). Leave empty for any prize.'
                    : 'Pick a saved prize label or type one. Leave empty for any prize.'
                }
                error={isUnknownPrize ? 'No saved prize has this label.' : undefined}
              />
            )}

            <Switch
              label="Create a new action"
              checked={createNewAction}
              onChange={(e) => setCreateNewAction(e.currentTarget.checked)}
            />

            {createNewAction ? (
              <Stack gap="sm">
                <TextInput
                  label="New Action Name"
                  required
                  value={newActionName}
                  onChange={(e) => setNewActionName(e.currentTarget.value)}
                />
                <Group gap="lg" wrap="wrap">
                  <Switch
                    label="Add a points operation"
                    checked={addPointsSubAction}
                    onChange={(e) => setAddPointsSubAction(e.currentTarget.checked)}
                  />
                  <Switch
                    label="Add an outcome chat message"
                    checked={addMessageSubAction}
                    onChange={(e) => setAddMessageSubAction(e.currentTarget.checked)}
                  />
                </Group>

                {addPointsSubAction && (
                  <Stack gap="xs">
                    <Divider label="Points Reward" labelPosition="left" />
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
                      <Select
                        label="Point Type"
                        data={data.pointTypes}
                        value={pointTypeName}
                        onChange={(v) => v && setPointTypeName(v)}
                      />
                      <Select
                        label="Operation"
                        data={data.operations}
                        value={operation}
                        onChange={(v) => v && setOperation(v)}
                      />
                    </SimpleGrid>
                    {operation !== 'AddActive' && (
                      <TextInput
                        label="Target User"
                        description="Defaults to the viewer who triggered the game outcome."
                        value={targetUser}
                        onChange={(e) => setTargetUser(e.currentTarget.value)}
                      />
                    )}
                    <TextInput
                      label="Amount or Formula"
                      description="Examples: %Score%, 250, or $math(%Score% * 2)$"
                      value={amountExpression}
                      onChange={(e) => setAmountExpression(e.currentTarget.value)}
                    />
                    {activeAmountPreview && (
                      <Text size="xs" c={activeAmountPreview.valid ? 'dimmed' : 'ptbError'}>
                        {activeAmountPreview.message}
                      </Text>
                    )}
                  </Stack>
                )}

                {addMessageSubAction && (
                  <Stack gap="xs">
                    <Divider label="Outcome Message" labelPosition="left" />
                    <Group justify="space-between" align="center">
                      <Text size="xs" fw={600}>Message Template</Text>
                      <Button
                        size="compact-xs"
                        variant="subtle"
                        onClick={() => selectedOutcome && setMessageTemplate(selectedOutcome.suggestedMessage)}
                      >
                        Use suggested default
                      </Button>
                    </Group>
                    <Textarea
                      minRows={3}
                      autosize
                      description="Edit this game's suggested message for the new action; tokens use this event's outcome data."
                      value={messageTemplate}
                      onChange={(e) => setMessageTemplate(e.currentTarget.value)}
                    />
                    {selectedOutcome && selectedOutcome.variables.length > 0 && (
                      <>
                        <Text size="xs" c="dimmed">Available variables:</Text>
                        <Group gap={6} wrap="wrap">
                          {selectedOutcome.variables.map((v) => (
                            <Tooltip key={v.name} label={v.description || v.exampleValue}>
                              <Button
                                size="compact-xs"
                                variant="light"
                                onClick={() =>
                                  setMessageTemplate((prev) =>
                                    prev.trim() ? `${prev.trimEnd()} %${v.name}%` : `%${v.name}%`,
                                  )
                                }
                              >
                                %{v.name}%
                              </Button>
                            </Tooltip>
                          ))}
                        </Group>
                      </>
                    )}
                    <Text size="xs" c="dimmed">
                      Preview: {previewMessageWithSamples(messageTemplate, selectedOutcome)}
                    </Text>
                  </Stack>
                )}
              </Stack>
            ) : (
              <Select
                label="Existing Action"
                searchable
                data={data.allActions.map((a) => ({
                  value: a.id,
                  label: a.enabled ? a.name : `${a.name} (Disabled)`,
                  disabled: !a.enabled,
                }))}
                value={existingActionId}
                onChange={setExistingActionId}
              />
            )}

            <Alert color="ptbInfo" variant="light">
              This creates a regular action trigger. You can add more sub-actions or edit the action in Manage Actions after setup.
            </Alert>

            <Group justify="flex-end" gap="xs">
              <Button disabled={createMutation.isPending} variant="default" onClick={closeWizard}>
                Cancel
              </Button>
              <Button
                disabled={!canSave}
                loading={createMutation.isPending}
                onClick={() =>
                  createMutation.mutate({
                    sessionId: wizardSessionRef.current,
                    payload: {
                      defaultCommandName,
                      gameTitle,
                      eventType: selectedEventType,
                      prizeLabel: selectedOutcome?.supportsPrizeFilter ? prizeLabel.trim() || null : null,
                      createNewAction,
                      newActionName: newActionName.trim(),
                      addPointsSubAction,
                      pointTypeName,
                      operation,
                      targetUser,
                      amountExpression: amountExpression.trim(),
                      addMessageSubAction,
                      messageTemplate: messageTemplate.trim(),
                      existingActionId,
                    },
                  })
                }
              >
                Create Link
              </Button>
            </Group>
          </Stack>
        )}
      </Modal>
    </Stack>
  );
}
