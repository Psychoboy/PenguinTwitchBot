import {
  ActionIcon,
  Alert,
  Anchor,
  Badge,
  Button,
  Card,
  Group,
  Modal,
  NumberInput,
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
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, Clock, RefreshCw, Save, Search, Trash2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  addManualSongCooldown,
  clearAllSongCooldowns,
  clearSongCooldown,
  fetchSongCooldowns,
  saveSongCooldownSettings,
} from '../../../api/client';
import type { SongCooldownSettingsDto } from '../../../api/types';
import { formatLocalDateTime } from '../../fishing/fishingHelpers';

function formatTimeRemaining(expiresUtc: string): string {
  const diffMs = new Date(expiresUtc).getTime() - Date.now();
  if (diffMs <= 0) return 'Expired';
  const totalSec = Math.floor(diffMs / 1000);
  const h = Math.floor(totalSec / 3600);
  const m = Math.floor((totalSec % 3600) / 60);
  const s = totalSec % 60;
  if (h > 0) return `${h}h ${m}m`;
  if (m > 0) return `${m}m ${s}s`;
  return `${s}s`;
}

export function SongCooldownsPanel() {
  const queryClient = useQueryClient();
  const [draftSettings, setDraftSettings] = useState<SongCooldownSettingsDto | null>(null);
  const [songInput, setSongInput] = useState('');
  const [title, setTitle] = useState('');
  const [durationMinutes, setDurationMinutes] = useState(60);
  const [search, setSearch] = useState('');
  const [confirmClearAllOpen, setConfirmClearAllOpen] = useState(false);

  const query = useQuery({
    queryKey: ['music-cooldowns'],
    queryFn: ({ signal }) => fetchSongCooldowns(signal),
  });

  const settings: SongCooldownSettingsDto = draftSettings ??
    query.data?.settings ?? {
      enabled: false,
      cooldownMinutes: 60,
      messageEnabled: false,
      message: "Song '{0}' is on cooldown for another {1}.",
      exemptSkippedVetoed: false,
    };

  const saveSettingsMutation = useMutation({
    mutationFn: (next: SongCooldownSettingsDto) => saveSongCooldownSettings(next),
    onSuccess: () => {
      setDraftSettings(null);
      notifications.show({ title: 'Settings Saved', message: 'Song cooldown settings saved.', color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['music-cooldowns'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Save Failed',
        message: err instanceof Error ? err.message : 'Unable to save settings.',
        color: 'ptbError',
      });
    },
  });

  const addMutation = useMutation({
    mutationFn: () => addManualSongCooldown(songInput.trim(), title.trim() || undefined, durationMinutes),
    onSuccess: (added) => {
      setSongInput('');
      setTitle('');
      notifications.show({ title: 'Cooldown Added', message: `Added cooldown for ${added.songId}`, color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['music-cooldowns'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Add Failed',
        message: err instanceof Error ? err.message : 'Unable to add cooldown.',
        color: 'ptbError',
      });
    },
  });

  const clearOneMutation = useMutation({
    mutationFn: (songId: string) => clearSongCooldown(songId),
    onSuccess: () => {
      notifications.show({ title: 'Cooldown Cleared', message: 'Song cooldown removed.', color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['music-cooldowns'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Clear Cooldown Failed',
        message: err instanceof Error ? err.message : 'Unable to clear song cooldown.',
        color: 'ptbError',
      });
    },
  });

  const clearAllMutation = useMutation({
    mutationFn: clearAllSongCooldowns,
    onSuccess: () => {
      setConfirmClearAllOpen(false);
      notifications.show({ title: 'Cooldowns Cleared', message: 'Cleared all active song cooldowns.', color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['music-cooldowns'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Clear All Failed',
        message: err instanceof Error ? err.message : 'Unable to clear active song cooldowns.',
        color: 'ptbError',
      });
    },
  });

  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return (query.data?.activeCooldowns ?? []).filter((c) => {
      if (!term) return true;
      return (
        c.title.toLowerCase().includes(term) ||
        c.songId.toLowerCase().includes(term) ||
        (c.addedBy ?? '').toLowerCase().includes(term)
      );
    });
  }, [query.data?.activeCooldowns, search]);

  if (query.isLoading) {
    return <Skeleton height={260} />;
  }

  if (query.isError) {
    return (
      <Alert color="ptbError" icon={<AlertCircle size={16} />}>
        {query.error instanceof Error ? query.error.message : 'Unable to load song cooldowns.'}
      </Alert>
    );
  }

  return (
    <Stack gap="md">
      <Card withBorder className="ptb-surface" padding="md">
        <Stack gap="md">
          <Title order={5}>Cooldown Settings</Title>
          <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md">
            <Stack gap="xs">
              <Switch
                checked={settings.enabled}
                onChange={(e) => setDraftSettings({ ...settings, enabled: e.currentTarget.checked })}
                label="Enable Song Request Cooldowns"
              />
              <NumberInput
                size="xs"
                label="Cooldown Duration (Minutes)"
                min={1}
                max={10080}
                allowDecimal={false}
                disabled={!settings.enabled}
                value={settings.cooldownMinutes}
                onChange={(v) =>
                  setDraftSettings({
                    ...settings,
                    cooldownMinutes: typeof v === 'number' && v >= 1 ? Math.trunc(v) : 60,
                  })
                }
              />
              <Switch
                checked={settings.exemptSkippedVetoed}
                onChange={(e) => setDraftSettings({ ...settings, exemptSkippedVetoed: e.currentTarget.checked })}
                label="Exempt Skipped / Vetoed Songs from Cooldown"
              />
            </Stack>

            <Stack gap="xs">
              <Switch
                checked={settings.messageEnabled}
                onChange={(e) => setDraftSettings({ ...settings, messageEnabled: e.currentTarget.checked })}
                label="Send Chat Response Message on Cooldown"
              />
              <Textarea
                size="xs"
                label="Cooldown Response Message Template"
                description="Use {0} for Song Title/ID and {1} for remaining time."
                disabled={!settings.messageEnabled}
                minRows={2}
                value={settings.message}
                onChange={(e) => setDraftSettings({ ...settings, message: e.currentTarget.value })}
              />
            </Stack>
          </SimpleGrid>

          <Group>
            <Button
              size="xs"
              leftSection={<Save size={14} />}
              loading={saveSettingsMutation.isPending}
              onClick={() => saveSettingsMutation.mutate(settings)}
            >
              Save Settings
            </Button>
          </Group>
        </Stack>
      </Card>

      <Card withBorder className="ptb-surface" padding="md">
        <Stack gap="sm">
          <Title order={5}>Add Manual Song Cooldown</Title>
          <SimpleGrid cols={{ base: 1, sm: 2, md: 4 }} spacing="sm">
            <TextInput
              size="xs"
              label="YouTube URL or Video ID"
              value={songInput}
              onChange={(e) => setSongInput(e.currentTarget.value)}
            />
            <TextInput
              size="xs"
              label="Title (optional)"
              value={title}
              onChange={(e) => setTitle(e.currentTarget.value)}
            />
            <NumberInput
              size="xs"
              label="Minutes"
              min={1}
              max={10080}
              allowDecimal={false}
              value={durationMinutes}
              onChange={(v) => setDurationMinutes(typeof v === 'number' && v >= 1 ? Math.trunc(v) : 60)}
            />
            <Group align="flex-end">
              <Button
                size="xs"
                color="ptbWarning"
                leftSection={<Clock size={14} />}
                loading={addMutation.isPending}
                disabled={!songInput.trim()}
                onClick={() => addMutation.mutate()}
                fullWidth
              >
                Add Cooldown
              </Button>
            </Group>
          </SimpleGrid>
        </Stack>
      </Card>

      <Card withBorder className="ptb-surface" padding="md">
        <Stack gap="sm">
          <Group justify="space-between" align="center" wrap="wrap" gap="xs">
            <Title order={5}>Active Song Cooldowns ({query.data?.activeCooldowns.length ?? 0})</Title>
            <Group gap="xs" wrap="wrap">
              <TextInput
                size="xs"
                placeholder="Search cooldowns..."
                leftSection={<Search size={14} />}
                value={search}
                onChange={(e) => setSearch(e.currentTarget.value)}
              />
              <Button
                size="xs"
                variant="outline"
                color="ptbError"
                disabled={(query.data?.activeCooldowns.length ?? 0) === 0}
                loading={clearAllMutation.isPending}
                onClick={() => setConfirmClearAllOpen(true)}
              >
                Clear All
              </Button>
              <ActionIcon variant="subtle" onClick={() => void query.refetch()} aria-label="Refresh cooldowns">
                <RefreshCw size={16} />
              </ActionIcon>
            </Group>
          </Group>

          {filtered.length === 0 ? (
            <Alert color="ptbInfo">No active song cooldowns.</Alert>
          ) : (
            <Table.ScrollContainer minWidth={620}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Title</Table.Th>
                    <Table.Th>Song ID</Table.Th>
                    <Table.Th>Time Remaining</Table.Th>
                    <Table.Th>Expires At</Table.Th>
                    <Table.Th>Added By</Table.Th>
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {filtered.map((item) => (
                    <Table.Tr key={item.id}>
                      <Table.Td>{item.title || item.songId}</Table.Td>
                      <Table.Td>
                        <Anchor href={`https://youtu.be/${item.songId}`} target="_blank" rel="noreferrer" size="xs">
                          {item.songId}
                        </Anchor>
                      </Table.Td>
                      <Table.Td>
                        <Badge size="xs" color="ptbWarning" variant="light">
                          {formatTimeRemaining(item.cooldownExpiresAtUtc)}
                        </Badge>
                      </Table.Td>
                      <Table.Td><Text size="xs" c="dimmed">{formatLocalDateTime(item.cooldownExpiresAtUtc)}</Text></Table.Td>
                      <Table.Td><Text size="xs">{item.addedBy}</Text></Table.Td>
                      <Table.Td ta="right">
                        <Tooltip label="Clear cooldown">
                          <ActionIcon
                            color="ptbError"
                            variant="subtle"
                            onClick={() => clearOneMutation.mutate(item.songId)}
                            aria-label={`Clear cooldown for ${item.songId}`}
                          >
                            <Trash2 size={15} />
                          </ActionIcon>
                        </Tooltip>
                      </Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
          )}
        </Stack>
      </Card>

      <Modal opened={confirmClearAllOpen} onClose={() => setConfirmClearAllOpen(false)} title="Clear All Song Cooldowns" centered>
        <Stack gap="md">
          <Text size="sm">Are you sure you want to clear all active song cooldowns?</Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setConfirmClearAllOpen(false)}>Cancel</Button>
            <Button color="ptbError" loading={clearAllMutation.isPending} onClick={() => clearAllMutation.mutate()}>Clear All</Button>
          </Group>
        </Stack>
      </Modal>
    </Stack>
  );
}
