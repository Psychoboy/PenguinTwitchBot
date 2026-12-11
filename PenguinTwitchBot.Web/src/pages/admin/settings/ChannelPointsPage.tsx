import {
  ActionIcon,
  Alert,
  Badge,
  Box,
  Button,
  Card,
  Checkbox,
  ColorInput,
  Container,
  Divider,
  Group,
  Modal,
  NumberInput,
  SegmentedControl,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Text,
  Textarea,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { useLocalStorage } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Coins, Eye, LayoutGrid, List, Pencil, Plus, RefreshCw, Search, Trash2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  CHANNEL_POINT_COOLDOWN_MAX,
  CHANNEL_POINT_PROMPT_MAX,
  CHANNEL_POINT_TITLE_MAX,
  createChannelPointReward,
  deleteChannelPointReward,
  fetchChannelPointRewards,
  updateChannelPointReward,
  type ChannelPointRewardDto,
  type SaveChannelPointRewardRequest,
} from '../../../api/settingsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { EditorModal } from '../../../components/EditorModal';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { formatDuration } from '../../../utils/format';
import { HelpButton } from '../../../components/help/HelpButton';

const QUERY_KEY = ['admin-channel-points'];
const DEFAULT_COLOR = '#9146FF';

type ViewMode = 'grid' | 'list';
type OwnerFilter = 'all' | 'owned' | 'external';

interface EditorState {
  id: string | null;
  draft: SaveChannelPointRewardRequest;
}

const EMPTY_REWARD: SaveChannelPointRewardRequest = {
  title: '',
  cost: 1,
  prompt: '',
  isEnabled: true,
  isPaused: false,
  isUserInputRequired: false,
  backgroundColor: '',
  shouldRedemptionsSkipQueue: false,
  isMaxPerStreamEnabled: false,
  maxPerStream: null,
  isMaxPerUserPerStreamEnabled: false,
  maxPerUserPerStream: null,
  isGlobalCooldownEnabled: false,
  globalCooldownSeconds: null,
};

function toDraft(r: ChannelPointRewardDto): SaveChannelPointRewardRequest {
  return {
    title: r.title,
    cost: r.cost,
    prompt: r.prompt ?? '',
    isEnabled: r.isEnabled,
    isPaused: r.isPaused,
    isUserInputRequired: r.isUserInputRequired,
    backgroundColor: r.backgroundColor ?? '',
    shouldRedemptionsSkipQueue: r.shouldRedemptionsSkipQueue,
    isMaxPerStreamEnabled: r.isMaxPerStreamEnabled,
    maxPerStream: r.maxPerStream,
    isMaxPerUserPerStreamEnabled: r.isMaxPerUserPerStreamEnabled,
    maxPerUserPerStream: r.maxPerUserPerStream,
    isGlobalCooldownEnabled: r.isGlobalCooldownEnabled,
    globalCooldownSeconds: r.globalCooldownSeconds,
  };
}

