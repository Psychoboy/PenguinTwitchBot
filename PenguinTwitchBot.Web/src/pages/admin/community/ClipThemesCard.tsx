import {
  Accordion,
  Badge,
  Box,
  Button,
  Card,
  ColorInput,
  Grid,
  Group,
  NumberInput,
  Select,
  SimpleGrid,
  Slider,
  Stack,
  Switch,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { randomId, useDebouncedValue } from '@mantine/hooks';
import { Copy, Play, RotateCcw, Trash2 } from 'lucide-react';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import type { ClipTheme, ShoutoutSettings } from '../../../api/communityAdminApi';
import { MediaUrlPicker } from '../../../components/MediaUrlPicker';

const RANDOM_THEME = 'random';
const NAME_MAX = 50;

const ANIMATION_OPTIONS = [
  { value: 'fade', label: 'Fade' },
  { value: 'slide', label: 'Slide in' },
  { value: 'zoom', label: 'Zoom' },
  { value: 'flip', label: 'Flip' },
];

const CORNER_OPTIONS = [
  { value: 'top-left', label: 'Top left' },
  { value: 'top-right', label: 'Top right' },
  { value: 'bottom-left', label: 'Bottom left' },
  { value: 'bottom-right', label: 'Bottom right' },
];

const THEME_DEFAULT = 'default';
const FONT_OPTIONS = [
  { value: THEME_DEFAULT, label: 'Theme default' },
  { value: 'sans', label: 'Sans serif' },
  { value: 'serif', label: 'Serif' },
  { value: 'mono', label: 'Monospace' },
  { value: 'hand', label: 'Handwritten' },
  { value: 'impact', label: 'Impact' },
];

interface ClipThemesCardProps {
  activeThemeId: string;
  customized: ClipTheme[];
  builtIns: ClipTheme[];
  onChange: (change: Pick<Partial<ShoutoutSettings>, 'theme' | 'themes'>) => void;
}

export function ClipThemesCard({ activeThemeId, customized, builtIns, onChange }: ClipThemesCardProps) {
  const [selectedId, setSelectedId] = useState(activeThemeId);
  const isBuiltIn = (id: string) => builtIns.some((b) => b.id === id);
  const themes = [
    ...builtIns.map((b) => customized.find((c) => c.id === b.id) ?? b),
    ...customized.filter((c) => !isBuiltIn(c.id)),
  ];
  const theme = themes.find((t) => t.id === selectedId) ?? themes[0];
  const options = themes.map((t) => ({ value: t.id, label: t.name || 'Unnamed theme' }));
  const edited = customized.some((c) => c.id === theme.id);

  const updateTheme = (change: Partial<ClipTheme>) => {
    const next = { ...theme, ...change };
    onChange({ themes: edited ? customized.map((c) => (c.id === theme.id ? next : c)) : [...customized, next] });
  };

  const duplicate = () => {
    const copy = { ...theme, id: randomId('theme-').toLowerCase(), name: `${theme.name.slice(0, NAME_MAX - 5)} Copy` };
    onChange({ themes: [...customized, copy] });
    setSelectedId(copy.id);
  };

  const removeCustomization = () => {
    const change: Pick<Partial<ShoutoutSettings>, 'theme' | 'themes'> = { themes: customized.filter((c) => c.id !== theme.id) };
    if (!isBuiltIn(theme.id)) {
      if (activeThemeId === theme.id) change.theme = theme.style;
      setSelectedId(theme.style);
    }
    onChange(change);
  };

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="md">
        <Title order={4}>Clip Themes</Title>
        <SimpleGrid cols={{ base: 1, sm: 2 }}>
          <Select
            label="Active theme"
            description="Used when a clip plays on stream."
            allowDeselect={false}
            data={[...options, { value: RANDOM_THEME, label: 'Random (different each clip)' }]}
            value={activeThemeId}
            onChange={(v) => {
              if (!v) return;
              onChange({ theme: v });
              if (v !== RANDOM_THEME) setSelectedId(v);
            }}
          />
          <Select
            label="Theme to customize"
            description="Edit any theme, or duplicate one to make your own."
            allowDeselect={false}
            data={options}
            value={theme.id}
            onChange={(v) => v && setSelectedId(v)}
          />
        </SimpleGrid>
        <Group gap="xs">
          <Button size="xs" variant="light" leftSection={<Copy size={14} />} onClick={duplicate}>Duplicate Theme</Button>
          {isBuiltIn(theme.id) ? (
            <Button size="xs" variant="default" leftSection={<RotateCcw size={14} />} disabled={!edited} onClick={removeCustomization}>
              Reset to Default
            </Button>
          ) : (
            <Button size="xs" variant="light" color="ptbError" leftSection={<Trash2 size={14} />} onClick={removeCustomization}>
              Delete Theme
            </Button>
          )}
          <Badge variant="light" color={isBuiltIn(theme.id) && !edited ? 'gray' : 'ptbInfo'}>
            {isBuiltIn(theme.id) ? (edited ? 'Built-in, customized' : 'Built-in') : 'Custom'}
          </Badge>
        </Group>

        <Grid gap="lg">
          <Grid.Col span={{ base: 12, lg: 5 }}>
            <ThemeFields
              key={theme.id}
              theme={theme}
              builtIns={builtIns}
              isBuiltIn={isBuiltIn(theme.id)}
              onChange={updateTheme}
            />
          </Grid.Col>
          <Grid.Col span={{ base: 12, lg: 7 }}>
            <Box style={{ position: 'sticky', top: 80 }}>
              <ClipThemePreview theme={theme} />
            </Box>
          </Grid.Col>
        </Grid>
      </Stack>
    </Card>
  );
}

