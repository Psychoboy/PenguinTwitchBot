import {
  Accordion,
  Alert,
  Badge,
  Button,
  ColorInput,
  Container,
  Divider,
  Grid,
  Group,
  NavLink,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, ArrowLeft, Palette, Plus, RotateCcw, Save, Trash2 } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import {
  fetchGameThemes,
  restoreStockGameThemes,
  saveGameThemes,
  type DropGameSoundOverrideDto,
  type DropGameThemeDto,
} from '../../../api/gamesAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { MediaUrlPicker } from '../../../components/MediaUrlPicker';
import { DropGameSoundEditor } from './shared/DropGameSoundEditor';
import { HelpButton } from '../../../components/help/HelpButton';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';

const SEASON_PRESETS = [
  { value: 'spring', label: 'Spring (Cherry Blossoms)' },
  { value: 'summer', label: 'Summer (Tropical Pool Party)' },
  { value: 'fall', label: 'Fall (Autumn Leaf Pile)' },
  { value: 'winter', label: 'Winter (Snowy Frost)' },
  { value: 'halloween', label: 'Halloween (Spooky Cauldron)' },
  { value: 'christmas', label: 'Christmas (Holiday Celebration)' },
];

const BG_PARTICLE_TYPES = [
  { value: 'petals', label: 'Blossom Petals' },
  { value: 'bubbles', label: 'Beach Bubbles' },
  { value: 'leaves', label: 'Autumn Leaves' },
  { value: 'snow', label: 'Snowflakes' },
  { value: 'stars', label: 'Sparkle Stars' },
  { value: 'bats', label: 'Spooky Bats' },
  { value: 'none', label: 'None' },
];

const LANDING_PARTICLE_TYPES = [
  { value: 'leaves', label: 'Autumn Leaves Burst' },
  { value: 'petals', label: 'Cherry Petals Poof' },
  { value: 'snow', label: 'Snow Powder Puff' },
  { value: 'splash', label: 'Water Splash' },
  { value: 'candies', label: 'Halloween Treats / Candies' },
  { value: 'confetti', label: 'Holiday Sparkles & Confetti' },
  { value: 'none', label: 'None' },
];

