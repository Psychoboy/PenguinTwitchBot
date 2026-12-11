import { Box, Group, Stack, Text } from '@mantine/core';
import type { ThemePaletteDto } from '../../../api/themeApi';
import { BRAND_FIELDS } from './themeEditorShared';

const contrastByKey: Record<string, keyof ThemePaletteDto> = {
  primary: 'primaryContrastText',
  secondary: 'secondaryContrastText',
  tertiary: 'tertiaryContrastText',
  info: 'infoContrastText',
  success: 'successContrastText',
  warning: 'warningContrastText',
  error: 'errorContrastText',
};

export function ThemePreviewPanel({ palette, label }: { palette: ThemePaletteDto; label: string }) {
  return (
    <Box
      aria-label={label}
      style={{
        border: `1px solid ${palette.linesDefault ?? 'transparent'}`,
        borderRadius: 8,
        overflow: 'hidden',
        background: palette.background ?? undefined,
      }}
    >
      <Group px="sm" py={8} style={{ background: palette.appbarBackground ?? undefined, color: palette.appbarText ?? undefined }}>
        <Text size="sm" fw={700} c="inherit">
          App Bar
        </Text>
      </Group>
      <Group align="stretch" gap={0} wrap="nowrap">
        <Stack
          gap={6}
          p="sm"
          w={110}
          style={{ background: palette.drawerBackground ?? undefined, color: palette.drawerText ?? undefined }}
        >
          <Text size="xs" c="inherit">
            Dashboard
          </Text>
          <Text size="xs" c="inherit">
            Commands
          </Text>
          <Text size="xs" c="inherit">
            Settings
          </Text>
        </Stack>
        <Box p="sm" style={{ flex: 1 }}>
          <Stack
            gap={6}
            p="sm"
            style={{
              background: palette.surface ?? undefined,
              borderRadius: 6,
              border: `1px solid ${palette.linesDefault ?? 'transparent'}`,
            }}
          >
            <Text size="sm" fw={700} style={{ color: palette.textPrimary ?? undefined }}>
              Card Title
            </Text>
            <Text size="xs" style={{ color: palette.textSecondary ?? undefined }}>
              Secondary text on the surface color.
            </Text>
            <Group gap={6} mt={4}>
              {BRAND_FIELDS.map(({ key, label: name }) => (
                <Box
                  key={key}
                  px={8}
                  py={3}
                  style={{
                    background: palette[key] ?? undefined,
                    color: palette[contrastByKey[key]] ?? undefined,
                    borderRadius: 4,
                    fontSize: 11,
                    fontWeight: 600,
                  }}
                >
                  {name}
                </Box>
              ))}
            </Group>
          </Stack>
        </Box>
      </Group>
    </Box>
  );
}