function rewardError(d: SaveChannelPointRewardRequest): string | null {
  if (!d.title.trim()) return 'A reward name is required.';
  if (d.cost < 1) return 'Cost must be at least 1.';
  if (d.isMaxPerStreamEnabled && (d.maxPerStream ?? 0) < 1) return 'Max per stream must be at least 1.';
  if (d.isMaxPerUserPerStreamEnabled && (d.maxPerUserPerStream ?? 0) < 1) return 'Max per user per stream must be at least 1.';
  const cooldown = d.globalCooldownSeconds ?? 0;
  if (d.isGlobalCooldownEnabled && (cooldown < 1 || cooldown > CHANNEL_POINT_COOLDOWN_MAX)) {
    return `Cooldown must be between 1 second and ${formatDuration(CHANNEL_POINT_COOLDOWN_MAX)}.`;
  }
  if (d.backgroundColor && !/^#[0-9a-fA-F]{6}$/.test(d.backgroundColor.trim())) return 'Background color must be a hex value such as #9146FF.';
  return null;
}

function toPayload(d: SaveChannelPointRewardRequest): SaveChannelPointRewardRequest {
  return {
    ...d,
    title: d.title.trim(),
    prompt: d.prompt?.trim() ? d.prompt.trim() : null,
    backgroundColor: d.backgroundColor?.trim() ? d.backgroundColor.trim() : null,
  };
}

function limitsSummary(r: ChannelPointRewardDto): string[] {
  const parts: string[] = [];
  if (r.isMaxPerStreamEnabled && r.maxPerStream) parts.push(`${r.maxPerStream} per stream`);
  if (r.isMaxPerUserPerStreamEnabled && r.maxPerUserPerStream) parts.push(`${r.maxPerUserPerStream} per user`);
  if (r.isGlobalCooldownEnabled && r.globalCooldownSeconds) parts.push(`${formatDuration(r.globalCooldownSeconds)} cooldown`);
  return parts;
}

const numberFormat = new Intl.NumberFormat();

export function ChannelPointsPage() {
  return (
    <AdminAccessGuard>
      <ChannelPointsContent />
    </AdminAccessGuard>
  );
}

function ChannelPointsContent() {
  const queryClient = useQueryClient();
  const [view, setView] = useLocalStorage<ViewMode>({ key: 'ptb-channel-points-view', defaultValue: 'grid' });
  const [search, setSearch] = useState('');
  const [owner, setOwner] = useState<OwnerFilter>('all');
  const [editor, setEditor] = useState<EditorState | null>(null);
  const [viewing, setViewing] = useState<ChannelPointRewardDto | null>(null);
  const [confirmDelete, setConfirmDelete] = useState<ChannelPointRewardDto | null>(null);

  const query = useQuery({ queryKey: QUERY_KEY, queryFn: ({ signal }) => fetchChannelPointRewards(signal) });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: QUERY_KEY });
  const rewards = useMemo(() => query.data ?? [], [query.data]);

  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return rewards.filter((r) => {
      if (owner === 'owned' && !r.isOwned) return false;
      if (owner === 'external' && r.isOwned) return false;
      return !term || r.title.toLowerCase().includes(term) || (r.prompt ?? '').toLowerCase().includes(term);
    });
  }, [rewards, search, owner]);

  const saveMutation = useMutation({
    mutationFn: (state: EditorState) =>
      state.id ? updateChannelPointReward(state.id, toPayload(state.draft)) : createChannelPointReward(toPayload(state.draft)),
    onSuccess: (_, state) => {
      setEditor(null);
      notifications.show({ title: state.id ? 'Reward Updated' : 'Reward Created', message: `'${state.draft.title.trim()}' saved.`, color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) =>
      notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const toggleMutation = useMutation({
    mutationFn: ({ reward, patch }: { reward: ChannelPointRewardDto; patch: Partial<SaveChannelPointRewardRequest> }) =>
      updateChannelPointReward(reward.id, toPayload({ ...toDraft(reward), ...patch })),
    onMutate: ({ reward, patch }) => {
      queryClient.setQueryData<ChannelPointRewardDto[]>(QUERY_KEY, (prev) =>
        prev?.map((r) => (r.id === reward.id ? { ...r, ...patch } : r))
      );
    },
    onError: (err) =>
      notifications.show({ title: 'Update Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
    onSettled: invalidate,
  });

  const deleteMutation = useMutation({
    mutationFn: (reward: ChannelPointRewardDto) => deleteChannelPointReward(reward.id),
    onSuccess: (_, reward) => {
      setConfirmDelete(null);
      notifications.show({ title: 'Reward Deleted', message: `Deleted '${reward.title}'.`, color: 'ptbInfo' });
      invalidate();
    },
    onError: (err) =>
      notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const actions: RewardActions = {
    open: (r) => (r.isOwned ? setEditor({ id: r.id, draft: toDraft(r) }) : setViewing(r)),
    remove: setConfirmDelete,
    toggle: (reward, patch) => toggleMutation.mutate({ reward, patch }),
    togglePendingId: toggleMutation.isPending ? toggleMutation.variables?.reward.id ?? null : null,
  };

  const ownedCount = rewards.filter((r) => r.isOwned).length;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <Stack gap={2}>
            <Group gap="xs">
              <Coins size={26} color="var(--ptb-primary)" />
              <Title order={2}>Channel Points</Title>
              <HelpButton topic="channel-points" />
            </Group>
            <Text size="xs" c="dimmed">
              Create and manage rewards available in your channel. Rewards created outside the bot are shown read-only.
            </Text>
          </Stack>
          <Button leftSection={<Plus size={14} />} onClick={() => setEditor({ id: null, draft: { ...EMPTY_REWARD } })}>
            Create Reward
          </Button>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="md">
            <Group justify="space-between" wrap="wrap" gap="sm">
              <Group gap="sm" wrap="wrap">
                <TextInput
                  size="xs"
                  w={240}
                  placeholder="Search rewards"
                  leftSection={<Search size={14} />}
                  value={search}
                  onChange={(e) => setSearch(e.currentTarget.value)}
                  aria-label="Search rewards"
                />
                <SegmentedControl
                  size="xs"
                  value={owner}
                  onChange={(v) => setOwner(v as OwnerFilter)}
                  data={[
                    { value: 'all', label: `All (${rewards.length})` },
                    { value: 'owned', label: `Bot (${ownedCount})` },
                    { value: 'external', label: `External (${rewards.length - ownedCount})` },
                  ]}
                />
              </Group>
              <Group gap="xs">
                <SegmentedControl
                  size="xs"
                  value={view}
                  onChange={(v) => setView(v as ViewMode)}
                  aria-label="Layout"
                  data={[
                    { value: 'grid', label: <Group gap={4} wrap="nowrap"><LayoutGrid size={14} /><span>Grid</span></Group> },
                    { value: 'list', label: <Group gap={4} wrap="nowrap"><List size={14} /><span>List</span></Group> },
                  ]}
                />
                <Tooltip label="Refresh from Twitch">
                  <ActionIcon variant="default" size="md" onClick={() => void query.refetch()} loading={query.isFetching} aria-label="Refresh rewards">
                    <RefreshCw size={15} />
                  </ActionIcon>
                </Tooltip>
              </Group>
            </Group>

            {query.isLoading ? (
              <SimpleGrid cols={{ base: 1, sm: 2, lg: 3, xl: 4 }}>
                {[0, 1, 2, 3].map((i) => <Skeleton key={i} height={150} />)}
              </SimpleGrid>
            ) : query.isError && !query.data ? (
              <QueryErrorAlert title="Could not load rewards" error={query.error} onRetry={() => void query.refetch()} />
            ) : filtered.length === 0 ? (
              <Text size="sm" c="dimmed" ta="center" py="lg">
                {rewards.length === 0 ? 'No rewards found. Create one to get started.' : 'No rewards match the current filters.'}
              </Text>
            ) : view === 'grid' ? (
              <SimpleGrid cols={{ base: 1, sm: 2, lg: 3, xl: 4 }} spacing="md">
                {filtered.map((r) => <RewardCard key={r.id} reward={r} actions={actions} />)}
              </SimpleGrid>
            ) : (
              <RewardTable rewards={filtered} actions={actions} />
            )}
          </Stack>
        </Card>
      </Stack>

      <EditorModal
        opened={Boolean(editor)}
        title={editor?.id ? `Edit Reward: ${editor.draft.title}` : 'Create Reward'}
        size="xl"
        pending={saveMutation.isPending}
        submitLabel={editor?.id ? 'Save Changes' : 'Create Reward'}
        validationError={editor ? rewardError(editor.draft) : null}
        onClose={() => setEditor(null)}
        onSubmit={() => editor && saveMutation.mutate(editor)}
      >
        {editor && (
          <RewardFields
            draft={editor.draft}
            isNew={!editor.id}
            onChange={(draft) => setEditor({ ...editor, draft })}
          />
        )}
      </EditorModal>

      <Modal opened={Boolean(viewing)} onClose={() => setViewing(null)} title={viewing?.title} centered>
        {viewing && (
          <Stack gap="sm">
            <Alert color="ptbInfo" variant="light">
              This reward was not created by the bot, so it can only be changed from the Twitch dashboard.
            </Alert>
            <RewardDetails reward={viewing} />
          </Stack>
        )}
      </Modal>

      <ConfirmDialog
        opened={Boolean(confirmDelete)}
        title="Delete Reward"
        message={<>Delete <strong>{confirmDelete?.title}</strong>? Viewers will no longer be able to redeem it. This cannot be undone.</>}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => confirmDelete && deleteMutation.mutate(confirmDelete)}
        onClose={() => setConfirmDelete(null)}
      />
    </Container>
  );
}

interface RewardActions {
  open: (reward: ChannelPointRewardDto) => void;
  remove: (reward: ChannelPointRewardDto) => void;
  toggle: (reward: ChannelPointRewardDto, patch: Partial<SaveChannelPointRewardRequest>) => void;
  togglePendingId: string | null;
}

function RewardStateSwitches({ reward, actions, size = 'xs' }: { reward: ChannelPointRewardDto; actions: RewardActions; size?: 'xs' | 'sm' }) {
  const disabled = !reward.isOwned || actions.togglePendingId === reward.id;
  return (
    <Group gap="md" wrap="nowrap">
      <Switch
        size={size}
        label="Enabled"
        checked={reward.isEnabled}
        disabled={disabled}
        onChange={(e) => actions.toggle(reward, { isEnabled: e.currentTarget.checked })}
        aria-label={`Enable ${reward.title}`}
      />
      <Switch
        size={size}
        label="Paused"
        checked={reward.isPaused}
        disabled={disabled}
        onChange={(e) => actions.toggle(reward, { isPaused: e.currentTarget.checked })}
        aria-label={`Pause ${reward.title}`}
      />
    </Group>
  );
}

function RewardBadges({ reward }: { reward: ChannelPointRewardDto }) {
  return (
    <>
      {!reward.isEnabled && <Badge size="xs" variant="light" color="ptbWarning">Disabled</Badge>}
      {reward.isPaused && <Badge size="xs" variant="light" color="gray">Paused</Badge>}
      {!reward.isOwned && <Badge size="xs" variant="light" color="ptbInfo">External</Badge>}
      {reward.isUserInputRequired && <Badge size="xs" variant="outline" color="gray">Needs input</Badge>}
      {reward.shouldRedemptionsSkipQueue && <Badge size="xs" variant="outline" color="gray">Skips queue</Badge>}
    </>
  );
}

function RowActions({ reward, actions }: { reward: ChannelPointRewardDto; actions: RewardActions }) {
  return (
    <Group gap={4} wrap="nowrap">
      <Tooltip label={reward.isOwned ? 'Edit reward' : 'View reward'}>
        <ActionIcon size="sm" variant="subtle" onClick={() => actions.open(reward)} aria-label={`${reward.isOwned ? 'Edit' : 'View'} ${reward.title}`}>
          {reward.isOwned ? <Pencil size={15} /> : <Eye size={15} />}
        </ActionIcon>
      </Tooltip>
      {reward.isOwned && (
        <Tooltip label="Delete reward">
          <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => actions.remove(reward)} aria-label={`Delete ${reward.title}`}>
            <Trash2 size={15} />
          </ActionIcon>
        </Tooltip>
      )}
    </Group>
  );
}

function RewardCard({ reward, actions }: { reward: ChannelPointRewardDto; actions: RewardActions }) {
  const color = reward.backgroundColor || DEFAULT_COLOR;
  const limits = limitsSummary(reward);
  return (
    <Card
      withBorder
      padding="sm"
      radius="md"
      style={{ borderTop: `4px solid ${color}`, opacity: reward.isEnabled ? 1 : 0.7 }}
    >
      <Stack gap="xs" h="100%">
        <Group justify="space-between" wrap="nowrap" align="flex-start">
          <Text fw={700} lineClamp={2}>{reward.title}</Text>
          <RowActions reward={reward} actions={actions} />
        </Group>
        <Group gap={6}>
          <Badge size="lg" variant="light" color="ptbPrimary" leftSection={<Coins size={12} />}>
            {numberFormat.format(reward.cost)}
          </Badge>
          <RewardBadges reward={reward} />
        </Group>
        {reward.prompt && <Text size="xs" c="dimmed" lineClamp={2}>{reward.prompt}</Text>}
        {limits.length > 0 && <Text size="xs" c="dimmed">{limits.join(' | ')}</Text>}
        <Box mt="auto" pt="xs">
          <RewardStateSwitches reward={reward} actions={actions} />
        </Box>
      </Stack>
    </Card>
  );
}

function RewardTable({ rewards, actions }: { rewards: ChannelPointRewardDto[]; actions: RewardActions }) {
  return (
    <Table.ScrollContainer minWidth={900}>
      <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
        <Table.Thead>
          <Table.Tr>
            <Table.Th w={28} />
            <Table.Th>Reward</Table.Th>
            <Table.Th>Cost</Table.Th>
            <Table.Th>State</Table.Th>
            <Table.Th>Limits</Table.Th>
            <Table.Th>Details</Table.Th>
            <Table.Th ta="right">Actions</Table.Th>
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {rewards.map((r) => (
            <Table.Tr key={r.id}>
              <Table.Td>
                <Box w={14} h={14} style={{ borderRadius: 4, background: r.backgroundColor || DEFAULT_COLOR }} />
              </Table.Td>
              <Table.Td>
                <Text size="sm" fw={600}>{r.title}</Text>
                {r.prompt && <Text size="xs" c="dimmed" maw={320} truncate="end">{r.prompt}</Text>}
              </Table.Td>
              <Table.Td><Text size="sm" fw={600}>{numberFormat.format(r.cost)}</Text></Table.Td>
              <Table.Td><RewardStateSwitches reward={r} actions={actions} /></Table.Td>
              <Table.Td><Text size="xs" c="dimmed">{limitsSummary(r).join(', ') || 'None'}</Text></Table.Td>
              <Table.Td><Group gap={4}><RewardBadges reward={r} /></Group></Table.Td>
              <Table.Td><Group justify="flex-end"><RowActions reward={r} actions={actions} /></Group></Table.Td>
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
    </Table.ScrollContainer>
  );
}

function RewardDetails({ reward }: { reward: ChannelPointRewardDto }) {
  const limits = limitsSummary(reward);
  return (
    <Stack gap={6}>
      <Group gap={6}>
        <Badge variant="light" leftSection={<Coins size={12} />}>{numberFormat.format(reward.cost)}</Badge>
        <RewardBadges reward={reward} />
      </Group>
      {reward.prompt && <Text size="sm">{reward.prompt}</Text>}
      <Text size="sm" c="dimmed">Limits: {limits.length > 0 ? limits.join(', ') : 'None'}</Text>
    </Stack>
  );
}

interface RewardFieldsProps {
  draft: SaveChannelPointRewardRequest;
  isNew: boolean;
  onChange: (draft: SaveChannelPointRewardRequest) => void;
}

function RewardFields({ draft, isNew, onChange }: RewardFieldsProps) {
  const set = (patch: Partial<SaveChannelPointRewardRequest>) => onChange({ ...draft, ...patch });
  const optionalInt = (v: string | number) => (typeof v === 'number' ? v : null);
  const cooldown = draft.globalCooldownSeconds ?? 0;
  const cooldownMinutes = Math.floor(cooldown / 60);
  const cooldownSeconds = cooldown % 60;
  const setCooldown = (minutes: number, seconds: number) =>
    set({ globalCooldownSeconds: Math.max(0, Math.round(minutes)) * 60 + Math.max(0, Math.round(seconds)) });

  return (
    <>
      <Text size="sm" fw={700} c="var(--ptb-primary)">Basics</Text>
      <Group grow align="flex-start">
        <TextInput
          label="Name"
          required
          data-autofocus
          maxLength={CHANNEL_POINT_TITLE_MAX}
          description={`${draft.title.length}/${CHANNEL_POINT_TITLE_MAX} characters`}
          value={draft.title}
          onChange={(e) => set({ title: e.currentTarget.value })}
        />
        <NumberInput
          label="Cost"
          required
          min={1}
          allowDecimal={false}
          allowNegative={false}
          thousandSeparator=","
          description="Channel points per redemption"
          value={draft.cost}
          onChange={(v) => set({ cost: typeof v === 'number' ? v : draft.cost })}
          onBlur={() => set({ cost: Math.max(1, Math.round(draft.cost || 1)) })}
        />
      </Group>
      <Textarea
        label="Prompt"
        description={`Shown to viewers when redeeming. ${(draft.prompt ?? '').length}/${CHANNEL_POINT_PROMPT_MAX} characters`}
        autosize
        minRows={2}
        maxLength={CHANNEL_POINT_PROMPT_MAX}
        value={draft.prompt ?? ''}
        onChange={(e) => set({ prompt: e.currentTarget.value })}
      />
      <Group gap="xl">
        <Checkbox
          label="Require viewer input"
          checked={draft.isUserInputRequired}
          onChange={(e) => set({ isUserInputRequired: e.currentTarget.checked })}
        />
        <Checkbox
          label="Skip the request queue"
          checked={draft.shouldRedemptionsSkipQueue}
          onChange={(e) => set({ shouldRedemptionsSkipQueue: e.currentTarget.checked })}
        />
      </Group>

      <Divider />
      <Text size="sm" fw={700} c="var(--ptb-primary)">Limits & Cooldown</Text>
      <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="md">
        <Stack gap={6}>
          <Checkbox
            label="Limit per stream"
            checked={draft.isMaxPerStreamEnabled}
            onChange={(e) => set({ isMaxPerStreamEnabled: e.currentTarget.checked, maxPerStream: draft.maxPerStream ?? 1 })}
          />
          {draft.isMaxPerStreamEnabled && (
            <NumberInput
              aria-label="Max redemptions per stream"
              min={1}
              allowDecimal={false}
              allowNegative={false}
              value={draft.maxPerStream ?? ''}
              onChange={(v) => set({ maxPerStream: optionalInt(v) })}
            />
          )}
        </Stack>
        <Stack gap={6}>
          <Checkbox
            label="Limit per viewer per stream"
            checked={draft.isMaxPerUserPerStreamEnabled}
            onChange={(e) => set({ isMaxPerUserPerStreamEnabled: e.currentTarget.checked, maxPerUserPerStream: draft.maxPerUserPerStream ?? 1 })}
          />
          {draft.isMaxPerUserPerStreamEnabled && (
            <NumberInput
              aria-label="Max redemptions per viewer per stream"
              min={1}
              allowDecimal={false}
              allowNegative={false}
              value={draft.maxPerUserPerStream ?? ''}
              onChange={(v) => set({ maxPerUserPerStream: optionalInt(v) })}
            />
          )}
        </Stack>
        <Stack gap={6}>
          <Checkbox
            label="Cooldown between redemptions"
            checked={draft.isGlobalCooldownEnabled}
            onChange={(e) => set({ isGlobalCooldownEnabled: e.currentTarget.checked, globalCooldownSeconds: draft.globalCooldownSeconds ?? 60 })}
          />
          {draft.isGlobalCooldownEnabled && (
            <Group gap="xs" grow>
              <NumberInput
                aria-label="Cooldown minutes"
                rightSection={<Text size="xs" c="dimmed">min</Text>}
                min={0}
                max={Math.floor(CHANNEL_POINT_COOLDOWN_MAX / 60)}
                allowDecimal={false}
                allowNegative={false}
                value={cooldownMinutes}
                onChange={(v) => setCooldown(typeof v === 'number' ? v : 0, cooldownSeconds)}
              />
              <NumberInput
                aria-label="Cooldown seconds"
                rightSection={<Text size="xs" c="dimmed">sec</Text>}
                min={0}
                max={59}
                allowDecimal={false}
                allowNegative={false}
                value={cooldownSeconds}
                onChange={(v) => setCooldown(cooldownMinutes, Math.min(59, typeof v === 'number' ? v : 0))}
              />
            </Group>
          )}
        </Stack>
      </SimpleGrid>

      <Divider />
      <Text size="sm" fw={700} c="var(--ptb-primary)">Appearance & State</Text>
      <Group align="flex-end" gap="lg" wrap="wrap">
        <ColorInput
          label="Background Color"
          format="hex"
          placeholder={DEFAULT_COLOR}
          w={220}
          value={draft.backgroundColor ?? ''}
          onChange={(v) => set({ backgroundColor: v })}
        />
        <Box
          px="md"
          py={6}
          style={{
            borderRadius: 'var(--mantine-radius-sm)',
            background: draft.backgroundColor || DEFAULT_COLOR,
            color: '#fff',
            fontWeight: 700,
            fontSize: 'var(--mantine-font-size-sm)',
          }}
        >
          {draft.title.trim() || 'Reward preview'}
        </Box>
      </Group>
      <Group gap="xl">
        <Switch label="Enabled" checked={draft.isEnabled} onChange={(e) => set({ isEnabled: e.currentTarget.checked })} />
        {!isNew && <Switch label="Paused" checked={draft.isPaused} onChange={(e) => set({ isPaused: e.currentTarget.checked })} />}
      </Group>
    </>
  );
}