interface ThemeFieldsProps {
  theme: ClipTheme;
  builtIns: ClipTheme[];
  isBuiltIn: boolean;
  onChange: (change: Partial<ClipTheme>) => void;
}

function ThemeFields({ theme, builtIns, isBuiltIn, onChange }: ThemeFieldsProps) {
  const changeNumber = (key: 'avatarSize' | 'gameArtSize' | 'introImageSeconds' | 'outroImageSeconds') => (value: number | string) => {
    if (typeof value === 'number') onChange({ [key]: value });
  };

  const moveTo = (key: 'avatarCorner' | 'gameArtCorner', corner: string | null) => {
    if (!corner) return;
    const other = key === 'avatarCorner' ? 'gameArtCorner' : 'avatarCorner';
    onChange(theme[other] === corner ? { [key]: corner, [other]: theme[key] } : { [key]: corner });
  };

  return (
    <Accordion multiple defaultValue={['look', 'media']} variant="separated">
      <Accordion.Item value="look">
        <Accordion.Control>Look</Accordion.Control>
        <Accordion.Panel>
          <Stack gap="sm">
            {!isBuiltIn && (
              <>
                <TextInput
                  label="Theme name"
                  required
                  maxLength={NAME_MAX}
                  error={theme.name.trim() ? null : 'A theme name is required.'}
                  value={theme.name}
                  onChange={(e) => onChange({ name: e.currentTarget.value })}
                />
                <Select
                  label="Base style"
                  allowDeselect={false}
                  data={builtIns.map((b) => ({ value: b.style, label: b.name }))}
                  value={theme.style}
                  onChange={(v) => v && onChange({ style: v })}
                />
              </>
            )}
            <ColorInput label="Accent color" format="hex" value={theme.accentColor} onChange={(accentColor) => onChange({ accentColor })} />
            <ColorInput
              label="Frame color"
              placeholder="Theme default"
              format="hex"
              value={theme.frameColor}
              onChange={(frameColor) => onChange({ frameColor })}
            />
            <NumberInput
              label="Corner radius"
              placeholder="Theme default"
              min={0}
              max={200}
              allowDecimal={false}
              value={theme.cornerRadius ?? ''}
              onChange={(v) => onChange({ cornerRadius: typeof v === 'number' ? v : null })}
            />
            <Select
              label="Entrance animation"
              allowDeselect={false}
              data={ANIMATION_OPTIONS}
              value={theme.animation}
              onChange={(v) => v && onChange({ animation: v })}
            />
            <Switch
              label="Show progress bar"
              checked={theme.showProgressBar}
              onChange={(e) => onChange({ showProgressBar: e.currentTarget.checked })}
            />
          </Stack>
        </Accordion.Panel>
      </Accordion.Item>

      <Accordion.Item value="media">
        <Accordion.Control>Intro &amp; Outro Media</Accordion.Control>
        <Accordion.Panel>
          <Stack gap="sm">
            <MediaUrlPicker
              label="Intro media"
              helperText="Plays before the clip. Transparent WebM works well."
              kind="image-video"
              value={theme.introMedia}
              entityKey={`${theme.id}-intro`}
              onChange={(introMedia) => onChange({ introMedia: introMedia.trim() })}
            />
            <MediaUrlPicker
              label="Outro media"
              helperText="Plays after the clip."
              kind="image-video"
              value={theme.outroMedia}
              entityKey={`${theme.id}-outro`}
              onChange={(outroMedia) => onChange({ outroMedia: outroMedia.trim() })}
            />
            <Text size="xs" c="dimmed">Videos play to the end, up to 30 seconds. Images and GIFs show for the time below.</Text>
            <SimpleGrid cols={2}>
              <NumberInput
                label="Intro image seconds"
                min={1}
                max={30}
                allowDecimal={false}
                value={theme.introImageSeconds}
                onChange={changeNumber('introImageSeconds')}
              />
              <NumberInput
                label="Outro image seconds"
                min={1}
                max={30}
                allowDecimal={false}
                value={theme.outroImageSeconds}
                onChange={changeNumber('outroImageSeconds')}
              />
            </SimpleGrid>
            <Text size="sm" fw={500}>Media volume</Text>
            <Slider
              thumbLabel="Media volume"
              value={theme.mediaVolume}
              onChange={(mediaVolume) => onChange({ mediaVolume })}
              label={(v) => `${v}%`}
            />
            <Switch
              label="Fill the whole overlay"
              description="Off keeps intro and outro media the same size as the clip."
              checked={theme.mediaFullScreen}
              onChange={(e) => onChange({ mediaFullScreen: e.currentTarget.checked })}
            />
          </Stack>
        </Accordion.Panel>
      </Accordion.Item>

      <Accordion.Item value="caption">
        <Accordion.Control>Caption</Accordion.Control>
        <Accordion.Panel>
          <Stack gap="sm">
            <Switch
              label="Show caption"
              checked={theme.showCaption}
              onChange={(e) => onChange({ showCaption: e.currentTarget.checked })}
            />
            <TextInput
              label="Caption"
              description="Use (name), (game) and (title) as placeholders."
              maxLength={120}
              value={theme.captionText}
              onChange={(e) => onChange({ captionText: e.currentTarget.value })}
            />
            <ColorInput
              label="Text color"
              placeholder="Theme default"
              format="hex"
              value={theme.textColor}
              onChange={(textColor) => onChange({ textColor })}
            />
            <Select
              label="Font"
              allowDeselect={false}
              data={FONT_OPTIONS}
              value={theme.font || THEME_DEFAULT}
              onChange={(v) => v && onChange({ font: v === THEME_DEFAULT ? '' : v })}
            />
            <Text size="sm" fw={500}>Text size</Text>
            <Slider
              thumbLabel="Text size"
              min={50}
              max={250}
              step={5}
              value={theme.captionScale}
              onChange={(captionScale) => onChange({ captionScale })}
              label={(v) => `${v}%`}
            />
          </Stack>
        </Accordion.Panel>
      </Accordion.Item>

      <Accordion.Item value="artwork">
        <Accordion.Control>Avatar &amp; Game Art</Accordion.Control>
        <Accordion.Panel>
          <Stack gap="sm">
            <Switch
              label="Show streamer avatar"
              checked={theme.showAvatar}
              onChange={(e) => onChange({ showAvatar: e.currentTarget.checked })}
            />
            <SimpleGrid cols={2}>
              <NumberInput label="Avatar size" min={40} max={400} allowDecimal={false} value={theme.avatarSize} onChange={changeNumber('avatarSize')} />
              <Select
                label="Avatar corner"
                allowDeselect={false}
                data={CORNER_OPTIONS}
                value={theme.avatarCorner}
                onChange={(v) => moveTo('avatarCorner', v)}
              />
            </SimpleGrid>
            <Switch
              label="Show game art"
              checked={theme.showGameArt}
              onChange={(e) => onChange({ showGameArt: e.currentTarget.checked })}
            />
            <SimpleGrid cols={2}>
              <NumberInput label="Game art size" min={40} max={400} allowDecimal={false} value={theme.gameArtSize} onChange={changeNumber('gameArtSize')} />
              <Select
                label="Game art corner"
                allowDeselect={false}
                data={CORNER_OPTIONS}
                value={theme.gameArtCorner}
                onChange={(v) => moveTo('gameArtCorner', v)}
              />
            </SimpleGrid>
          </Stack>
        </Accordion.Panel>
      </Accordion.Item>
    </Accordion>
  );
}

