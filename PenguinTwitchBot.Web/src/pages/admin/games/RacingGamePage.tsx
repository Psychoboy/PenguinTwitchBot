import {
  Alert,
  Button,
  Divider,
  Grid,
  Group,
  NumberInput,
  Paper,
  Select,
  Slider,
  Stack,
  Switch,
  Tabs,
  Text,
  TextInput,
} from '@mantine/core';
import {
  Car,
  Flag,
  Flame,
  Gauge,
  MessageSquare,
  Play,
  RotateCcw,
  Route,
  Settings,
  Square,
  Timer,
  Trophy,
  UserPlus,
  Users,
  Volume2,
  Zap,
} from 'lucide-react';
import { useState } from 'react';
import {
  fetchRacingState,
  resetRacingSettings,
  runRacingTest,
  saveRacingSettings,
  STRIP_POSITION_OPTIONS,
  type RacingGameSettingsDto,
  type RacingGameStateDto,
} from '../../../api/dropGamesApi';
import type { DropGameSoundConfigDto } from '../../../api/gamesAdminApi';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { DropGameAudioPanel, type DropGameSoundItemSpec } from './shared/DropGameAudioPanel';
import { GameOutcomeAutomationPanel } from './shared/GameOutcomeAutomationPanel';
import { OverlayGameLayout } from './shared/OverlayGameLayout';
import { useDropGameEditorState } from './shared/useDropGameEditorState';
import { RacingMessagesEditor } from './RacingMessagesEditor';

const TRACK_TYPE_OPTIONS = [
  { value: '0', label: 'Perimeter Ring (Outer Screen Border)' },
  { value: '1', label: 'Edge Strip Oval' },
  { value: '2', label: 'Figure-8 Intersection' },
  { value: '3', label: 'Drag / Sprint Strip' },
  { value: '4', label: 'Derby Bowl (Crash Arena)' },
];

const LEADERBOARD_POSITION_OPTIONS = [
  { value: '0', label: 'Top Center' },
  { value: '1', label: 'Top Left' },
  { value: '2', label: 'Top Right' },
  { value: '3', label: 'Middle Left' },
  { value: '4', label: 'Middle Right' },
  { value: '5', label: 'Bottom Left' },
  { value: '6', label: 'Bottom Center' },
  { value: '7', label: 'Bottom Right' },
  { value: '8', label: 'Hidden' },
];

const GAME_MODE_OPTIONS = [
  { value: '0', label: 'Grand Prix (Mass Start Grid)' },
  { value: '1', label: 'Solo Time Trial (Hot Laps)' },
  { value: '2', label: 'Elimination (Knockout Per Lap)' },
  { value: '3', label: 'Destruction Derby (Last Kart Standing)' },
];

const CONTROL_RANK_OPTIONS = [
  { value: '0', label: 'Viewer' },
  { value: '1', label: 'Regular' },
  { value: '2', label: 'Follower' },
  { value: '3', label: 'Subscriber' },
  { value: '4', label: 'Vip' },
  { value: '5', label: 'Moderator' },
  { value: '6', label: 'Streamer' },
];

const RACING_SOUNDS: DropGameSoundItemSpec[] = [
  { key: 'startSound', title: 'Race Start Sound', helperText: 'Plays when the race countdown begins' },
  { key: 'countdownSound', title: 'Countdown Beep Sound', helperText: 'Plays on each 3-2-1 countdown tick' },
  { key: 'endSound', title: 'Race Finish Sound', helperText: 'Plays when the race completes' },
  { key: 'engineSound', title: 'Engine Acceleration Sound', helperText: 'Plays as vehicles accelerate down the track' },
  { key: 'screechSound', title: 'Tire Screech / Skid Sound', helperText: 'Plays when a kart hits an oil slick or performs sharp drifts' },
  { key: 'crashSound', title: 'Car Bump / Collision Sound', helperText: 'Plays when two karts collide and bounce off each other' },
  { key: 'boostSound', title: 'Boost Pad / Slingshot Sound', helperText: 'Plays when driving over boost pads or slingshot overtaking' },
  { key: 'winSound', title: 'Victory Fanfare', helperText: 'Plays when the winning kart crosses the checkered finish line' },
];

