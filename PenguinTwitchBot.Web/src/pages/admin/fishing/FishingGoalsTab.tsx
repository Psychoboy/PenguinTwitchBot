import { ActionIcon, Alert, Badge, Button, Group, NumberInput, Paper, Progress, Select, SimpleGrid, Skeleton, Stack, Switch, Table, Text, TextInput } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Pencil, Plus, RotateCcw, Save, Trash2 } from 'lucide-react';
import { useState } from 'react';
import {
  addStarterFishingGoals,
  deleteFishingGoal,
  fetchFishingGoalsAdmin,
  resetFishingChannelGoal,
  saveFishingChannelGoal,
  saveFishingGoal,
  saveNewStreamGap,
  type FishingChannelGoalSettings,
  type FishingGoalDto,
  type FishingGoalPeriod,
  type FishingGoalsAdminDto,
  type FishingGoalType,
} from '../../../api/fishingProgressApi';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { EditorModal } from '../../../components/EditorModal';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';

const QUERY_KEY = ['admin-fishing-goals'];
const NEW_ID = '00000000-0000-0000-0000-000000000000';
const RARITIES = ['Common', 'Uncommon', 'Rare', 'Epic', 'Legendary', 'Mythical'];
const TYPES: Array<{ value: FishingGoalType; label: string; target: string }> = [
  { value: 'Catches', label: 'Catch fish', target: 'Number of fish' },
  { value: 'Species', label: 'Catch different fish types', target: 'Number of fish types' },
  { value: 'Gold', label: 'Earn gold from catches', target: 'Gold' },
  { value: 'SingleWeight', label: 'Land one heavy fish', target: 'Weight (kg)' },
  { value: 'Streak', label: 'Fish in streams in a row', target: 'Streams in a row' },
];
const PERIODS: Array<{ value: FishingGoalPeriod; label: string }> = [
  { value: 'Stream', label: 'Each stream' },
  { value: 'Week', label: 'Each week' },
  { value: 'Season', label: 'Once a season' },
];

const errorMessage = (err: unknown, fallback: string) => (err instanceof Error ? err.message : fallback);

export function FishingGoalsTab() {
  const query = useQuery({ queryKey: QUERY_KEY, queryFn: ({ signal }) => fetchFishingGoalsAdmin(signal) });

  if (query.isLoading) return <Skeleton height={320} />;
  if (!query.data) {
    return <QueryErrorAlert title="Could not load fishing goals" error={query.error} onRetry={() => void query.refetch()} />;
  }
  return (
    <Stack gap="md">
      <PlayerGoals data={query.data} />
      <ChannelGoal data={query.data} />
      <StreamGap hours={query.data.newStreamGapHours} />
    </Stack>
  );
}

function useGoalMutation<T>(mutationFn: (value: T) => Promise<unknown>, success: string, onDone?: () => void) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn,
    onSuccess: async () => {
      notifications.show({ color: 'ptbSuccess', message: success });
      await queryClient.invalidateQueries({ queryKey: QUERY_KEY });
      onDone?.();
    },
    onError: (err) => notifications.show({ color: 'ptbError', message: errorMessage(err, 'Could not save.') }),
  });
}

function describeFilters(goal: FishingGoalDto) {
  return [
    goal.minRarity && `${goal.minRarity} or better`,
    goal.category && `${goal.category} only`,
    goal.minStars && `${goal.minStars}+ stars`,
  ].filter(Boolean).join(', ');
}

function describeRewards(goal: FishingGoalDto, pointTypes: FishingGoalsAdminDto['pointTypes']) {
  const rewards = goal.pointRewards.map((x) => `${x.amount.toLocaleString()} ${pointTypes.find((p) => p.id === x.pointTypeId)?.name ?? ''}`);
  return (goal.goldReward > 0 ? [`${goal.goldReward.toLocaleString()}g`, ...rewards] : rewards).join(', ') || 'Nothing';
}