function ClipThemePreview({ theme }: { theme: ClipTheme }) {
  const frameRef = useRef<HTMLIFrameElement | null>(null);
  const themeJson = JSON.stringify(theme);
  const [debouncedJson] = useDebouncedValue(themeJson, 250);
  const display = useMemo(() => {
    const current = JSON.parse(debouncedJson) as ClipTheme;
    return {
      theme: current,
      caption: current.captionText
        .replaceAll('(name)', 'PenguinFan')
        .replaceAll('(game)', 'Just Chatting')
        .replaceAll('(title)', 'An unbelievable play'),
    };
  }, [debouncedJson]);

  const post = useCallback(
    (playMedia: boolean) => {
      frameRef.current?.contentWindow?.postMessage({ type: 'clip_preview_display', display, playMedia }, window.location.origin);
    },
    [display],
  );

  useEffect(() => {
    post(false);
    const onMessage = (event: MessageEvent) => {
      if (event.origin !== window.location.origin || event.source !== frameRef.current?.contentWindow) return;
      if (event.data?.type === 'clip_preview_ready') post(false);
    };
    window.addEventListener('message', onMessage);
    return () => window.removeEventListener('message', onMessage);
  }, [post]);

  return (
    <Stack gap="xs">
      <Group justify="space-between">
        <Text size="sm" fw={600}>Preview: {theme.name}</Text>
        <Button size="compact-xs" variant="light" leftSection={<Play size={12} />} onClick={() => post(true)}>
          {theme.introMedia || theme.outroMedia ? 'Play with intro and outro' : 'Replay'}
        </Button>
      </Group>
      <Box
        style={{
          aspectRatio: '16 / 9',
          border: '1px solid var(--ptb-divider)',
          borderRadius: 6,
          overflow: 'hidden',
          background: '#3a4150',
        }}
      >
        <iframe
          ref={frameRef}
          src="/clips.html?preview=1"
          title="Clip overlay preview"
          style={{ width: '100%', height: '100%', border: 'none', display: 'block' }}
        />
      </Box>
      <Text size="xs" c="dimmed">Sample artwork only. Saved changes apply from the next clip, with no OBS refresh needed.</Text>
    </Stack>
  );
}