export function RacingGamePage() {
  const [activeTab, setActiveTab] = useState<string | null>('track');
  const [testRacerCount, setTestRacerCount] = useState(14);
  const editor = useDropGameEditorState<RacingGameSettingsDto, RacingGameStateDto>({
    queryKey: 'admin-drop-racing',
    gameTitle: 'Racing Minigame',
    fetchState: fetchRacingState,
    saveSettings: saveRacingSettings,
    resetSettings: resetRacingSettings,
    runTest: runRacingTest,
    initialEmoteInput: 'PogChamp',
  });

  const s = editor.settings;
  const themes = editor.data?.themes ?? [];
  const defaultMessages = editor.data?.defaultMessages ?? s?.messages;
  const overlayUrl = editor.data?.overlayKey
    ? `/racing.html?key=${encodeURIComponent(editor.data.overlayKey)}`
    : '/racing.html';

  const themeOptions = themes.map((t) => ({
    value: t.id,
    label: `${t.name} ${t.isStock ? '(Seasonal Stock)' : '(Custom)'}`,
  }));

  const renderLiveTester = () =>
    s ? (
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Text fw={700} size="sm">
            Live Racing Tester
          </Text>

          {!s.gameEnabled && (
            <Alert color="ptbWarning" variant="light" py="xs">
              Enable Racing above and save before running live overlay tests.
            </Alert>
          )}

          <TextInput
            size="xs"
            label="Test Emote Input"
            description="Emote code or image URL (e.g. PogChamp, LUL)"
            value={editor.testEmoteInput}
            onChange={(e) => editor.setTestEmoteInput(e.currentTarget.value)}
          />

          <Stack gap="xs">
            <Button
              size="xs"
              color="ptbSuccess"
              leftSection={<Flag size={14} />}
              loading={editor.testing}
              disabled={!s.gameEnabled || editor.busy}
              onClick={() => editor.triggerTest({ action: 'start-lobby' })}
            >
              Open {s.lobbyDurationSeconds}s Race Lobby
            </Button>
            <Group grow gap="xs">
              <Button
                size="xs"
                color="ptbInfo"
                leftSection={<UserPlus size={14} />}
                loading={editor.testing}
                disabled={!s.gameEnabled || editor.busy}
                onClick={() => editor.triggerTest({ action: 'join-racer' })}
              >
                +1 Test Racer
              </Button>
              <Button
                size="xs"
                color="ptbWarning"
                leftSection={<Timer size={14} />}
                loading={editor.testing}
                disabled={!s.gameEnabled || editor.busy}
                onClick={() => editor.triggerTest({ action: 'solo-timetrial' })}
              >
                Solo Time Trial
              </Button>
            </Group>
            <Button
              size="xs"
              variant="outline"
              color="ptbError"
              leftSection={<Square size={14} />}
              loading={editor.testing}
              disabled={editor.busy}
              onClick={() => editor.triggerTest({ action: 'stop-session' })}
            >
              Stop Active Race
            </Button>
          </Stack>

          <Divider label="Bulk & Quick Launch" labelPosition="left" />

          <Group align="flex-end" gap="xs">
            <NumberInput
              size="xs"
              label="Test Racers"
              min={2}
              max={40}
              allowDecimal={false}
              value={testRacerCount}
              onChange={(v) => setTestRacerCount(typeof v === 'number' ? v : 14)}
              style={{ width: 96 }}
            />
            <Button
              size="xs"
              color="ptbPrimary"
              leftSection={<Users size={14} />}
              loading={editor.testing}
              disabled={!s.gameEnabled || editor.busy}
              style={{ flex: 1 }}
              onClick={() =>
                editor.triggerTest({
                  action: 'add-racers',
                  racerCount: testRacerCount,
                  autoLaunch: false,
                })
              }
            >
              Add {testRacerCount} Racers to Grid
            </Button>
          </Group>

          <Stack gap="xs">
            <Button
              size="xs"
              color="ptbSecondary"
              leftSection={<Gauge size={14} />}
              loading={editor.testing}
              disabled={!s.gameEnabled || editor.busy}
              onClick={() => editor.triggerTest({ action: 'quick-heats' })}
            >
              Quick Launch Multi-Heat (14+ Racers)
            </Button>
            <Button
              size="xs"
              variant="outline"
              color="ptbPrimary"
              leftSection={<Play size={14} />}
              loading={editor.testing}
              disabled={!s.gameEnabled || editor.busy}
              onClick={() => editor.triggerTest({ action: 'quick-single' })}
            >
              Quick Launch Single Race (6 Racers)
            </Button>
            <Button
              size="xs"
              color="ptbError"
              leftSection={<Flame size={14} />}
              loading={editor.testing}
              disabled={!s.gameEnabled || editor.busy}
              onClick={() => editor.triggerTest({ action: 'quick-derby' })}
            >
              Quick Launch Demolition Derby (8 Racers)
            </Button>
          </Stack>
        </Stack>
      </Paper>
    ) : null;

  return (
    <OverlayGameLayout
      helpTopic="racing-game"
      title="Racing Minigame"
      description="Non-intrusive stream overlay racing minigame featuring perimeter & edge tracks, mass-start Grand Prix, solo time trials, drafting boosts, and vehicle bumping collisions."
      icon={Car}
      featureEnabled={editor.data?.dropGamesEnabled ?? true}
      isLoading={editor.query.isLoading}
      error={!editor.query.data && editor.query.error}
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
              label="Enable Racing"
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
        <Tabs value={activeTab} onChange={setActiveTab} keepMounted={false}>
          <Tabs.List mb="md">
            <Tabs.Tab value="track" leftSection={<Route size={14} />}>
              Track & Layout
            </Tabs.Tab>
            <Tabs.Tab value="modes" leftSection={<Settings size={14} />}>
              Modes & Rules
            </Tabs.Tab>
            <Tabs.Tab value="physics" leftSection={<Gauge size={14} />}>
              Physics & Hazards
            </Tabs.Tab>
            <Tabs.Tab value="points-audio" leftSection={<Volume2 size={14} />}>
              Score & Audio
            </Tabs.Tab>
            <Tabs.Tab value="messages" leftSection={<MessageSquare size={14} />}>
              Messages & Chat
            </Tabs.Tab>
            <Tabs.Tab value="automation" leftSection={<Zap size={14} />}>
              Automation & Triggers
            </Tabs.Tab>
          </Tabs.List>

          {/* TAB 1: TRACK & LAYOUT */}
          <Tabs.Panel value="track">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="md">
                    <Text fw={700} size="sm">
                      Circuit Geometry & Screen Placement
                    </Text>

                    <Select
                      label="Active Theme"
                      description="Seasonal theme for karts, curbs, confetti, and soundtrack."
                      data={themeOptions}
                      value={s.activeThemeId}
                      onChange={(v) => v && editor.patchSettings({ activeThemeId: v })}
                    />

                    <Grid gap="md">
                      <Grid.Col span={{ base: 12, sm: 6 }}>
                        <Select
                          label="Track Layout"
                          description="Perimeter hugs outer borders; Oval and Drag run on an edge."
                          data={TRACK_TYPE_OPTIONS}
                          value={String(s.trackType)}
                          onChange={(v) =>
                            v !== null && editor.patchSettings({ trackType: Number.parseInt(v, 10) })
                          }
                        />
                      </Grid.Col>
                      <Grid.Col span={{ base: 12, sm: 6 }}>
                        <Select
                          label="Edge Position (for Edge / Drag)"
                          description="Screen border used when running in Edge Oval or Drag mode."
                          data={STRIP_POSITION_OPTIONS}
                          value={String(s.stripPosition)}
                          onChange={(v) =>
                            v !== null && editor.patchSettings({ stripPosition: Number.parseInt(v, 10) })
                          }
                        />
                      </Grid.Col>
                    </Grid>

                    <div>
                      <Text size="sm" fw={500} mb={4}>
                        Track Road Transparency: <b>{Math.round(s.trackAlpha * 100)}%</b>
                      </Text>
                      <Slider
                        min={0.1}
                        max={1.0}
                        step={0.05}
                        value={s.trackAlpha}
                        onChange={(v) => editor.patchSettings({ trackAlpha: v })}
                      />
                      <Text size="xs" c="dimmed" mt={4}>
                        Controls the opacity of the asphalt road. Lower values keep the stream video transparent and non-intrusive.
                      </Text>
                    </div>

                    <div>
                      <Text size="sm" fw={500} mb={4}>
                        Track Road Width: <b>{s.trackThicknessPercent.toFixed(1)}%</b>
                      </Text>
                      <Slider
                        min={2.0}
                        max={10.0}
                        step={0.2}
                        value={s.trackThicknessPercent}
                        onChange={(v) => editor.patchSettings({ trackThicknessPercent: v })}
                      />
                      <Text size="xs" c="dimmed" mt={4}>
                        Controls the width of the racetrack lanes. Default ~4.2% (~45px) keeps the track sleek and non-intrusive.
                      </Text>
                    </div>

                    <Switch
                      label="Show Track Rumble Strips / Curbs"
                      checked={s.showTrackBorders}
                      onChange={(e) => editor.patchSettings({ showTrackBorders: e.currentTarget.checked })}
                    />

                    <Select
                      label="Leaderboard Position"
                      description="Pick a spot that doesn't cover your camera. It moves inward to stay off the track."
                      data={LEADERBOARD_POSITION_OPTIONS}
                      value={String(s.leaderboardPosition)}
                      onChange={(v) =>
                        v !== null && editor.patchSettings({ leaderboardPosition: Number.parseInt(v, 10) })
                      }
                    />

                    <div>
                      <Text size="sm" fw={500} mb={4}>
                        Racers on Leaderboard: <b>{s.leaderboardRows}</b>
                      </Text>
                      <Slider
                        min={1}
                        max={12}
                        step={1}
                        value={s.leaderboardRows}
                        disabled={s.leaderboardPosition === 8}
                        onChange={(v) => editor.patchSettings({ leaderboardRows: v })}
                      />
                      <Text size="xs" c="dimmed" mt={4}>
                        Fewer racers cover less of your stream.
                      </Text>
                    </div>
                  </Stack>
                </Paper>
              </Grid.Col>

              <Grid.Col span={{ base: 12, md: 5 }}>{renderLiveTester()}</Grid.Col>
            </Grid>
          </Tabs.Panel>

          {/* TAB 2: MODES & RULES */}
          <Tabs.Panel value="modes">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="md">
                    <Text fw={700} size="sm">
                      Race Format & Timing
                    </Text>

                    <Select
                      label="Default Race Mode"
                      data={GAME_MODE_OPTIONS}
                      value={String(s.defaultGameMode)}
                      onChange={(v) =>
                        v !== null && editor.patchSettings({ defaultGameMode: Number.parseInt(v, 10) })
                      }
                    />

                    <div>
                      <Text size="sm" fw={500} mb={4}>
                        Lobby Registration Window: <b>{s.lobbyDurationSeconds} seconds</b>
                      </Text>
                      <Slider
                        min={15}
                        max={180}
                        step={5}
                        value={s.lobbyDurationSeconds}
                        onChange={(v) => editor.patchSettings({ lobbyDurationSeconds: v })}
                      />
                      <Text size="xs" c="dimmed" mt={4}>
                        Time window for viewers to type <code>!race [emote]</code> before the countdown lights and simultaneous launch.
                      </Text>
                    </div>

                    <div>
                      <Text size="sm" fw={500} mb={4}>
                        Total Laps: <b>{s.totalLaps} lap(s)</b>
                      </Text>
                      <Slider
                        min={1}
                        max={6}
                        step={1}
                        value={s.totalLaps}
                        onChange={(v) => editor.patchSettings({ totalLaps: v })}
                      />
                    </div>

                    <div>
                      <Text size="sm" fw={500} mb={4}>
                        Max Racers per Heat: <b>{s.maxRacersPerHeat} racers</b>
                      </Text>
                      <Slider
                        min={2}
                        max={24}
                        step={1}
                        value={s.maxRacersPerHeat}
                        onChange={(v) => editor.patchSettings({ maxRacersPerHeat: v })}
                      />
                    </div>

                    <div>
                      <Text size="sm" fw={500} mb={4}>
                        Max Lobby Racers:{' '}
                        <b>{s.maxLobbyRacers === 0 ? 'Unlimited (0)' : `${s.maxLobbyRacers} racers`}</b>
                      </Text>
                      <Slider
                        min={0}
                        max={120}
                        step={5}
                        value={s.maxLobbyRacers}
                        onChange={(v) => editor.patchSettings({ maxLobbyRacers: v })}
                      />
                      <Text size="xs" c="dimmed" mt={4}>
                        Maximum viewers allowed to join the starting grid (0 for unlimited). Entrants exceeding racers per heat automatically split across qualifying heats.
                      </Text>
                    </div>

                    <div>
                      <Text size="sm" fw={500} mb={4}>
                        Base Vehicle Speed: <b>{s.baseSpeed.toFixed(2)}x</b> (Default: 0.50x)
                      </Text>
                      <Slider
                        min={0.2}
                        max={2.0}
                        step={0.05}
                        value={s.baseSpeed}
                        onChange={(v) => editor.patchSettings({ baseSpeed: v })}
                      />
                    </div>

                    <Switch
                      label="Auto-Open Lobby when a Viewer types !race"
                      checked={s.autoStartOnCommand}
                      onChange={(e) => editor.patchSettings({ autoStartOnCommand: e.currentTarget.checked })}
                    />

                    <Select
                      label="Control Command Minimum Rank"
                      description="Minimum rank required to run !race start, !race stop, and !race launch from chat."
                      data={CONTROL_RANK_OPTIONS}
                      value={String(s.controlCommandMinimumRank)}
                      onChange={(v) =>
                        v !== null &&
                        editor.patchSettings({ controlCommandMinimumRank: Number.parseInt(v, 10) })
                      }
                    />
                  </Stack>
                </Paper>
              </Grid.Col>

              <Grid.Col span={{ base: 12, md: 5 }}>{renderLiveTester()}</Grid.Col>
            </Grid>
          </Tabs.Panel>

          {/* TAB 3: PHYSICS & HAZARDS */}
          <Tabs.Panel value="physics">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <Stack gap="md">
                  <Paper withBorder p="md" radius="sm" className="ptb-surface">
                    <Stack gap="md">
                      <Text fw={700} size="sm">
                        Suspense & Track Action Tuning
                      </Text>

                      <Switch
                        label="Enable Vehicle-to-Vehicle Bumping Collisions"
                        checked={s.enableVehicleCollisions}
                        onChange={(e) =>
                          editor.patchSettings({ enableVehicleCollisions: e.currentTarget.checked })
                        }
                      />

                      <Switch
                        label="Enable Slipstream / Drafting Overtake Boosts"
                        checked={s.enableDrafting}
                        onChange={(e) => editor.patchSettings({ enableDrafting: e.currentTarget.checked })}
                      />

                      <Switch
                        label="Enable Track Debris & Boost Pads"
                        checked={s.enableDebrisHazards}
                        onChange={(e) =>
                          editor.patchSettings({ enableDebrisHazards: e.currentTarget.checked })
                        }
                      />

                      {s.enableDebrisHazards && (
                        <div>
                          <Text size="sm" fw={500} mb={4}>
                            Debris & Hazard Density: <b>{s.debrisDensity} hazards</b>
                          </Text>
                          <Slider
                            min={0}
                            max={14}
                            step={1}
                            value={s.debrisDensity}
                            onChange={(v) => editor.patchSettings({ debrisDensity: v })}
                          />
                          <Text size="xs" c="dimmed" mt={4}>
                            Scatters oil slicks/ice (360 spinouts), traffic cones, and boost pads along the circuit.
                          </Text>
                        </div>
                      )}

                      <Divider />

                      <Switch
                        label="Enable Rubber-Banding (Catch-Up Mechanic)"
                        checked={s.enableRubberBanding}
                        onChange={(e) =>
                          editor.patchSettings({ enableRubberBanding: e.currentTarget.checked })
                        }
                      />

                      {s.enableRubberBanding && (
                        <div>
                          <Text size="sm" fw={500} mb={4}>
                            Catch-Up Strength: <b>{Math.round(s.rubberBandStrength * 100)}%</b>
                          </Text>
                          <Slider
                            min={0.05}
                            max={0.6}
                            step={0.05}
                            value={s.rubberBandStrength}
                            onChange={(v) => editor.patchSettings({ rubberBandStrength: v })}
                          />
                          <Text size="xs" c="dimmed" mt={4}>
                            Grants trailing vehicles a gentle speed bonus so races stay tight and photofinishes happen frequently.
                          </Text>
                        </div>
                      )}
                    </Stack>
                  </Paper>

                  <Paper withBorder p="md" radius="sm" className="ptb-surface">
                    <Stack gap="md">
                      <Text fw={700} size="sm">
                        Vehicle Durability & Combat
                      </Text>

                      <div>
                        <Switch
                          color="ptbError"
                          label="Enable Vehicle Damage & Durability"
                          checked={s.enableVehicleDamage}
                          onChange={(e) =>
                            editor.patchSettings({ enableVehicleDamage: e.currentTarget.checked })
                          }
                        />
                        <Text size="xs" c="dimmed" mt={4}>
                          Enables HP health bars, collision ramming damage, and detachable parts (bumpers, spoilers, wheels). Always active in Demolition Derby mode.
                        </Text>
                      </div>

                      <div>
                        <Switch
                          label="Spawn Arena Item Pickups (Wrenches & Shields)"
                          checked={s.enableItemPickups}
                          onChange={(e) =>
                            editor.patchSettings({ enableItemPickups: e.currentTarget.checked })
                          }
                        />
                        <Text size="xs" c="dimmed" mt={4}>
                          Spawns repair wrenches (+35 HP) and spiked shields (5s invulnerable ramming aura) on track.
                        </Text>
                      </div>

                      <div>
                        <Text size="sm" fw={500} mb={4}>
                          Starting Vehicle Durability: <b>{s.startingHealth} HP</b>
                        </Text>
                        <Slider
                          min={50}
                          max={200}
                          step={10}
                          value={s.startingHealth}
                          onChange={(v) => editor.patchSettings({ startingHealth: v })}
                        />
                      </div>

                      <div>
                        <Text size="sm" fw={500} mb={4}>
                          Ramming Damage Multiplier: <b>{s.ramDamageMultiplier.toFixed(1)}x</b>
                        </Text>
                        <Slider
                          min={0.5}
                          max={3.0}
                          step={0.1}
                          value={s.ramDamageMultiplier}
                          onChange={(v) => editor.patchSettings({ ramDamageMultiplier: v })}
                        />
                      </div>

                      <NumberInput
                        label="Derby Knockout Bonus Score"
                        description="Score added to a driver whenever they total an opponent kart."
                        min={0}
                        max={500}
                        allowDecimal={false}
                        value={s.derbyKnockoutPoints}
                        onChange={(v) =>
                          editor.patchSettings({ derbyKnockoutPoints: typeof v === 'number' ? v : 0 })
                        }
                      />
                    </Stack>
                  </Paper>
                </Stack>
              </Grid.Col>

              <Grid.Col span={{ base: 12, md: 5 }}>{renderLiveTester()}</Grid.Col>
            </Grid>
          </Tabs.Panel>

          {/* TAB 4: SCORE & AUDIO */}
          <Tabs.Panel value="points-audio">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <Stack gap="md">
                  <Paper withBorder p="md" radius="sm" className="ptb-surface">
                    <Stack gap="sm">
                      <Group gap="xs">
                        <Trophy size={16} />
                        <Text fw={700} size="sm">
                          Placement Score
                        </Text>
                      </Group>
                      <Text size="xs" c="dimmed">
                        Each racer's score is sent to the Race End trigger as %Score%. Racing does not pay points
                        itself: use an Outcome Automation on Race End to turn the score into points.
                      </Text>
                      <Grid gap="md">
                        <Grid.Col span={{ base: 12, sm: 6, lg: 3 }}>
                          <NumberInput
                            label="1st Place Score"
                            min={0}
                            max={1000}
                            allowDecimal={false}
                            value={s.winPointsFirst}
                            onChange={(v) =>
                              editor.patchSettings({ winPointsFirst: typeof v === 'number' ? v : 0 })
                            }
                          />
                        </Grid.Col>
                        <Grid.Col span={{ base: 12, sm: 6, lg: 3 }}>
                          <NumberInput
                            label="2nd Place Score"
                            min={0}
                            max={1000}
                            allowDecimal={false}
                            value={s.winPointsSecond}
                            onChange={(v) =>
                              editor.patchSettings({ winPointsSecond: typeof v === 'number' ? v : 0 })
                            }
                          />
                        </Grid.Col>
                        <Grid.Col span={{ base: 12, sm: 6, lg: 3 }}>
                          <NumberInput
                            label="3rd Place Score"
                            min={0}
                            max={1000}
                            allowDecimal={false}
                            value={s.winPointsThird}
                            onChange={(v) =>
                              editor.patchSettings({ winPointsThird: typeof v === 'number' ? v : 0 })
                            }
                          />
                        </Grid.Col>
                        <Grid.Col span={{ base: 12, sm: 6, lg: 3 }}>
                          <NumberInput
                            label="Participation Score"
                            min={0}
                            max={1000}
                            allowDecimal={false}
                            value={s.participationPoints}
                            onChange={(v) =>
                              editor.patchSettings({ participationPoints: typeof v === 'number' ? v : 0 })
                            }
                          />
                        </Grid.Col>
                      </Grid>
                    </Stack>
                  </Paper>

                  <DropGameAudioPanel
                    title="Racing Sound Effects"
                    description="Configure optional sounds for countdowns, engines, skids, collisions, boost pads, and victory fanfare."
                    maxConcurrentSounds={s.maxConcurrentSounds}
                    maxConcurrentSoundsLimit={6}
                    onMaxConcurrentSoundsChange={(v) => editor.patchSettings({ maxConcurrentSounds: v })}
                    items={RACING_SOUNDS}
                    getSoundConfig={(key) => s[key] as DropGameSoundConfigDto}
                    onSoundConfigChange={(key, value) =>
                      editor.patchSettings({ [key]: value } as Partial<RacingGameSettingsDto>)
                    }
                  />
                </Stack>
              </Grid.Col>

              <Grid.Col span={{ base: 12, md: 5 }}>{renderLiveTester()}</Grid.Col>
            </Grid>
          </Tabs.Panel>

          {/* TAB 5: MESSAGES & CHAT */}
          <Tabs.Panel value="messages">
            <Stack gap="md">
              <Paper withBorder p="md" radius="sm" className="ptb-surface">
                <Group justify="space-between" align="center" wrap="wrap" gap="md">
                  <div>
                    <Text fw={700} size="sm">
                      Race Chat Broadcasts
                    </Text>
                    <Text size="sm" c="dimmed">
                      Enable or disable global race announcements in Twitch chat for lobby, starts, heats, and victories.
                    </Text>
                  </div>
                  <Switch
                    label="Announce Race Status in Chat"
                    checked={s.announceSessionStatusInChat}
                    onChange={(e) =>
                      editor.patchSettings({ announceSessionStatusInChat: e.currentTarget.checked })
                    }
                  />
                </Group>
              </Paper>

              {defaultMessages && (
                <RacingMessagesEditor
                  messages={s.messages}
                  defaultMessages={defaultMessages}
                  onChange={(next) => editor.patchSettings({ messages: next })}
                />
              )}
            </Stack>
          </Tabs.Panel>

          {/* TAB 6: AUTOMATION & TRIGGERS */}
          <Tabs.Panel value="automation">
            <Grid gap="md">
              <Grid.Col span={{ base: 12, md: 6 }}>
                <GameOutcomeAutomationPanel
                  defaultCommandName="race"
                  gameTitle="Racing"
                  enabled={activeTab === 'automation'}
                />
              </Grid.Col>
              <Grid.Col span={{ base: 12, md: 6 }}>
                <GameOutcomeAutomationPanel
                  defaultCommandName="timetrial"
                  gameTitle="Time Trial"
                  enabled={activeTab === 'automation'}
                />
              </Grid.Col>
            </Grid>
          </Tabs.Panel>
        </Tabs>
      )}

      <ConfirmDialog
        opened={editor.resetConfirmOpen}
        onClose={() => editor.setResetConfirmOpen(false)}
        title="Reset Racing Settings"
        message="Reset all Racing Minigame settings to default values?"
        onConfirm={editor.resetNow}
        pending={editor.resetting}
        confirmLabel="Reset to Defaults"
        confirmColor="ptbWarning"
      />
    </OverlayGameLayout>
  );
}
