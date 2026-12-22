import {
  ActionIcon,
  Alert,
  Avatar,
  Badge,
  Button,
  Group,
  NumberInput,
  Paper,
  SegmentedControl,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, ArrowDown, ArrowUp, Fish, ImageDown, Link2, RefreshCw, RotateCcw, Save } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  fetchPeopleFishState,
  FISH_RARITY_OPTIONS,
  getRarityMeta,
  linkFishToPerson,
  PEOPLE_FISH_ROLE_LABELS,
  PERSON_FISH_OVERRIDES,
  refreshPeopleFishAvatar,
  resetPeopleFish,
  savePeopleFishSettings,
  setPeopleFishOptOut,
  syncPeopleFish,
  type PeopleFishPersonDto,
  type PeopleFishRoleSettings,
  type PeopleFishSettings,
  type PeopleFishStateDto,
} from '../../../api/fishingAdminApi';
import { formatRelativeTime } from '../../../utils/format';

export const PEOPLE_FISH_QUERY_KEY = ['admin-fishing-people'];

const EXCLUSION_LABELS: Record<string, string> = {
  'opted-out': 'Opted out',
  'not-seen-recently': 'Not seen recently',
  bot: 'Bot',
  banned: 'Banned',
  'role-off': 'Role turned off',
};

type PeopleFilter = 'all' | 'fish' | 'left-out';

interface FishingPeopleFishTabProps {
  onRefresh: () => void;
}

