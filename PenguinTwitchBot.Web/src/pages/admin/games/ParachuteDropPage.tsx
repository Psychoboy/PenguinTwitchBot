import {
  Alert,
  Button,
  Grid,
  Group,
  MultiSelect,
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
  Crosshair,
  Droplets,
  Flame,
  Info,
  Rocket,
  RotateCcw,
  Settings,
  Sparkles,
  Swords,
  Volume2,
  Waves,
  Wind,
  Zap,
} from 'lucide-react';
import { useState } from 'react';
import {
  CRASH_LANDING_SCORE_OPTIONS,
  fetchParachuteState,
  resetParachuteSettings,
  runParachuteTest,
  saveParachuteSettings,
  type ParachuteGameSettingsDto,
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

const DROPLET_SIZES = [
  { value: 'Small', label: 'Small (Light nudge)' },
  { value: 'Medium', label: 'Medium (Standard)' },
  { value: 'Large', label: 'Large (Heavy bump)' },
  { value: 'Giant', label: 'Giant (Massive knockback)' },
  { value: 'Random', label: 'Random Mix' },
];

const RANDOM_SIZE_POOL = DROPLET_SIZES.filter((s) => s.value !== 'Random');

const DROPLET_SPEEDS = [
  { value: 'Slow', label: 'Slow (0.6x)' },
  { value: 'Normal', label: 'Normal (1.0x)' },
  { value: 'Fast', label: 'Fast (1.6x)' },
  { value: 'Hyper', label: 'Hyper (2.2x)' },
  { value: 'Random', label: 'Random Mix' },
];

const DROPLET_PATTERNS = [
  { value: 'Targeted', label: 'Targeted (Intercepts active parachutists)' },
  { value: 'TopRain', label: 'Top Rain (Falls from sky)' },
  { value: 'SideWind', label: 'Side Wind (Diagonal crosswind)' },
  { value: 'Fountain', label: 'Fountain (Arcs from sides)' },
];

const ROCKET_PATTERNS = [
  { value: 'Targeted', label: 'Targeted (Lead active players)' },
  { value: 'Barrage', label: 'Barrage (Wide multi-rocket salvo)' },
  { value: 'Random', label: 'Random (Unpredictable fireworks)' },
];

const PARACHUTE_SOUNDS: DropGameSoundItemSpec[] = [
  { key: 'startSound', title: 'Round Start Sound', helperText: 'Plays immediately when a Parachute Drop round begins' },
  { key: 'endSound', title: 'Round End Sound', helperText: 'Plays immediately when a Parachute Drop round finishes' },
  { key: 'dropSound', title: 'Parachute Drop Sound', helperText: 'Plays when a viewer drops from the sky' },
  { key: 'parachuteFlapSound', title: 'Parachute Flap / Open Sound', helperText: 'Plays when a falling character deploys their parachute canopy' },
  { key: 'winSound', title: 'Landing Pad Win Sound', helperText: 'Plays when a player successfully touches down on the target' },
  { key: 'rocketLaunchSound', title: 'Rocket Launch Sound', helperText: 'Plays when rockets fire up into the sky' },
  { key: 'rocketExplodeSound', title: 'Rocket Detonation Sound', helperText: 'Plays when a rocket reaches fuse apex or explodes' },
  { key: 'parachutePopSound', title: 'Parachute Pop / Sabotage Sound', helperText: 'Plays when a parachute canopy is destroyed' },
  { key: 'cannonballSound', title: 'Cannonball Splash Sound (Water Landing)', helperText: 'Plays when a crash-landing player lands in the water pool' },
  { key: 'crashLandSound', title: 'Crash Splat Sound (Ground Landing)', helperText: 'Plays when a crash-landing player impacts the floor' },
];

export function ParachuteDropPage() {
  const [activeTab, setActiveTab] = useState<string | null>('gameplay');
  const editor = useDropGameEditorState<ParachuteGameSettingsDto>({
    queryKey: 'admin-drop-parachute',
    gameTitle: 'Parachute Drop',
    fetchState: fetchParachuteState,
    saveSettings: saveParachuteSettings,
    resetSettings: resetParachuteSettings,
    runTest: runParachuteTest,
  });

  const s = editor.settings;
  const themes = editor.data?.themes ?? [];
  const overlayUrl = editor.data?.overlayKey
    ? `/parachute.html?key=${encodeURIComponent(editor.data.overlayKey)}`
    : undefined;

  const renderLiveTester = () =>
    s ? (
      <DropGameLiveTesterCard
        title="Test Parachute Drop Live"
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
        <Button size="xs" color="ptbInfo" leftSection={<Wind size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'drop' })}>
          Launch Test Parachute Drop
        </Button>
        <Button size="xs" variant="outline" color="ptbSuccess" leftSection={<Crosshair size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'bullseye' })}>
          Launch Guaranteed Center (100 pts) Drop
        </Button>
        <Button size="xs" color="ptbSecondary" leftSection={<Droplets size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'combo-droplets' })}>
          Combo Test: Drop + Mid-Air Droplets Collision
        </Button>
        <Button size="xs" color="ptbError" leftSection={<Rocket size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'combo-rocket' })}>
          Combo Test: Drop + Rocket Intercept
        </Button>
        <Button size="xs" leftSection={<Swords size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'head-on-bounce' })}>
          Test: Mid-Air 2-Player Head-On Collision Bounce
        </Button>
        <Button size="xs" variant="outline" color="ptbSecondary" leftSection={<Waves size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'upward-fountain' })}>
          Test: Drop + Upward Fountain Knockup
        </Button>
      </DropGameLiveTesterCard>
    ) : null;

  return (
    <OverlayGameLayout
      helpTopic="parachute-game"
      title="Parachute Drop"
      description="Customizable stream overlay minigame with seasonal themes, interactive droplets, rocket sabotage, and landing bullseye scoring."
      icon={<Wind size={26} color="var(--ptb-primary)" />}
      featureEnabled={editor.data?.dropGamesEnabled ?? true}
      isLoading={editor.query.isLoading}
      error={editor.query.isError && !editor.query.data ? (editor.query.error instanceof Error ? editor.query.error.message : 'Failed to load Parachute settings.') : null}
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
              label="Enable Parachute Drop"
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
            <Tabs.Tab value="gameplay" leftSection={<Settings size={14} />}>Gameplay &amp; Target</Tabs.Tab>
            <Tabs.Tab value="droplets" leftSection={<Droplets size={14} />}>Interactive Droplets</Tabs.Tab>
            <Tabs.Tab value="rockets" leftSection={<Rocket size={14} />}>Rockets &amp; Sabotage</Tabs.Tab>
            <Tabs.Tab value="session" leftSection={<Sparkles size={14} />}>Session &amp; Display</Tabs.Tab>
            <Tabs.Tab value="audio" leftSection={<Volume2 size={14} />}>Audio &amp; Sound Effects</Tabs.Tab>
            <Tabs.Tab value="automation" leftSection={<Zap size={14} />}>Automation &amp; Messages</Tabs.Tab>
          </Tabs.List>

          <Tabs.Panel value="gameplay">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="sm">
                    <Text fw={700} size="sm">Gameplay &amp; Target Configuration</Text>
                    <Select
                      label="Active Theme"
                      description="Select a stock seasonal theme or custom theme."
                      data={themes.map((t) => ({ value: t.id, label: `${t.name} ${t.isStock ? '(Seasonal Stock)' : '(Custom)'}` }))}
                      value={s.activeThemeId}
                      onChange={(v) => v && editor.patchSettings({ activeThemeId: v })}
                    />
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                      <NumberInput
                        label="Target Width (%)"
                        description="Width of landing platform (% of screen)"
                        min={5}
                        max={60}
                        step={1}
                        value={s.targetWidthPercent}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ targetWidthPercent: v })}
                      />
                      <NumberInput
                        label="Target Position X (0.15 - 0.85)"
                        description="0.50 = Dead Center"
                        min={0.15}
                        max={0.85}
                        step={0.05}
                        value={s.targetCenterX}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ targetCenterX: v })}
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
                        description="Wall & mid-air bounce elasticity"
                        min={0.1}
                        max={5}
                        step={0.05}
                        value={s.bounciness}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ bounciness: v })}
                      />
                      <NumberInput
                        label="Mass (0.1 - 10.0)"
                        description="Higher mass resists knockback"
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

          <Tabs.Panel value="droplets">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="sm">
                    <div>
                      <Text fw={700} size="sm">Default Droplets Physics &amp; Sub-Action Settings</Text>
                      <Text size="xs" c="dimmed">
                        Droplets physically collide with parachuting characters mid-air and alter their landing trajectory based on size and speed.
                      </Text>
                    </div>
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                      <NumberInput
                        label="Default Droplet Count (1 - 30)"
                        min={1}
                        max={30}
                        allowDecimal={false}
                        value={s.defaultDropletCount}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ defaultDropletCount: v })}
                      />
                      <NumberInput
                        label="Knockback Force Multiplier"
                        description="1.0 = Standard push force on collision"
                        min={0.1}
                        max={5}
                        step={0.1}
                        value={s.defaultKnockbackMultiplier}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ defaultKnockbackMultiplier: v })}
                      />
                    </SimpleGrid>
                    <SimpleGrid cols={{ base: 1, sm: s.defaultDropletSize === 'Random' ? 2 : 3 }} spacing="sm">
                      <Select
                        label="Default Droplet Size"
                        data={DROPLET_SIZES}
                        value={s.defaultDropletSize}
                        onChange={(v) => v && editor.patchSettings({ defaultDropletSize: v })}
                      />
                      {s.defaultDropletSize === 'Random' && (
                        <MultiSelect
                          label="Random Sizes Pool"
                          description="Sizes rolled when Random is selected"
                          data={RANDOM_SIZE_POOL}
                          value={s.defaultDropletRandomSizes ?? ['Small', 'Medium', 'Large', 'Giant']}
                          onChange={(vals) =>
                            editor.patchSettings({
                              defaultDropletRandomSizes: vals.length > 0 ? vals : ['Small', 'Medium', 'Large', 'Giant'],
                            })
                          }
                        />
                      )}
                      <Select
                        label="Default Droplet Speed"
                        data={DROPLET_SPEEDS}
                        value={s.defaultDropletSpeed}
                        onChange={(v) => v && editor.patchSettings({ defaultDropletSpeed: v })}
                      />
                      <Select
                        label="Default Spawn Pattern"
                        data={DROPLET_PATTERNS}
                        value={s.defaultDropletPattern}
                        onChange={(v) => v && editor.patchSettings({ defaultDropletPattern: v })}
                      />
                    </SimpleGrid>
                  </Stack>
                </Paper>
              </Grid.Col>
              <Grid.Col span={{ base: 12, md: 5 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="xs">
                    <Text fw={700} size="sm">Live Droplet Barrage Tester</Text>
                    <Button size="xs" leftSection={<Droplets size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'droplets-default' })}>
                      Fire Droplets Now (Uses Default Settings)
                    </Button>
                    <Button
                      size="xs"
                      variant="outline"
                      color="ptbWarning"
                      leftSection={<Zap size={14} />}
                      loading={editor.testing}
                      disabled={editor.busy}
                      onClick={() => editor.triggerTest({ action: 'droplets-custom', size: 'Giant', speed: 'Hyper', pattern: 'Targeted', count: 4 })}
                    >
                      Fire Giant Hyper Targeted Barrage (4x)
                    </Button>
                    <Button
                      size="xs"
                      variant="outline"
                      color="ptbInfo"
                      leftSection={<Sparkles size={14} />}
                      loading={editor.testing}
                      disabled={editor.busy}
                      onClick={() => editor.triggerTest({ action: 'droplets-custom', size: 'Random', speed: 'Random', pattern: 'SideWind', count: 12 })}
                    >
                      Fire Random Side-Wind Storm (12x)
                    </Button>
                  </Stack>
                </Paper>
              </Grid.Col>
            </Grid>
          </Tabs.Panel>

          <Tabs.Panel value="rockets">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="sm">
                    <div>
                      <Text fw={700} size="sm">Sky Rockets &amp; Parachute Sabotage Settings</Text>
                      <Text size="xs" c="dimmed">
                        Rockets launch into the sky to push players mid-air. Direct hits on a parachute canopy destroy it, triggering a high-speed free-fall.
                      </Text>
                    </div>
                    <Group gap="lg" wrap="wrap">
                      <Switch
                        label="Enable Sky Rockets & Sabotage System"
                        checked={s.enableRockets}
                        onChange={(e) => editor.patchSettings({ enableRockets: e.currentTarget.checked })}
                      />
                      <Switch
                        color="ptbError"
                        label="Direct Canopy Hit Kills Parachute"
                        checked={s.directHitKillsParachute}
                        onChange={(e) => editor.patchSettings({ directHitKillsParachute: e.currentTarget.checked })}
                      />
                    </Group>
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                      <Select
                        label="Default Rocket Pattern"
                        data={ROCKET_PATTERNS}
                        value={s.rocketLaunchPattern}
                        onChange={(v) => v && editor.patchSettings({ rocketLaunchPattern: v })}
                      />
                      <Select
                        label="Crash Landing Score Outcome"
                        data={CRASH_LANDING_SCORE_OPTIONS}
                        value={String(s.crashLandingScoreMode)}
                        onChange={(v) => v !== null && editor.patchSettings({ crashLandingScoreMode: Number.parseInt(v, 10) })}
                      />
                      <NumberInput
                        label="Knockback Multiplier"
                        description="Force applied on explosive body knockback"
                        min={0.1}
                        max={5}
                        step={0.1}
                        value={s.rocketKnockbackMultiplier}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ rocketKnockbackMultiplier: v })}
                      />
                      <NumberInput
                        label="Canopy Kill Chance (0.0 - 1.0)"
                        description="1.0 = 100% kill chance on canopy hit"
                        min={0}
                        max={1}
                        step={0.05}
                        disabled={!s.directHitKillsParachute}
                        value={s.canopyKillChance}
                        onChange={(v) => typeof v === 'number' && editor.patchSettings({ canopyKillChance: v })}
                      />
                    </SimpleGrid>
                  </Stack>
                </Paper>
              </Grid.Col>
              <Grid.Col span={{ base: 12, md: 5 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="xs">
                    <Text fw={700} size="sm">Live Rocket &amp; Sabotage Tester</Text>
                    <Button size="xs" leftSection={<Rocket size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'rocket-single' })}>
                      Fire Single Test Rocket
                    </Button>
                    <Button size="xs" color="ptbSecondary" leftSection={<Flame size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'rocket-barrage' })}>
                      Fire Rocket Barrage (6 Rockets)
                    </Button>
                    <Button size="xs" color="ptbError" leftSection={<Rocket size={14} />} loading={editor.testing} disabled={editor.busy} onClick={() => editor.triggerTest({ action: 'combo-rocket' })}>
                      Combo Test: Drop + Rocket Intercept
                    </Button>
                    <Alert color="ptbInfo" variant="light" icon={<Info size={15} />}>
                      Trigger rockets from Channel Points, Bits, or Action Groups via SubActions -&gt; Parachute Rockets.
                    </Alert>
                  </Stack>
                </Paper>
              </Grid.Col>
            </Grid>
          </Tabs.Panel>

          <Tabs.Panel value="session">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <DropGameSessionDisplayPanel
                  gameName="Parachute Drop"
                  commandPrefix="!drop"
                  entryNoun="Drops"
                  countLabel="Show Active Parachutists Count"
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
                  title="Parachute Audio & Sound Effects"
                  description="Configure optional sounds for round events, drops, landing pads, rockets, and sabotage."
                  maxConcurrentSounds={s.maxConcurrentSounds}
                  onMaxConcurrentSoundsChange={(val) => editor.patchSettings({ maxConcurrentSounds: val })}
                  items={PARACHUTE_SOUNDS}
                  getSoundConfig={(key) => s[key] as DropGameSoundConfigDto}
                  onSoundConfigChange={(key, next) => editor.patchSettings({ [key]: next } as Partial<ParachuteGameSettingsDto>)}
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
                    defaultCommandName="drop"
                    gameTitle="Parachute Drop"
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
        title="Reset Parachute Settings to Defaults"
        message="Are you sure you want to reset all Parachute Drop settings to defaults?"
        loading={editor.resetting}
        onCancel={() => editor.setResetConfirmOpen(false)}
        onConfirm={editor.resetNow}
      />
    </OverlayGameLayout>
  );
}
