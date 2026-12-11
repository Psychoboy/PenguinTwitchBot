import {
  Button,
  Divider,
  Grid,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Slider,
  Stack,
  Switch,
  Tabs,
  Text,
} from '@mantine/core';
import {
  Crosshair,
  Disc,
  RotateCcw,
  Settings,
  Snowflake,
  Sparkles,
  Volume2,
  Zap,
} from 'lucide-react';
import { useState } from 'react';
import {
  COLLISION_MODE_OPTIONS,
  fetchCurlingState,
  resetCurlingSettings,
  runCurlingTest,
  saveCurlingSettings,
  SLIDE_DIRECTION_OPTIONS,
  STRIP_POSITION_OPTIONS,
  type CurlingGameSettingsDto,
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

const SCORING_TYPE_OPTIONS = [
  { value: '0', label: 'Curling House Rings (Button = 100 pts)' },
  { value: '1', label: 'Shuffleboard Zones (Apex = 30 pts, Kitchen = -10 pts)' },
];

const ICE_CONDITION_OPTIONS = [
  { value: '0', label: 'Normal Ice (Standard Drag)' },
  { value: '1', label: 'Slick Ice (-20% Drag, Longer Slides)' },
  { value: '2', label: 'Heavy Frost (+25% Drag, Shorter Slides)' },
  { value: '3', label: 'Cross-Drift (Lateral Drift Waves)' },
];

const TARGET_DISTANCE_MODES = [
  { value: '0', label: 'Fixed Distance' },
  { value: '1', label: 'Randomize Per Round (70% - 92%)' },
  { value: '2', label: 'Randomize Per Throw (68% - 92%)' },
];

const CURLING_SOUNDS: DropGameSoundItemSpec[] = [
  { key: 'startSound', title: 'Round Start Sound', helperText: 'Plays immediately when a Curling / Shuffleboard round begins' },
  { key: 'endSound', title: 'Round End Sound', helperText: 'Plays immediately when a Curling / Shuffleboard round finishes' },
  { key: 'slideSound', title: 'Stone Sliding Sound', helperText: 'Plays when a stone begins sliding down the sheet' },
  { key: 'sweepSound', title: 'Sweeping Sound', helperText: 'Plays rapid broom brush sweeps over the ice surface' },
  { key: 'hitSound', title: 'Stone Impact / Bonk Sound', helperText: 'Plays when two granite stones collide' },
  { key: 'scoreSound', title: 'Score Sound', helperText: 'Plays when a stone comes to rest in a scoring zone' },
  { key: 'winSound', title: 'Bullseye / Win Fanfare', helperText: 'Plays when a stone lands directly in the button or apex' },
  { key: 'foulSound', title: 'Foul / Miss / Out of Play Sound', helperText: 'Plays when a stone misses all scoring zones or slides out of bounds' },
];

export function CurlingGamePage() {
  const [activeTab, setActiveTab] = useState<string | null>('gameplay');
  const [testPower, setTestPower] = useState(50);

  const editor = useDropGameEditorState<CurlingGameSettingsDto>({
    queryKey: 'admin-drop-curling',
    gameTitle: 'Curling / Shuffleboard',
    fetchState: fetchCurlingState,
    saveSettings: saveCurlingSettings,
    resetSettings: resetCurlingSettings,
    runTest: runCurlingTest,
  });

  const s = editor.settings;
  const themes = editor.data?.themes ?? [];
  const overlayUrl = editor.data?.overlayKey
    ? `/curling.html?key=${encodeURIComponent(editor.data.overlayKey)}`
    : undefined;

  const renderLiveTester = () =>
    s ? (
      <DropGameLiveTesterCard
        title="Live Curling Tester"
        username={editor.testUsername}
        onUsernameChange={editor.setTestUsername}
        emoteInput={editor.testEmoteInput}
        onEmoteInputChange={editor.setTestEmoteInput}
        emoteHelperText="Leave blank for theme default stone, or enter emote code / image URL."
        gameEnabled={s.gameEnabled}
        defaultDurationSeconds={s.defaultSessionDurationSeconds}
        busy={editor.busy}
        onStartRound={() => editor.triggerTest({ action: 'start-session' })}
        onStopRound={() => editor.triggerTest({ action: 'stop-session' })}
        extraInputs={
          <NumberInput
            size="xs"
            label="Throw Power (1 - 100)"
            description="Power around ~50-55 lands near the button under normal ice"
            min={1}
            max={100}
            allowDecimal={false}
            value={testPower}
            onChange={(v) => typeof v === 'number' && setTestPower(v)}
          />
        }
      >
        <Button size="xs" leftSection={<Disc size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'slide', power: testPower })}>
          Launch Test Stone Slide
        </Button>
        <Button size="xs" variant="outline" color="ptbSuccess" leftSection={<Crosshair size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'bullseye', power: testPower })}>
          Launch Guaranteed Button (100 pts) Slide
        </Button>
      </DropGameLiveTesterCard>
    ) : null;

  return (
    <OverlayGameLayout
      helpTopic="curling-game"
      title="Curling / Shuffleboard"
      description="Edge strip minigame featuring dynamic ice sheet conditions, anti-griefing lock-on-rest collisions, inward-facing nametags, and dual house / shuffleboard scoring."
      icon={<Disc size={26} color="var(--ptb-primary)" />}
      featureEnabled={editor.data?.dropGamesEnabled ?? true}
      isLoading={editor.query.isLoading}
      error={editor.query.isError && !editor.query.data ? (editor.query.error instanceof Error ? editor.query.error.message : 'Failed to load Curling settings.') : null}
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
              label="Enable Curling / Shuffleboard"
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
            <Tabs.Tab value="gameplay" leftSection={<Settings size={14} />}>Sheet &amp; Track Layout</Tabs.Tab>
            <Tabs.Tab value="mechanics" leftSection={<Snowflake size={14} />}>Ice Sheet &amp; Mechanics</Tabs.Tab>
            <Tabs.Tab value="session" leftSection={<Sparkles size={14} />}>Session &amp; Display</Tabs.Tab>
            <Tabs.Tab value="audio" leftSection={<Volume2 size={14} />}>Audio &amp; Sound Effects</Tabs.Tab>
            <Tabs.Tab value="automation" leftSection={<Zap size={14} />}>Automation &amp; Messages</Tabs.Tab>
          </Tabs.List>

          <Tabs.Panel value="gameplay">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="sm">
                    <Text fw={700} size="sm">Sheet Track &amp; Screen Placement</Text>
                    <Select
                      label="Active Theme"
                      description="Select a theme with custom stone decals, handles, and sheet media."
                      data={themes.map((t) => ({ value: t.id, label: `${t.name} ${t.isStock ? '(Seasonal Stock)' : '(Custom)'}` }))}
                      value={s.activeThemeId}
                      onChange={(v) => v && editor.patchSettings({ activeThemeId: v })}
                    />
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                      <Select
                        label="Strip Position"
                        description="Edge of the screen where the track sits."
                        data={STRIP_POSITION_OPTIONS}
                        value={String(s.stripPosition)}
                        onChange={(v) => v !== null && editor.patchSettings({ stripPosition: Number.parseInt(v, 10) })}
                      />
                      <Select
                        label="Slide Direction"
                        description="Delivery direction down the sheet track."
                        data={SLIDE_DIRECTION_OPTIONS}
                        value={String(s.slideDirection)}
                        onChange={(v) => v !== null && editor.patchSettings({ slideDirection: Number.parseInt(v, 10) })}
                      />
                    </SimpleGrid>
                    <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
                      <NumberInput
                        label="Track Thickness (%)"
                        description="10% - 25% (default 14%)"
                        min={10}
                        max={25}
                        step={1}
                        value={s.trackThicknessPercent}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ trackThicknessPercent: v })}
                      />
                      <NumberInput
                        label="Board Alpha"
                        description="0.0 = transparent, 1.0 = solid"
                        min={0}
                        max={1}
                        step={0.05}
                        value={s.boardAlpha}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ boardAlpha: v })}
                      />
                      <NumberInput
                        label="Target Alpha"
                        description="Opacity of house rings (default 0.45)"
                        min={0.1}
                        max={1}
                        step={0.05}
                        value={s.targetAlpha}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ targetAlpha: v })}
                      />
                    </SimpleGrid>
                    <Switch
                      label="Show 1px Sheet Boundary Guide Rails (Turn off for borderless floating stones)"
                      checked={s.showBoardBorders}
                      onChange={(e) => editor.patchSettings({ showBoardBorders: e.currentTarget.checked })}
                    />

                    <Divider label="Game Style & Collision Rules" labelPosition="left" />
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                      <Select
                        label="Scoring Mode"
                        description="Curling House rings or Shuffleboard bands."
                        data={SCORING_TYPE_OPTIONS}
                        value={String(s.scoringType)}
                        onChange={(v) => v !== null && editor.patchSettings({ scoringType: Number.parseInt(v, 10) })}
                      />
                      <Select
                        label="Collision Mode"
                        description="LockOnRest prevents late throwers from displacing resting stones."
                        data={COLLISION_MODE_OPTIONS}
                        value={String(s.collisionMode)}
                        onChange={(v) => v !== null && editor.patchSettings({ collisionMode: Number.parseInt(v, 10) })}
                      />
                    </SimpleGrid>
                    {s.scoringType === 1 && (
                      <Stack gap={4}>
                        <Switch
                          color="ptbError"
                          label="Enable 10-OFF Penalty Zone (The Kitchen)"
                          checked={s.enableShuffleboardKitchenPenalty}
                          onChange={(e) => editor.patchSettings({ enableShuffleboardKitchenPenalty: e.currentTarget.checked })}
                        />
                        <Text size="xs" c="dimmed">
                          When enabled, sliding past the 30-point apex into the kitchen incurs a -10 point penalty. When off, overshot pucks score 0 points.
                        </Text>
                      </Stack>
                    )}
                  </Stack>
                </Paper>
              </Grid.Col>
              <Grid.Col span={{ base: 12, md: 5 }}>{renderLiveTester()}</Grid.Col>
            </Grid>
          </Tabs.Panel>

          <Tabs.Panel value="mechanics">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="sm">
                    <div>
                      <Text fw={700} size="sm">Dynamic Sheet Conditions</Text>
                      <Text size="xs" c="dimmed">
                        Varying ice conditions change drag and drift, preventing viewers from memorizing a single power number.
                      </Text>
                    </div>
                    <Switch
                      label="Enable Dynamic Ice Sheet Conditions (Randomizes condition per round)"
                      checked={s.enableDynamicIceConditions}
                      onChange={(e) => editor.patchSettings({ enableDynamicIceConditions: e.currentTarget.checked })}
                    />
                    {!s.enableDynamicIceConditions && (
                      <Select
                        label="Static Ice Condition"
                        description="Condition applied to all slides when dynamic conditions are disabled."
                        data={ICE_CONDITION_OPTIONS}
                        value={String(s.iceCondition)}
                        onChange={(v) => v !== null && editor.patchSettings({ iceCondition: Number.parseInt(v, 10) })}
                      />
                    )}
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                      <Select
                        label="Target Distance Mode"
                        description="Fixed distance, randomize per round, or per throw."
                        data={TARGET_DISTANCE_MODES}
                        value={String(s.targetDistanceMode)}
                        onChange={(v) => v !== null && editor.patchSettings({ targetDistanceMode: Number.parseInt(v, 10) })}
                      />
                      <NumberInput
                        label="Default Target Distance (%)"
                        description="Distance from start of track (default 84%)"
                        min={60}
                        max={95}
                        step={1}
                        value={s.targetDistancePercent}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ targetDistancePercent: v })}
                      />
                    </SimpleGrid>

                    <Divider label="Viewer Controls & Power" labelPosition="left" />
                    <Switch
                      label="Allow Viewers to Specify Manual Power (e.g. !curl 75 or !curl 75 emote)"
                      checked={s.enableViewerPowerControl}
                      onChange={(e) => editor.patchSettings({ enableViewerPowerControl: e.currentTarget.checked })}
                    />
                    <Stack gap={4}>
                      <Text size="xs" fw={600}>Throw Power Variance: {s.powerVariancePercent}%</Text>
                      <Slider
                        min={0}
                        max={25}
                        step={0.5}
                        value={s.powerVariancePercent}
                        onChange={(val) => editor.patchSettings({ powerVariancePercent: val })}
                      />
                      <Text size="xs" c="dimmed">
                        Adds natural delivery variance so two viewers throwing with the same power do not stop at the exact same spot.
                      </Text>
                    </Stack>
                    <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
                      <NumberInput
                        label="Default Min Power"
                        description="When viewer omits power (default 65)"
                        min={1}
                        max={100}
                        allowDecimal={false}
                        value={s.defaultPowerMin}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ defaultPowerMin: v })}
                      />
                      <NumberInput
                        label="Default Max Power"
                        description="When viewer omits power (default 85)"
                        min={1}
                        max={100}
                        allowDecimal={false}
                        value={s.defaultPowerMax}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ defaultPowerMax: v })}
                      />
                      <NumberInput
                        label="Last Call Cutoff (Seconds)"
                        description="Cut off new slides in final seconds"
                        min={0}
                        max={30}
                        allowDecimal={false}
                        value={s.lastCallCutoffSeconds}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ lastCallCutoffSeconds: v })}
                      />
                    </SimpleGrid>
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
                  gameName="Curling / Shuffleboard"
                  commandPrefix="!curl"
                  entryNoun="Slides"
                  countLabel="Show Slide Count"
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
                  title="Curling Audio & Sound Effects"
                  description="Configure optional sounds for round events, sliding stone friction, sweeping, impacts, and scoring."
                  maxConcurrentSounds={s.maxConcurrentSounds}
                  onMaxConcurrentSoundsChange={(val) => editor.patchSettings({ maxConcurrentSounds: val })}
                  items={CURLING_SOUNDS}
                  getSoundConfig={(key) => s[key] as DropGameSoundConfigDto}
                  onSoundConfigChange={(key, next) => editor.patchSettings({ [key]: next } as Partial<CurlingGameSettingsDto>)}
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
                    defaultCommandName="curl"
                    gameTitle="Curling & Shuffleboard"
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
        title="Reset Curling Settings to Defaults"
        message="Are you sure you want to reset all Curling / Shuffleboard settings to defaults?"
        loading={editor.resetting}
        onCancel={() => editor.setResetConfirmOpen(false)}
        onConfirm={editor.resetNow}
      />
    </OverlayGameLayout>
  );
}
