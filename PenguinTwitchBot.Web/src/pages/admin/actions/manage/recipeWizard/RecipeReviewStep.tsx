import { Alert, Button, List, Stack, Text } from '@mantine/core';
import { useMutation, useQuery } from '@tanstack/react-query';
import { notifications } from '@mantine/notifications';
import { Play } from 'lucide-react';
import {
  fetchRecipeChannelPointRewards,
  testRecipeFireworks,
  type ActionRecipeDto,
  type RecipeWizardContextDto,
} from '../../../../../api/actionsAdminApi';
import {
  isCreatingReward,
  isRequiredTrigger,
  isTwitchAlertEnabled,
  parseCommandList,
  recipeCommandName,
  type RecipeDraft,
} from './recipeWizardModel';

interface RecipeReviewStepProps {
  recipe: ActionRecipeDto;
  draft: RecipeDraft;
  context: RecipeWizardContextDto;
  busy: boolean;
}

const HIDDEN_PARAMS: Record<string, (key: string) => boolean> = {
  'obs-source-visibility': (key) => key !== 'CommandName',
  'keyword-reaction': (key) => key !== 'MessageText',
  'command-group-toggle': (key) => key !== 'Operation',
  'points-reward-command': (key) => key === 'Amount',
};

export function RecipeReviewStep({ recipe, draft, context, busy }: RecipeReviewStepProps) {
  const p = draft.params;
  const commandName = recipeCommandName(recipe, draft);
  const isTwitch = recipe.kind === 'TwitchResponse' || recipe.kind === 'ChannelPoint';
  const rewardsQuery = useQuery({
    queryKey: ['admin-recipe-channel-point-rewards'],
    queryFn: ({ signal }) => fetchRecipeChannelPointRewards(signal),
    enabled: recipe.kind === 'ChannelPoint',
  });
  const fireworksMutation = useMutation({
    mutationFn: () =>
      testRecipeFireworks({
        burstCount: Number(p.BurstCount) || 1,
        delayMilliseconds: Number(p.DelayMilliseconds) || 0,
        shell: p.Shell ?? '',
        size: p.Size ?? '',
      }),
    onSuccess: () => notifications.show({ title: 'Fireworks', message: 'Fireworks test show queued.', color: 'ptbSuccess' }),
    onError: (err) => notifications.show({ title: 'Fireworks Test Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const hidden = HIDDEN_PARAMS[recipe.id] ?? (isTwitch ? (key: string) => key !== 'MessageText' : () => false);
  const shownParams = recipe.parameters.filter((param) => !hidden(param.key));
  const creatingReward = isCreatingReward(draft);
  const rewardTitle = creatingReward ? p.NewRewardTitle : p.RewardTitle;
  const rewardCost = creatingReward ? p.RewardCost : rewardsQuery.data?.find((r) => r.title.toLowerCase() === (rewardTitle ?? '').toLowerCase())?.cost;
  const noTrigger = (recipe.kind === 'Standard' || recipe.kind === 'TwitchResponse') && !commandName && draft.triggers.length === 0;

  return (
    <Stack gap="sm">
      <List size="sm" spacing={4}>
        <List.Item>Recipe: {recipe.title}</List.Item>
        <List.Item>Queue: {draft.queueName}{draft.newQueue ? ' (new)' : ''}</List.Item>
        <List.Item>Group: {draft.groupName.trim() || 'Ungrouped'}</List.Item>
        <List.Item>Action: {draft.actionName}</List.Item>
        {commandName && <List.Item>Command: !{commandName}</List.Item>}
        {recipe.supportsCommandSettings && (
          <>
            <List.Item>New command minimum rank: {draft.commandMinimumRank}</List.Item>
            <List.Item>New command cooldowns: user {draft.commandUserCooldown} s, global {draft.commandGlobalCooldown} s</List.Item>
          </>
        )}
        {draft.triggers.map((t, i) => <List.Item key={`${t.name}-${i}`}>Trigger: {t.name}</List.Item>)}
        {shownParams.map((param) => <List.Item key={param.key}>{param.label}: {p[param.key] ?? ''}</List.Item>)}
        {recipe.id === 'points-reward-command' && <List.Item>Amount: {p.Amount}</List.Item>}
        {isTwitch && (
          <>
            <List.Item>Overlay alert: {isTwitchAlertEnabled(draft) ? draft.alert.Text : 'Off'}</List.Item>
            <List.Item>Additional sound: {p.SoundFile || 'None'}</List.Item>
            <List.Item>Fireworks bursts: {p.FireworksCount || '0'}</List.Item>
          </>
        )}
        {recipe.kind === 'ChannelPoint' && (
          <>
            <List.Item>Reward: {rewardTitle}</List.Item>
            <List.Item>Setup: {creatingReward ? 'Create new reward' : 'Existing reward'}</List.Item>
            <List.Item>Cost: {rewardCost ?? '?'} points</List.Item>
            {creatingReward && <List.Item>Skip Queue: {(p.RewardSkipQueue ?? '').toLowerCase() === 'true' ? 'On' : 'Off'}</List.Item>}
          </>
        )}
        {recipe.id === 'keyword-reaction' && <List.Item>Sound: {p.SoundFile || 'None'}</List.Item>}
        {recipe.id === 'command-group-toggle' && (
          <List.Item>Commands: {parseCommandList(p.CommandNamesJson).map((c) => `!${c}`).join(', ')}</List.Item>
        )}
        {recipe.id === 'obs-source-visibility' && (
          <>
            <List.Item>Source: {p.SceneName} / {p.SourceName}</List.Item>
            <List.Item>Visibility duration: {p.DurationSeconds} seconds</List.Item>
          </>
        )}
        {recipe.id === 'alert' && (
          <>
            <List.Item>Alert text: {draft.alert.Text}</List.Item>
            <List.Item>Media: {draft.alert.File || 'Text only'}</List.Item>
            <List.Item>Audio: {draft.alert.AudioFile || 'None selected'}</List.Item>
            <List.Item>Duration: {draft.alert.Duration} seconds</List.Item>
            <List.Item>Channel: {draft.alert.AlertChannel || 'Default'}</List.Item>
          </>
        )}
      </List>

      <Alert color="ptbInfo" variant="light">
        Nothing is created until you confirm. Created actions will be tagged with their recipe and remain editable in Manage Actions.
      </Alert>
      {noTrigger && (
        <Alert color="ptbWarning" variant="light">
          This action has no trigger yet. You can create it now and link it to an event later in Manage Actions.
        </Alert>
      )}
      {recipe.kind !== 'ChannelPoint' && recipe.requiresTrigger && !draft.triggers.some((t) => isRequiredTrigger(recipe, t)) && (
        <Alert color="ptbWarning" variant="light">
          This recipe needs a {recipe.triggerRequirementDescription} before it can be created.
        </Alert>
      )}
      {recipe.id === 'fireworks-show' && (
        <div>
          <Button
            variant="light"
            color="ptbWarning"
            leftSection={<Play size={14} />}
            disabled={!context.fireworksWidgetPresent || busy}
            loading={fireworksMutation.isPending}
            onClick={() => fireworksMutation.mutate()}
          >
            Test fire
          </Button>
          {!context.fireworksWidgetPresent && <Text size="xs" c="dimmed" mt={4}>Add an enabled Fireworks widget to test.</Text>}
        </div>
      )}
    </Stack>
  );
}
