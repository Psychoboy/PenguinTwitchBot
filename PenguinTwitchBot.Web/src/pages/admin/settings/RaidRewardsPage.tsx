import {
  Button,
  Card,
  Container,
  Group,
  Image,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Text,
  Textarea,
  TextInput,
  Title,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Save, Swords } from 'lucide-react';
import { useState } from 'react';
import {
  RAID_REWARD_MESSAGE_MAX,
  RAID_REWARD_PREVIEW_MAX,
  RAID_REWARD_TEMPLATE_MAX,
  RAID_REWARD_WINDOW_MAX,
  RAID_REWARD_WINDOW_MIN,
  fetchRaidRewards,
  previewRaidReward,
  saveRaidRewards,
  type PointTypeOptionDto,
  type RaidRewardSettingsDto,
} from '../../../api/settingsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { HelpButton } from '../../../components/help/HelpButton';

const QUERY_KEY = ['admin-raid-rewards'];
const PREVIEW_TARGET = 'SomeStreamer';

interface Draft {
  rev: number;
  settings: RaidRewardSettingsDto;
}

export function buildRaidRewardPreview(s: RaidRewardSettingsDto, pointTypeName: string): string {
  let text = s.announcementTemplate
    .replaceAll('{target}', PREVIEW_TARGET)
    .replaceAll('{message}', () => s.message)
    .replaceAll('{submessage}', () => s.subscriberMessage)
    .replaceAll('{minutes}', String(s.timeWindowMinutes))
    .replaceAll('{points}', String(s.pointsToAward))
    .replaceAll('{pointtype}', () => pointTypeName);
  if (s.subscriberMessage.trim() && s.subscriberExtendedTemplate.trim()) {
    text += ' ' + s.subscriberExtendedTemplate.replaceAll('{submessage}', () => s.subscriberMessage);
  }
  return text.slice(0, RAID_REWARD_PREVIEW_MAX);
}

function settingsError(s: RaidRewardSettingsDto): string | null {
  if (!s.pointTypeId) return 'Select a point type.';
  if (s.pointsToAward < 1) return 'Points to award must be at least 1.';
  if (s.timeWindowMinutes < RAID_REWARD_WINDOW_MIN || s.timeWindowMinutes > RAID_REWARD_WINDOW_MAX) {
    return `Time window must be between ${RAID_REWARD_WINDOW_MIN} and ${RAID_REWARD_WINDOW_MAX} minutes.`;
  }
  if (!s.message.trim()) return 'The message viewers must send is required.';
  return null;
}

export function RaidRewardsPage() {
  return (
    <AdminAccessGuard>
      <RaidRewardsContent />
    </AdminAccessGuard>
  );
}