const SOUND_GROUPS: {
  groupId: string;
  label: string;
  items: { key: string; title: string }[];
}[] = [
  {
    groupId: 'balloon',
    label: 'Balloon Ascent Sounds (7)',
    items: [
      { key: 'balloonStartSound', title: 'Balloon Start Sound' },
      { key: 'balloonEndSound', title: 'Balloon End Sound' },
      { key: 'balloonLaunchSound', title: 'Balloon Launch Sound' },
      { key: 'balloonPopSound', title: 'Balloon Pop Sound' },
      { key: 'balloonBonkSound', title: 'Balloon Heavy Impact / Bonk Sound' },
      { key: 'balloonNudgeSound', title: 'Balloon Light Nudge Sound' },
      { key: 'balloonWinSound', title: 'Balloon Win Sound' },
    ],
  },
  {
    groupId: 'curling',
    label: 'Curling / Shuffleboard Sounds (8)',
    items: [
      { key: 'curlingStartSound', title: 'Curling Start Sound' },
      { key: 'curlingEndSound', title: 'Curling End Sound' },
      { key: 'curlingSlideSound', title: 'Curling Stone Slide Sound' },
      { key: 'curlingSweepSound', title: 'Curling Sweeping Sound' },
      { key: 'curlingHitSound', title: 'Curling Stone Hit Sound' },
      { key: 'curlingScoreSound', title: 'Curling Score Sound' },
      { key: 'curlingWinSound', title: 'Curling Bullseye / Win Sound' },
      { key: 'curlingFoulSound', title: 'Curling Foul / Miss Sound' },
    ],
  },
  {
    groupId: 'golf',
    label: 'Golf (Chip & Putt) Sounds (7)',
    items: [
      { key: 'golfStartSound', title: 'Golf Start Sound' },
      { key: 'golfEndSound', title: 'Golf End Sound' },
      { key: 'golfStrikeSound', title: 'Golf Club Strike Sound' },
      { key: 'golfBounceSound', title: 'Golf Turf Bounce Sound' },
      { key: 'golfCupSound', title: 'Golf Cup Rattle Sound' },
      { key: 'golfLipOutSound', title: 'Golf Rim Lip-Out Sound' },
      { key: 'golfWinSound', title: 'Golf Hole-in-One / Win Fanfare' },
    ],
  },
  {
    groupId: 'racing',
    label: 'Racing Sounds (7)',
    items: [
      { key: 'racingStartSound', title: 'Race Countdown / Start Sound' },
      { key: 'racingEndSound', title: 'Race Finish Sound' },
      { key: 'racingEngineSound', title: 'Engine Acceleration Sound' },
      { key: 'racingScreechSound', title: 'Tire Screech / Spinout Sound' },
      { key: 'racingCrashSound', title: 'Vehicle Bump / Collision Sound' },
      { key: 'racingBoostSound', title: 'Turbo Boost Pad Sound' },
      { key: 'racingWinSound', title: 'Checkered Flag / Victory Fanfare' },
    ],
  },
  {
    groupId: 'platform',
    label: 'Platforms Roulette Sounds (8)',
    items: [
      { key: 'platformStartSound', title: 'Round Start Sound' },
      { key: 'platformEndSound', title: 'Round End Sound' },
      { key: 'platformLandSound', title: 'Player Lands on a Platform' },
      { key: 'platformWobbleSound', title: 'Platform Wobble / Shake' },
      { key: 'platformFakeOutSound', title: 'False Alarm Crack' },
      { key: 'platformDrumrollSound', title: 'Final Standoff Drumroll' },
      { key: 'platformFallSound', title: 'Platform Falls' },
      { key: 'platformWinSound', title: 'Last Platform Standing / Win' },
    ],
  },
  {
    groupId: 'parachute',
    label: 'Parachute Sounds (10)',
    items: [
      { key: 'parachuteStartSound', title: 'Parachute Start Sound' },
      { key: 'parachuteEndSound', title: 'Parachute End Sound' },
      { key: 'parachuteDropSound', title: 'Parachute Drop Sound' },
      { key: 'parachuteFlapSound', title: 'Parachute Flap / Open Sound' },
      { key: 'parachuteWinSound', title: 'Parachute Win Sound' },
      { key: 'parachuteRocketLaunchSound', title: 'Parachute Rocket Launch Sound' },
      { key: 'parachuteRocketExplodeSound', title: 'Parachute Rocket Detonation Sound' },
      { key: 'parachutePopSound', title: 'Parachute Pop / Sabotage Sound' },
      { key: 'parachuteCannonballSound', title: 'Cannonball Splash Sound (Water Landing)' },
      { key: 'parachuteCrashLandSound', title: 'Crash Splat Sound (Ground Landing)' },
    ],
  },
  {
    groupId: 'plinko',
    label: 'Plinko Sounds (5)',
    items: [
      { key: 'plinkoStartSound', title: 'Plinko Start Sound' },
      { key: 'plinkoEndSound', title: 'Plinko End Sound' },
      { key: 'plinkoDropSound', title: 'Plinko Drop Sound' },
      { key: 'plinkoWinSound', title: 'Plinko Win Sound' },
      { key: 'plinkoPegCollisionSound', title: 'Plinko Peg Collision Sound' },
    ],
  },
];

function createDefaultSoundOverride(): DropGameSoundOverrideDto {
  return { override: false, enabled: true, audioFile: '', volume: 50, volumeDb: null };
}