export function FishingPeopleFishTab({ onRefresh }: FishingPeopleFishTabProps) {
  const queryClient = useQueryClient();
  const query = useQuery({
    queryKey: PEOPLE_FISH_QUERY_KEY,
    queryFn: ({ signal }) => fetchPeopleFishState(signal),
  });
  const [edits, setEdits] = useState<PeopleFishSettings | null>(null);
  const [filter, setFilter] = useState<PeopleFilter>('all');
  const [search, setSearch] = useState('');

  const applyState = (state: PeopleFishStateDto) => {
    queryClient.setQueryData(PEOPLE_FISH_QUERY_KEY, state);
    onRefresh();
  };
  const showError = (err: unknown) =>
    notifications.show({ color: 'ptbError', message: err instanceof Error ? err.message : 'Something went wrong.' });

  const saveMutation = useMutation({
    mutationFn: savePeopleFishSettings,
    onSuccess: (state, submitted) => {
      applyState(state);
      setEdits((current) => (current === submitted ? null : current));
      notifications.show({ color: 'ptbSuccess', message: 'People Fish settings saved.' });
    },
    onError: showError,
  });

  const syncMutation = useMutation({
    mutationFn: syncPeopleFish,
    onSuccess: ({ result, state }, refreshAvatars) => {
      applyState(state);
      const avatars = refreshAvatars || result.avatarsUpdated > 0 || result.avatarsFailed > 0
        ? ` Avatars updated: ${result.avatarsUpdated}${result.avatarsFailed ? `, failed: ${result.avatarsFailed}` : ''}.`
        : '';
      notifications.show({
        color: 'ptbSuccess',
        message: `${result.active} people fish (${result.created} new, ${result.disabled} turned off).${avatars}`,
      });
    },
    onError: showError,
  });

  const personMutation = useMutation({
    mutationFn: (action: () => Promise<PeopleFishStateDto>) => action(),
    onSuccess: applyState,
    onError: showError,
  });

  const people = useMemo(() => {
    const q = search.trim().toLowerCase();
    return (query.data?.people ?? [])
      .filter((p) => filter === 'all' || (filter === 'fish') === !p.exclusion)
      .filter((p) => !q || p.displayName.toLowerCase().includes(q) || p.username.toLowerCase().includes(q))
      .sort((a, b) => Date.parse(b.lastSeen) - Date.parse(a.lastSeen));
  }, [query.data, filter, search]);

  if (!query.data) {
    if (query.isError) {
      return (
        <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Failed to load People Fish">
          {query.error instanceof Error ? query.error.message : 'Could not load People Fish.'}
        </Alert>
      );
    }
    return <Skeleton height={360} />;
  }

  const state = query.data;
  // Opt-outs change on their own, so the form always shows the saved list.
  const draft = edits ? { ...edits, optedOut: state.settings.optedOut } : state.settings;
  const dirty = edits !== null && JSON.stringify(draft) !== JSON.stringify(state.settings);
  const patch = (next: Partial<PeopleFishSettings>) => setEdits({ ...draft, ...next });
  const patchRole = (role: string, next: Partial<PeopleFishRoleSettings>) =>
    patch({ roles: { ...draft.roles, [role]: { ...draft.roles[role], ...next } } });
  const moveRole = (index: number, delta: number) => {
    const order = [...draft.rolePriority];
    const [role] = order.splice(index, 1);
    order.splice(index + delta, 0, role);
    patch({ rolePriority: order });
  };
  const fishCount = state.people.filter((p) => !p.exclusion).length;

  return (
    <Stack gap="md">
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Group justify="space-between" wrap="wrap" gap="xs">
            <Switch
              label="Turn moderators, VIPs and subscribers into fish"
              checked={draft.enabled}
              onChange={(e) => patch({ enabled: e.currentTarget.checked })}
            />
            <Group gap="xs">
              <Button
                size="xs"
                variant="outline"
                leftSection={<RefreshCw size={13} />}
                loading={syncMutation.isPending && syncMutation.variables === false}
                disabled={syncMutation.isPending || dirty}
                onClick={() => syncMutation.mutate(false)}
              >
                Sync now
              </Button>
              <Button
                size="xs"
                variant="outline"
                leftSection={<ImageDown size={13} />}
                loading={syncMutation.isPending && syncMutation.variables === true}
                disabled={syncMutation.isPending || dirty}
                onClick={() => syncMutation.mutate(true)}
              >
                Refresh avatars
              </Button>
              {dirty && (
                <Button size="xs" variant="default" disabled={saveMutation.isPending} onClick={() => setEdits(null)}>
                  Discard
                </Button>
              )}
              <Button
                size="xs"
                leftSection={<Save size={13} />}
                loading={saveMutation.isPending}
                disabled={!dirty}
                onClick={() => edits && saveMutation.mutate(edits)}
              >
                Save
              </Button>
            </Group>
          </Group>
          <Text size="xs" c="dimmed">
            Roles come from Twitch every hour. Each person is one fish with their Twitch avatar, using the first role in
            the priority list that's turned on and whose "seen within" they meet. Edit a people fish on the Fish Types tab:
            any field you change stays as you set it until you reset it.
          </Text>
          <Group gap="md" align="flex-end" wrap="wrap">
            <NumberInput
              size="xs"
              label="Check avatars every (hours)"
              min={1}
              max={720}
              allowDecimal={false}
              value={draft.avatarRefreshHours}
              onChange={(v) => typeof v === 'number' && patch({ avatarRefreshHours: v })}
              w={200}
            />
            <Stack gap={4}>
              <Text size="xs" fw={500}>Role priority</Text>
              <Group gap="xs">
                {draft.rolePriority.map((role, index) => (
                  <Badge
                    key={role}
                    variant="light"
                    size="lg"
                    leftSection={
                      <ActionIcon
                        size="xs"
                        variant="transparent"
                        aria-label={`Move ${PEOPLE_FISH_ROLE_LABELS[role]} up`}
                        disabled={index === 0}
                        onClick={() => moveRole(index, -1)}
                      >
                        <ArrowUp size={11} />
                      </ActionIcon>
                    }
                    rightSection={
                      <ActionIcon
                        size="xs"
                        variant="transparent"
                        aria-label={`Move ${PEOPLE_FISH_ROLE_LABELS[role]} down`}
                        disabled={index === draft.rolePriority.length - 1}
                        onClick={() => moveRole(index, 1)}
                      >
                        <ArrowDown size={11} />
                      </ActionIcon>
                    }
                  >
                    {index + 1}. {PEOPLE_FISH_ROLE_LABELS[role] ?? role}
                  </Badge>
                ))}
              </Group>
            </Stack>
          </Group>
        </Stack>
      </Paper>

      <SimpleGrid cols={{ base: 1, md: 3 }} spacing="md">
        {draft.rolePriority.map((role) => (
          <RoleCard key={role} role={role} settings={draft.roles[role]} onChange={(next) => patchRole(role, next)} />
        ))}
      </SimpleGrid>

      {state.suggestions.length > 0 && (
        <Alert color="ptbInfo" icon={<Link2 size={16} />} title="Fish that look like people">
          <Stack gap="xs">
            <Text size="sm">
              These fish have the same name as someone with a role. Link one to make it their people fish: it keeps its
              image, rarity and gold, and its catches stay in history. Names aren't proof, so check it's the right person.
            </Text>
            {state.suggestions.map((s) => (
              <Group key={`${s.fishId}-${s.userId}`} gap="xs">
                <Text size="sm">
                  <b>{s.fishName}</b> → {s.displayName}
                </Text>
                <Button
                  size="compact-xs"
                  variant="light"
                  loading={personMutation.isPending}
                  onClick={() => personMutation.mutate(() => linkFishToPerson(s.fishId, s.userId))}
                >
                  Link
                </Button>
              </Group>
            ))}
          </Stack>
        </Alert>
      )}

      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Group justify="space-between" wrap="wrap" gap="xs">
            <Title order={5}>
              People ({fishCount} of {state.people.length} are fish)
            </Title>
            <Group gap="xs">
              <SegmentedControl
                size="xs"
                value={filter}
                onChange={(v) => setFilter(v as PeopleFilter)}
                data={[
                  { value: 'all', label: 'All' },
                  { value: 'fish', label: 'Fish' },
                  { value: 'left-out', label: 'Left out' },
                ]}
              />
              <TextInput
                size="xs"
                placeholder="Search people..."
                value={search}
                onChange={(e) => setSearch(e.currentTarget.value)}
              />
            </Group>
          </Group>
          <Table.ScrollContainer minWidth={720}>
            <Table striped verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Person</Table.Th>
                  <Table.Th>Roles</Table.Th>
                  <Table.Th>Last seen</Table.Th>
                  <Table.Th>Fish</Table.Th>
                  <Table.Th ta="right">Actions</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {people.length === 0 ? (
                  <Table.Tr>
                    <Table.Td colSpan={5}>
                      <Text size="sm" c="dimmed" ta="center" py="md">
                        No one matches.
                      </Text>
                    </Table.Td>
                  </Table.Tr>
                ) : (
                  people.map((person) => (
                    <PersonRow
                      key={person.userId}
                      person={person}
                      optedOut={state.settings.optedOut.includes(person.userId)}
                      busy={personMutation.isPending}
                      run={(action) => personMutation.mutate(action)}
                    />
                  ))
                )}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        </Stack>
      </Paper>
    </Stack>
  );
}

