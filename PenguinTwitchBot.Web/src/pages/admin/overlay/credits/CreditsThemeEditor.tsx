import {
  Divider,
  Group,
  NumberInput,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Text,
  Textarea,
  TextInput,
} from '@mantine/core';
import { MediaUrlPicker } from '../../../../components/MediaUrlPicker';
import type { CreditsThemeConfig } from './creditsTypes';

interface CreditsThemeEditorProps {
  themeId: string;
  config: CreditsThemeConfig;
  readOnly?: boolean;
  onChange: (next: CreditsThemeConfig) => void;
}

function ColorRow({
  label,
  value,
  readOnly,
  onChange,
}: {
  label: string;
  value: string;
  readOnly?: boolean;
  onChange: (v: string) => void;
}) {
  return (
    <Group gap="xs" align="flex-end">
      <input
        type="color"
        disabled={readOnly}
        value={value.startsWith('#') && value.length === 7 ? value : '#ffffff'}
        onChange={(e) => onChange(e.target.value)}
        style={{ width: 32, height: 32, border: '1px solid var(--mantine-color-default-border)', borderRadius: 4, background: 'none', cursor: readOnly ? 'not-allowed' : 'pointer' }}
      />
      <TextInput size="xs" label={label} readOnly={readOnly} style={{ flex: 1 }} value={value} onChange={(e) => onChange(e.currentTarget.value)} />
    </Group>
  );
}