function createNewCustomTheme(existingCount: number): DropGameThemeDto {
  const suffix = Math.random().toString(16).slice(2, 8);
  const theme: DropGameThemeDto = {
    id: `custom_${suffix}`,
    name: `Custom Theme ${existingCount + 1}`,
    isStock: false,
    seasonPreset: 'spring',
    enableBackgroundParticles: true,
    particleType: 'stars',
    particleDensity: 35,
    enableLandingParticles: true,
    landingParticleType: 'confetti',
    landingParticleDensity: 36,
    primaryColor: '#A855F7',
    secondaryColor: '#EC4899',
    accentColor: '#FACC15',
    targetColor: '#22C55E',
    textColor: '#FFFFFF',
    defaultCharacterImageUrl: '',
    defaultDropletImageUrl: '',
    parachuteCanopyImageUrl: '',
    targetPlatformImageUrl: '',
    plinkoBoardBackgroundImageUrl: '',
    plinkoPegImageUrl: '',
    plinkoWinningSlotImageUrl: '',
    plinkoDividerImageUrl: '',
    balloonCanopyImageUrl: '',
    balloonCloudPlatformImageUrl: '',
    balloonDebrisImageUrl: '',
    balloonDartImageUrl: '',
    balloonAnvilImageUrl: '',
    balloonNudgeImageUrl: '',
    balloonWindGustImageUrl: '',
    curlingStoneImageUrl: '',
    curlingHouseImageUrl: '',
    golfBallImageUrl: '',
    golfFlagPinImageUrl: '',
    golfGreenImageUrl: '',
    racingVehicleImageUrl: '',
    racingTrackImageUrl: '',
    racingHazardImageUrl: '',
    racingBoostImageUrl: '',
  };
  for (const group of SOUND_GROUPS) {
    for (const item of group.items) {
      theme[item.key] = createDefaultSoundOverride();
    }
  }
  return theme;
}

