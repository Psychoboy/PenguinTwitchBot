import {
  Alert,
  Button,
  Card,
  Checkbox,
  ColorInput,
  Grid,
  Group,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Tabs,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Download, Eye, EyeOff, Moon, Save, Sun, TriangleAlert } from 'lucide-react';
import { useEffect, useState } from 'react';
import {
  createTheme,
  downloadThemeDraft,
  previewTheme,
  THEME_TEXT_LIMITS,
  toSaveRequest,
  updateTheme,
  type AdminThemeDto,
  type PaletteKey,
  type RawThemePalette,
  type SaveThemeRequest,
} from '../../../api/themesAdminApi';
import type { ThemePaletteDto } from '../../../api/themeApi';
import { usePtbTheme } from '../../../theme/ThemeProvider';
import { ThemePreviewPanel } from './ThemePreviewPanel';
import {
  ADMIN_THEMES_KEY,
  BRAND_FIELDS,
  CONTRAST_FIELDS,
  errorMessage,
  PUBLIC_THEMES_KEY,
  SURFACE_FIELDS,
  type ColorFieldDef,
} from './themeEditorShared';

const PREVIEW_DEBOUNCE_MS = 300;

type PaletteSide = 'darkPalette' | 'lightPalette';

interface ThemeEditorProps {
  initial: AdminThemeDto;
  onClose: () => void;
}

export function ThemeEditor({ initial, onClose }: ThemeEditorProps) {
  const queryClient = useQueryClient();
  const { setPreviewTheme, isDarkMode } = usePtbTheme();
  const isNew = initial.id === '';
  const [draft, setDraft] = useState<SaveThemeRequest>(() => toSaveRequest(initial));
  const [dirty, setDirty] = useState(isNew);
  const [liveAppPreview, setLiveAppPreview] = useState(false);
  const [side, setSide] = useState<PaletteSide>(isDarkMode ? 'darkPalette' : 'lightPalette');
  const [debounced] = useDebouncedValue(draft, PREVIEW_DEBOUNCE_MS);

  const nameError = !draft.name.trim() ? 'Theme name is required.' : null;

  const preview = useQuery({
    queryKey: [...ADMIN_THEMES_KEY, 'preview', debounced],
    queryFn: ({ signal }) => previewTheme({ ...debounced, name: debounced.name.trim() || 'Preview' }, signal),
    placeholderData: keepPreviousData,
    staleTime: Infinity,
    retry: false,
  });
  const resolved = preview.data?.theme;

  useEffect(() => {
    setPreviewTheme(liveAppPreview && resolved ? resolved : null);
  }, [liveAppPreview, resolved, setPreviewTheme]);

  useEffect(() => () => setPreviewTheme(null), [setPreviewTheme]);

  const update = (patch: Partial<SaveThemeRequest>) => {
    setDraft((current) => ({ ...current, ...patch }));
    setDirty(true);
  };

  const setColor = (paletteSide: PaletteSide, key: PaletteKey, value: string | null) => {
    setDraft((current) => ({ ...current, [paletteSide]: { ...current[paletteSide], [key]: value } }));
    setDirty(true);
  };

  const saveMutation = useMutation({
    mutationFn: (body: SaveThemeRequest) => (isNew ? createTheme(body) : updateTheme(initial.id, body)),
    onSuccess: (saved) => {
      void queryClient.invalidateQueries({ queryKey: ADMIN_THEMES_KEY, exact: true });
      void queryClient.invalidateQueries({ queryKey: PUBLIC_THEMES_KEY });
      notifications.show({ title: 'Theme Saved', message: `Theme '${saved.name}' saved.`, color: 'ptbSuccess' });
      onClose();
    },
    onError: (err) => notifications.show({ title: 'Save failed', message: errorMessage(err), color: 'ptbError' }),
  });

  const exportMutation = useMutation({
    mutationFn: downloadThemeDraft,
    onError: (err) => notifications.show({ title: 'Export failed', message: errorMessage(err), color: 'ptbError' }),
  });

  const pending = saveMutation.isPending;
  const lockDefault = !isNew && initial.isDefault;

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="md">
        <Group justify="space-between" wrap="wrap">
          <Stack gap={2}>
            <Title order={4}>{isNew ? 'Create New Theme' : `Edit Theme: ${initial.name}`}</Title>
            <Text size="xs" c="dimmed">
              Configure colors for both the dark and light palettes. The preview updates as you type.
            </Text>
          </Stack>
          <Group gap="sm">
            <Button variant="default" disabled={pending} onClick={onClose}>
              Cancel
            </Button>
            <Button
              variant="outline"
              leftSection={<Download size={15} />}
              disabled={pending || nameError !== null}
              loading={exportMutation.isPending}
              onClick={() => exportMutation.mutate(draft)}
            >
              Export Theme
            </Button>
            <Button
              variant={liveAppPreview ? 'filled' : 'outline'}
              color="ptbSecondary"
              leftSection={liveAppPreview ? <EyeOff size={15} /> : <Eye size={15} />}
              disabled={!resolved && !liveAppPreview}
              onClick={() => setLiveAppPreview((v) => !v)}
            >
              {liveAppPreview ? 'Stop Previewing App' : 'Preview Across App'}
            </Button>
            <Button
              leftSection={<Save size={15} />}
              disabled={!dirty || nameError !== null}
              loading={pending}
              onClick={() => saveMutation.mutate(draft)}
            >
              Save Theme
            </Button>
          </Group>
        </Group>

        {liveAppPreview && resolved && (
          <Alert color="ptbInfo" variant="light" icon={<Eye size={16} />}>
            The whole app is showing this draft for you only. Nothing is saved until you click Save Theme.
          </Alert>
        )}

        <fieldset disabled={pending} style={{ border: 0, padding: 0, margin: 0, minWidth: 0 }}>
          <Stack gap="md">
            <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md">
              <TextInput
                label="Theme Name"
                required
                maxLength={THEME_TEXT_LIMITS.name}
                value={draft.name}
                error={nameError}
                onChange={(e) => update({ name: e.currentTarget.value })}
              />
              <TextInput
                label="Description"
                maxLength={THEME_TEXT_LIMITS.description}
                value={draft.description}
                onChange={(e) => update({ description: e.currentTarget.value })}
              />
            </SimpleGrid>
            <Group gap="xl">
              <Checkbox
                label="Default theme for new visitors"
                description={lockDefault ? 'Set another theme as the default to change this.' : undefined}
                checked={draft.isDefault}
                disabled={lockDefault}
                onChange={(e) => {
                  const isDefault = e.currentTarget.checked;
                  update({ isDefault, isEnabled: isDefault ? true : draft.isEnabled });
                }}
              />
              <Switch
                label="Enabled for users"
                checked={draft.isEnabled}
                disabled={draft.isDefault}
                onChange={(e) => update({ isEnabled: e.currentTarget.checked })}
              />
            </Group>

            <Tabs value={side} onChange={(v) => v && setSide(v as PaletteSide)}>
              <Tabs.List mb="md">
                <Tabs.Tab value="darkPalette" leftSection={<Moon size={14} />}>
                  Dark Palette
                </Tabs.Tab>
                <Tabs.Tab value="lightPalette" leftSection={<Sun size={14} />}>
                  Light Palette
                </Tabs.Tab>
              </Tabs.List>
              {(['darkPalette', 'lightPalette'] as const).map((paletteSide) => (
                <Tabs.Panel key={paletteSide} value={paletteSide}>
                  <PaletteEditor
                    raw={draft[paletteSide]}
                    resolved={resolved ? (paletteSide === 'darkPalette' ? resolved.darkPalette : resolved.lightPalette) : null}
                    lowContrast={paletteSide === 'darkPalette' ? preview.data?.darkLowContrast : preview.data?.lightLowContrast}
                    previewError={preview.isError && !preview.data ? errorMessage(preview.error) : null}
                    label={paletteSide === 'darkPalette' ? 'Dark' : 'Light'}
                    onChange={(key, value) => setColor(paletteSide, key, value)}
                  />
                </Tabs.Panel>
              ))}
            </Tabs>
          </Stack>
        </fieldset>
      </Stack>
    </Card>
  );
}

