import {
  Badge,
  Button,
  Divider,
  Group,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Text,
  TextInput,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import { ExternalLink, Flame, Play, Save, Square } from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import type { DropGameSoundConfigDto } from '../../../api/gamesAdminApi';
import {
  saveFishingOverlaySettings,
  startFishingFrenzy,
  stopFishingFrenzy,
  testOverlayPreset,
  type FishingFrenzyStateDto,
  type FishingOverlayDisplaySettingsDto,
  type FishingSettingsDto,
  type FishTypeAdminDto,
} from '../../../api/fishingAdminApi';
import { dbToGain, gainToDb } from '../games/shared/audioDecibels';
import { DecibelVolumeSlider } from '../games/shared/DecibelVolumeSlider';
import { DropGameSoundEditor } from '../games/shared/DropGameSoundEditor';

interface FishingOverlayFrenzyTabProps {
  settings: FishingSettingsDto;
  overlayDisplay: FishingOverlayDisplaySettingsDto;
  overlayKey: string;
  activeFrenzy?: FishingFrenzyStateDto | null;
  fishTypes: FishTypeAdminDto[];
  onRefresh: () => void;
}

const DEFAULT_SOUND: DropGameSoundConfigDto = {
  enabled: true,
  audioFile: '',
  volume: 80,
  volumeDb: null,
};

export function FishingOverlayFrenzyTab({
  settings,
  overlayDisplay,
  overlayKey,
  activeFrenzy,
  fishTypes,
  onRefresh,
}: FishingOverlayFrenzyTabProps) {
  const [nowMs, setNowMs] = useState(() => Date.now());
  const frenzyEndsMs = activeFrenzy ? Date.parse(activeFrenzy.endsAtUtc) : Number.NaN;
  useEffect(() => {
    if (!Number.isFinite(frenzyEndsMs)) return undefined;
    const delay = frenzyEndsMs - Date.now();
    if (delay <= 0) return undefined;
    const timer = window.setTimeout(() => {
      setNowMs(Date.now());
      onRefresh();
    }, delay + 250);
    return () => window.clearTimeout(timer);
  }, [frenzyEndsMs, onRefresh]);
  const liveFrenzy =
    activeFrenzy && (!Number.isFinite(frenzyEndsMs) || frenzyEndsMs > nowMs) ? activeFrenzy : null;

  const [frenzyName, setFrenzyName] = useState('Golden Hour Frenzy');
  const [frenzyMinutes, setFrenzyMinutes] = useState<number | string>(10);
  const [frenzyMultiplier, setFrenzyMultiplier] = useState<number | string>(2.0);
  const [frenzyCategory, setFrenzyCategory] = useState<string | null>(null);

  const [displayDurationMs, setDisplayDurationMs] = useState<number>(settings.displayDurationMs);
  const [enableCastAnimation, setEnableCastAnimation] = useState<boolean>(
    settings.enableCastAnimation,
  );
  const [castAnimationMs, setCastAnimationMs] = useState<number>(settings.castAnimationMs);
  const [soundEnabled, setSoundEnabled] = useState<boolean>(settings.soundEnabled);
  const [soundVolumeDb, setSoundVolumeDb] = useState<number>(gainToDb(settings.soundVolume ?? 0.8));
  const [displayDraft, setDisplayDraft] = useState<FishingOverlayDisplaySettingsDto>(overlayDisplay);

  const allCategories = useMemo(() => {
    const set = new Set<string>();
    for (const f of fishTypes) {
      for (const c of f.categories) {
        if (c.trim()) set.add(c.trim());
      }
    }
    return Array.from(set).sort((a, b) => a.localeCompare(b));
  }, [fishTypes]);

  const presetMutation = useMutation({
    mutationFn: testOverlayPreset,
    onSuccess: (_, preset) =>
      notifications.show({
        color: 'ptbInfo',
        message: `Queued '${preset}' test event for the Fishing overlay.`,
      }),
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Overlay test failed.',
      }),
  });

  const startFrenzyMutation = useMutation({
    mutationFn: () =>
      startFishingFrenzy({
        name: frenzyName.trim() || 'Fishing Frenzy',
        durationMinutes:
          typeof frenzyMinutes === 'number'
            ? frenzyMinutes
            : Number.parseInt(String(frenzyMinutes), 10) || 10,
        rarityMultiplier:
          typeof frenzyMultiplier === 'number'
            ? frenzyMultiplier
            : Number.parseFloat(String(frenzyMultiplier)) || 2.0,
        targetCategory: frenzyCategory,
      }),
    onSuccess: (state) => {
      notifications.show({
        color: 'ptbSuccess',
        message: `Started frenzy '${state.name}'!`,
      });
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to start frenzy.',
      }),
  });

  const stopFrenzyMutation = useMutation({
    mutationFn: stopFishingFrenzy,
    onSuccess: () => {
      notifications.show({ color: 'ptbWarning', message: 'Fishing frenzy stopped.' });
      onRefresh();
    },
    onError: (err) => {
      onRefresh();
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to stop frenzy.',
      });
    },
  });

  const saveOverlayMutation = useMutation({
    mutationFn: () =>
      saveFishingOverlaySettings({
        displayDurationMs,
        enableCastAnimation,
        castAnimationMs,
        soundEnabled,
        soundVolume: dbToGain(soundVolumeDb),
        overlayDisplay: displayDraft,
      }),
    onSuccess: () => {
      notifications.show({ color: 'ptbSuccess', message: 'Overlay & audio settings saved.' });
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to save overlay settings.',
      }),
  });

  const fishingOverlayUrl = overlayKey
    ? `/fishing.html?key=${encodeURIComponent(overlayKey)}`
    : '/fishing.html';

  const patchSound = (
    key:
      | 'castSound'
      | 'biteSound'
      | 'catchCommonSound'
      | 'catchRareSound'
      | 'catchLegendarySound'
      | 'accidentSound'
      | 'frenzySound',
    next: DropGameSoundConfigDto,
  ) => {
    setDisplayDraft((prev) => ({ ...prev, [key]: next }));
  };

  return (
    <Stack gap="md">
      {/* Live Preview & Frenzy Control */}
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Group justify="space-between" align="center" wrap="wrap" gap="xs">
            <Text fw={700} size="sm">Overlay Live Preview & Frenzy Control</Text>
            <Group gap="xs">
              <Button
                component="a"
                href={fishingOverlayUrl}
                target="_blank"
                rel="noreferrer"
                size="xs"
                variant="outline"
                rightSection={<ExternalLink size={12} />}
              >
                Open Fishing Overlay
              </Button>
              <Button
                component="a"
                href="/fishing-tournaments.html"
                target="_blank"
                rel="noreferrer"
                size="xs"
                variant="outline"
                rightSection={<ExternalLink size={12} />}
              >
                Open Tournament Overlay
              </Button>
            </Group>
          </Group>

          <Group gap="xs" wrap="wrap">
            <Button
              size="xs"
              variant="light"
              leftSection={<Play size={12} />}
              disabled={presetMutation.isPending}
              onClick={() => presetMutation.mutate('common')}
            >
              Test Common Catch
            </Button>
            <Button
              size="xs"
              variant="light"
              color="yellow"
              leftSection={<Play size={12} />}
              disabled={presetMutation.isPending}
              onClick={() => presetMutation.mutate('legendary')}
            >
              Test Legendary + New Dex + PB
            </Button>
            <Button
              size="xs"
              variant="light"
              color="cyan"
              leftSection={<Play size={12} />}
              disabled={presetMutation.isPending}
              onClick={() => presetMutation.mutate('multicast')}
            >
              Test 3x Multi-Cast Combo
            </Button>
            <Button
              size="xs"
              variant="light"
              color="teal"
              leftSection={<Play size={12} />}
              disabled={presetMutation.isPending}
              onClick={() => presetMutation.mutate('doublecatch')}
            >
              Test Double Catch
            </Button>
            <Button
              size="xs"
              variant="light"
              color="grape"
              leftSection={<Play size={12} />}
              disabled={presetMutation.isPending}
              onClick={() => presetMutation.mutate('predator')}
            >
              Test Predator
            </Button>
            <Button
              size="xs"
              variant="light"
              color="ptbError"
              leftSection={<Play size={12} />}
              disabled={presetMutation.isPending}
              onClick={() => presetMutation.mutate('rodsnap')}
            >
              Test Rod Snap Accident
            </Button>
          </Group>

          <Divider label="Fishing Frenzy" labelPosition="left" />

          {liveFrenzy && (
            <Group justify="space-between" align="center" wrap="wrap">
              <Badge size="md" color="ptbWarning" variant="light" leftSection={<Flame size={13} />}>
                ACTIVE: {liveFrenzy.name} ({liveFrenzy.rarityMultiplier}x Rarity
                {liveFrenzy.targetCategory ? ` · ${liveFrenzy.targetCategory}` : ''})
              </Badge>
              <Button
                size="xs"
                color="ptbError"
                leftSection={<Square size={12} />}
                loading={stopFrenzyMutation.isPending}
                disabled={stopFrenzyMutation.isPending}
                onClick={() => stopFrenzyMutation.mutate()}
              >
                Stop Frenzy
              </Button>
            </Group>
          )}

          <Group align="flex-end" gap="xs" wrap="wrap">
            <TextInput
              size="xs"
              label="Frenzy Name"
              value={frenzyName}
              onChange={(e) => setFrenzyName(e.currentTarget.value)}
              style={{ flex: 2, minWidth: 180 }}
            />
            <NumberInput
              size="xs"
              label="Minutes"
              min={1}
              max={180}
              allowDecimal={false}
              value={frenzyMinutes}
              onChange={setFrenzyMinutes}
              w={95}
            />
            <NumberInput
              size="xs"
              label="Multiplier"
              min={1.0}
              max={10.0}
              step={0.25}
              decimalScale={2}
              suffix="x"
              value={frenzyMultiplier}
              onChange={setFrenzyMultiplier}
              w={105}
            />
            <Select
              size="xs"
              label="Target Category (optional)"
              clearable
              placeholder="None (All Fish)"
              data={allCategories}
              value={frenzyCategory}
              onChange={setFrenzyCategory}
              w={190}
            />
            <Button
              size="xs"
              color="ptbWarning"
              leftSection={<Flame size={13} />}
              loading={startFrenzyMutation.isPending}
              disabled={!frenzyName.trim() || startFrenzyMutation.isPending}
              onClick={() => startFrenzyMutation.mutate()}
            >
              Start Frenzy
            </Button>
          </Group>
        </Stack>
      </Paper>

      {/* Overlay Display, Animation & Audio */}
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="md">
          <Group justify="space-between" align="center" wrap="wrap">
            <Text fw={700} size="sm">Overlay Display, Animation & Sound Overrides</Text>
            <Button
              size="xs"
              leftSection={<Save size={13} />}
              loading={saveOverlayMutation.isPending}
              disabled={saveOverlayMutation.isPending}
              onClick={() => saveOverlayMutation.mutate()}
            >
              Save Overlay & Audio Settings
            </Button>
          </Group>

          <SimpleGrid cols={{ base: 1, sm: 2, md: 4 }} spacing="sm">
            <NumberInput
              size="xs"
              label="Display Duration (ms)"
              min={1000}
              max={30000}
              step={500}
              allowDecimal={false}
              value={displayDurationMs}
              onChange={(v) => typeof v === 'number' && setDisplayDurationMs(v)}
            />
            <NumberInput
              size="xs"
              label="Cast Animation (ms)"
              min={500}
              max={5000}
              step={100}
              allowDecimal={false}
              value={castAnimationMs}
              onChange={(v) => typeof v === 'number' && setCastAnimationMs(v)}
            />
            <Switch
              mt="lg"
              size="xs"
              label="Enable Cast Animation"
              checked={enableCastAnimation}
              onChange={(e) => setEnableCastAnimation(e.currentTarget.checked)}
            />
            <Switch
              mt="lg"
              size="xs"
              label="Sound Enabled"
              checked={soundEnabled}
              onChange={(e) => setSoundEnabled(e.currentTarget.checked)}
            />
          </SimpleGrid>

          <DecibelVolumeSlider
            label="Custom Fish Volume"
            valueDb={soundVolumeDb}
            onChange={setSoundVolumeDb}
          />

          <Divider label="Banner & Reminder Visibility" labelPosition="left" />

          <SimpleGrid cols={{ base: 1, sm: 2, md: 3 }} spacing="sm">
            <Select
              size="xs"
              label="Frenzy Banner Mode"
              allowDeselect={false}
              data={['Auto', 'OnCast', 'Periodic', 'Always', 'Hidden']}
              value={displayDraft.frenzyBannerMode}
              onChange={(v) => v && setDisplayDraft((p) => ({ ...p, frenzyBannerMode: v }))}
            />
            <Select
              size="xs"
              label="Tournament Overlay Mode"
              allowDeselect={false}
              data={['Auto', 'OnCast', 'Periodic', 'Always']}
              value={displayDraft.tournamentOverlayMode}
              onChange={(v) => v && setDisplayDraft((p) => ({ ...p, tournamentOverlayMode: v }))}
            />
            <NumberInput
              size="xs"
              label="Auto Always Threshold (min)"
              min={1}
              max={120}
              allowDecimal={false}
              value={displayDraft.autoAlwaysThresholdMinutes}
              onChange={(v) =>
                typeof v === 'number' &&
                setDisplayDraft((p) => ({ ...p, autoAlwaysThresholdMinutes: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Frenzy Reminder Interval (min)"
              min={1}
              max={60}
              allowDecimal={false}
              value={displayDraft.frenzyReminderIntervalMinutes}
              onChange={(v) =>
                typeof v === 'number' &&
                setDisplayDraft((p) => ({ ...p, frenzyReminderIntervalMinutes: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Frenzy Reminder Duration (sec)"
              min={5}
              max={60}
              allowDecimal={false}
              value={displayDraft.frenzyReminderDurationSeconds}
              onChange={(v) =>
                typeof v === 'number' &&
                setDisplayDraft((p) => ({ ...p, frenzyReminderDurationSeconds: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Tournament Reminder Interval (min)"
              min={1}
              max={60}
              allowDecimal={false}
              value={displayDraft.tournamentReminderIntervalMinutes}
              onChange={(v) =>
                typeof v === 'number' &&
                setDisplayDraft((p) => ({ ...p, tournamentReminderIntervalMinutes: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Tournament Reminder Duration (sec)"
              min={5}
              max={60}
              allowDecimal={false}
              value={displayDraft.tournamentReminderDurationSeconds}
              onChange={(v) =>
                typeof v === 'number' &&
                setDisplayDraft((p) => ({ ...p, tournamentReminderDurationSeconds: v }))
              }
            />
          </SimpleGrid>

          <Divider label="Fishing Sound Effects" labelPosition="left" />

          <SimpleGrid cols={{ base: 1, lg: 2 }} spacing="sm">
            <DropGameSoundEditor
              title="Cast Sound"
              soundConfig={displayDraft.castSound ?? DEFAULT_SOUND}
              onSoundConfigChange={(next) => patchSound('castSound', next)}
              entityKey="fishing-sfx-cast"
            />
            <DropGameSoundEditor
              title="Bite Sound"
              soundConfig={displayDraft.biteSound ?? DEFAULT_SOUND}
              onSoundConfigChange={(next) => patchSound('biteSound', next)}
              entityKey="fishing-sfx-bite"
            />
            <DropGameSoundEditor
              title="Catch (Common / Uncommon)"
              soundConfig={displayDraft.catchCommonSound ?? DEFAULT_SOUND}
              onSoundConfigChange={(next) => patchSound('catchCommonSound', next)}
              entityKey="fishing-sfx-common"
            />
            <DropGameSoundEditor
              title="Catch (Rare / Epic)"
              soundConfig={displayDraft.catchRareSound ?? DEFAULT_SOUND}
              onSoundConfigChange={(next) => patchSound('catchRareSound', next)}
              entityKey="fishing-sfx-rare"
            />
            <DropGameSoundEditor
              title="Catch (Legendary / Mythical)"
              soundConfig={displayDraft.catchLegendarySound ?? DEFAULT_SOUND}
              onSoundConfigChange={(next) => patchSound('catchLegendarySound', next)}
              entityKey="fishing-sfx-legendary"
            />
            <DropGameSoundEditor
              title="Accident Sound"
              soundConfig={displayDraft.accidentSound ?? DEFAULT_SOUND}
              onSoundConfigChange={(next) => patchSound('accidentSound', next)}
              entityKey="fishing-sfx-accident"
            />
            <DropGameSoundEditor
              title="Frenzy Sound"
              soundConfig={displayDraft.frenzySound ?? DEFAULT_SOUND}
              onSoundConfigChange={(next) => patchSound('frenzySound', next)}
              entityKey="fishing-sfx-frenzy"
            />
          </SimpleGrid>
        </Stack>
      </Paper>
    </Stack>
  );
}