function RoleCard({
  role,
  settings,
  onChange,
}: {
  role: string;
  settings: PeopleFishRoleSettings;
  onChange: (next: Partial<PeopleFishRoleSettings>) => void;
}) {
  const label = PEOPLE_FISH_ROLE_LABELS[role] ?? role;
  return (
    <Paper withBorder p="md" radius="sm" className="ptb-surface">
      <Stack gap="xs">
        <Switch
          label={<Text fw={700}>{label}s</Text>}
          checked={settings.enabled}
          onChange={(e) => onChange({ enabled: e.currentTarget.checked })}
        />
        <SimpleGrid cols={2} spacing="xs">
          <Select
            size="xs"
            label="Rarity"
            allowDeselect={false}
            data={FISH_RARITY_OPTIONS.map((o) => ({ value: o.value, label: o.label }))}
            value={String(settings.rarity)}
            onChange={(v) => v !== null && onChange({ rarity: Number.parseInt(v, 10) })}
          />
          <TextInput
            size="xs"
            label="Category"
            value={settings.category}
            onChange={(e) => onChange({ category: e.currentTarget.value })}
          />
          <NumberInput
            size="xs"
            label="Share of rarity (%)"
            description={`How many ${getRarityMeta(settings.rarity).label} catches are ${label}s`}
            min={1}
            max={100}
            allowDecimal={false}
            value={settings.sharePercent}
            onChange={(v) => typeof v === 'number' && onChange({ sharePercent: v })}
          />
          <NumberInput
            size="xs"
            label="Seen within (days)"
            description="0 includes everyone"
            min={0}
            max={3650}
            allowDecimal={false}
            value={settings.seenWithinDays}
            onChange={(v) => typeof v === 'number' && onChange({ seenWithinDays: v })}
          />
          <NumberInput
            size="xs"
            label="Base gold"
            min={1}
            allowDecimal={false}
            value={settings.baseGold}
            onChange={(v) => typeof v === 'number' && onChange({ baseGold: v })}
          />
          <NumberInput
            size="xs"
            label="Base weight (kg)"
            min={0.01}
            decimalScale={2}
            value={settings.baseWeight}
            onChange={(v) => typeof v === 'number' && onChange({ baseWeight: v })}
          />
        </SimpleGrid>
      </Stack>
    </Paper>
  );
}

