import {
  Button,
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
} from '@mantine/core';
import {
  AlertTriangle,
  Cloud,
  Crosshair,
  Flame,
  RotateCcw,
  Settings,
  ShieldAlert,
  Sparkles,
  Volume2,
  Zap,
} from 'lucide-react';
import { useState } from 'react';
import {
  CRASH_LANDING_SCORE_OPTIONS,
  fetchBalloonState,
  resetBalloonSettings,
  runBalloonTest,
  saveBalloonSettings,
  type BalloonAscentGameSettingsDto,
} from '../../../api/dropGamesApi';
import type { DropGameSoundConfigDto } from '../../../api/gamesAdminApi';
import { MediaUrlPicker } from '../../../components/MediaUrlPicker';
import { ConfirmResetDefaultsModal } from './shared/ConfirmResetDefaultsModal';
import { DropGameAudioPanel, type DropGameSoundItemSpec } from './shared/DropGameAudioPanel';
import { DropGameLiveTesterCard } from './shared/DropGameLiveTesterCard';
import { DropGameSessionDisplayPanel } from './shared/DropGameSessionDisplayPanel';
import { GameOutcomeAutomationPanel } from './shared/GameOutcomeAutomationPanel';
import { GameSessionMessageSettings } from './shared/GameSessionMessageSettings';
import { OverlayGameLayout } from './shared/OverlayGameLayout';
import { useDropGameEditorState } from './shared/useDropGameEditorState';

const BALLOON_SOUNDS: DropGameSoundItemSpec[] = [
  { key: 'startSound', title: 'Round Start Sound', helperText: 'Plays immediately when a Balloon Ascent round begins' },
  { key: 'endSound', title: 'Round End Sound', helperText: 'Plays immediately when a Balloon Ascent round finishes' },
  { key: 'launchSound', title: 'Balloon Launch Sound', helperText: 'Plays when a balloon is launched into the sky' },
  { key: 'popSound', title: 'Balloon Pop Sound', helperText: 'Plays when a sharp hazard punctures a balloon' },
  { key: 'bonkSound', title: 'Heavy Impact / Bonk Sound', helperText: 'Plays when a heavy anvil debris strikes a balloon' },
  { key: 'nudgeSound', title: 'Light Nudge Sound', helperText: 'Plays when light debris bounces off a balloon' },
  { key: 'winSound', title: 'Cloud Landing Win Sound', helperText: 'Plays when a balloon reaches the cloud landing platform' },
];