interface PaletteEditorProps {
  raw: RawThemePalette;
  resolved: ThemePaletteDto | null;
  lowContrast: boolean | undefined;
  previewError: string | null;
  label: string;
  onChange: (key: PaletteKey, value: string | null) => void;
}

function PaletteEditor({ raw, resolved, lowContrast, previewError, label, onChange }: PaletteEditorProps) {
  const colorGrid = (fields: ColorFieldDef[]) => (
    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
      {fields.map(({ key, label: fieldLabel }) => (
        <ColorInput
          key={key}
          label={fieldLabel}
          format="hexa"
          value={raw[key] ?? ''}
          placeholder={resolved?.[key] ?? undefined}
          onChange={(value) => onChange(key, value || null)}
        />
      ))}
    </SimpleGrid>
  );

  return (
    <Grid gap="md">
      <Grid.Col span={{ base: 12, lg: 7 }}>
        <Stack gap="md">
          <Stack gap="xs">
            <Text fw={600}>Brand &amp; Status Colors</Text>
            {colorGrid(BRAND_FIELDS)}
          </Stack>
          <Stack gap="xs">
            <Text fw={600}>Surface &amp; Layout Colors</Text>
            {colorGrid(SURFACE_FIELDS)}
          </Stack>
          <Stack gap="xs">
            <Text fw={600}>Contrast Text Overrides</Text>
            <Text size="xs" c="dimmed">
              Optional text colors for filled controls. Automatic contrast is used unless you choose an override.
            </Text>
            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
              {CONTRAST_FIELDS.map(({ key, label: fieldLabel }) => (
                <Group key={key} gap="xs" align="flex-end" wrap="nowrap">
                  <ColorInput
                    style={{ flex: 1 }}
                    label={fieldLabel}
                    format="hexa"
                    value={raw[key] ?? ''}
                    placeholder={resolved ? `Automatic (${resolved[key]})` : 'Automatic'}
                    onChange={(value) => onChange(key, value || null)}
                  />
                  <Button variant="subtle" size="xs" disabled={!raw[key]} onClick={() => onChange(key, null)} aria-label={`Use automatic ${fieldLabel}`}>
                    Auto
                  </Button>
                </Group>
              ))}
            </SimpleGrid>
            {lowContrast && (
              <Alert color="ptbWarning" variant="light" icon={<TriangleAlert size={16} />}>
                One or more overrides are below 4.5:1 contrast.
              </Alert>
            )}
          </Stack>
        </Stack>
      </Grid.Col>
      <Grid.Col span={{ base: 12, lg: 5 }}>
        <Stack gap="xs" style={{ position: 'sticky', top: 16 }}>
          <Text fw={600}>Preview ({label})</Text>
          {previewError ? (
            <Alert color="ptbError" variant="light" icon={<TriangleAlert size={16} />}>
              {previewError}
            </Alert>
          ) : resolved ? (
            <ThemePreviewPanel palette={resolved} label={`${label} palette preview`} />
          ) : (
            <Skeleton height={200} />
          )}
        </Stack>
      </Grid.Col>
    </Grid>
  );
}