export function CreditsThemeEditor({ themeId, config, readOnly, onChange }: CreditsThemeEditorProps) {
  const patch = (p: Partial<CreditsThemeConfig>) => {
    if (readOnly) return;
    onChange({ ...config, ...p });
  };

  return (
    <Stack gap="md">
      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
        <Select
          size="xs"
          label="Animation Mode"
          disabled={readOnly}
          data={[
            { value: 'SmoothScroll', label: 'Smooth Scroll' },
            { value: 'Crawl3D', label: '3D Crawl' },
            { value: 'PagedSlideshow', label: 'Paged Slideshow' },
          ]}
          value={config.animationMode}
          onChange={(v) => v && patch({ animationMode: v })}
        />
        <Select
          size="xs"
          label="Default Section Layout"
          disabled={readOnly}
          data={[
            { value: 'SingleColumn', label: 'Single Column' },
            { value: 'Grid2', label: '2-Column Grid' },
            { value: 'Grid3', label: '3-Column Grid' },
            { value: 'Grid4', label: '4-Column Grid' },
            { value: 'InlinePills', label: 'Inline Pills' },
            { value: 'AvatarCards', label: 'Avatar Cards' },
            { value: 'ClassicCast', label: 'Classic Cast' },
          ]}
          value={config.defaultLayout}
          onChange={(v) => v && patch({ defaultLayout: v })}
        />
      </SimpleGrid>

      <Divider label="Colors" labelPosition="left" />
      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
        <ColorRow label="Text Color" value={config.textColor} readOnly={readOnly} onChange={(v) => patch({ textColor: v })} />
        <ColorRow label="Secondary Text Color" value={config.secondaryTextColor} readOnly={readOnly} onChange={(v) => patch({ secondaryTextColor: v })} />
        <ColorRow label="Accent Color" value={config.accentColor} readOnly={readOnly} onChange={(v) => patch({ accentColor: v })} />
        <ColorRow label="Header Color" value={config.headerColor} readOnly={readOnly} onChange={(v) => patch({ headerColor: v })} />
        <ColorRow label="Section Title Color" value={config.sectionTitleColor} readOnly={readOnly} onChange={(v) => patch({ sectionTitleColor: v })} />
        <TextInput size="xs" label="Text Shadow" readOnly={readOnly} value={config.textShadow} onChange={(e) => patch({ textShadow: e.currentTarget.value })} />
      </SimpleGrid>

      <Divider label="Background" labelPosition="left" />
      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
        <Select
          size="xs"
          label="Background Type"
          disabled={readOnly}
          data={['Transparent', 'Solid', 'Gradient', 'Image', 'Starfield']}
          value={config.backgroundType}
          onChange={(v) => v && patch({ backgroundType: v })}
        />
        <ColorRow label="Background Color" value={config.backgroundColor} readOnly={readOnly} onChange={(v) => patch({ backgroundColor: v })} />
      </SimpleGrid>
      {config.backgroundType === 'Gradient' && (
        <TextInput size="xs" label="Background Gradient CSS" readOnly={readOnly} value={config.backgroundGradient} onChange={(e) => patch({ backgroundGradient: e.currentTarget.value })} />
      )}
      {config.backgroundType === 'Image' && (
        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
          {readOnly ? (
            <TextInput size="xs" label="Background Image URL" readOnly value={config.backgroundImageUrl ?? ''} />
          ) : (
            <MediaUrlPicker
              label="Background Image URL"
              kind="image"
              entityKey={themeId}
              value={config.backgroundImageUrl ?? ''}
              onChange={(v) => patch({ backgroundImageUrl: v || null })}
            />
          )}
          <NumberInput size="xs" label="Blur (px)" disabled={readOnly} min={0} max={50} allowDecimal={false} value={config.backgroundBlurPx} onChange={(v) => patch({ backgroundBlurPx: typeof v === 'number' ? v : 0 })} />
        </SimpleGrid>
      )}

      <Divider label="Typography & Spacing" labelPosition="left" />
      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
        <TextInput size="xs" label="Heading Font" readOnly={readOnly} value={config.fontFamilyHeading} onChange={(e) => patch({ fontFamilyHeading: e.currentTarget.value })} />
        <TextInput size="xs" label="Body Font" readOnly={readOnly} value={config.fontFamilyBody} onChange={(e) => patch({ fontFamilyBody: e.currentTarget.value })} />
      </SimpleGrid>
      <SimpleGrid cols={{ base: 2, sm: 3 }} spacing="xs">
        <NumberInput size="xs" label="Header (px)" disabled={readOnly} min={12} max={180} allowDecimal={false} value={config.headerFontSizePx} onChange={(v) => patch({ headerFontSizePx: typeof v === 'number' ? v : 64 })} />
        <NumberInput size="xs" label="Subtitle (px)" disabled={readOnly} min={10} max={100} allowDecimal={false} value={config.subtitleFontSizePx} onChange={(v) => patch({ subtitleFontSizePx: typeof v === 'number' ? v : 28 })} />
        <NumberInput size="xs" label="Section (px)" disabled={readOnly} min={12} max={120} allowDecimal={false} value={config.sectionTitleFontSizePx} onChange={(v) => patch({ sectionTitleFontSizePx: typeof v === 'number' ? v : 36 })} />
        <NumberInput size="xs" label="Entry (px)" disabled={readOnly} min={10} max={100} allowDecimal={false} value={config.entryFontSizePx} onChange={(v) => patch({ entryFontSizePx: typeof v === 'number' ? v : 26 })} />
        <NumberInput size="xs" label="Max Width (px)" disabled={readOnly} min={320} max={1920} allowDecimal={false} value={config.containerMaxWidthPx} onChange={(v) => patch({ containerMaxWidthPx: typeof v === 'number' ? v : 960 })} />
        <NumberInput size="xs" label="Section Gap (px)" disabled={readOnly} min={0} max={240} allowDecimal={false} value={config.sectionGapPx} onChange={(v) => patch({ sectionGapPx: typeof v === 'number' ? v : 56 })} />
      </SimpleGrid>

      <Divider label="Avatars" labelPosition="left" />
      <Group gap="lg" wrap="wrap">
        <Switch size="xs" label="Show Avatars" disabled={readOnly} checked={config.showAvatars} onChange={(e) => patch({ showAvatars: e.currentTarget.checked })} />
        <Switch size="xs" label="Italic Headings" disabled={readOnly} checked={config.headingItalic} onChange={(e) => patch({ headingItalic: e.currentTarget.checked })} />
      </Group>
      <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="xs">
        <NumberInput size="xs" label="Avatar Size (px)" disabled={readOnly} min={16} max={160} allowDecimal={false} value={config.avatarSizePx} onChange={(v) => patch({ avatarSizePx: typeof v === 'number' ? v : 40 })} />
        <Select size="xs" label="Avatar Shape" disabled={readOnly} data={['circle', 'rounded', 'square']} value={config.avatarShape} onChange={(v) => v && patch({ avatarShape: v })} />
        <Select size="xs" label="Fallback" disabled={readOnly} data={['ColoredSilhouette', 'Initials', 'CustomImage', 'Hide']} value={config.avatarFallbackMode} onChange={(v) => v && patch({ avatarFallbackMode: v })} />
      </SimpleGrid>

      <Divider label="Custom CSS" labelPosition="left" />
      <Text size="11px" c="dimmed">Optional advanced CSS rules applied to this theme.</Text>
      <Textarea
        size="xs"
        readOnly={readOnly}
        minRows={4}
        autosize
        styles={{ input: { fontFamily: 'monospace', fontSize: 12 } }}
        value={config.customCss}
        onChange={(e) => patch({ customCss: e.currentTarget.value })}
      />
    </Stack>
  );
}