function RaidRewardsContent() {
  const queryClient = useQueryClient();
  const [draft, setDraft] = useState<Draft | null>(null);
  const query = useQuery({ queryKey: QUERY_KEY, queryFn: ({ signal }) => fetchRaidRewards(signal) });

  const saveMutation = useMutation({
    mutationFn: (vars: Draft) => saveRaidRewards(vars.settings),
    onSuccess: async (_, vars) => {
      await queryClient.invalidateQueries({ queryKey: QUERY_KEY });
      setDraft((current) => (current && current.rev === vars.rev ? null : current));
      notifications.show({ title: 'Raid Rewards Saved', message: 'Raid reward settings saved.', color: 'ptbSuccess' });
    },
    onError: (err) =>
      notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const header = (
    <Stack gap={2}>
      <Group gap="xs">
        <Swords size={26} color="var(--ptb-primary)" />
        <Title order={2}>Raid Rewards</Title>
        <HelpButton topic="raid-rewards" />
      </Group>
      <Text size="xs" c="dimmed">
        When you raid out to another channel, viewers who were in your chat before the raid can post the configured message in the
        raided channel's chat within the time window to earn points. Points are awarded once per raid. Subscribers may use the
        optional subscriber message instead.
      </Text>
    </Stack>
  );

  if (query.isLoading) {
    return (
      <Container fluid py="sm">
        <Stack gap="md">
          {header}
          <Skeleton height={420} />
        </Stack>
      </Container>
    );
  }
  if (!query.data) {
    return (
      <Container fluid py="sm">
        <Stack gap="md">
          {header}
          <QueryErrorAlert title="Could not load raid rewards" error={query.error} onRetry={() => void query.refetch()} />
        </Stack>
      </Container>
    );
  }

  const settings = draft?.settings ?? query.data.settings;
  const set = (patch: Partial<RaidRewardSettingsDto>) =>
    setDraft((current) => ({ rev: (current?.rev ?? 0) + 1, settings: { ...(current?.settings ?? query.data.settings), ...patch } }));
  const validation = settingsError(settings);

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        {header}
        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="md">
            <Switch label="Enable Raid Rewards" checked={settings.enabled} onChange={(e) => set({ enabled: e.currentTarget.checked })} />

            <SimpleGrid cols={{ base: 1, md: 3 }} spacing="md">
              <Select
                label="Point Type"
                description="The type of points to award."
                placeholder="Select a point type"
                data={query.data.pointTypes.map((p) => ({ value: p.id, label: p.name }))}
                value={settings.pointTypeId}
                allowDeselect={false}
                onChange={(v) => v && set({ pointTypeId: v })}
              />
              <NumberInput
                label="Points to Award"
                min={1}
                allowDecimal={false}
                allowNegative={false}
                thousandSeparator=","
                value={settings.pointsToAward}
                onChange={(v) => typeof v === 'number' && set({ pointsToAward: v })}
                onBlur={() => settings.pointsToAward < 1 && set({ pointsToAward: 1 })}
              />
              <NumberInput
                label="Time Window (minutes)"
                min={RAID_REWARD_WINDOW_MIN}
                max={RAID_REWARD_WINDOW_MAX}
                allowDecimal={false}
                allowNegative={false}
                value={settings.timeWindowMinutes}
                onChange={(v) => typeof v === 'number' && set({ timeWindowMinutes: v })}
                onBlur={() => {
                  const clamped = Math.min(RAID_REWARD_WINDOW_MAX, Math.max(RAID_REWARD_WINDOW_MIN, Math.round(settings.timeWindowMinutes)));
                  if (clamped !== settings.timeWindowMinutes) set({ timeWindowMinutes: clamped });
                }}
              />
            </SimpleGrid>

            <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md">
              <TextInput
                label="Message viewers must send"
                description="Awarded if a viewer's chat message contains this phrase (case-insensitive)."
                required
                maxLength={RAID_REWARD_MESSAGE_MAX}
                value={settings.message}
                onChange={(e) => set({ message: e.currentTarget.value })}
              />
              <TextInput
                label="Subscriber-only message (optional)"
                description="Alternative phrase only subscribers may use (e.g. contains sub-only emotes). Leave blank to disable."
                maxLength={RAID_REWARD_MESSAGE_MAX}
                value={settings.subscriberMessage}
                onChange={(e) => set({ subscriberMessage: e.currentTarget.value })}
              />
            </SimpleGrid>

            <Group gap="xl">
              <Switch
                label="Announce raid reward message"
                checked={settings.postAnnouncement}
                onChange={(e) => set({ postAnnouncement: e.currentTarget.checked })}
              />
              <Switch
                label="Send reminders after 30 and 60 seconds if the raid has not happened"
                checked={settings.postAnnouncement && settings.postReminders}
                disabled={!settings.postAnnouncement}
                onChange={(e) => set({ postReminders: e.currentTarget.checked })}
              />
            </Group>

            <Textarea
              label="Announcement template"
              description="Placeholders: {target} {message} {submessage} {minutes} {points} {pointtype}"
              autosize
              minRows={2}
              maxLength={RAID_REWARD_TEMPLATE_MAX}
              value={settings.announcementTemplate}
              onChange={(e) => set({ announcementTemplate: e.currentTarget.value })}
            />
            <Textarea
              label="Subscriber extended message"
              description="Appended to the announcement when a subscriber message is set. Placeholder: {submessage}"
              autosize
              minRows={2}
              maxLength={RAID_REWARD_TEMPLATE_MAX}
              value={settings.subscriberExtendedTemplate}
              onChange={(e) => set({ subscriberExtendedTemplate: e.currentTarget.value })}
            />

            <RaidRewardPreview settings={settings} pointTypes={query.data.pointTypes} />

            <Group>
              <Button
                leftSection={<Save size={15} />}
                loading={saveMutation.isPending}
                disabled={!draft || Boolean(validation)}
                onClick={() => draft && saveMutation.mutate(draft)}
              >
                Save
              </Button>
              {draft && (
                <Button variant="subtle" color="gray" disabled={saveMutation.isPending} onClick={() => setDraft(null)}>
                  Discard Changes
                </Button>
              )}
              {draft && validation && (
                <Text size="xs" c="ptbError">
                  {validation}
                </Text>
              )}
            </Group>
          </Stack>
        </Card>
      </Stack>
    </Container>
  );
}

function RaidRewardPreview({ settings, pointTypes }: { settings: RaidRewardSettingsDto; pointTypes: PointTypeOptionDto[] }) {
  const pointTypeName = pointTypes.find((p) => p.id === settings.pointTypeId)?.name ?? 'points';
  const [text] = useDebouncedValue(buildRaidRewardPreview(settings, pointTypeName), 300);
  const preview = useQuery({
    queryKey: ['admin-raid-rewards-preview', text],
    queryFn: ({ signal }) => previewRaidReward(text, signal),
    placeholderData: keepPreviousData,
    staleTime: 60_000,
  });

  return (
    <Paper withBorder p="sm" radius="sm">
      <Text size="sm" fw={700} mb={6}>
        Preview
      </Text>
      {preview.isError && !preview.data ? (
        <Text size="sm">{text}</Text>
      ) : !preview.data ? (
        <Skeleton height={20} />
      ) : (
        <Text size="sm" component="div" style={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>
          {preview.data.map((segment, i) =>
            segment.emoteUrl ? (
              <Image
                key={i}
                src={segment.emoteUrl}
                alt={segment.text}
                title={segment.text}
                h={24}
                w="auto"
                display="inline-block"
                style={{ verticalAlign: 'middle' }}
              />
            ) : (
              <span key={i}>{segment.text}</span>
            )
          )}
        </Text>
      )}
    </Paper>
  );
}