export function GameThemesPage() {
  const queryClient = useQueryClient();
  const [draftState, setDraftState] = useState<{ themes: DropGameThemeDto[]; rev: number } | null>(null);
  const [selectedId, setSelectedId] = useState<string | null>(null);

  const query = useQuery({
    queryKey: ['admin-game-themes'],
    queryFn: ({ signal }) => fetchGameThemes(signal),
  });

  const themes = draftState?.themes ?? query.data?.themes ?? [];
  const fallbacks = query.data?.soundFallbacks ?? {};
  const selectedTheme =
    themes.find((t) => t.id === selectedId) ?? themes[0] ?? null;

  const setDraftThemes = (nextThemes: DropGameThemeDto[]) => {
    setDraftState((prev) => ({ themes: nextThemes, rev: (prev?.rev ?? 0) + 1 }));
  };

  const updateSelectedTheme = (updater: (theme: DropGameThemeDto) => DropGameThemeDto) => {
    if (!selectedTheme) return;
    setDraftState((prev) => {
      const base = prev?.themes ?? query.data?.themes ?? [];
      return {
        themes: base.map((t) => (t.id === selectedTheme.id ? updater(t) : t)),
        rev: (prev?.rev ?? 0) + 1,
      };
    });
  };

  const saveMutation = useMutation({
    mutationFn: (vars: { themes: DropGameThemeDto[]; rev: number | null }) => saveGameThemes(vars.themes),
    onSuccess: (updated, vars) => {
      queryClient.setQueryData(['admin-game-themes'], updated);
      setDraftState((prev) => {
        if (!prev || (vars.rev !== null && prev.rev === vars.rev)) {
          return null;
        }
        return prev;
      });
      notifications.show({ color: 'ptbSuccess', message: 'Theme settings saved!' });
    },
    onError: (err) => {
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to save theme settings.',
      });
    },
  });

  const restoreMutation = useMutation({
    mutationFn: restoreStockGameThemes,
    onSuccess: (updated) => {
      queryClient.setQueryData(['admin-game-themes'], updated);
      setDraftState((prev) => {
        if (!prev) return null;
        const stockThemes = updated.themes.filter((t) => t.isStock);
        const merged = [...prev.themes];
        for (const stock of stockThemes) {
          const idx = merged.findIndex((t) => t.id.toLowerCase() === stock.id.toLowerCase());
          if (idx >= 0) {
            merged[idx] = stock;
          } else {
            merged.unshift(stock);
          }
        }
        return { themes: merged, rev: prev.rev + 1 };
      });
      notifications.show({
        color: 'ptbInfo',
        message: 'Restored stock seasonal and holiday themes (Spring, Summer, Fall, Winter, Halloween, Christmas).',
      });
    },
    onError: (err) => {
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to restore stock themes.',
      });
    },
  });

  const handleCreateCustom = () => {
    const customCount = themes.filter((t) => !t.isStock).length;
    const created = createNewCustomTheme(customCount);
    setDraftThemes([...themes, created]);
    setSelectedId(created.id);
  };

  const handleDeleteSelected = () => {
    if (!selectedTheme || selectedTheme.isStock) return;
    const next = themes.filter((t) => t.id !== selectedTheme.id);
    setDraftThemes(next);
    setSelectedId(next[0]?.id ?? null);
  };

  return (
    <AdminAccessGuard>
      <Container fluid px="md" py="sm">
        <Stack gap="md">
          <Group justify="space-between" align="center" wrap="wrap" gap="sm">
            <Group gap="sm" align="center" wrap="wrap">
              <Button component={Link} to="/games" variant="subtle" size="xs" leftSection={<ArrowLeft size={14} />}>
                All Games
              </Button>
              <Palette size={26} color="var(--ptb-primary)" />
              <div>
                <Title order={2}>Minigame Themes &amp; Assets</Title>
                <Text size="xs" c="dimmed">
                  Customize seasonal visuals, custom sprites, particle systems, and audio overrides for Balloon Ascent, Curling / Shuffleboard, Golf, Parachute Drop, Plinko, and Racing.
                </Text>
              </div>
              <HelpButton topic="game-themes" />
            </Group>

            <Group gap="xs" wrap="wrap">
              <Button
                size="sm"
                variant="outline"
                color="ptbWarning"
                leftSection={<RotateCcw size={15} />}
                loading={restoreMutation.isPending}
                onClick={() => restoreMutation.mutate()}
              >
                Restore Stock Themes
              </Button>
              <Button
                size="sm"
                leftSection={<Save size={15} />}
                loading={saveMutation.isPending}
                disabled={themes.length === 0}
                onClick={() => saveMutation.mutate({ themes, rev: draftState?.rev ?? null })}
              >
                Save All Themes
              </Button>
            </Group>
          </Group>

          {query.isLoading ? (
            <Skeleton height={360} />
          ) : query.isError && !query.data ? (
            <QueryErrorAlert title="Could not load themes" error={query.error} onRetry={() => void query.refetch()} />
          ) : query.data && !query.data.dropGamesEnabled ? (
            <Alert color="ptbWarning" icon={<AlertCircle size={16} />}>
              Minigames are currently disabled. Enable them on the Bot Settings page.
            </Alert>
          ) : (
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, md: 3 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="sm">
                    <Group justify="space-between" align="center">
                      <Text fw={700} size="sm">Themes</Text>
                      <Button size="compact-xs" leftSection={<Plus size={13} />} onClick={handleCreateCustom}>
                        New Theme
                      </Button>
                    </Group>

                    <Stack gap={2}>
                      {themes.map((theme) => (
                        <NavLink
                          key={theme.id}
                          component="button"
                          active={selectedTheme?.id === theme.id}
                          onClick={() => setSelectedId(theme.id)}
                          label={
                            <Group justify="space-between" wrap="nowrap" gap="xs">
                              <Group gap="xs" wrap="nowrap" style={{ minWidth: 0 }}>
                                <span
                                  style={{
                                    display: 'inline-block',
                                    width: 14,
                                    height: 14,
                                    borderRadius: '50%',
                                    backgroundColor: theme.primaryColor,
                                    border: `2px solid ${theme.secondaryColor}`,
                                    flexShrink: 0,
                                  }}
                                />
                                <Text size="xs" fw={500} truncate>{theme.name}</Text>
                              </Group>
                              {theme.isStock && (
                                <Badge size="xs" variant="outline" color="ptbInfo">Stock</Badge>
                              )}
                            </Group>
                          }
                        />
                      ))}
                    </Stack>

                    <Divider />
                    <Button
                      size="xs"
                      variant="outline"
                      fullWidth
                      loading={restoreMutation.isPending}
                      onClick={() => restoreMutation.mutate()}
                    >
                      Restore Default Stock Themes
                    </Button>
                  </Stack>
                </Paper>
              </Grid.Col>

              <Grid.Col span={{ base: 12, md: 9 }}>
                {selectedTheme && (
                  <Paper withBorder p="md" radius="sm" className="ptb-surface">
                    <Stack gap="md">
                      <Group justify="space-between" align="center" wrap="wrap" gap="xs">
                        <Text fw={700} size="md">
                          Editing Theme: {selectedTheme.name} ({selectedTheme.id})
                        </Text>
                        {!selectedTheme.isStock && (
                          <Button
                            size="xs"
                            color="ptbError"
                            variant="outline"
                            leftSection={<Trash2 size={13} />}
                            onClick={handleDeleteSelected}
                          >
                            Delete Theme
                          </Button>
                        )}
                      </Group>

                      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                        <TextInput
                          label="Theme Display Name"
                          value={selectedTheme.name}
                          onChange={(e) => {
                            const name = e.currentTarget.value;
                            updateSelectedTheme((t) => ({ ...t, name }));
                          }}
                        />
                        <Select
                          label="Seasonal Style"
                          data={SEASON_PRESETS}
                          value={selectedTheme.seasonPreset}
                          onChange={(val) => val && updateSelectedTheme((t) => ({ ...t, seasonPreset: val }))}
                        />
                      </SimpleGrid>

                      <Paper withBorder p="sm" radius="sm">
                        <Stack gap="xs">
                          <Text fw={700} size="xs">Seasonal Particle Systems</Text>
                          <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                            <Paper withBorder p="sm" radius="sm">
                              <Stack gap="xs">
                                <Group justify="space-between">
                                  <Text size="xs" fw={600}>Background Ambient Particles</Text>
                                  <Switch
                                    size="xs"
                                    checked={selectedTheme.enableBackgroundParticles}
                                    onChange={(e) => {
                                      const checked = e.currentTarget.checked;
                                      updateSelectedTheme((t) => ({ ...t, enableBackgroundParticles: checked }));
                                    }}
                                  />
                                </Group>
                                {selectedTheme.enableBackgroundParticles ? (
                                  <SimpleGrid cols={2} spacing="xs">
                                    <Select
                                      size="xs"
                                      label="Type"
                                      data={BG_PARTICLE_TYPES}
                                      value={selectedTheme.particleType}
                                      onChange={(v) => v && updateSelectedTheme((t) => ({ ...t, particleType: v }))}
                                    />
                                    <NumberInput
                                      size="xs"
                                      label="Density (5-80)"
                                      min={5}
                                      max={80}
                                      allowDecimal={false}
                                      value={selectedTheme.particleDensity}
                                      onChange={(v) =>
                                        typeof v === 'number' &&
                                        updateSelectedTheme((t) => ({ ...t, particleDensity: v }))
                                      }
                                    />
                                  </SimpleGrid>
                                ) : (
                                  <Text size="xs" c="dimmed">
                                    Background is clear (ambient particles turned off).
                                  </Text>
                                )}
                              </Stack>
                            </Paper>

                            <Paper withBorder p="sm" radius="sm">
                              <Stack gap="xs">
                                <Group justify="space-between">
                                  <Text size="xs" fw={600}>Landing Pad Impact Particles</Text>
                                  <Switch
                                    size="xs"
                                    checked={selectedTheme.enableLandingParticles}
                                    onChange={(e) => {
                                      const checked = e.currentTarget.checked;
                                      updateSelectedTheme((t) => ({ ...t, enableLandingParticles: checked }));
                                    }}
                                  />
                                </Group>
                                {selectedTheme.enableLandingParticles ? (
                                  <SimpleGrid cols={2} spacing="xs">
                                    <Select
                                      size="xs"
                                      label="Type"
                                      data={LANDING_PARTICLE_TYPES}
                                      value={selectedTheme.landingParticleType}
                                      onChange={(v) =>
                                        v && updateSelectedTheme((t) => ({ ...t, landingParticleType: v }))
                                      }
                                    />
                                    <NumberInput
                                      size="xs"
                                      label="Amount (10-70)"
                                      min={10}
                                      max={70}
                                      allowDecimal={false}
                                      value={selectedTheme.landingParticleDensity}
                                      onChange={(v) =>
                                        typeof v === 'number' &&
                                        updateSelectedTheme((t) => ({ ...t, landingParticleDensity: v }))
                                      }
                                    />
                                  </SimpleGrid>
                                ) : (
                                  <Text size="xs" c="dimmed">Landing impact puff is turned off.</Text>
                                )}
                              </Stack>
                            </Paper>
                          </SimpleGrid>
                        </Stack>
                      </Paper>

                      <SimpleGrid cols={{ base: 2, sm: 4 }} spacing="sm">
                        <ColorInput
                          size="xs"
                          label="Primary Color"
                          value={selectedTheme.primaryColor}
                          onChange={(v) => updateSelectedTheme((t) => ({ ...t, primaryColor: v }))}
                        />
                        <ColorInput
                          size="xs"
                          label="Secondary Color"
                          value={selectedTheme.secondaryColor}
                          onChange={(v) => updateSelectedTheme((t) => ({ ...t, secondaryColor: v }))}
                        />
                        <ColorInput
                          size="xs"
                          label="Accent / Bullseye Color"
                          value={selectedTheme.accentColor}
                          onChange={(v) => updateSelectedTheme((t) => ({ ...t, accentColor: v }))}
                        />
                        <ColorInput
                          size="xs"
                          label="Target Pad Color"
                          value={selectedTheme.targetColor}
                          onChange={(v) => updateSelectedTheme((t) => ({ ...t, targetColor: v }))}
                        />
                      </SimpleGrid>

                      <Divider label="Custom Sprites & Media Overrides" labelPosition="left" />
                      <Text size="xs" c="dimmed">
                        Leave blank to use built-in seasonal vector and canvas art automatically.
                      </Text>

                      <Paper withBorder p="sm" radius="sm">
                        <Stack gap="xs">
                          <Text fw={700} size="xs">Shared Sprites &amp; Emotes</Text>
                          <SimpleGrid cols={{ base: 1, md: 2 }} spacing="sm">
                            <MediaUrlPicker
                              label="Character Emotes / Images"
                              kind="image"
                              allowEmotes
                              allowMultiple
                              entityKey={selectedTheme.id}
                              placeholder="Type emote name or image URL..."
                              helperText="Used when a viewer runs minigames without specifying an emote. Multiple items can be added to randomly pick one per turn."
                              value={selectedTheme.defaultCharacterImageUrl ?? ''}
                              onChange={(v) =>
                                updateSelectedTheme((t) => ({ ...t, defaultCharacterImageUrl: v }))
                              }
                            />
                            <MediaUrlPicker
                              label="Droplet / Debris Emotes / Images"
                              kind="image"
                              allowEmotes
                              allowMultiple
                              entityKey={selectedTheme.id}
                              placeholder="Type emote name or image URL..."
                              helperText="Used for interactive droplets & hazards when no custom emote is provided."
                              value={selectedTheme.defaultDropletImageUrl ?? ''}
                              onChange={(v) =>
                                updateSelectedTheme((t) => ({ ...t, defaultDropletImageUrl: v }))
                              }
                            />
                          </SimpleGrid>
                        </Stack>
                      </Paper>

                      <Accordion variant="separated" multiple defaultValue={['parachute']}>
                        <Accordion.Item value="balloon-visuals">
                          <Accordion.Control>
                            <Text fw={600} size="sm">Balloon Ascent Visuals</Text>
                          </Accordion.Control>
                          <Accordion.Panel>
                            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                              <MediaUrlPicker label="Balloon Canopy Image" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Optional custom balloon canopy sprite." value={selectedTheme.balloonCanopyImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, balloonCanopyImageUrl: v }))} />
                              <MediaUrlPicker label="Cloud Platform Image" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Optional custom cloud landing platform sprite." value={selectedTheme.balloonCloudPlatformImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, balloonCloudPlatformImageUrl: v }))} />
                              <MediaUrlPicker label="Dart Hazard Image (Sharp / Pop)" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Custom dart / puncturing projectile sprite." value={selectedTheme.balloonDartImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, balloonDartImageUrl: v }))} />
                              <MediaUrlPicker label="Anvil Hazard Image (Heavy Slam)" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Custom heavy anvil / weight projectile sprite." value={selectedTheme.balloonAnvilImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, balloonAnvilImageUrl: v }))} />
                              <MediaUrlPicker label="Nudge Hazard Image (Light Bump)" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Custom light bounce debris sprite." value={selectedTheme.balloonNudgeImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, balloonNudgeImageUrl: v }))} />
                              <MediaUrlPicker label="Wind Gust Hazard Image (Lateral Drift)" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Custom crosswind / puff sprite." value={selectedTheme.balloonWindGustImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, balloonWindGustImageUrl: v }))} />
                              <MediaUrlPicker label="General / Fallback Hazard Image" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Optional fallback debris sprite." value={selectedTheme.balloonDebrisImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, balloonDebrisImageUrl: v }))} />
                            </SimpleGrid>
                          </Accordion.Panel>
                        </Accordion.Item>

                        <Accordion.Item value="curling-visuals">
                          <Accordion.Control>
                            <Text fw={600} size="sm">Curling / Shuffleboard Visuals</Text>
                          </Accordion.Control>
                          <Accordion.Panel>
                            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                              <MediaUrlPicker label="Stone / Puck Image" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Optional custom granite stone or shuffleboard puck sprite." value={selectedTheme.curlingStoneImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, curlingStoneImageUrl: v }))} />
                              <MediaUrlPicker label="House / Target Rings Image" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Optional custom house target rings image." value={selectedTheme.curlingHouseImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, curlingHouseImageUrl: v }))} />
                            </SimpleGrid>
                          </Accordion.Panel>
                        </Accordion.Item>

                        <Accordion.Item value="golf-visuals">
                          <Accordion.Control>
                            <Text fw={600} size="sm">Golf (Chip &amp; Putt) Visuals</Text>
                          </Accordion.Control>
                          <Accordion.Panel>
                            <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
                              <MediaUrlPicker label="Golf Ball Image" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Optional custom golf ball sprite." value={selectedTheme.golfBallImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, golfBallImageUrl: v }))} />
                              <MediaUrlPicker label="Flagstick / Pin Image" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Optional custom flagstick sprite." value={selectedTheme.golfFlagPinImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, golfFlagPinImageUrl: v }))} />
                              <MediaUrlPicker label="Putting Green Image" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Optional custom putting green surface image." value={selectedTheme.golfGreenImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, golfGreenImageUrl: v }))} />
                            </SimpleGrid>
                          </Accordion.Panel>
                        </Accordion.Item>

                        <Accordion.Item value="racing-visuals">
                          <Accordion.Control>
                            <Text fw={600} size="sm">Racing Visuals</Text>
                          </Accordion.Control>
                          <Accordion.Panel>
                            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                              <MediaUrlPicker label="Custom Vehicle / Kart Image" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Optional custom kart/vehicle sprite." value={selectedTheme.racingVehicleImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, racingVehicleImageUrl: v }))} />
                              <MediaUrlPicker label="Custom Track Surface Image" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Optional custom asphalt / ice / road surface texture." value={selectedTheme.racingTrackImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, racingTrackImageUrl: v }))} />
                            </SimpleGrid>
                          </Accordion.Panel>
                        </Accordion.Item>

                        <Accordion.Item value="parachute">
                          <Accordion.Control>
                            <Text fw={600} size="sm">Parachute Drop Visuals</Text>
                          </Accordion.Control>
                          <Accordion.Panel>
                            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                              <MediaUrlPicker label="Parachute Canopy Image" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Optional custom parachute canopy sprite." value={selectedTheme.parachuteCanopyImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, parachuteCanopyImageUrl: v }))} />
                              <MediaUrlPicker label="Parachute Target Platform Image" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Optional custom landing platform image." value={selectedTheme.targetPlatformImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, targetPlatformImageUrl: v }))} />
                            </SimpleGrid>
                          </Accordion.Panel>
                        </Accordion.Item>

                        <Accordion.Item value="plinko-visuals">
                          <Accordion.Control>
                            <Text fw={600} size="sm">Plinko Bounce Visuals</Text>
                          </Accordion.Control>
                          <Accordion.Panel>
                            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                              <MediaUrlPicker label="Plinko Board Background Image" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Optional custom Plinko board background." value={selectedTheme.plinkoBoardBackgroundImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, plinkoBoardBackgroundImageUrl: v }))} />
                              <MediaUrlPicker label="Plinko Peg Image" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Optional custom peg sprite." value={selectedTheme.plinkoPegImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, plinkoPegImageUrl: v }))} />
                              <MediaUrlPicker label="Plinko Winning Slot Trophy Image" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Optional custom winning bucket decoration." value={selectedTheme.plinkoWinningSlotImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, plinkoWinningSlotImageUrl: v }))} />
                              <MediaUrlPicker label="Plinko Slot Divider Image" kind="image" allowEmotes entityKey={selectedTheme.id} helperText="Optional custom slot divider pillar." value={selectedTheme.plinkoDividerImageUrl ?? ''} onChange={(v) => updateSelectedTheme((t) => ({ ...t, plinkoDividerImageUrl: v }))} />
                            </SimpleGrid>
                          </Accordion.Panel>
                        </Accordion.Item>
                      </Accordion>

                      <Divider label="Theme Audio & Sound Overrides" labelPosition="left" />
                      <Text size="xs" c="dimmed">
                        Optionally customize or mute sounds specifically when this theme is active.
                      </Text>

                      <Accordion variant="separated" multiple>
                        {SOUND_GROUPS.map((group) => (
                          <Accordion.Item key={group.groupId} value={group.groupId}>
                            <Accordion.Control>
                              <Text fw={600} size="sm">{group.label}</Text>
                            </Accordion.Control>
                            <Accordion.Panel>
                              <Stack gap="xs">
                                {group.items.map((item) => {
                                  const rawOverride = selectedTheme[item.key] as DropGameSoundOverrideDto | undefined;
                                  const soundOverride = rawOverride ?? createDefaultSoundOverride();
                                  return (
                                    <DropGameSoundEditor
                                      key={`${selectedTheme.id}:${item.key}`}
                                      entityKey={selectedTheme.id}
                                      title={item.title}
                                      isThemeOverride
                                      soundOverride={soundOverride}
                                      fallbackInfo={fallbacks[item.key]}
                                      onSoundOverrideChange={(next) =>
                                        updateSelectedTheme((t) => ({ ...t, [item.key]: next }))
                                      }
                                    />
                                  );
                                })}
                              </Stack>
                            </Accordion.Panel>
                          </Accordion.Item>
                        ))}
                      </Accordion>
                    </Stack>
                  </Paper>
                )}
              </Grid.Col>
            </Grid>
          )}
        </Stack>
      </Container>
    </AdminAccessGuard>
  );
}
