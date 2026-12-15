import {
  Button,
  Divider,
  Grid,
  Group,
  Paper,
  Select,
  SimpleGrid,
  Slider,
  Stack,
  Switch,
  Tabs,
  Text,
} from '@mantine/core';
import { Palette, RotateCcw, Save, Volume2 } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import type { DropGameSoundConfigDto } from '../../../../api/gamesAdminApi';
import type {
  StarshipAppearanceSettingsDto,
  StarshipExpeditionSettingsDto,
  StarshipMetadataDto,
} from '../../../../api/starshipApi';
import { MediaUrlPicker } from '../../../../components/MediaUrlPicker';
import { DropGameSoundEditor } from '../shared/DropGameSoundEditor';

const DEFAULT_APPEARANCE: StarshipAppearanceSettingsDto = {
  panelColor: '#0a181d',
  textColor: '#edf5ef',
  mutedColor: '#a8c1bd',
  accentColor: '#66d0c2',
  highlightColor: '#f4bd68',
  warningColor: '#ef866f',
  panelOpacityPercent: 94,
  cornerRadiusPx: 7,
  fontFamily: 'Barlow Condensed',
  useShipAccent: true,
  animationsEnabled: true,
  showToasts: true,
  showRoleToasts: true,
  showRouteMap: true,
  overlayDisplayMode: 'AutomaticNoOverlap',
  showEffectChips: true,
  showVoteBars: true,
  showOddsPanel: true,
  showPath: true,
  useBuiltInShipArt: true,
  shipImages: [],
  useBuiltInObjectArt: true,
  objectImages: {},
};

const DEFAULT_SOUND: DropGameSoundConfigDto = {
  enabled: false,
  audioFile: '',
  volume: 50,
  volumeDb: null,
};

function joinImages(urls?: string[] | null): string {
  return (urls ?? []).join(', ');
}

function splitImages(val: string): string[] {
  return val
    .split(',')
    .map((s) => s.trim())
    .filter(Boolean);
}

function formatObjectKindLabel(kind: string): string {
  if (!kind) return 'Default';
  return kind
    .replace(/([a-z])([A-Z])/g, '$1 $2')
    .replace(/^./, (c) => c.toUpperCase());
}

interface StarshipAppearanceAudioTabProps {
  settings: StarshipExpeditionSettingsDto;
  metadata: StarshipMetadataDto;
  saving: boolean;
  onPatch: (patch: Partial<StarshipExpeditionSettingsDto>) => void;
  onSaveAppearance: () => void;
  onSaveAudio: () => void;
}