function PersonRow({
  person,
  optedOut,
  busy,
  run,
}: {
  person: PeopleFishPersonDto;
  optedOut: boolean;
  busy: boolean;
  run: (action: () => Promise<PeopleFishStateDto>) => void;
}) {
  const fish = person.fish;
  const isFish = Boolean(fish?.enabled) && !person.exclusion;
  return (
    <Table.Tr>
      <Table.Td>
        <Group gap="xs" wrap="nowrap">
          <Avatar src={fish?.smallImageUrl ?? undefined} size={32} radius="sm" alt={person.displayName}>
            <Fish size={14} />
          </Avatar>
          <div>
            <Text size="xs" fw={700}>{person.displayName || person.username}</Text>
            {fish && fish.name !== (person.displayName || person.username) && (
              <Text size="xs" c="dimmed">Fish: {fish.name}</Text>
            )}
          </div>
        </Group>
      </Table.Td>
      <Table.Td>
        <Group gap={4}>
          {person.isMod && <Badge size="xs" color="green" variant={person.role === 'moderator' ? 'filled' : 'light'}>Mod</Badge>}
          {person.isVip && <Badge size="xs" color="pink" variant={person.role === 'vip' ? 'filled' : 'light'}>VIP</Badge>}
          {person.isSub && <Badge size="xs" color="violet" variant={person.role === 'subscriber' ? 'filled' : 'light'}>Sub</Badge>}
        </Group>
      </Table.Td>
      <Table.Td>
        <Text size="xs">{person.lastSeen.startsWith('0001') ? 'Never' : formatRelativeTime(person.lastSeen)}</Text>
      </Table.Td>
      <Table.Td>
        {person.exclusion ? (
          <Badge size="xs" color="gray" variant="light">{EXCLUSION_LABELS[person.exclusion] ?? person.exclusion}</Badge>
        ) : fish ? (
          <Group gap={4}>
            <Badge size="xs" variant="light" color={getRarityMeta(fish.rarity).color}>
              {getRarityMeta(fish.rarity).label}
            </Badge>
            {(fish.personOverrides ?? 0) > 0 && (
              <Badge size="xs" variant="outline" color="ptbWarning">Edited</Badge>
            )}
            {!isFish && <Badge size="xs" color="gray" variant="light">Off</Badge>}
          </Group>
        ) : (
          <Text size="xs" c="dimmed">After the next sync</Text>
        )}
      </Table.Td>
      <Table.Td ta="right">
        <Group gap={4} justify="flex-end" wrap="nowrap">
          {fish && (
            <>
              <Tooltip label="Download their Twitch avatar again">
                <ActionIcon
                  size="sm"
                  variant="subtle"
                  aria-label={`Refresh avatar for ${person.displayName}`}
                  disabled={busy || ((fish.personOverrides ?? 0) & PERSON_FISH_OVERRIDES.image) !== 0}
                  onClick={() => run(() => refreshPeopleFishAvatar(fish.id))}
                >
                  <ImageDown size={14} />
                </ActionIcon>
              </Tooltip>
              <Tooltip label="Reset to defaults: role settings and Twitch avatar">
                <ActionIcon
                  size="sm"
                  variant="subtle"
                  aria-label={`Reset ${person.displayName} to defaults`}
                  disabled={busy || (fish.personOverrides ?? 0) === 0}
                  onClick={() => run(() => resetPeopleFish(fish.id))}
                >
                  <RotateCcw size={14} />
                </ActionIcon>
              </Tooltip>
            </>
          )}
          <Switch
            size="xs"
            label="Opt out"
            checked={optedOut}
            disabled={busy}
            onChange={(e) => {
              const next = e.currentTarget.checked;
              run(() => setPeopleFishOptOut(person.userId, next));
            }}
          />
        </Group>
      </Table.Td>
    </Table.Tr>
  );
}