function PlayerGoals({ data }: { data: FishingGoalsAdminDto }) {
  const [editing, setEditing] = useState<FishingGoalDto | null>(null);
  const [deleting, setDeleting] = useState<FishingGoalDto | null>(null);
  const saveMutation = useGoalMutation(saveFishingGoal, 'Goal saved.', () => setEditing(null));
  const toggleMutation = useGoalMutation(saveFishingGoal, 'Goal saved.');
  const deleteMutation = useGoalMutation(deleteFishingGoal, 'Goal deleted.', () => setDeleting(null));
  const starterMutation = useGoalMutation<void>(addStarterFishingGoals, 'Starter goals added.');

  const addGoal = () =>
    setEditing({
      id: NEW_ID,
      name: '',
      type: 'Catches',
      period: 'Stream',
      target: 5,
      minRarity: null,
      category: null,
      minStars: null,
      goldReward: 0,
      pointRewards: [],
      enabled: true,
      sortOrder: Math.max(0, ...data.goals.map((x) => x.sortOrder + 1)),
    });

  return (
    <Paper withBorder p="md" radius="sm" className="ptb-surface">
      <Stack gap="sm">
        <Group justify="space-between">
          <div>
            <Text fw={600}>Player goals</Text>
            <Text size="xs" c="dimmed">Each player works on these by fishing. Goals can pay gold, points or both. Gold from goals is not counted in Balance Analysis.</Text>
          </div>
          <Group gap="xs">
            {data.goals.length === 0 && (
              <Button size="xs" variant="outline" loading={starterMutation.isPending} onClick={() => starterMutation.mutate()}>
                Add Starter Goals
              </Button>
            )}
            <Button size="xs" leftSection={<Plus size={14} />} onClick={addGoal}>Add Goal</Button>
          </Group>
        </Group>
        {data.goals.length === 0 ? (
          <Text size="sm" c="dimmed">No goals yet, so players see none.</Text>
        ) : (
          <Table.ScrollContainer minWidth={640}>
            <Table verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>On</Table.Th>
                  <Table.Th>Goal</Table.Th>
                  <Table.Th>What to do</Table.Th>
                  <Table.Th>Renews</Table.Th>
                  <Table.Th ta="right">Pays</Table.Th>
                  <Table.Th />
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {data.goals.map((goal) => (
                  <Table.Tr key={goal.id}>
                    <Table.Td>
                      <Switch
                        size="xs"
                        aria-label={`Turn on ${goal.name}`}
                        checked={goal.enabled}
                        disabled={toggleMutation.isPending}
                        onChange={(e) => toggleMutation.mutate({ ...goal, enabled: e.currentTarget.checked })}
                      />
                    </Table.Td>
                    <Table.Td fw={600}>{goal.name}</Table.Td>
                    <Table.Td>
                      {TYPES.find((x) => x.value === goal.type)?.label}: {goal.target.toLocaleString()}
                      {describeFilters(goal) && <Text size="xs" c="dimmed">{describeFilters(goal)}</Text>}
                    </Table.Td>
                    <Table.Td>{PERIODS.find((x) => x.value === goal.period)?.label}</Table.Td>
                    <Table.Td ta="right">{describeRewards(goal, data.pointTypes)}</Table.Td>
                    <Table.Td>
                      <Group gap={4} justify="flex-end" wrap="nowrap">
                        <ActionIcon variant="subtle" aria-label={`Edit ${goal.name}`} onClick={() => setEditing(goal)}><Pencil size={15} /></ActionIcon>
                        <ActionIcon variant="subtle" color="ptbError" aria-label={`Delete ${goal.name}`} onClick={() => setDeleting(goal)}><Trash2 size={15} /></ActionIcon>
                      </Group>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        )}
      </Stack>

      {editing && (
        <GoalEditor
          key={editing.id}
          initial={editing}
          categories={data.categories}
          pointTypes={data.pointTypes}
          pending={saveMutation.isPending}
          onSave={(goal) => saveMutation.mutate(goal)}
          onClose={() => setEditing(null)}
        />
      )}
      <ConfirmDialog
        opened={deleting !== null}
        title="Delete goal"
        message={`Delete ${deleting?.name}? Gold and points already earned stay with the players.`}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => deleting && deleteMutation.mutate(deleting.id)}
        onClose={() => setDeleting(null)}
      />
    </Paper>
  );
}

function GoalEditor({
  initial,
  categories,
  pointTypes,
  pending,
  onSave,
  onClose,
}: {
  initial: FishingGoalDto;
  categories: string[];
  pointTypes: FishingGoalsAdminDto['pointTypes'];
  pending: boolean;
  onSave: (goal: FishingGoalDto) => void;
  onClose: () => void;
}) {
  const [goal, setGoal] = useState(initial);
  const type = TYPES.find((x) => x.value === goal.type)!;
  const isStreak = goal.type === 'Streak';
  const problem = !goal.name.trim() ? 'Name the goal.' : goal.target <= 0
      ? 'The target must be above 0.'
      : goal.pointRewards.some((x) => x.amount < 1)
        ? 'Points must be above 0.'
        : null;
  const unusedPointType = pointTypes.find((p) => goal.pointRewards.every((x) => x.pointTypeId !== p.id));
  const patch = (next: Partial<FishingGoalDto>) => setGoal((prev) => ({ ...prev, ...next }));
  const patchReward = (index: number, next: Partial<FishingGoalDto['pointRewards'][number]>) =>
    patch({ pointRewards: goal.pointRewards.map((x, i) => (i === index ? { ...x, ...next } : x)) });

  return (
    <EditorModal
      opened
      title={initial.id === NEW_ID ? 'Add Goal' : 'Edit Goal'}
      pending={pending}
      submitLabel="Save Goal"
      validationError={problem}
      onClose={onClose}
      onSubmit={() => onSave(goal)}
    >
      <TextInput label="Name" maxLength={100} value={goal.name} onChange={(e) => patch({ name: e.currentTarget.value })} />
      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
        <Select
          label="What to do"
          allowDeselect={false}
          data={TYPES.map(({ value, label }) => ({ value, label }))}
          value={goal.type}
          onChange={(v) => {
            if (!v) return;
            const next = v as FishingGoalType;
            patch(next === 'Streak' ? { type: next, period: 'Season', minRarity: null, category: null, minStars: null } : { type: next });
          }}
        />
        <NumberInput
          label={type.target}
          min={goal.type === 'SingleWeight' ? 0.01 : 1}
          allowDecimal={goal.type === 'SingleWeight'}
          value={goal.target}
          onChange={(v) => patch({ target: Number(v) || 0 })}
        />
        <Select
          label="Renews"
          allowDeselect={false}
          disabled={isStreak}
          data={PERIODS}
          value={goal.period}
          onChange={(v) => v && patch({ period: v as FishingGoalPeriod })}
        />
        <NumberInput label="Gold reward" min={0} max={1_000_000} allowDecimal={false} value={goal.goldReward} onChange={(v) => patch({ goldReward: Number(v) || 0 })} />
      </SimpleGrid>
      {goal.pointRewards.map((reward, index) => (
        <Group key={reward.pointTypeId} gap="sm" align="flex-end" wrap="nowrap">
          <Select
            label="Point type"
            style={{ flex: 1 }}
            allowDeselect={false}
            data={pointTypes
              .filter((p) => p.id === reward.pointTypeId || goal.pointRewards.every((x) => x.pointTypeId !== p.id))
              .map((p) => ({ value: p.id, label: p.name }))}
            value={reward.pointTypeId}
            onChange={(v) => v && patchReward(index, { pointTypeId: v })}
          />
          <NumberInput
            label="Points reward"
            style={{ flex: 1 }}
            min={1}
            max={1_000_000_000}
            allowDecimal={false}
            value={reward.amount}
            onChange={(v) => patchReward(index, { amount: Number(v) || 0 })}
          />
          <ActionIcon
            size={36}
            variant="subtle"
            color="ptbError"
            aria-label="Remove points reward"
            onClick={() => patch({ pointRewards: goal.pointRewards.filter((_, i) => i !== index) })}
          >
            <Trash2 size={15} />
          </ActionIcon>
        </Group>
      ))}
      {unusedPointType && (
        <Group>
          <Button
            size="xs"
            variant="light"
            leftSection={<Plus size={14} />}
            onClick={() => patch({ pointRewards: [...goal.pointRewards, { pointTypeId: unusedPointType.id, amount: 100 }] })}
          >
            Add Points Reward
          </Button>
        </Group>
      )}
      {!isStreak && (
        <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
          <Select label="Lowest rarity" placeholder="Any" clearable data={RARITIES} value={goal.minRarity} onChange={(v) => patch({ minRarity: v })} />
          <Select label="Category" placeholder="Any" clearable searchable data={categories} value={goal.category} onChange={(v) => patch({ category: v })} />
          <NumberInput
            label="Fewest stars"
            placeholder="Any"
            min={1}
            max={5}
            allowDecimal={false}
            value={goal.minStars ?? ''}
            onChange={(v) => patch({ minStars: typeof v === 'number' ? v : null })}
          />
        </SimpleGrid>
      )}
    </EditorModal>
  );
}

function ChannelGoal({ data }: { data: FishingGoalsAdminDto }) {
  const [draft, setDraft] = useState<FishingChannelGoalSettings | null>(null);
  const [confirmReset, setConfirmReset] = useState(false);
  const saveMutation = useGoalMutation(saveFishingChannelGoal, 'Channel goal saved.', () => setDraft(null));
  const resetMutation = useGoalMutation<void>(resetFishingChannelGoal, 'Channel goal started over.', () => setConfirmReset(false));
  const settings = draft ?? data.channelGoal;
  const status = data.channelGoalStatus;
  const patch = (next: Partial<FishingChannelGoalSettings>) => setDraft({ ...settings, ...next });

  return (
    <Paper withBorder p="md" radius="sm" className="ptb-surface">
      <Stack gap="sm">
        <Group justify="space-between">
          <div>
            <Text fw={600}>Channel goal</Text>
            <Text size="xs" c="dimmed">Every catch fills one bar for the whole channel. Show it with the Fishing Goal overlay widget.</Text>
          </div>
          <Switch label="On" checked={settings.enabled} onChange={(e) => patch({ enabled: e.currentTarget.checked })} />
        </Group>

        {status.enabled && (
          <div>
            <Group justify="space-between" mb={4}>
              <Group gap="xs">
                <Text size="sm">{status.current.toLocaleString()} / {status.target.toLocaleString()} fish</Text>
                {status.timesReached > 0 && <Badge size="sm" color="ptbSuccess" variant="light">Reached {status.timesReached}x</Badge>}
                {status.frenzyWaiting && <Badge size="sm" color="ptbWarning" variant="light">Frenzy starts after the current one</Badge>}
              </Group>
              <Button size="compact-xs" variant="subtle" leftSection={<RotateCcw size={12} />} onClick={() => setConfirmReset(true)}>
                Start Over
              </Button>
            </Group>
            <Progress value={(status.current / Math.max(1, status.target)) * 100} aria-label="Channel goal progress" />
          </div>
        )}

        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
          <TextInput label="Name" maxLength={60} value={settings.name} onChange={(e) => patch({ name: e.currentTarget.value })} />
          <NumberInput label="Fish to catch" min={1} max={1_000_000} allowDecimal={false} value={settings.target} onChange={(v) => patch({ target: Number(v) || 1 })} />
          <Select
            label="When it is reached"
            allowDeselect={false}
            data={[
              { value: 'stop', label: 'Stop there' },
              { value: 'repeat', label: 'Start again' },
              { value: 'raise', label: 'Start again with a higher target' },
            ]}
            value={settings.whenReached}
            onChange={(v) => v && patch({ whenReached: v })}
          />
          {settings.whenReached === 'raise' && (
            <NumberInput label="Raise by (%)" min={1} max={500} allowDecimal={false} value={settings.raisePercent} onChange={(v) => patch({ raisePercent: Number(v) || 1 })} />
          )}
        </SimpleGrid>
        <Group gap="lg">
          <Switch label="Start over each stream" checked={settings.resetEachStream} onChange={(e) => patch({ resetEachStream: e.currentTarget.checked })} />
          <Switch label="Announce in chat" checked={settings.announceInChat} onChange={(e) => patch({ announceInChat: e.currentTarget.checked })} />
          <Switch label="Start a frenzy when reached" checked={settings.startFrenzy} onChange={(e) => patch({ startFrenzy: e.currentTarget.checked })} />
        </Group>
        {settings.startFrenzy && (
          <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
            <NumberInput label="Frenzy minutes" min={1} max={240} allowDecimal={false} value={settings.frenzyMinutes} onChange={(v) => patch({ frenzyMinutes: Number(v) || 1 })} />
            <NumberInput label="Frenzy multiplier" min={1} max={10} step={0.5} value={settings.frenzyMultiplier} onChange={(v) => patch({ frenzyMultiplier: Number(v) || 1 })} />
          </SimpleGrid>
        )}
        <Group>
          <Button size="xs" leftSection={<Save size={14} />} disabled={!draft} loading={saveMutation.isPending} onClick={() => saveMutation.mutate(settings)}>
            Save Channel Goal
          </Button>
        </Group>
      </Stack>
      <ConfirmDialog
        opened={confirmReset}
        title="Start the channel goal over"
        message="Set the progress back to 0?"
        confirmLabel="Start Over"
        pending={resetMutation.isPending}
        onConfirm={() => resetMutation.mutate()}
        onClose={() => setConfirmReset(false)}
      />
    </Paper>
  );
}

function StreamGap({ hours }: { hours: number }) {
  const [draft, setDraft] = useState<number | null>(null);
  const saveMutation = useGoalMutation(saveNewStreamGap, 'Saved.', () => setDraft(null));

  return (
    <Paper withBorder p="md" radius="sm" className="ptb-surface">
      <Stack gap="sm">
        <Text fw={600}>Stream restarts</Text>
        <Group align="flex-end" gap="sm">
          <NumberInput label="Hours offline before a new stream counts" w={300} min={0} max={24} step={0.5} value={draft ?? hours} onChange={(v) => setDraft(Number(v) || 0)} />
          <Button leftSection={<Save size={14} />} disabled={draft === null || draft === hours} loading={saveMutation.isPending} onClick={() => draft !== null && saveMutation.mutate(draft)}>
            Save
          </Button>
        </Group>
        <Alert color="ptbInfo" py="xs">
          If you go live again sooner than this, it is the same stream: goals, streaks and the channel goal carry on.
        </Alert>
      </Stack>
    </Paper>
  );
}
