import {
  ActionIcon,
  Button,
  ColorInput,
  Grid,
  Group,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Tabs,
  Text,
  TextInput,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import {
  Grid3x3,
  Plus,
  RotateCcw,
  Settings,
  Sparkles,
  Trash2,
  Trophy,
  Volume2,
  Zap,
} from 'lucide-react';
import { useRef, useState } from 'react';
import {
  fetchDefaultPlinkoBuckets,
  fetchPlinkoState,
  resetPlinkoSettings,
  runPlinkoTest,
  savePlinkoSettings,
  type PlinkoBucketDto,
  type PlinkoGameSettingsDto,
} from '../../../api/dropGamesApi';
import type { DropGameSoundConfigDto } from '../../../api/gamesAdminApi';
import { ConfirmResetDefaultsModal } from './shared/ConfirmResetDefaultsModal';
import { DropGameAudioPanel, type DropGameSoundItemSpec } from './shared/DropGameAudioPanel';
import { DropGameLiveTesterCard } from './shared/DropGameLiveTesterCard';
import { DropGameSessionDisplayPanel } from './shared/DropGameSessionDisplayPanel';
import { GameOutcomeAutomationPanel } from './shared/GameOutcomeAutomationPanel';
import { GameSessionMessageSettings } from './shared/GameSessionMessageSettings';
import { OverlayGameLayout } from './shared/OverlayGameLayout';
import { useDropGameEditorState } from './shared/useDropGameEditorState';

const PLINKO_SOUNDS: DropGameSoundItemSpec[] = [
  { key: 'startSound', title: 'Round Start Sound', helperText: 'Plays immediately when a Plinko round begins' },
  { key: 'endSound', title: 'Round End Sound', helperText: 'Plays immediately when a Plinko round finishes' },
  { key: 'dropSound', title: 'Token Drop Sound', helperText: 'Plays when a viewer drops a Plinko token into the board' },
  { key: 'winSound', title: 'Winning Bucket Sound', helperText: 'Plays when a token lands into any winning bucket' },
  { key: 'pegCollisionSound', title: 'Peg Collision Bounce Sound', helperText: 'Plays when a Plinko token bounces off a board peg' },
];

export function PlinkoBouncePage() {
  const [activeTab, setActiveTab] = useState<string | null>('gameplay');
  const [resettingBuckets, setResettingBuckets] = useState(false);
  const bucketEditRevRef = useRef(0);

  const editor = useDropGameEditorState<PlinkoGameSettingsDto>({
    queryKey: 'admin-drop-plinko',
    gameTitle: 'Plinko Bounce',
    fetchState: fetchPlinkoState,
    saveSettings: savePlinkoSettings,
    resetSettings: resetPlinkoSettings,
    runTest: runPlinkoTest,
  });

  const s = editor.settings;
  const themes = editor.data?.themes ?? [];
  const overlayUrl = editor.data?.overlayKey
    ? `/plinko.html?key=${encodeURIComponent(editor.data.overlayKey)}`
    : undefined;

  const updateBucket = (idx: number, patch: Partial<PlinkoBucketDto>) => {
    if (!s) return;
    bucketEditRevRef.current += 1;
    const next = s.buckets.map((b, i) => (i === idx ? { ...b, ...patch } : b));
    editor.patchSettings({ buckets: next });
  };

  const addBucket = () => {
    if (!s) return;
    bucketEditRevRef.current += 1;
    editor.patchSettings({
      buckets: [
        ...s.buckets,
        { label: '100 PTS', score: 100, isWin: true, color: '#3B82F6', weight: 15 },
      ],
    });
  };

  const removeBucket = (idx: number) => {
    if (!s || s.buckets.length <= 2) return;
    bucketEditRevRef.current += 1;
    editor.patchSettings({ buckets: s.buckets.filter((_, i) => i !== idx) });
  };

  const resetBuckets = async () => {
    const startRev = bucketEditRevRef.current;
    setResettingBuckets(true);
    try {
      const defaults = await fetchDefaultPlinkoBuckets();
      if (bucketEditRevRef.current === startRev) {
        editor.patchSettings({ buckets: defaults });
      }
    } catch (err) {
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to load default buckets.',
      });
    } finally {
      setResettingBuckets(false);
    }
  };

  const totalWeight = s
    ? Math.max(1, s.buckets.reduce((sum, b) => sum + Math.max(1, b.weight), 0))
    : 1;

  const renderLiveTester = () =>
    s ? (
      <DropGameLiveTesterCard
        title="Test Plinko Bounce Live"
        username={editor.testUsername}
        onUsernameChange={editor.setTestUsername}
        emoteInput={editor.testEmoteInput}
        onEmoteInputChange={editor.setTestEmoteInput}
        gameEnabled={s.gameEnabled}
        defaultDurationSeconds={s.defaultSessionDurationSeconds}
        busy={editor.busy}
        onStartRound={() => editor.triggerTest({ action: 'start-session' })}
        onStopRound={() => editor.triggerTest({ action: 'stop-session' })}
      >
        <Button size="xs" color="ptbSecondary" leftSection={<Grid3x3 size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'drop' })}>
          Launch Test Plinko Token (Weighted Random)
        </Button>
        <Button size="xs" variant="outline" color="ptbSuccess" leftSection={<Trophy size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'jackpot' })}>
          Launch Guaranteed Winning Bucket Token
        </Button>
      </DropGameLiveTesterCard>
    ) : null;

  return (
    <OverlayGameLayout
      helpTopic="plinko-game"
      title="Plinko Bounce"
      description="Peg board drop game with dynamic physics, customizable prize buckets, sound effects, and win actions."
      icon={<Grid3x3 size={26} color="var(--ptb-primary)" />}
      featureEnabled={editor.data?.dropGamesEnabled ?? true}
      isLoading={editor.query.isLoading}
      error={editor.query.isError && !editor.query.data ? (editor.query.error instanceof Error ? editor.query.error.message : 'Failed to load Plinko settings.') : null}
      onRetry={() => void editor.query.refetch()}
      overlayUrl={overlayUrl}
      onSave={editor.saveNow}
      saving={editor.saving}
      saveDisabled={!s || editor.busy}
      saveLabel="Save All Settings"
      headerActions={
        s && (
          <>
            <Switch
              size="sm"
              label="Enable Plinko Bounce"
              checked={s.gameEnabled}
              onChange={(e) => editor.patchSettings({ gameEnabled: e.currentTarget.checked })}
            />
            <Button
              size="sm"
              variant="outline"
              color="ptbWarning"
              leftSection={<RotateCcw size={14} />}
              onClick={() => editor.setResetConfirmOpen(true)}
            >
              Reset to Defaults
            </Button>
          </>
        )
      }
    >
      {s && (
        <Tabs value={activeTab} onChange={setActiveTab}>
          <Tabs.List mb="md">
            <Tabs.Tab value="gameplay" leftSection={<Settings size={14} />}>Board &amp; Buckets</Tabs.Tab>
            <Tabs.Tab value="session" leftSection={<Sparkles size={14} />}>Session &amp; Display</Tabs.Tab>
            <Tabs.Tab value="audio" leftSection={<Volume2 size={14} />}>Audio &amp; Sound Effects</Tabs.Tab>
            <Tabs.Tab value="automation" leftSection={<Zap size={14} />}>Automation &amp; Messages</Tabs.Tab>
          </Tabs.List>

          <Tabs.Panel value="gameplay">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <Stack gap="md">
                  <Paper withBorder p="md" radius="sm" className="ptb-surface">
                    <Stack gap="sm">
                      <Text fw={700} size="sm">Plinko Board &amp; Physics Settings</Text>
                      <Select
                        label="Active Theme"
                        data={themes.map((t) => ({ value: t.id, label: `${t.name} ${t.isStock ? '(Seasonal Stock)' : '(Custom)'}` }))}
                        value={s.activeThemeId}
                        onChange={(v) => v && editor.patchSettings({ activeThemeId: v })}
                      />
                      <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
                        <NumberInput
                          label="Peg Rows (4 - 14)"
                          description="Default: 4"
                          min={4}
                          max={14}
                          allowDecimal={false}
                          value={s.rowCount}
                          onChange={(v) => typeof v === 'number' && editor.patchSettings({ rowCount: v })}
                        />
                        <NumberInput
                          label="Peg Radius (4 - 30px)"
                          description="Default: 12px"
                          min={4}
                          max={30}
                          allowDecimal={false}
                          value={s.pegRadius}
                          onChange={(v) => typeof v === 'number' && editor.patchSettings({ pegRadius: v })}
                        />
                        <NumberInput
                          label="Peg Transparency (0 - 100%)"
                          description="100% = fully visible"
                          min={0}
                          max={100}
                          step={5}
                          allowDecimal={false}
                          value={s.pegTransparency}
                          onChange={(v) => typeof v === 'number' && editor.patchSettings({ pegTransparency: v })}
                        />
                      </SimpleGrid>
                      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                        <NumberInput
                          label="Puck Radius (10 - 50px)"
                          description="Player token avatar size (default 36px)"
                          min={10}
                          max={50}
                          allowDecimal={false}
                          value={s.puckRadius}
                          onChange={(v) => typeof v === 'number' && editor.patchSettings({ puckRadius: v })}
                        />
                        <NumberInput
                          label="Bucket Divider Height (60 - 220px)"
                          description="Height of bottom slot dividers (default 120px)"
                          min={60}
                          max={220}
                          step={5}
                          allowDecimal={false}
                          value={s.bucketHeight}
                          onChange={(v) => typeof v === 'number' && editor.patchSettings({ bucketHeight: v })}
                        />
                      </SimpleGrid>
                      <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
                        <NumberInput
                          label="Gravity (0.1 - 10.0)"
                          description="1.0 = Standard fall speed"
                          min={0.1}
                          max={10}
                          step={0.1}
                          value={s.gravity}
                          onChange={(v) => typeof v === 'number' && editor.patchSettings({ gravity: v })}
                        />
                        <NumberInput
                          label="Bounciness (0.1 - 5.0)"
                          description="Peg & token bounce elasticity"
                          min={0.1}
                          max={5}
                          step={0.05}
                          value={s.bounciness}
                          onChange={(v) => typeof v === 'number' && editor.patchSettings({ bounciness: v })}
                        />
                        <NumberInput
                          label="Mass (0.1 - 10.0)"
                          description="Token weight during collisions"
                          min={0.1}
                          max={10}
                          step={0.1}
                          value={s.mass}
                          onChange={(v) => typeof v === 'number' && editor.patchSettings({ mass: v })}
                        />
                      </SimpleGrid>
                    </Stack>
                  </Paper>

                  <Paper withBorder p="md" radius="sm" className="ptb-surface">
                    <Stack gap="sm">
                      <Group justify="space-between" align="center" wrap="wrap" gap="xs">
                        <Text fw={700} size="sm">Prize Buckets ({s.buckets.length})</Text>
                        <Group gap="xs">
                          <Button size="compact-xs" variant="outline" loading={resettingBuckets} onClick={() => void resetBuckets()}>
                            Reset Default Buckets
                          </Button>
                          <Button size="compact-xs" leftSection={<Plus size={13} />} onClick={addBucket}>
                            Add Bucket
                          </Button>
                        </Group>
                      </Group>

                      <Stack gap="xs">
                        {s.buckets.map((bucket, idx) => {
                          const pct = ((Math.max(1, bucket.weight) * 100) / totalWeight).toFixed(1);
                          return (
                            <Paper key={idx} withBorder p="xs" radius="sm">
                              <Grid gap="xs" align="flex-end">
                                <Grid.Col span={{ base: 12, sm: 3 }}>
                                  <TextInput
                                    size="xs"
                                    label="Bucket Label"
                                    value={bucket.label}
                                    onChange={(e) => updateBucket(idx, { label: e.currentTarget.value })}
                                  />
                                </Grid.Col>
                                <Grid.Col span={{ base: 6, sm: 2 }}>
                                  <NumberInput
                                    size="xs"
                                    label="Score"
                                    allowDecimal={false}
                                    value={bucket.score}
                                    onChange={(v) => typeof v === 'number' && updateBucket(idx, { score: v })}
                                  />
                                </Grid.Col>
                                <Grid.Col span={{ base: 6, sm: 2 }}>
                                  <NumberInput
                                    size="xs"
                                    label={`Weight (${pct}%)`}
                                    min={1}
                                    max={1000}
                                    allowDecimal={false}
                                    value={bucket.weight}
                                    onChange={(v) => typeof v === 'number' && updateBucket(idx, { weight: v })}
                                  />
                                </Grid.Col>
                                <Grid.Col span={{ base: 6, sm: 2 }}>
                                  <ColorInput
                                    size="xs"
                                    label="Color"
                                    value={bucket.color}
                                    onChange={(v) => updateBucket(idx, { color: v })}
                                  />
                                </Grid.Col>
                                <Grid.Col span={{ base: 4, sm: 2 }}>
                                  <Switch
                                    size="xs"
                                    mb={4}
                                    label="Win"
                                    checked={bucket.isWin}
                                    onChange={(e) => updateBucket(idx, { isWin: e.currentTarget.checked })}
                                  />
                                </Grid.Col>
                                <Grid.Col span={{ base: 2, sm: 1 }}>
                                  <ActionIcon
                                    variant="subtle"
                                    color="ptbError"
                                    disabled={s.buckets.length <= 2}
                                    onClick={() => removeBucket(idx)}
                                    aria-label={`Delete bucket ${bucket.label}`}
                                  >
                                    <Trash2 size={15} />
                                  </ActionIcon>
                                </Grid.Col>
                              </Grid>
                            </Paper>
                          );
                        })}
                      </Stack>
                    </Stack>
                  </Paper>
                </Stack>
              </Grid.Col>
              <Grid.Col span={{ base: 12, md: 5 }}>{renderLiveTester()}</Grid.Col>
            </Grid>
          </Tabs.Panel>

          <Tabs.Panel value="session">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <DropGameSessionDisplayPanel
                  gameName="Plinko Bounce"
                  commandPrefix="!plinko"
                  entryNoun="Drops"
                  countLabel="Show Tokens Counter"
                  countFieldKey="showTokenCount"
                  settings={s}
                  onChange={editor.patchSettings}
                  showPlinkoExtras
                  maxHeaderYOffset={500}
                />
              </Grid.Col>
              <Grid.Col span={{ base: 12, md: 5 }}>{renderLiveTester()}</Grid.Col>
            </Grid>
          </Tabs.Panel>

          <Tabs.Panel value="audio">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <DropGameAudioPanel
                  title="Plinko Audio & Sound Effects"
                  description="Configure optional sounds for round events, drops, peg collisions, and winning buckets."
                  maxConcurrentSounds={s.maxConcurrentSounds}
                  onMaxConcurrentSoundsChange={(val) => editor.patchSettings({ maxConcurrentSounds: val })}
                  items={PLINKO_SOUNDS}
                  getSoundConfig={(key) => s[key] as DropGameSoundConfigDto}
                  onSoundConfigChange={(key, next) => editor.patchSettings({ [key]: next } as Partial<PlinkoGameSettingsDto>)}
                />
              </Grid.Col>
              <Grid.Col span={{ base: 12, md: 5 }}>{renderLiveTester()}</Grid.Col>
            </Grid>
          </Tabs.Panel>

          <Tabs.Panel value="automation">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, lg: 8 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <GameOutcomeAutomationPanel
                    defaultCommandName="plinko"
                    gameTitle="Plinko Bounce"
                    enabled={activeTab === 'automation'}
                  />
                </Paper>
              </Grid.Col>
              <Grid.Col span={{ base: 12, lg: 4 }}>
                <GameSessionMessageSettings value={s} onChange={editor.patchSettings} />
              </Grid.Col>
            </Grid>
          </Tabs.Panel>
        </Tabs>
      )}

      <ConfirmResetDefaultsModal
        opened={editor.resetConfirmOpen}
        title="Reset Plinko Settings to Defaults"
        message="Are you sure you want to reset all Plinko settings to defaults? Your custom bucket configurations will be reset."
        loading={editor.resetting}
        onCancel={() => editor.setResetConfirmOpen(false)}
        onConfirm={editor.resetNow}
      />
    </OverlayGameLayout>
  );
}
