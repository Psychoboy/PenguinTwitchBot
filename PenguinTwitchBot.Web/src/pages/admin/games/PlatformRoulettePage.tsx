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
import { AlignEndHorizontal, FastForward, RotateCcw, Settings, Sparkles, UserPlus, Users, Volume2, Zap } from 'lucide-react';
import { useState } from 'react';
import {
  fetchPlatformState,
  resetPlatformSettings,
  runPlatformTest,
  savePlatformSettings,
  STRIP_POSITION_OPTIONS,
  type PlatformRouletteGameSettingsDto,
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

const PLATFORM_SOUNDS: DropGameSoundItemSpec[] = [
  { key: 'startSound', title: 'Round Start Sound', helperText: 'Plays when joining opens' },
  { key: 'landSound', title: 'Landing Sound', helperText: 'Plays when a viewer hops onto a pad' },
  { key: 'wobbleSound', title: 'Wobble Sound', helperText: 'Plays when pads start shaking before a fall' },
  { key: 'fakeOutSound', title: 'False Alarm Sound', helperText: 'Plays when a pad cracks and dips but holds' },
  { key: 'drumrollSound', title: 'Drumroll Sound', helperText: 'Plays during the shaking and the final standoff' },
  { key: 'fallSound', title: 'Pad Fall Sound', helperText: 'Plays when a pad drops away' },
  { key: 'winSound', title: 'Win Sound', helperText: 'Plays when the last pad is left with viewers on it' },
  { key: 'endSound', title: 'Round End Sound', helperText: 'Plays when nobody survives or the round is stopped' },
];

export function PlatformRoulettePage() {
  const [activeTab, setActiveTab] = useState<string | null>('pads');
  const [testPlayerCount, setTestPlayerCount] = useState(12);

  const editor = useDropGameEditorState<PlatformRouletteGameSettingsDto>({
    queryKey: 'admin-drop-platform',
    gameTitle: 'Platforms Roulette',
    fetchState: fetchPlatformState,
    saveSettings: savePlatformSettings,
    resetSettings: resetPlatformSettings,
    runTest: runPlatformTest,
  });

  const s = editor.settings;
  const themes = editor.data?.themes ?? [];
  const overlayUrl = editor.data?.overlayKey
    ? `/platform.html?key=${encodeURIComponent(editor.data.overlayKey)}`
    : undefined;
  const winnerScore = s ? s.winScore + s.scorePerPadOutlasted * (s.padCount - 1) : 0;

  const renderLiveTester = () =>
    s ? (
      <DropGameLiveTesterCard
        title="Live Platforms Roulette Tester"
        username={editor.testUsername}
        onUsernameChange={editor.setTestUsername}
        emoteInput={editor.testEmoteInput}
        onEmoteInputChange={editor.setTestEmoteInput}
        emoteHelperText="Optional pad number and emote, for example: 3 Kappa"
        gameEnabled={s.gameEnabled}
        defaultDurationSeconds={s.defaultSessionDurationSeconds}
        busy={editor.busy}
        onStartRound={() => editor.triggerTest({ action: 'start-session' })}
        onStopRound={() => editor.triggerTest({ action: 'stop-session' })}
        extraInputs={
          <NumberInput
            size="xs"
            label="Test Players to Add"
            min={1}
            max={100}
            allowDecimal={false}
            value={testPlayerCount}
            onChange={(v) => typeof v === 'number' && setTestPlayerCount(v)}
          />
        }
      >
        <Button size="xs" leftSection={<UserPlus size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'join' })}>
          Join as Test User
        </Button>
        <Button size="xs" variant="outline" leftSection={<Users size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'add-players', count: testPlayerCount })}>
          Add Test Players
        </Button>
        <Button size="xs" variant="outline" color="ptbWarning" leftSection={<FastForward size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'go' })}>
          Close Joining Now
        </Button>
      </DropGameLiveTesterCard>
    ) : null;

  return (
    <OverlayGameLayout
      helpTopic="platform-game"
      title="Platforms Roulette"
      description="Viewers hop on a pad along the edge of the screen. Pads fall one by one, and whoever is on the last pad standing wins."
      icon={<AlignEndHorizontal size={26} color="var(--ptb-primary)" />}
      featureEnabled={editor.data?.dropGamesEnabled ?? true}
      isLoading={editor.query.isLoading}
      error={editor.query.isError && !editor.query.data ? (editor.query.error instanceof Error ? editor.query.error.message : 'Failed to load Platforms Roulette settings.') : null}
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
              label="Enable Platforms Roulette"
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
            <Tabs.Tab value="pads" leftSection={<Settings size={14} />}>Pads &amp; Score</Tabs.Tab>
            <Tabs.Tab value="session" leftSection={<Sparkles size={14} />}>Session &amp; Display</Tabs.Tab>
            <Tabs.Tab value="audio" leftSection={<Volume2 size={14} />}>Audio &amp; Sound Effects</Tabs.Tab>
            <Tabs.Tab value="automation" leftSection={<Zap size={14} />}>Automation &amp; Messages</Tabs.Tab>
          </Tabs.List>

          <Tabs.Panel value="pads">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="sm">
                    <Text fw={700} size="sm">Pads &amp; Screen Placement</Text>
                    <Select
                      label="Active Theme"
                      description="Pad colors, particles and the default penguin come from the theme."
                      data={themes.map((t) => ({ value: t.id, label: `${t.name} ${t.isStock ? '(Seasonal Stock)' : '(Custom)'}` }))}
                      value={s.activeThemeId}
                      onChange={(v) => v && editor.patchSettings({ activeThemeId: v })}
                    />
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                      <Select
                        label="Strip Position"
                        description="Edge of the screen where the pads sit."
                        data={STRIP_POSITION_OPTIONS}
                        value={String(s.stripPosition)}
                        onChange={(v) => v !== null && editor.patchSettings({ stripPosition: Number.parseInt(v, 10) })}
                      />
                      <NumberInput
                        label="Number of Pads"
                        description="3 - 8 (default 5)"
                        min={3}
                        max={8}
                        allowDecimal={false}
                        value={s.padCount}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ padCount: v })}
                      />
                    </SimpleGrid>
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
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
                        label="Pad Opacity"
                        description="0.1 = faint, 1.0 = solid"
                        min={0.1}
                        max={1}
                        step={0.05}
                        value={s.padAlpha}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ padAlpha: v })}
                      />
                    </SimpleGrid>

                    <Divider label="Round Pacing" labelPosition="left" />
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                      <NumberInput
                        label="Seconds Between Falls"
                        description="Quiet time after a pad finishes falling, before the next warning. 1 - 30 (default 4)"
                        min={1}
                        max={30}
                        allowDecimal={false}
                        value={s.secondsBetweenFalls}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ secondsBetweenFalls: v })}
                      />
                      <NumberInput
                        label="Max Players Per Round"
                        description="2 - 500 (default 100)"
                        min={2}
                        max={500}
                        allowDecimal={false}
                        value={s.maxPlayers}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ maxPlayers: v })}
                      />
                    </SimpleGrid>
                    <Switch
                      label="Suspense Effects (shaking decoys, false alarms and a final standoff)"
                      checked={s.enableSuspense}
                      onChange={(e) => editor.patchSettings({ enableSuspense: e.currentTarget.checked })}
                    />
                    <Switch
                      label={`Let Viewers Pick a Pad (!platform 1 to !platform ${s.padCount})`}
                      checked={s.allowPadChoice}
                      onChange={(e) => editor.patchSettings({ allowPadChoice: e.currentTarget.checked })}
                    />
                    <Text size="xs" c="dimmed">
                      Viewers who do not pick a pad are placed on one of the emptiest pads. Every pad has the same chance to be the last one standing.
                    </Text>

                    <Divider label="Score" labelPosition="left" />
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                      <NumberInput
                        label="Win Bonus"
                        description="Added for everyone on the last pad"
                        min={0}
                        max={100000}
                        allowDecimal={false}
                        value={s.winScore}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ winScore: v })}
                      />
                      <NumberInput
                        label="Score per Pad Outlasted"
                        description="Added for each pad that fell before yours"
                        min={0}
                        max={10000}
                        allowDecimal={false}
                        value={s.scorePerPadOutlasted}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ scorePerPadOutlasted: v })}
                      />
                    </SimpleGrid>
                    <Text size="xs" c="dimmed">
                      A winner scores {winnerScore} with {s.padCount} pads. The game does not pay points itself: use the Outcome Automations on the Automation tab to turn %Score% into points.
                    </Text>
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
                  gameName="Platforms Roulette"
                  commandPrefix="!platform"
                  entryNoun="Players"
                  countLabel="Show Player Count"
                  countFieldKey="showDropCount"
                  settings={s}
                  onChange={editor.patchSettings}
                  showPlinkoExtras
                  roundOnly
                />
              </Grid.Col>
              <Grid.Col span={{ base: 12, md: 5 }}>{renderLiveTester()}</Grid.Col>
            </Grid>
          </Tabs.Panel>

          <Tabs.Panel value="audio">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <DropGameAudioPanel
                  title="Platforms Roulette Audio & Sound Effects"
                  description="Sounds for landing, wobbles, false alarms, the drumroll, falls and the win."
                  maxConcurrentSounds={s.maxConcurrentSounds}
                  onMaxConcurrentSoundsChange={(val) => editor.patchSettings({ maxConcurrentSounds: val })}
                  items={PLATFORM_SOUNDS}
                  getSoundConfig={(key) => s[key] as DropGameSoundConfigDto}
                  onSoundConfigChange={(key, next) => editor.patchSettings({ [key]: next } as Partial<PlatformRouletteGameSettingsDto>)}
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
                    defaultCommandName="platform"
                    gameTitle="Platforms Roulette"
                    enabled={activeTab === 'automation'}
                  />
                </Paper>
              </Grid.Col>
              <Grid.Col span={{ base: 12, lg: 4 }}>
                <GameSessionMessageSettings
                  value={s}
                  onChange={editor.patchSettings}
                  startMessageHelperText="Placeholders: {duration}, {pads}."
                  endMessageHelperText="Placeholders: {winners_summary}, {winner_count}, {count}."
                />
              </Grid.Col>
            </Grid>
          </Tabs.Panel>
        </Tabs>
      )}

      <ConfirmResetDefaultsModal
        opened={editor.resetConfirmOpen}
        title="Reset Platforms Roulette Settings to Defaults"
        message="Are you sure you want to reset all Platforms Roulette settings to defaults?"
        loading={editor.resetting}
        onCancel={() => editor.setResetConfirmOpen(false)}
        onConfirm={editor.resetNow}
      />
    </OverlayGameLayout>
  );
}
