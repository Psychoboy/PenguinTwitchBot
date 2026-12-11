import {
  Button,
  Divider,
  Grid,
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
  Flag,
  RotateCcw,
  Settings,
  Sparkles,
  Trophy,
  Volume2,
  Wind,
  Zap,
} from 'lucide-react';
import { useState } from 'react';
import {
  COLLISION_MODE_OPTIONS,
  fetchGolfState,
  resetGolfSettings,
  runGolfTest,
  saveGolfSettings,
  SLIDE_DIRECTION_OPTIONS,
  STRIP_POSITION_OPTIONS,
  type GolfGameSettingsDto,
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

const GREEN_CONDITION_OPTIONS = [
  { value: '0', label: 'Standard Green (Normal Turf Roll)' },
  { value: '1', label: 'Fast Links (-28% Turf Drag, Longer Roll)' },
  { value: '2', label: 'Heavy Dew (+25% Turf Drag, Softer Check)' },
  { value: '3', label: 'Cross Breeze (Lateral Wind Drift While Airborne)' },
];

const PIN_DISTANCE_MODES = [
  { value: '0', label: 'Fixed Pin Distance' },
  { value: '1', label: 'Randomize Per Round' },
];

const GOLF_SOUNDS: DropGameSoundItemSpec[] = [
  { key: 'startSound', title: 'Round Start Sound', helperText: 'Plays immediately when a Golf round begins' },
  { key: 'endSound', title: 'Round End Sound', helperText: 'Plays immediately when a Golf round finishes' },
  { key: 'strikeSound', title: 'Club Strike / Putt Sound', helperText: 'Plays when a golf ball is struck from the tee or putted' },
  { key: 'bounceSound', title: 'Turf Bounce / Thud Sound', helperText: 'Plays when an airborne chip shot bounces on the turf' },
  { key: 'cupSound', title: 'Cup Rattle Sound', helperText: 'Plays when the golf ball drops into the sunken cup' },
  { key: 'lipOutSound', title: 'Rim Lip-Out Sound', helperText: 'Plays when a fast shot catches the edge of the cup and lips out' },
  { key: 'winSound', title: 'Hole-in-One / Win Fanfare', helperText: 'Plays when a viewer sinks a shot in the cup or scores on the green' },
];

export function GolfGamePage() {
  const [activeTab, setActiveTab] = useState<string | null>('gameplay');
  const [testPower, setTestPower] = useState(72);

  const editor = useDropGameEditorState<GolfGameSettingsDto>({
    queryKey: 'admin-drop-golf',
    gameTitle: 'Golf (Chip & Putt)',
    fetchState: fetchGolfState,
    saveSettings: saveGolfSettings,
    resetSettings: resetGolfSettings,
    runTest: runGolfTest,
  });

  const s = editor.settings;
  const themes = editor.data?.themes ?? [];
  const overlayUrl = editor.data?.overlayKey
    ? `/golf.html?key=${encodeURIComponent(editor.data.overlayKey)}`
    : undefined;

  const renderLiveTester = () =>
    s ? (
      <DropGameLiveTesterCard
        title="Live Golf Tester"
        username={editor.testUsername}
        onUsernameChange={editor.setTestUsername}
        emoteInput={editor.testEmoteInput}
        onEmoteInputChange={editor.setTestEmoteInput}
        emoteHelperText="Leave blank for theme default golf ball, or enter emote code / image URL."
        gameEnabled={s.gameEnabled}
        defaultDurationSeconds={s.defaultSessionDurationSeconds}
        busy={editor.busy}
        onStartRound={() => editor.triggerTest({ action: 'start-session' })}
        onStopRound={() => editor.triggerTest({ action: 'stop-session' })}
        extraInputs={
          <NumberInput
            size="xs"
            label="Swing Power (1 - 100)"
            description="Power around ~70-74 chips onto the green near the pin under normal conditions"
            min={1}
            max={100}
            allowDecimal={false}
            value={testPower}
            onChange={(v) => typeof v === 'number' && setTestPower(v)}
          />
        }
      >
        <Button size="xs" leftSection={<Flag size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'shot', power: testPower })}>
          Launch Test Golf Shot
        </Button>
        <Button size="xs" variant="outline" color="ptbSuccess" leftSection={<Trophy size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'hole-in-one', power: testPower })}>
          Launch Guaranteed Hole-in-One (100 pts)
        </Button>
      </DropGameLiveTesterCard>
    ) : null;

  return (
    <OverlayGameLayout
      helpTopic="golf-game"
      title="Golf (Chip & Putt)"
      description="Non-intrusive edge strip golf minigame featuring an invisible fairway, parabolic chip flight arcs, compact putting green with cup capture, and single or multi-stroke play."
      icon={<Flag size={26} color="var(--ptb-primary)" />}
      featureEnabled={editor.data?.dropGamesEnabled ?? true}
      isLoading={editor.query.isLoading}
      error={editor.query.isError && !editor.query.data ? (editor.query.error instanceof Error ? editor.query.error.message : 'Failed to load Golf settings.') : null}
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
              label="Enable Golf"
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
            <Tabs.Tab value="gameplay" leftSection={<Settings size={14} />}>Green &amp; Strip Layout</Tabs.Tab>
            <Tabs.Tab value="conditions" leftSection={<Wind size={14} />}>Green Conditions &amp; Power</Tabs.Tab>
            <Tabs.Tab value="session" leftSection={<Sparkles size={14} />}>Session &amp; Display</Tabs.Tab>
            <Tabs.Tab value="audio" leftSection={<Volume2 size={14} />}>Audio &amp; Sound Effects</Tabs.Tab>
            <Tabs.Tab value="automation" leftSection={<Zap size={14} />}>Automation &amp; Messages</Tabs.Tab>
          </Tabs.List>

          <Tabs.Panel value="gameplay">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="sm">
                    <Text fw={700} size="sm">Putting Green &amp; Non-Intrusive Strip Layout</Text>
                    <Select
                      label="Active Theme"
                      description="Select a seasonal or custom theme for ball decals, turf puffs, and putting green colors."
                      data={themes.map((t) => ({ value: t.id, label: `${t.name} ${t.isStock ? '(Seasonal Stock)' : '(Custom)'}` }))}
                      value={s.activeThemeId}
                      onChange={(v) => v && editor.patchSettings({ activeThemeId: v })}
                    />
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                      <Select
                        label="Strip Position"
                        description="Edge of the screen where the golf strip sits."
                        data={STRIP_POSITION_OPTIONS}
                        value={String(s.stripPosition)}
                        onChange={(v) => v !== null && editor.patchSettings({ stripPosition: Number.parseInt(v, 10) })}
                      />
                      <Select
                        label="Shot Direction"
                        description="Direction from the tee box toward the putting green."
                        data={SLIDE_DIRECTION_OPTIONS.map((o) => (o.value === '5' ? { value: '5', label: 'Center Putting Green' } : o))}
                        value={String(s.slideDirection)}
                        onChange={(v) => v !== null && editor.patchSettings({ slideDirection: Number.parseInt(v, 10) })}
                      />
                    </SimpleGrid>
                    <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
                      <NumberInput
                        label="Strip Thickness (%)"
                        description="10% - 25% (default 14%)"
                        min={10}
                        max={25}
                        step={1}
                        value={s.trackThicknessPercent}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ trackThicknessPercent: v })}
                      />
                      <NumberInput
                        label="Fairway Alpha"
                        description="0.0 = invisible fairway, 1.0 = solid"
                        min={0}
                        max={1}
                        step={0.05}
                        value={s.boardAlpha}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ boardAlpha: v })}
                      />
                      <NumberInput
                        label="Putting Green Alpha"
                        description="Opacity of putting green (default 0.45)"
                        min={0.1}
                        max={1}
                        step={0.05}
                        value={s.targetAlpha}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ targetAlpha: v })}
                      />
                    </SimpleGrid>
                    <Switch
                      label="Show 1px Strip Guide Rails (Off by default for an invisible fairway)"
                      checked={s.showBoardBorders}
                      onChange={(e) => editor.patchSettings({ showBoardBorders: e.currentTarget.checked })}
                    />

                    <Divider label="Stroke Mode, Scoring & Collisions" labelPosition="left" />
                    <Text size="xs" c="dimmed">
                      Closest-to-the-Pin Scoring: Sinking awards up to <strong>{s.maxScore} pts</strong>. Green scores scale with proximity down to <strong>1 pt</strong> at the fringe; off-green scores are <strong>0 pts</strong>.
                    </Text>
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                      <NumberInput
                        label="Max Strokes Per Player"
                        description="1 = Single-Stroke; 2-5 = Multi-Stroke Chip & Putt"
                        min={1}
                        max={5}
                        allowDecimal={false}
                        value={s.maxStrokesPerPlayer}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ maxStrokesPerPlayer: v })}
                      />
                      <NumberInput
                        label="Stroke Penalty (Points)"
                        description="Deducted per extra stroke after Stroke 1"
                        min={0}
                        max={50}
                        step={5}
                        allowDecimal={false}
                        disabled={s.maxStrokesPerPlayer <= 1}
                        value={s.strokePenaltyPoints}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ strokePenaltyPoints: v })}
                      />
                      <NumberInput
                        label="Maximum Base Score"
                        description="Cup value; green edge stays 1 point"
                        min={1}
                        max={1000}
                        allowDecimal={false}
                        value={s.maxScore}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ maxScore: v })}
                      />
                      <Select
                        label="Ground Ball Collision"
                        description="Airborne balls fly over resting balls."
                        data={COLLISION_MODE_OPTIONS}
                        value={String(s.collisionMode)}
                        onChange={(v) => v !== null && editor.patchSettings({ collisionMode: Number.parseInt(v, 10) })}
                      />
                    </SimpleGrid>
                  </Stack>
                </Paper>
              </Grid.Col>
              <Grid.Col span={{ base: 12, md: 5 }}>{renderLiveTester()}</Grid.Col>
            </Grid>
          </Tabs.Panel>

          <Tabs.Panel value="conditions">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="sm">
                    <div>
                      <Text fw={700} size="sm">Dynamic Green &amp; Wind Conditions</Text>
                      <Text size="xs" c="dimmed">
                        Varying turf speeds and breeze conditions keep viewers engaged so a single memorized power number does not always hole out.
                      </Text>
                    </div>
                    <Switch
                      label="Enable Dynamic Green Conditions (Randomizes condition per round)"
                      checked={s.enableDynamicGreenConditions}
                      onChange={(e) => editor.patchSettings({ enableDynamicGreenConditions: e.currentTarget.checked })}
                    />
                    {!s.enableDynamicGreenConditions && (
                      <Select
                        label="Static Green Condition"
                        description="Condition applied to all shots when dynamic conditions are disabled."
                        data={GREEN_CONDITION_OPTIONS}
                        value={String(s.greenCondition)}
                        onChange={(v) => v !== null && editor.patchSettings({ greenCondition: Number.parseInt(v, 10) })}
                      />
                    )}
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                      <Select
                        label="Pin Distance Mode"
                        description="Fixed pin distance or randomize putting green position each round."
                        data={PIN_DISTANCE_MODES}
                        value={String(s.targetDistanceMode)}
                        onChange={(v) => v !== null && editor.patchSettings({ targetDistanceMode: Number.parseInt(v, 10) })}
                      />
                      <NumberInput
                        label="Default Pin Distance (%)"
                        description="Pin distance from tee (% of strip, default 84%)"
                        min={40}
                        max={95}
                        step={1}
                        value={s.targetDistancePercent}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ targetDistancePercent: v })}
                      />
                    </SimpleGrid>
                    {s.targetDistanceMode === 1 && (
                      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                        <NumberInput
                          label="Pin Min Distance (%)"
                          description="Default 70%"
                          min={40}
                          max={95}
                          step={1}
                          value={s.pinDistanceMinPercent}
                          onChange={(v) => typeof v === 'number' && editor.patchSettings({ pinDistanceMinPercent: v })}
                        />
                        <NumberInput
                          label="Pin Max Distance (%)"
                          description="Default 92%"
                          min={40}
                          max={95}
                          step={1}
                          value={s.pinDistanceMaxPercent}
                          onChange={(v) => typeof v === 'number' && editor.patchSettings({ pinDistanceMaxPercent: v })}
                        />
                      </SimpleGrid>
                    )}

                    <Divider label="Golf Clubs & Power Tuning" labelPosition="left" />
                    <Text size="xs" c="dimmed">
                      Driver is used on Stroke 1 (tee shot), Wedge is used when chipping from off the green, and Putter is used when on the green.
                    </Text>
                    <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
                      <NumberInput
                        label="Driver Power Multiplier"
                        description="Tee shot club (default 1.0x)"
                        min={0.4}
                        max={2.5}
                        step={0.05}
                        decimalScale={2}
                        value={s.driverPowerMultiplier}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ driverPowerMultiplier: v })}
                      />
                      <NumberInput
                        label="Wedge Power Multiplier"
                        description="Approach chip club (default 1.0x)"
                        min={0.4}
                        max={2.5}
                        step={0.05}
                        decimalScale={2}
                        value={s.wedgePowerMultiplier}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ wedgePowerMultiplier: v })}
                      />
                      <NumberInput
                        label="Putter Power Multiplier"
                        description="Putting club for green rolls (default 1.0x)"
                        min={0.4}
                        max={2.5}
                        step={0.05}
                        decimalScale={2}
                        value={s.putterPowerMultiplier}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ putterPowerMultiplier: v })}
                      />
                    </SimpleGrid>

                    <Divider label="Viewer Controls & Power" labelPosition="left" />
                    <Switch
                      label="Allow Viewers to Specify Manual Power (e.g. !golf 75, !golf 75 emote, or !golf emote)"
                      checked={s.enableViewerPowerControl}
                      onChange={(e) => editor.patchSettings({ enableViewerPowerControl: e.currentTarget.checked })}
                    />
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
                        description="Cut off new shots in final seconds"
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
                  gameName="Golf (Chip & Putt)"
                  commandPrefix="!golf"
                  entryNoun="Rounds / Balls"
                  countLabel="Show Shot Count"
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
                  title="Golf Audio & Sound Effects"
                  description="Configure optional sounds for round events, club strike, turf bounces, cup rattle, rim lip-outs, and hole-in-one fanfare."
                  maxConcurrentSounds={s.maxConcurrentSounds}
                  onMaxConcurrentSoundsChange={(val) => editor.patchSettings({ maxConcurrentSounds: val })}
                  items={GOLF_SOUNDS}
                  getSoundConfig={(key) => s[key] as DropGameSoundConfigDto}
                  onSoundConfigChange={(key, next) => editor.patchSettings({ [key]: next } as Partial<GolfGameSettingsDto>)}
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
                    defaultCommandName="golf"
                    gameTitle="Golf"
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
        title="Reset Golf Settings to Defaults"
        message="Are you sure you want to reset all Golf (Chip & Putt) settings to defaults?"
        loading={editor.resetting}
        onCancel={() => editor.setResetConfirmOpen(false)}
        onConfirm={editor.resetNow}
      />
    </OverlayGameLayout>
  );
}
