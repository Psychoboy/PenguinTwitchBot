import {
  Button,
  Card,
  Group,
  NumberInput,
  Select,
  SimpleGrid,
  Skeleton,
  Slider,
  Stack,
  Switch,
  Text,
  Textarea,
  TextInput,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Save } from 'lucide-react';
import { useMemo, useState } from 'react';
import { fetchShoutoutSettings, updateShoutoutSettings, type ShoutoutSettings, type ShoutoutSettingsState } from '../../../api/communityAdminApi';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { ClipThemesCard } from './ClipThemesCard';

const SETTINGS_KEY = ['admin-shoutout-settings'];

const CLIP_SELECTION_OPTIONS = [
  { value: 'featured', label: 'Featured first, then any' },
  { value: 'random', label: 'Random clip' },
  { value: 'most-viewed', label: 'Most viewed clip' },
];

export function ShoutoutSettingsTab() {
  const query = useQuery({ queryKey: SETTINGS_KEY, queryFn: ({ signal }) => fetchShoutoutSettings(signal) });

  if (query.isLoading) return <Skeleton height={420} />;
  if (!query.data) {
    return <QueryErrorAlert title="Could not load shoutout settings" error={query.error} onRetry={() => void query.refetch()} />;
  }
  return <SettingsForm state={query.data} />;
}

function SettingsForm({ state }: { state: ShoutoutSettingsState }) {
  const saved = state.settings;
  const queryClient = useQueryClient();
  const [edits, setEdits] = useState<Partial<ShoutoutSettings>>({});
  const draft = useMemo(() => ({ ...saved, ...edits }), [saved, edits]);
  const patch = (change: Partial<ShoutoutSettings>) => setEdits((prev) => ({ ...prev, ...change }));
  const patchNumber = (key: 'cooldownHours' | 'preferredClipAgeDays' | 'maxClipSeconds') => (value: number | string) => {
    if (typeof value === 'number') patch({ [key]: value });
  };
  const dirty = (Object.keys(edits) as (keyof ShoutoutSettings)[]).some((key) => edits[key] !== saved[key]);

  const saveMutation = useMutation({
    mutationFn: () => updateShoutoutSettings(draft),
    onSuccess: (result) => {
      queryClient.setQueryData<ShoutoutSettingsState>(SETTINGS_KEY, { ...state, settings: result });
      setEdits({});
      notifications.show({ title: 'Saved', message: 'Shoutout settings saved.', color: 'ptbSuccess' });
    },
    onError: (err) =>
      notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  return (
    <Stack gap="md">
      <SimpleGrid cols={{ base: 1, lg: 2 }} spacing="md">
        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Title order={4}>Shoutout Behavior</Title>
            <NumberInput
              label="Auto shoutout cooldown (hours)"
              description="How long before the same streamer is automatically shouted out again."
              min={1}
              max={720}
              allowDecimal={false}
              value={draft.cooldownHours}
              onChange={patchNumber('cooldownHours')}
            />
            <Switch
              label="Send chat message"
              checked={draft.sendChatMessage}
              onChange={(e) => patch({ sendChatMessage: e.currentTarget.checked })}
            />
            <Switch
              label="Send Twitch shoutout"
              description="Also sends Twitch's own /shoutout, within Twitch's rate limits."
              checked={draft.sendTwitchShoutout}
              onChange={(e) => patch({ sendTwitchShoutout: e.currentTarget.checked })}
            />
            <Switch
              label="!so plays a clip"
              checked={draft.commandPlaysClip}
              onChange={(e) => patch({ commandPlaysClip: e.currentTarget.checked })}
            />
            <Switch
              label="!so uses AI"
              description="For streamers not in your list. Listed streamers use their own AI setting."
              checked={draft.commandUsesAi}
              onChange={(e) => patch({ commandUsesAi: e.currentTarget.checked })}
            />
            <Textarea
              label="Default message"
              description="Used when there is no AI or custom message. Use (name) and (game) as placeholders."
              autosize
              minRows={2}
              maxLength={450}
              value={draft.defaultMessage}
              onChange={(e) => patch({ defaultMessage: e.currentTarget.value })}
            />
            <TextInput
              label="Unknown game text"
              description="Replaces (game) when the streamer has no category set."
              maxLength={60}
              value={draft.unknownGameText}
              onChange={(e) => patch({ unknownGameText: e.currentTarget.value })}
            />
          </Stack>
        </Card>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Title order={4}>Clip Selection</Title>
            <Select
              label="Which clip to play"
              allowDeselect={false}
              data={CLIP_SELECTION_OPTIONS}
              value={draft.clipSelection}
              onChange={(v) => v && patch({ clipSelection: v })}
            />
            <NumberInput
              label="Prefer clips from the last (days)"
              description="Older clips are only used when there are no recent ones. 0 means any age."
              min={0}
              max={3650}
              allowDecimal={false}
              value={draft.preferredClipAgeDays}
              onChange={patchNumber('preferredClipAgeDays')}
            />
            <NumberInput
              label="Maximum clip length (seconds)"
              description="Longer clips are skipped."
              min={5}
              max={60}
              allowDecimal={false}
              value={draft.maxClipSeconds}
              onChange={patchNumber('maxClipSeconds')}
            />
            <Stack gap={4} pb="md">
              <Text size="sm" fw={500}>Clip volume</Text>
              <Slider
                thumbLabel="Clip volume"
                min={0}
                max={100}
                value={draft.volume}
                onChange={(volume) => patch({ volume })}
                label={(v) => `${v}%`}
                marks={[{ value: 0, label: 'Mute' }, { value: 50, label: '50%' }, { value: 100, label: '100%' }]}
              />
            </Stack>
          </Stack>
        </Card>
      </SimpleGrid>

      <ClipThemesCard
        activeThemeId={draft.theme}
        customized={draft.themes ?? []}
        builtIns={state.builtInThemes}
        onChange={patch}
      />

      <Group justify="flex-end">
        <Button variant="default" disabled={!dirty || saveMutation.isPending} onClick={() => setEdits({})}>
          Discard Changes
        </Button>
        <Button
          leftSection={<Save size={14} />}
          disabled={!dirty}
          loading={saveMutation.isPending}
          onClick={() => saveMutation.mutate()}
        >
          Save Settings
        </Button>
      </Group>
    </Stack>
  );
}