export function BalloonAscentPage() {
  const [activeTab, setActiveTab] = useState<string | null>('gameplay');
  const editor = useDropGameEditorState<BalloonAscentGameSettingsDto>({
    queryKey: 'admin-drop-balloon',
    gameTitle: 'Balloon Ascent',
    fetchState: fetchBalloonState,
    saveSettings: saveBalloonSettings,
    resetSettings: resetBalloonSettings,
    runTest: runBalloonTest,
  });

  const s = editor.settings;
  const themes = editor.data?.themes ?? [];
  const overlayUrl = editor.data?.overlayKey
    ? `/balloon.html?key=${encodeURIComponent(editor.data.overlayKey)}`
    : undefined;

  const renderLiveTester = () =>
    s ? (
      <DropGameLiveTesterCard
        title="Live Balloon Ascent Tester"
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
        <Button size="xs" leftSection={<Cloud size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'ascent' })}>
          Launch Test Balloon Ascent
        </Button>
        <Button size="xs" variant="outline" color="ptbSuccess" leftSection={<Crosshair size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'bullseye' })}>
          Launch Guaranteed Center (100 pts) Ascent
        </Button>
        <Button size="xs" color="ptbWarning" leftSection={<AlertTriangle size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'hazard-wave' })}>
          Spawn Random Hazard Wave (6 Debris)
        </Button>
        <Button size="xs" color="ptbError" leftSection={<Flame size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'combo-dart' })}>
          Combo Test: Balloon Ascent + Dart Intercept
        </Button>
      </DropGameLiveTesterCard>
    ) : null;

  return (
    <OverlayGameLayout
      helpTopic="balloon-game"
      title="Balloon Ascent"
      description="Vertical ascent minigame with rising balloons, dynamic mid-air hazards, cloud landing platform, and secure client scoring."
      icon={<Cloud size={26} color="var(--ptb-primary)" />}
      featureEnabled={editor.data?.dropGamesEnabled ?? true}
      isLoading={editor.query.isLoading}
      error={editor.query.isError && !editor.query.data ? (editor.query.error instanceof Error ? editor.query.error.message : 'Failed to load Balloon settings.') : null}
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
              label="Enable Balloon Ascent"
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
            <Tabs.Tab value="gameplay" leftSection={<Settings size={14} />}>Cloud Platform &amp; Physics</Tabs.Tab>
            <Tabs.Tab value="hazards" leftSection={<ShieldAlert size={14} />}>Hazards &amp; Sabotage</Tabs.Tab>
            <Tabs.Tab value="session" leftSection={<Sparkles size={14} />}>Session &amp; Display</Tabs.Tab>
            <Tabs.Tab value="audio" leftSection={<Volume2 size={14} />}>Audio &amp; Sound Effects</Tabs.Tab>
            <Tabs.Tab value="automation" leftSection={<Zap size={14} />}>Automation &amp; Messages</Tabs.Tab>
          </Tabs.List>

          <Tabs.Panel value="gameplay">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="sm">
                    <Text fw={700} size="sm">Cloud Platform &amp; Flight Settings</Text>
                    <Select
                      label="Active Theme"
                      description="Select a stock seasonal theme or custom theme."
                      data={themes.map((t) => ({ value: t.id, label: `${t.name} ${t.isStock ? '(Seasonal Stock)' : '(Custom)'}` }))}
                      value={s.activeThemeId}
                      onChange={(v) => v && editor.patchSettings({ activeThemeId: v })}
                    />
                    <SimpleGrid cols={{ base: 1, sm: 2, lg: 4 }} spacing="sm">
                      <NumberInput
                        label="Cloud Width (%)"
                        description="Width (% of screen)"
                        min={5}
                        max={60}
                        step={1}
                        value={s.targetWidthPercent}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ targetWidthPercent: v })}
                      />
                      <NumberInput
                        label="Cloud Center X"
                        description="0.50 = Dead Center"
                        min={0.15}
                        max={0.85}
                        step={0.05}
                        value={s.targetCenterX}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ targetCenterX: v })}
                      />
                      <NumberInput
                        label="Cloud Speed (0 - 5)"
                        description="0.0 = Stationary"
                        min={0}
                        max={5}
                        step={0.1}
                        value={s.targetSpeed}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ targetSpeed: v })}
                      />
                      <NumberInput
                        label="Cloud Opacity"
                        description="0.1 to 1.0"
                        min={0.1}
                        max={1}
                        step={0.05}
                        value={s.targetAlpha}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ targetAlpha: v })}
                      />
                    </SimpleGrid>
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                      <NumberInput
                        label="Buoyancy / Rise Speed (0.1 - 10.0)"
                        description="1.0 = Standard rise speed"
                        min={0.1}
                        max={10}
                        step={0.1}
                        value={s.buoyancy}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ buoyancy: v })}
                      />
                      <NumberInput
                        label="Natural Sway Amount (0.0 - 5.0)"
                        description="Natural pendulum wobble during rise"
                        min={0}
                        max={5}
                        step={0.1}
                        value={s.swayAmount}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ swayAmount: v })}
                      />
                    </SimpleGrid>
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                      <NumberInput
                        label="Bounciness (0.1 - 5.0)"
                        description="Wall and balloon collision elasticity"
                        min={0.1}
                        max={5}
                        step={0.05}
                        value={s.bounciness}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ bounciness: v })}
                      />
                      <NumberInput
                        label="Mass (0.1 - 10.0)"
                        description="Higher mass resists downward knockbacks"
                        min={0.1}
                        max={10}
                        step={0.1}
                        value={s.mass}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ mass: v })}
                      />
                    </SimpleGrid>
                  </Stack>
                </Paper>
              </Grid.Col>
              <Grid.Col span={{ base: 12, md: 5 }}>{renderLiveTester()}</Grid.Col>
            </Grid>
          </Tabs.Panel>

          <Tabs.Panel value="hazards">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="sm">
                    <div>
                      <Text fw={700} size="sm">Falling Debris &amp; Hazard Mechanics</Text>
                      <Text size="xs" c="dimmed">
                        Hazards drop from the sky or fly laterally to disrupt rising balloons. Sharp darts can pop balloons into freefall.
                      </Text>
                    </div>

                    <Switch
                      label="Enable Mid-Air Hazards & Debris"
                      checked={s.enableHazards}
                      onChange={(e) => editor.patchSettings({ enableHazards: e.currentTarget.checked })}
                    />

                    {s.enableHazards && (
                      <>
                        <MediaUrlPicker
                          label="Default Hazard Emote or Image"
                          kind="image"
                          allowEmotes
                          placeholder="e.g. Kappa, dart, anvil, or image URL..."
                          helperText="Emote or custom image displayed for falling hazards."
                          value={s.defaultHazardEmote ?? ''}
                          onChange={(v) => editor.patchSettings({ defaultHazardEmote: v })}
                        />

                        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                          <Paper withBorder p="sm" radius="sm">
                            <Stack gap="xs">
                              <Group justify="space-between">
                                <Text size="xs" fw={700}>Darts (Sharp / Pop)</Text>
                                <Switch
                                  size="xs"
                                  color="ptbError"
                                  checked={s.enableDarts}
                                  onChange={(e) => editor.patchSettings({ enableDarts: e.currentTarget.checked })}
                                />
                              </Group>
                              <Text size="xs" c="dimmed">Punctures balloon on contact, sending player into freefall.</Text>
                              {s.enableDarts && (
                                <>
                                  <NumberInput
                                    size="xs"
                                    label="Pop Chance (0.0 - 1.0)"
                                    min={0}
                                    max={1}
                                    step={0.05}
                                    value={s.dartPopChance}
                                    onChange={(v) => typeof v === 'number' && editor.patchSettings({ dartPopChance: v })}
                                  />
                                  <MediaUrlPicker
                                    label="Dart Emote / Image"
                                    kind="image"
                                    allowEmotes
                                    value={s.defaultDartEmote ?? ''}
                                    onChange={(v) => editor.patchSettings({ defaultDartEmote: v })}
                                  />
                                </>
                              )}
                            </Stack>
                          </Paper>

                          <Paper withBorder p="sm" radius="sm">
                            <Stack gap="xs">
                              <Group justify="space-between">
                                <Text size="xs" fw={700}>Anvils (Heavy Push)</Text>
                                <Switch
                                  size="xs"
                                  color="ptbWarning"
                                  checked={s.enableAnvils}
                                  onChange={(e) => editor.patchSettings({ enableAnvils: e.currentTarget.checked })}
                                />
                              </Group>
                              <Text size="xs" c="dimmed">Heavy weight slams balloon downward without popping it.</Text>
                              {s.enableAnvils && (
                                <>
                                  <NumberInput
                                    size="xs"
                                    label="Push Force Multiplier"
                                    min={0.1}
                                    max={5}
                                    step={0.1}
                                    value={s.anvilKnockbackMultiplier}
                                    onChange={(v) => typeof v === 'number' && editor.patchSettings({ anvilKnockbackMultiplier: v })}
                                  />
                                  <MediaUrlPicker
                                    label="Anvil / Weight Emote / Image"
                                    kind="image"
                                    allowEmotes
                                    value={s.defaultAnvilEmote ?? ''}
                                    onChange={(v) => editor.patchSettings({ defaultAnvilEmote: v })}
                                  />
                                </>
                              )}
                            </Stack>
                          </Paper>

                          <Paper withBorder p="sm" radius="sm">
                            <Stack gap="xs">
                              <Group justify="space-between">
                                <Text size="xs" fw={700}>Nudges (Light Bump)</Text>
                                <Switch
                                  size="xs"
                                  color="ptbInfo"
                                  checked={s.enableNudges}
                                  onChange={(e) => editor.patchSettings({ enableNudges: e.currentTarget.checked })}
                                />
                              </Group>
                              <Text size="xs" c="dimmed">Light debris creates elastic bounce and slight altitude dip.</Text>
                              {s.enableNudges && (
                                <MediaUrlPicker
                                  label="Nudge Emote / Image"
                                  kind="image"
                                  allowEmotes
                                  value={s.defaultNudgeEmote ?? ''}
                                  onChange={(v) => editor.patchSettings({ defaultNudgeEmote: v })}
                                />
                              )}
                            </Stack>
                          </Paper>

                          <Paper withBorder p="sm" radius="sm">
                            <Stack gap="xs">
                              <Group justify="space-between">
                                <Text size="xs" fw={700}>Wind Gusts (Lateral Drift)</Text>
                                <Switch
                                  size="xs"
                                  color="ptbSecondary"
                                  checked={s.enableWindGusts}
                                  onChange={(e) => editor.patchSettings({ enableWindGusts: e.currentTarget.checked })}
                                />
                              </Group>
                              <Text size="xs" c="dimmed">Crosswind gust pushes the balloon horizontally left or right.</Text>
                              {s.enableWindGusts && (
                                <MediaUrlPicker
                                  label="Wind Gust Emote / Image"
                                  kind="image"
                                  allowEmotes
                                  value={s.defaultWindGustEmote ?? ''}
                                  onChange={(v) => editor.patchSettings({ defaultWindGustEmote: v })}
                                />
                              )}
                            </Stack>
                          </Paper>
                        </SimpleGrid>

                        <Select
                          label="Popped Balloon Score Outcome"
                          description="Score awarded when a balloon is popped by a sharp hazard"
                          data={CRASH_LANDING_SCORE_OPTIONS}
                          value={String(s.poppedScoreMode)}
                          onChange={(v) => v !== null && editor.patchSettings({ poppedScoreMode: Number.parseInt(v, 10) })}
                        />
                      </>
                    )}
                  </Stack>
                </Paper>
              </Grid.Col>
              <Grid.Col span={{ base: 12, md: 5 }}>{renderLiveTester()}</Grid.Col>
            </Grid>
          </Tabs.Panel>

          <Tabs.Panel value="session">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <DropGameSessionDisplayPanel
                  gameName="Balloon Ascent"
                  commandPrefix="!balloon"
                  entryNoun="Ascents"
                  countLabel="Show Balloon Count"
                  countFieldKey="showDropCount"
                  settings={s}
                  onChange={editor.patchSettings}
                />
              </Grid.Col>
              <Grid.Col span={{ base: 12, md: 5 }}>{renderLiveTester()}</Grid.Col>
            </Grid>
          </Tabs.Panel>

          <Tabs.Panel value="audio">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <DropGameAudioPanel
                  title="Balloon Audio & Sound Effects"
                  description="Configure optional sounds for round events, balloon launches, hazard impacts, and cloud landings."
                  maxConcurrentSounds={s.maxConcurrentSounds}
                  onMaxConcurrentSoundsChange={(val) => editor.patchSettings({ maxConcurrentSounds: val })}
                  items={BALLOON_SOUNDS}
                  getSoundConfig={(key) => s[key] as DropGameSoundConfigDto}
                  onSoundConfigChange={(key, next) => editor.patchSettings({ [key]: next } as Partial<BalloonAscentGameSettingsDto>)}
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
                    defaultCommandName="balloon"
                    gameTitle="Balloon Ascent"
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
        title="Reset Balloon Settings to Defaults"
        message="Are you sure you want to reset all Balloon Ascent settings to defaults?"
        loading={editor.resetting}
        onCancel={() => editor.setResetConfirmOpen(false)}
        onConfirm={editor.resetNow}
      />
    </OverlayGameLayout>
  );
}
