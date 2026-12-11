import {
  ActionIcon,
  Autocomplete,
  Box,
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
  Textarea,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import {
  Check,
  Copy,
  Download,
  Paintbrush,
  SlidersHorizontal,
  Sparkles,
  SunMedium,
  Type,
} from 'lucide-react';
import { useState } from 'react';

interface AlertCssOptions {
  color: string;
  fontSize: number;
  fontFamily: string;
  fontWeight: string;
  fontStyleItalic: boolean;
  textAlign: 'center' | 'left' | 'right';
  width: number;
  wordWrap: boolean;
  enableStroke: boolean;
  strokeWidth: number;
  strokeColor: string;
  enableShadow: boolean;
  shadowColor: string;
  shadowOffsetX: number;
  shadowOffsetY: number;
  shadowBlur: number;
  extraCss: string;
}

const DEFAULT_OPTIONS: AlertCssOptions = {
  color: 'white',
  fontSize: 50,
  fontFamily: 'Arial',
  fontWeight: 'normal',
  fontStyleItalic: false,
  textAlign: 'center',
  width: 600,
  wordWrap: true,
  enableStroke: true,
  strokeWidth: 1.0,
  strokeColor: 'black',
  enableShadow: true,
  shadowColor: 'black',
  shadowOffsetX: 1,
  shadowOffsetY: 0,
  shadowBlur: 5,
  extraCss: '',
};

const POPULAR_FONTS = [
  'Arial',
  'Impact',
  'Roboto',
  'Montserrat',
  'Poppins',
  'Bebas Neue',
  'Oswald',
  'Comic Sans MS',
  'Courier New',
  'Georgia',
  'Verdana',
  'Trebuchet MS',
  'Tahoma',
  'Times New Roman',
];

const FONT_WEIGHTS = ['normal', 'bold', '500', '600', '700', '800', '900'];
const TEXT_ALIGNMENTS: Array<'center' | 'left' | 'right'> = ['center', 'left', 'right'];

const COLOR_SWATCHES = ['white', '#ffff00', '#ff3333', '#00ff66', '#00ffff', '#b266ff', '#ffd700', 'black'];
const STROKE_SWATCHES = ['black', '#111111', 'white', '#333333', '#ff0000', '#00ffff'];
const SHADOW_SWATCHES = ['black', '#222222', '#00ffff', '#ff0000', '#ffff00', '#00ff66'];

const PRESETS: Record<string, AlertCssOptions> = {
  'Classic White with Outline': { ...DEFAULT_OPTIONS },
  'Impact Gamer (Yellow)': {
    ...DEFAULT_OPTIONS,
    color: 'yellow',
    fontSize: 56,
    fontFamily: 'Impact',
    fontWeight: 'bold',
    width: 650,
    enableStroke: true,
    strokeWidth: 2.0,
    strokeColor: 'black',
    enableShadow: true,
    shadowColor: 'black',
    shadowOffsetX: 2,
    shadowOffsetY: 2,
    shadowBlur: 6,
  },
  'Neon Cyan Glow': {
    ...DEFAULT_OPTIONS,
    color: '#00ffff',
    fontSize: 48,
    fontFamily: 'Montserrat',
    fontWeight: 'bold',
    enableStroke: false,
    enableShadow: true,
    shadowColor: '#00ffff',
    shadowOffsetX: 0,
    shadowOffsetY: 0,
    shadowBlur: 15,
  },
  'Fiery Crimson': {
    ...DEFAULT_OPTIONS,
    color: '#ff3333',
    fontSize: 52,
    fontFamily: 'Impact',
    fontWeight: '800',
    enableStroke: true,
    strokeWidth: 1.5,
    strokeColor: '#000000',
    enableShadow: true,
    shadowColor: '#ff0000',
    shadowOffsetX: 0,
    shadowOffsetY: 0,
    shadowBlur: 10,
  },
  'Golden Glory': {
    ...DEFAULT_OPTIONS,
    color: '#ffd700',
    fontSize: 50,
    fontFamily: 'Georgia',
    fontWeight: 'bold',
    enableStroke: true,
    strokeWidth: 1.0,
    strokeColor: '#3d2b00',
    enableShadow: true,
    shadowColor: '#000000',
    shadowOffsetX: 2,
    shadowOffsetY: 2,
    shadowBlur: 4,
  },
  'Clean Minimalist': {
    ...DEFAULT_OPTIONS,
    color: '#ffffff',
    fontSize: 42,
    fontFamily: 'Roboto',
    fontWeight: '500',
    enableStroke: false,
    enableShadow: true,
    shadowColor: '#222222',
    shadowOffsetX: 1,
    shadowOffsetY: 1,
    shadowBlur: 4,
  },
  'Retro Green Terminal': {
    ...DEFAULT_OPTIONS,
    color: '#00ff66',
    fontSize: 44,
    fontFamily: 'Courier New',
    fontWeight: 'bold',
    enableStroke: false,
    enableShadow: true,
    shadowColor: '#00ff66',
    shadowOffsetX: 0,
    shadowOffsetY: 0,
    shadowBlur: 8,
  },
};

function formatPx(val: number): string {
  return val === 0 ? '0' : `${val}px`;
}

function generateCss(o: AlertCssOptions): string {
  const parts: string[] = [];
  if (o.color.trim()) parts.push(`color: ${o.color.trim()};`);
  if (o.fontSize > 0) parts.push(`font-size: ${o.fontSize}px;`);
  if (o.fontFamily.trim()) parts.push(`font-family: ${o.fontFamily.trim()};`);
  if (o.fontWeight.trim() && o.fontWeight.trim().toLowerCase() !== 'normal') {
    parts.push(`font-weight: ${o.fontWeight.trim()};`);
  }
  if (o.fontStyleItalic) parts.push('font-style: italic;');
  if (o.textAlign && o.textAlign !== 'center') parts.push(`text-align: ${o.textAlign};`);
  if (o.width > 0) parts.push(`width: ${o.width}px;`);
  if (o.wordWrap) parts.push('word-wrap: break-word;');
  else parts.push('word-wrap: normal;overflow-wrap: normal;');
  if (o.enableStroke && o.strokeWidth > 0 && o.strokeColor.trim()) {
    const sw = Number.isInteger(o.strokeWidth) ? `${o.strokeWidth}px` : `${Number(o.strokeWidth.toFixed(1))}px`;
    parts.push(`-webkit-text-stroke-width: ${sw};-webkit-text-stroke-color: ${o.strokeColor.trim()};`);
  }
  if (o.enableShadow && o.shadowColor.trim()) {
    parts.push(
      `text-shadow: ${o.shadowColor.trim()} ${formatPx(o.shadowOffsetX)} ${formatPx(o.shadowOffsetY)} ${formatPx(o.shadowBlur)};`,
    );
  }
  if (o.extraCss.trim()) {
    const extra = o.extraCss.trim();
    parts.push(extra.endsWith(';') ? extra : `${extra};`);
  }
  return parts.join('');
}

function tryParsePx(val: string): number | null {
  const cleaned = val.replace(/px$/i, '').trim();
  if (!/^-?\d+$/.test(cleaned)) return null;
  const n = Number.parseInt(cleaned, 10);
  return Number.isFinite(n) ? n : null;
}

function tryParseShadowLengthPx(val: string): number | null {
  const trimmed = val.trim();
  if (!/^(?:0|-?(?:\d+(?:\.\d+)?|\.\d+)px)$/i.test(trimmed)) return null;
  const n = Number.parseFloat(trimmed.replace(/px$/i, ''));
  return Number.isFinite(n) ? n : null;
}

function isCssColorToken(val: string): boolean {
  const trimmed = val.trim();
  if (/^#[0-9a-fA-F]{3,8}$/.test(trimmed)) return true;
  if (/^(?:rgba?|hsla?)\([^)]+\)$/i.test(trimmed)) return true;
  if (/^[a-zA-Z]+$/.test(trimmed) && trimmed.toLowerCase() !== 'inset') return true;
  return false;
}

function hasTopLevelComma(val: string): boolean {
  let depth = 0;
  for (let i = 0; i < val.length; i += 1) {
    const ch = val[i];
    if (ch === '(') depth += 1;
    else if (ch === ')') depth = Math.max(0, depth - 1);
    else if (ch === ',' && depth === 0) return true;
  }
  return false;
}

function cssPropToReactKey(prop: string): string {
  const trimmed = prop.trim();
  if (trimmed.startsWith('--')) return trimmed;
  return trimmed.toLowerCase().replace(/-([a-z])/g, (_, ch: string) => ch.toUpperCase());
}

function tryParseNum(val: string): number | null {
  const cleaned = val.replace(/px/i, '').trim();
  const n = Number.parseFloat(cleaned);
  return Number.isFinite(n) ? n : null;
}

export const defaultAlertCss = (): string => generateCss(PRESETS['Classic White with Outline']);

function parseCss(css?: string | null): AlertCssOptions {
  if (!css || !css.trim()) {
    return { ...PRESETS['Classic White with Outline'] };
  }

  const opts: AlertCssOptions = {
    ...DEFAULT_OPTIONS,
    enableStroke: false,
    enableShadow: false,
    wordWrap: false,
  };

  const unhandled: string[] = [];
  for (const rule of css.split(';')) {
    const colon = rule.indexOf(':');
    if (colon < 0) continue;
    const key = rule.slice(0, colon).trim().toLowerCase();
    const val = rule.slice(colon + 1).trim();
    if (!key) continue;

    switch (key) {
      case 'color':
        opts.color = val;
        break;
      case 'font-size': {
        const fs = tryParsePx(val);
        if (fs != null) opts.fontSize = fs;
        else unhandled.push(`${key}: ${val};`);
        break;
      }
      case 'font-family': {
        const singleQuoted = /^'[^']*'$/.test(val) || /^"[^"]*"$/.test(val);
        opts.fontFamily = singleQuoted ? val.slice(1, -1) : val;
        break;
      }
      case 'font-weight':
        opts.fontWeight = val;
        break;
      case 'font-style':
        opts.fontStyleItalic = val.toLowerCase() === 'italic';
        break;
      case 'text-align': {
        const lower = val.toLowerCase();
        if (lower === 'left' || lower === 'right' || lower === 'center') {
          opts.textAlign = lower;
        }
        break;
      }
      case 'width': {
        const w = tryParsePx(val);
        if (w != null) opts.width = w;
        else unhandled.push(`${key}: ${val};`);
        break;
      }
      case 'word-wrap':
      case 'overflow-wrap': {
        const lower = val.toLowerCase();
        opts.wordWrap = lower.includes('break-word') || lower.includes('anywhere');
        break;
      }
      case '-webkit-text-stroke-width': {
        opts.enableStroke = true;
        const sw = tryParseNum(val);
        if (sw != null) opts.strokeWidth = sw;
        break;
      }
      case '-webkit-text-stroke-color':
        opts.enableStroke = true;
        opts.strokeColor = val;
        break;
      case 'text-shadow': {
        if (hasTopLevelComma(val)) {
          unhandled.push(`${key}: ${val};`);
        } else if (!val || val.toLowerCase() === 'none') {
          opts.enableShadow = false;
        } else {
          const tokens = val.match(/(?:(?:rgba?|hsla?)\([^)]+\)|#[0-9a-fA-F]+|[^\s]+)/gi) ?? [];
          const nums: number[] = [];
          let parsedColor: string | null = null;
          let unsupported = false;
          for (const token of tokens) {
            const px = tryParseShadowLengthPx(token);
            if (px != null) {
              nums.push(px);
            } else if (isCssColorToken(token) && parsedColor == null) {
              parsedColor = token;
            } else {
              unsupported = true;
              break;
            }
          }
          if (unsupported || nums.length === 0 || nums.length > 3) {
            unhandled.push(`${key}: ${val};`);
          } else {
            opts.enableShadow = true;
            if (parsedColor != null) opts.shadowColor = parsedColor;
            if (nums.length >= 1) opts.shadowOffsetX = nums[0];
            if (nums.length >= 2) opts.shadowOffsetY = nums[1];
            if (nums.length >= 3) opts.shadowBlur = nums[2];
          }
        }
        break;
      }
      default:
        unhandled.push(`${key}: ${val};`);
        break;
    }
  }

  opts.extraCss = unhandled.join(' ');
  return opts;
}

function buildPreviewStyle(o: AlertCssOptions): React.CSSProperties {
  const style: React.CSSProperties = {
    margin: 0,
    maxWidth: '100%',
    lineHeight: 1.2,
    textAlign: o.textAlign,
    color: o.color || undefined,
    fontSize: o.fontSize > 0 ? `${o.fontSize}px` : undefined,
    fontFamily: o.fontFamily || undefined,
    fontWeight: o.fontWeight || undefined,
    fontStyle: o.fontStyleItalic ? 'italic' : undefined,
    width: o.width > 0 ? `${o.width}px` : undefined,
    wordWrap: o.wordWrap ? 'break-word' : 'normal',
    overflowWrap: o.wordWrap ? 'break-word' : 'normal',
    textShadow:
      o.enableShadow && o.shadowColor.trim()
        ? `${o.shadowColor.trim()} ${formatPx(o.shadowOffsetX)} ${formatPx(o.shadowOffsetY)} ${formatPx(o.shadowBlur)}`
        : undefined,
  };
  const styleRecord = style as Record<string, unknown>;
  if (o.enableStroke && o.strokeWidth > 0 && o.strokeColor.trim()) {
    styleRecord.WebkitTextStrokeWidth = `${o.strokeWidth}px`;
    styleRecord.WebkitTextStrokeColor = o.strokeColor.trim();
  }
  if (o.extraCss.trim()) {
    for (const rule of o.extraCss.split(';')) {
      const colon = rule.indexOf(':');
      if (colon < 0) continue;
      const rawKey = rule.slice(0, colon).trim();
      const rawVal = rule.slice(colon + 1).trim();
      if (!rawKey || !rawVal) continue;
      styleRecord[cssPropToReactKey(rawKey)] = rawVal;
    }
  }
  return style;
}

interface AlertCssGeneratorProps {
  css: string;
  sampleText: string;
  onCssChange: (nextCss: string) => void;
}

export function AlertCssGenerator({ css, sampleText, onCssChange }: AlertCssGeneratorProps) {
  const [model, setModel] = useState<AlertCssOptions>(() => parseCss(css));
  const [selectedPreset, setSelectedPreset] = useState<string>('Classic White with Outline');
  const [autoApply, setAutoApply] = useState(true);

  const generatedCss = generateCss(model);

  const updateModel = (updater: (prev: AlertCssOptions) => AlertCssOptions) => {
    setModel((prev) => {
      const next = updater(prev);
      if (autoApply) {
        onCssChange(generateCss(next));
      }
      return next;
    });
  };

  const applyToAlert = () => {
    onCssChange(generatedCss);
    notifications.show({ color: 'ptbSuccess', message: 'Applied generated CSS to alert.' });
  };

  const importFromCurrentCss = () => {
    if (!css.trim()) {
      notifications.show({ color: 'ptbInfo', message: 'No CSS to import.' });
      return;
    }
    const parsed = parseCss(css);
    setModel(parsed);
    if (autoApply) {
      onCssChange(generateCss(parsed));
    }
    notifications.show({ color: 'ptbSuccess', message: 'Imported CSS settings into generator.' });
  };

  const handlePresetChange = (presetName: string | null) => {
    if (!presetName || !PRESETS[presetName]) return;
    setSelectedPreset(presetName);
    const next = { ...PRESETS[presetName] };
    setModel(next);
    if (autoApply) {
      onCssChange(generateCss(next));
    }
  };

  const copyCss = async () => {
    try {
      await navigator.clipboard.writeText(generatedCss);
      notifications.show({ color: 'ptbSuccess', message: 'CSS copied to clipboard.' });
    } catch {
      notifications.show({ color: 'ptbWarning', message: 'Failed to copy CSS.' });
    }
  };

  return (
    <Paper withBorder p="md" radius="md">
      <Stack gap="sm">
        <Group justify="space-between" wrap="wrap" gap="xs">
          <Group gap="xs">
            <Sparkles size={18} color="var(--ptb-primary)" />
            <div>
              <Text size="sm" fw={700}>Alert CSS Generator</Text>
              <Text size="xs" c="dimmed">Generate visual styles or select a preset for alert text</Text>
            </div>
          </Group>
          <Group gap="xs">
            <Button
              size="xs"
              variant="outline"
              leftSection={<Download size={13} />}
              disabled={!css.trim()}
              onClick={importFromCurrentCss}
            >
              Import Current CSS
            </Button>
            <Button size="xs" leftSection={<Check size={13} />} onClick={applyToAlert}>
              Apply CSS
            </Button>
          </Group>
        </Group>

        <Grid gap="sm" align="center">
          <Grid.Col span={{ base: 12, sm: 8 }}>
            <Select
              size="xs"
              label="Quick Presets"
              data={Object.keys(PRESETS)}
              value={selectedPreset}
              onChange={handlePresetChange}
            />
          </Grid.Col>
          <Grid.Col span={{ base: 12, sm: 4 }}>
            <Switch
              mt={{ base: 0, sm: 'md' }}
              size="xs"
              label="Auto-apply to Alert"
              checked={autoApply}
              onChange={(e) => setAutoApply(e.currentTarget.checked)}
            />
          </Grid.Col>
        </Grid>

        <Box
          style={{
            width: '100%',
            minHeight: 110,
            backgroundColor: '#0c0d12',
            backgroundImage: 'radial-gradient(rgba(255, 255, 255, 0.1) 1px, transparent 0)',
            backgroundSize: '14px 14px',
            border: '1px solid rgba(255, 255, 255, 0.15)',
            borderRadius: 6,
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            padding: 16,
            overflow: 'hidden',
            position: 'relative',
          }}
        >
          <Text
            style={{
              position: 'absolute',
              top: 4,
              left: 8,
              fontSize: 10,
              color: 'rgba(255,255,255,0.4)',
              textTransform: 'uppercase',
              letterSpacing: '0.5px',
            }}
          >
            Live CSS Preview
          </Text>
          <p style={buildPreviewStyle(model)}>
            {sampleText.trim() || 'Sample Alert Text'}
          </p>
        </Box>

        <Tabs defaultValue="typography">
          <Tabs.List>
            <Tabs.Tab value="typography" leftSection={<Type size={13} />}>Typography &amp; Colors</Tabs.Tab>
            <Tabs.Tab value="stroke" leftSection={<Paintbrush size={13} />}>Text Stroke / Outline</Tabs.Tab>
            <Tabs.Tab value="shadow" leftSection={<SunMedium size={13} />}>Shadow &amp; Glow</Tabs.Tab>
            <Tabs.Tab value="layout" leftSection={<SlidersHorizontal size={13} />}>Layout &amp; Advanced</Tabs.Tab>
          </Tabs.List>

          <Tabs.Panel value="typography" pt="sm">
            <Stack gap="sm">
              <Grid gap="sm">
                <Grid.Col span={{ base: 12, sm: 6 }}>
                  <Autocomplete
                    size="xs"
                    label="Font Family"
                    placeholder="Type or select font..."
                    data={POPULAR_FONTS}
                    value={model.fontFamily}
                    onChange={(v) => updateModel((m) => ({ ...m, fontFamily: v }))}
                  />
                </Grid.Col>
                <Grid.Col span={{ base: 6, sm: 3 }}>
                  <Select
                    size="xs"
                    label="Font Weight"
                    data={FONT_WEIGHTS}
                    value={model.fontWeight}
                    onChange={(v) => v && updateModel((m) => ({ ...m, fontWeight: v }))}
                  />
                </Grid.Col>
                <Grid.Col span={{ base: 6, sm: 3 }}>
                  <Select
                    size="xs"
                    label="Text Alignment"
                    data={TEXT_ALIGNMENTS}
                    value={model.textAlign}
                    onChange={(v) => {
                      if (v === 'center' || v === 'left' || v === 'right') {
                        updateModel((m) => ({ ...m, textAlign: v }));
                      }
                    }}
                  />
                </Grid.Col>
                <Grid.Col span={{ base: 12, sm: 8 }}>
                  <Stack gap={4}>
                    <Group justify="space-between">
                      <Text size="xs" c="dimmed">Font Size</Text>
                      <Text size="xs" fw={600}>{model.fontSize}px</Text>
                    </Group>
                    <Slider
                      min={12}
                      max={120}
                      step={1}
                      value={model.fontSize}
                      onChange={(v) => updateModel((m) => ({ ...m, fontSize: v }))}
                    />
                  </Stack>
                </Grid.Col>
                <Grid.Col span={{ base: 12, sm: 4 }}>
                  <Switch
                    mt={{ base: 0, sm: 'sm' }}
                    size="xs"
                    label="Italic"
                    checked={model.fontStyleItalic}
                    onChange={(e) => {
                      const checked = e.currentTarget.checked;
                      updateModel((m) => ({ ...m, fontStyleItalic: checked }));
                    }}
                  />
                </Grid.Col>
              </Grid>

              <Divider />
              <Stack gap={6}>
                <Text size="xs" fw={600} c="dimmed">Text Color</Text>
                <Group gap="xs" wrap="wrap" align="center">
                  <TextInput
                    size="xs"
                    label="Color (Name or #Hex)"
                    w={170}
                    value={model.color}
                    onChange={(e) => {
                      const v = e.currentTarget.value;
                      updateModel((m) => ({ ...m, color: v }));
                    }}
                  />
                  <Box
                    mt="md"
                    style={{
                      width: 28,
                      height: 28,
                      borderRadius: 4,
                      backgroundColor: model.color,
                      border: '1px solid rgba(255,255,255,0.3)',
                    }}
                  />
                  <Group gap={6} mt="md">
                    {COLOR_SWATCHES.map((c) => (
                      <Box
                        key={c}
                        title={c}
                        onClick={() => updateModel((m) => ({ ...m, color: c }))}
                        style={{
                          width: 22,
                          height: 22,
                          borderRadius: 3,
                          backgroundColor: c,
                          cursor: 'pointer',
                          border: '1px solid rgba(255,255,255,0.4)',
                        }}
                      />
                    ))}
                  </Group>
                </Group>
              </Stack>
            </Stack>
          </Tabs.Panel>

          <Tabs.Panel value="stroke" pt="sm">
            <Stack gap="sm">
              <Switch
                size="xs"
                label="Enable Text Outline (-webkit-text-stroke)"
                checked={model.enableStroke}
                onChange={(e) => {
                  const checked = e.currentTarget.checked;
                  updateModel((m) => ({ ...m, enableStroke: checked }));
                }}
              />
              {model.enableStroke && (
                <Grid gap="sm">
                  <Grid.Col span={{ base: 12, sm: 6 }}>
                    <Stack gap={4}>
                      <Group justify="space-between">
                        <Text size="xs" c="dimmed">Stroke Width</Text>
                        <Text size="xs" fw={600}>{model.strokeWidth}px</Text>
                      </Group>
                      <Slider
                        min={0.5}
                        max={8}
                        step={0.5}
                        value={model.strokeWidth}
                        onChange={(v) => updateModel((m) => ({ ...m, strokeWidth: v }))}
                      />
                    </Stack>
                  </Grid.Col>
                  <Grid.Col span={{ base: 12, sm: 6 }}>
                    <Group gap="xs" wrap="wrap" align="center">
                      <TextInput
                        size="xs"
                        label="Stroke Color"
                        w={140}
                        value={model.strokeColor}
                        onChange={(e) => {
                          const v = e.currentTarget.value;
                          updateModel((m) => ({ ...m, strokeColor: v }));
                        }}
                      />
                      <Box
                        mt="md"
                        style={{
                          width: 26,
                          height: 26,
                          borderRadius: 4,
                          backgroundColor: model.strokeColor,
                          border: '1px solid rgba(255,255,255,0.3)',
                        }}
                      />
                      <Group gap={4} mt="md">
                        {STROKE_SWATCHES.map((c) => (
                          <Box
                            key={c}
                            title={c}
                            onClick={() => updateModel((m) => ({ ...m, strokeColor: c }))}
                            style={{
                              width: 20,
                              height: 20,
                              borderRadius: 3,
                              backgroundColor: c,
                              cursor: 'pointer',
                              border: '1px solid rgba(255,255,255,0.4)',
                            }}
                          />
                        ))}
                      </Group>
                    </Group>
                  </Grid.Col>
                </Grid>
              )}
            </Stack>
          </Tabs.Panel>

          <Tabs.Panel value="shadow" pt="sm">
            <Stack gap="sm">
              <Switch
                size="xs"
                label="Enable Text Shadow"
                checked={model.enableShadow}
                onChange={(e) => {
                  const checked = e.currentTarget.checked;
                  updateModel((m) => ({ ...m, enableShadow: checked }));
                }}
              />
              {model.enableShadow && (
                <Grid gap="sm">
                  <Grid.Col span={{ base: 12, sm: 6 }}>
                    <Group gap="xs" wrap="wrap" align="center">
                      <TextInput
                        size="xs"
                        label="Shadow Color"
                        w={140}
                        value={model.shadowColor}
                        onChange={(e) => {
                          const v = e.currentTarget.value;
                          updateModel((m) => ({ ...m, shadowColor: v }));
                        }}
                      />
                      <Box
                        mt="md"
                        style={{
                          width: 26,
                          height: 26,
                          borderRadius: 4,
                          backgroundColor: model.shadowColor,
                          border: '1px solid rgba(255,255,255,0.3)',
                        }}
                      />
                      <Group gap={4} mt="md">
                        {SHADOW_SWATCHES.map((c) => (
                          <Box
                            key={c}
                            title={c}
                            onClick={() => updateModel((m) => ({ ...m, shadowColor: c }))}
                            style={{
                              width: 20,
                              height: 20,
                              borderRadius: 3,
                              backgroundColor: c,
                              cursor: 'pointer',
                              border: '1px solid rgba(255,255,255,0.4)',
                            }}
                          />
                        ))}
                      </Group>
                    </Group>
                  </Grid.Col>
                  <Grid.Col span={{ base: 12, sm: 6 }}>
                    <Stack gap={4}>
                      <Group justify="space-between">
                        <Text size="xs" c="dimmed">Blur Radius (Glow)</Text>
                        <Text size="xs" fw={600}>{model.shadowBlur}px</Text>
                      </Group>
                      <Slider
                        min={0}
                        max={30}
                        step={1}
                        value={model.shadowBlur}
                        onChange={(v) => updateModel((m) => ({ ...m, shadowBlur: v }))}
                      />
                    </Stack>
                  </Grid.Col>
                  <Grid.Col span={{ base: 12, sm: 6 }}>
                    <Stack gap={4}>
                      <Group justify="space-between">
                        <Text size="xs" c="dimmed">Offset X</Text>
                        <Text size="xs" fw={600}>{model.shadowOffsetX}px</Text>
                      </Group>
                      <Slider
                        min={-20}
                        max={20}
                        step={1}
                        value={model.shadowOffsetX}
                        onChange={(v) => updateModel((m) => ({ ...m, shadowOffsetX: v }))}
                      />
                    </Stack>
                  </Grid.Col>
                  <Grid.Col span={{ base: 12, sm: 6 }}>
                    <Stack gap={4}>
                      <Group justify="space-between">
                        <Text size="xs" c="dimmed">Offset Y</Text>
                        <Text size="xs" fw={600}>{model.shadowOffsetY}px</Text>
                      </Group>
                      <Slider
                        min={-20}
                        max={20}
                        step={1}
                        value={model.shadowOffsetY}
                        onChange={(v) => updateModel((m) => ({ ...m, shadowOffsetY: v }))}
                      />
                    </Stack>
                  </Grid.Col>
                </Grid>
              )}
            </Stack>
          </Tabs.Panel>

          <Tabs.Panel value="layout" pt="sm">
            <Grid gap="sm" align="center">
              <Grid.Col span={{ base: 12, sm: 6 }}>
                <NumberInput
                  size="xs"
                  label="Container Width (px)"
                  description="Max width for alert text wrapping"
                  min={100}
                  max={1920}
                  step={50}
                  allowDecimal={false}
                  value={model.width}
                  onChange={(v) => updateModel((m) => ({ ...m, width: typeof v === 'number' ? v : 600 }))}
                />
              </Grid.Col>
              <Grid.Col span={{ base: 12, sm: 6 }}>
                <Switch
                  size="xs"
                  label="Word Wrap (break-word)"
                  checked={model.wordWrap}
                  onChange={(e) => {
                    const checked = e.currentTarget.checked;
                    updateModel((m) => ({ ...m, wordWrap: checked }));
                  }}
                />
              </Grid.Col>
              <Grid.Col span={12}>
                <Textarea
                  size="xs"
                  label="Extra Custom CSS (Appended directly)"
                  description="Add any other custom CSS rules here"
                  placeholder="e.g. text-transform: uppercase; letter-spacing: 2px;"
                  rows={2}
                  value={model.extraCss}
                  onChange={(e) => {
                    const v = e.currentTarget.value;
                    updateModel((m) => ({ ...m, extraCss: v }));
                  }}
                />
              </Grid.Col>
            </Grid>
          </Tabs.Panel>
        </Tabs>

        <Divider />

        <Group justify="space-between" wrap="wrap" gap="xs" align="flex-end">
          <Box style={{ flex: 1, minWidth: 200 }}>
            <Text size="xs" c="dimmed">Generated CSS String:</Text>
            <Box
              style={{
                background: 'rgba(0,0,0,0.25)',
                border: '1px solid var(--ptb-lines-default, rgba(255,255,255,0.12))',
                borderRadius: 4,
                padding: '6px 10px',
                fontFamily: 'monospace',
                fontSize: 12,
                wordBreak: 'break-all',
              }}
            >
              {generatedCss}
            </Box>
          </Box>
          <Group gap="xs">
            <Tooltip label="Copy CSS to clipboard">
              <ActionIcon variant="subtle" onClick={() => void copyCss()} aria-label="Copy generated CSS">
                <Copy size={15} />
              </ActionIcon>
            </Tooltip>
            <Button size="xs" leftSection={<Check size={13} />} onClick={applyToAlert}>
              Apply to Alert
            </Button>
          </Group>
        </Group>
      </Stack>
    </Paper>
  );
}