export function StarshipAppearanceAudioTab({
  settings,
  metadata,
  saving,
  onPatch,
  onSaveAppearance,
  onSaveAudio,
}: StarshipAppearanceAudioTabProps) {
  const [eventSample, setEventSample] = useState('event');
  const statusFrameRef = useRef<HTMLIFrameElement | null>(null);
  const eventFrameRef = useRef<HTMLIFrameElement | null>(null);
  const latestAppearanceRef = useRef(settings.appearance);

  useEffect(() => {
    latestAppearanceRef.current = settings.appearance;
    const post = (win: Window | null | undefined) => {
      if (win) {
        win.postMessage(
          { type: 'starship_preview_appearance', appearance: settings.appearance },
          window.location.origin,
        );
      }
    };
    post(statusFrameRef.current?.contentWindow);
    post(eventFrameRef.current?.contentWindow);
  }, [settings.appearance]);

  useEffect(() => {
    const onMessage = (event: MessageEvent) => {
      if (event.origin !== window.location.origin) return;
      const isPreviewFrame =
        event.source === statusFrameRef.current?.contentWindow ||
        event.source === eventFrameRef.current?.contentWindow;
      if (isPreviewFrame && event.data && event.data.type === 'starship_preview_ready') {
        (event.source as Window).postMessage(
          { type: 'starship_preview_appearance', appearance: latestAppearanceRef.current },
          window.location.origin,
        );
      }
    };
    window.addEventListener('message', onMessage);
    return () => window.removeEventListener('message', onMessage);
  }, []);

  const patchAppearance = (patch: Partial<StarshipAppearanceSettingsDto>) => {
    onPatch({ appearance: { ...settings.appearance, ...patch } });
  };

  const renderColorInput = (
    label: string,
    key: 'panelColor' | 'textColor' | 'mutedColor' | 'accentColor' | 'highlightColor' | 'warningColor',
  ) => (
    <Group gap="xs" align="center" wrap="nowrap">
      <input
        type="color"
        aria-label={label}
        value={settings.appearance[key] || '#000000'}
        onChange={(e) => patchAppearance({ [key]: e.currentTarget.value })}
        style={{ width: 36, height: 30, border: 'none', background: 'transparent', cursor: 'pointer' }}
      />
      <div>
        <Text size="xs" fw={500}>{label}</Text>
        <Text size="10px" c="dimmed" ff="monospace">{settings.appearance[key]}</Text>
      </div>
    </Group>
  );

  const sortedCatalog = [...settings.eventCatalog].sort(
    (a, b) => a.sortOrder - b.sortOrder || a.title.localeCompare(b.title),
  );

  return (
    <Tabs defaultValue="appearance">
      <Tabs.List mb="md">
        <Tabs.Tab value="appearance" leftSection={<Palette size={14} />}>
          Overlay Appearance & Art
        </Tabs.Tab>
        <Tabs.Tab value="audio" leftSection={<Volume2 size={14} />}>
          Audio Cues
        </Tabs.Tab>
      </Tabs.List>

      <Tabs.Panel value="appearance">
        <Grid gap="md" align="flex-start">
          <Grid.Col span={{ base: 12, lg: 6 }}>
            <Stack gap="md">
              <Paper withBorder p="md" radius="sm" className="ptb-surface">
                <Stack gap="sm">
                  <Group justify="space-between" align="center">
                    <Text fw={700} size="sm">Colors & Style</Text>
                    <Group gap="xs">
                      <Button
                        size="compact-xs"
                        variant="outline"
                        leftSection={<RotateCcw size={12} />}
                        onClick={() => patchAppearance(DEFAULT_APPEARANCE)}
                      >
                        Reset
                      </Button>
                      <Button
                        size="compact-xs"
                        leftSection={<Save size={12} />}
                        loading={saving}
                        disabled={saving}
                        onClick={onSaveAppearance}
                      >
                        Save Appearance
                      </Button>
                    </Group>
                  </Group>

                  <SimpleGrid cols={{ base: 2, sm: 3 }} spacing="sm">
                    {renderColorInput('Panel color', 'panelColor')}
                    {renderColorInput('Text color', 'textColor')}
                    {renderColorInput('Secondary text', 'mutedColor')}
                    {renderColorInput('Accent color', 'accentColor')}
                    {renderColorInput('Highlight color', 'highlightColor')}
                    {renderColorInput('Warning / failure', 'warningColor')}
                  </SimpleGrid>

                  <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                    <div>
                      <Text size="xs" fw={500} mb={4}>
                        Panel opacity: <b>{settings.appearance.panelOpacityPercent}%</b>
                      </Text>
                      <Slider
                        min={0}
                        max={100}
                        value={settings.appearance.panelOpacityPercent}
                        onChange={(v) => patchAppearance({ panelOpacityPercent: v })}
                      />
                    </div>
                    <div>
                      <Text size="xs" fw={500} mb={4}>
                        Corner radius: <b>{settings.appearance.cornerRadiusPx} px</b>
                      </Text>
                      <Slider
                        min={0}
                        max={24}
                        value={settings.appearance.cornerRadiusPx}
                        onChange={(v) => patchAppearance({ cornerRadiusPx: v })}
                      />
                    </div>
                  </SimpleGrid>

                  <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                    <Select
                      size="xs"
                      label="Font"
                      allowDeselect={false}
                      data={metadata.fontFamilies.map((f) => ({ value: f, label: f }))}
                      value={settings.appearance.fontFamily}
                      onChange={(v) => v && patchAppearance({ fontFamily: v })}
                    />
                    <Group align="flex-end" pb={4}>
                      <Switch
                        size="xs"
                        label="Use each ship's own accent color"
                        checked={settings.appearance.useShipAccent}
                        onChange={(e) =>
                          patchAppearance({ useShipAccent: e.currentTarget.checked })
                        }
                      />
                    </Group>
                  </SimpleGrid>
                </Stack>
              </Paper>

              <Paper withBorder p="md" radius="sm" className="ptb-surface">
                <Stack gap="sm">
                  <Text fw={700} size="sm">Show or Hide Elements</Text>
                  <Select
                    size="xs"
                    label="Overlay visibility"
                    allowDeselect={false}
                    data={Object.entries(metadata.overlayDisplayModes).map(([k, v]) => ({
                      value: k,
                      label: v,
                    }))}
                    value={settings.appearance.overlayDisplayMode}
                    onChange={(v) => v && patchAppearance({ overlayDisplayMode: v })}
                  />
                  <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
                    <Switch
                      size="xs"
                      label="Animations"
                      checked={settings.appearance.animationsEnabled}
                      onChange={(e) =>
                        patchAppearance({ animationsEnabled: e.currentTarget.checked })
                      }
                    />
                    <Switch
                      size="xs"
                      label="Join toasts"
                      checked={settings.appearance.showToasts}
                      onChange={(e) => patchAppearance({ showToasts: e.currentTarget.checked })}
                    />
                    <Switch
                      size="xs"
                      label="Crew role toasts"
                      checked={settings.appearance.showRoleToasts}
                      onChange={(e) => patchAppearance({ showRoleToasts: e.currentTarget.checked })}
                    />
                    <Switch
                      size="xs"
                      label="Route map (status widget)"
                      checked={settings.appearance.showRouteMap}
                      onChange={(e) => patchAppearance({ showRouteMap: e.currentTarget.checked })}
                    />
                    <Switch
                      size="xs"
                      label="Effect chips on choices"
                      checked={settings.appearance.showEffectChips}
                      onChange={(e) =>
                        patchAppearance({ showEffectChips: e.currentTarget.checked })
                      }
                    />
                    <Switch
                      size="xs"
                      label="Live vote bars"
                      checked={settings.appearance.showVoteBars}
                      onChange={(e) => patchAppearance({ showVoteBars: e.currentTarget.checked })}
                    />
                    <Switch
                      size="xs"
                      label="Odds and loss lines"
                      checked={settings.appearance.showOddsPanel}
                      onChange={(e) => patchAppearance({ showOddsPanel: e.currentTarget.checked })}
                    />
                    <Switch
                      size="xs"
                      label="Path / sector footer"
                      checked={settings.appearance.showPath}
                      onChange={(e) => patchAppearance({ showPath: e.currentTarget.checked })}
                    />
                  </SimpleGrid>
                </Stack>
              </Paper>

              <Paper withBorder p="md" radius="sm" className="ptb-surface">
                <Stack gap="sm">
                  <Text fw={700} size="sm">Custom Images</Text>
                  <Text size="xs" c="dimmed">
                    Pick images from the media library. Side-on transparent PNG or WebP images work best.
                  </Text>
                  <Switch
                    size="xs"
                    label="Use built-in ship art"
                    checked={settings.appearance.useBuiltInShipArt}
                    onChange={(e) =>
                      patchAppearance({ useBuiltInShipArt: e.currentTarget.checked })
                    }
                  />
                  <MediaUrlPicker
                    label="Ship images"
                    kind="image"
                    allowMultiple
                    value={joinImages(settings.appearance.shipImages)}
                    entityKey="starship-ship-images"
                    onChange={(val) => patchAppearance({ shipImages: splitImages(val) })}
                  />
                  <Divider />
                  <Switch
                    size="xs"
                    label="Use built-in event object art"
                    checked={settings.appearance.useBuiltInObjectArt}
                    onChange={(e) =>
                      patchAppearance({ useBuiltInObjectArt: e.currentTarget.checked })
                    }
                  />
                  {metadata.objectKinds
                    .filter((k) => k.length > 0)
                    .map((kind) => (
                      <MediaUrlPicker
                        key={kind}
                        label={`${formatObjectKindLabel(kind)} images`}
                        kind="image"
                        allowMultiple
                        value={joinImages(settings.appearance.objectImages?.[kind])}
                        entityKey={`starship-obj-${kind}`}
                        onChange={(val) =>
                          patchAppearance({
                            objectImages: {
                              ...(settings.appearance.objectImages ?? {}),
                              [kind]: splitImages(val),
                            },
                          })
                        }
                      />
                    ))}
                </Stack>
              </Paper>
            </Stack>
          </Grid.Col>

          <Grid.Col span={{ base: 12, lg: 6 }}>
            <Paper withBorder p="md" radius="sm" className="ptb-surface">
              <Stack gap="sm">
                <Text fw={700} size="sm">Live Overlay Preview</Text>
                <Text size="xs" c="dimmed">
                  Reflects your current appearance edits live. Click Save Appearance to push to connected OBS overlays.
                </Text>

                <Text size="xs" fw={600}>Status Widget</Text>
                <iframe
                  ref={statusFrameRef}
                  className="starship-preview-frame"
                  src="/starship-status.html?preview=1&sample=status"
                  title="Status widget preview"
                  style={{
                    width: '100%',
                    height: 180,
                    border: '1px dashed var(--ptb-divider)',
                    borderRadius: 6,
                    background: '#181c24',
                  }}
                />

                <Group justify="space-between" align="center" mt="xs">
                  <Text size="xs" fw={600}>Event Widget</Text>
                  <Select
                    size="xs"
                    allowDeselect={false}
                    data={[
                      { value: 'event', label: 'Voting' },
                      { value: 'result', label: 'Result' },
                      { value: 'end', label: 'Voyage End' },
                    ]}
                    value={eventSample}
                    onChange={(v) => v && setEventSample(v)}
                    w={160}
                  />
                </Group>
                <iframe
                  ref={eventFrameRef}
                  className="starship-preview-frame"
                  src={`/starship-event.html?preview=1&sample=${eventSample}`}
                  title="Event widget preview"
                  style={{
                    width: '100%',
                    height: 460,
                    border: '1px dashed var(--ptb-divider)',
                    borderRadius: 6,
                    background: '#181c24',
                  }}
                />
              </Stack>
            </Paper>
          </Grid.Col>
        </Grid>
      </Tabs.Panel>

      <Tabs.Panel value="audio">
        <Paper withBorder p="md" radius="sm" className="ptb-surface">
          <Stack gap="md" style={{ maxWidth: 820 }}>
            <Group justify="space-between" align="center" wrap="wrap">
              <div>
                <Text fw={700} size="sm">Starship Audio Cues</Text>
                <Text size="xs" c="dimmed">
                  Configure boarding, event-type default cues, and emergency return audio. Individual events can inherit, override, or mute their cue in Event Catalog.
                </Text>
              </div>
              <Button
                size="xs"
                leftSection={<Save size={13} />}
                loading={saving}
                disabled={saving}
                onClick={onSaveAudio}
              >
                Save Audio Settings
              </Button>
            </Group>

            <DropGameSoundEditor
              title="Crew Boarding Open Cue"
              soundConfig={settings.boardingOpenSound}
              onSoundConfigChange={(next) => onPatch({ boardingOpenSound: next })}
              entityKey="starship-boarding"
            />

            <Divider label="Event-Type Default Cues" labelPosition="left" />

            {sortedCatalog.map((def) => {
              const cfg = settings.eventTypeOpenSounds?.[def.eventType] ?? DEFAULT_SOUND;
              return (
                <DropGameSoundEditor
                  key={def.eventType}
                  title={`${def.title} Default Cue`}
                  soundConfig={cfg}
                  onSoundConfigChange={(next) =>
                    onPatch({
                      eventTypeOpenSounds: {
                        ...(settings.eventTypeOpenSounds ?? {}),
                        [def.eventType]: next,
                      },
                    })
                  }
                  entityKey={`starship-ev-cue-${def.eventType}`}
                />
              );
            })}

            <Divider />

            <DropGameSoundEditor
              title="Emergency Return Cue"
              soundConfig={settings.emergencyReturnSound}
              onSoundConfigChange={(next) => onPatch({ emergencyReturnSound: next })}
              entityKey="starship-emergency"
            />
          </Stack>
        </Paper>
      </Tabs.Panel>
    </Tabs>
  );
}
