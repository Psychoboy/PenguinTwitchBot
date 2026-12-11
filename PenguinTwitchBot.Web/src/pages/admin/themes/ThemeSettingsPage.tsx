import { ActionIcon, Badge, Box, Button, Card, Container, Group, Skeleton, Stack, Switch, Table, Text, Title, Tooltip } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Copy, Download, FileUp, Palette, Pencil, Plus, RotateCcw, Shirt, Star, Trash2 } from 'lucide-react';
import { useState } from 'react';
import {
  deleteTheme,
  duplicateTheme,
  EXPORT_ALL_THEMES_URL,
  fetchAdminThemes,
  fetchThemeTemplate,
  resetThemes,
  setDefaultTheme,
  setThemeEnabled,
  themeExportUrl,
  type AdminThemeDto,
} from '../../../api/themesAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { usePtbTheme } from '../../../theme/ThemeProvider';
import { ImportThemesModal } from './ImportThemesModal';
import { ThemeEditor } from './ThemeEditor';
import { ADMIN_THEMES_KEY, errorMessage, PUBLIC_THEMES_KEY } from './themeEditorShared';
import { HelpButton } from '../../../components/help/HelpButton';

type ThemeAction =
  | { type: 'enabled'; theme: AdminThemeDto; enabled: boolean }
  | { type: 'default'; theme: AdminThemeDto }
  | { type: 'duplicate'; theme: AdminThemeDto }
  | { type: 'delete'; theme: AdminThemeDto };

const SWATCH_KEYS = ['primary', 'secondary', 'background', 'surface'] as const;

export function ThemeSettingsPage() {
  return (
    <AdminAccessGuard role="streamer">
      <ThemeSettingsContent />
    </AdminAccessGuard>
  );
}

function ThemeSettingsContent() {
  const queryClient = useQueryClient();
  const { activeThemeId, selectTheme, isDarkMode } = usePtbTheme();
  const [editing, setEditing] = useState<AdminThemeDto | null>(null);
  const [deleteTarget, setDeleteTarget] = useState<AdminThemeDto | null>(null);
  const [confirmReset, setConfirmReset] = useState(false);
  const [importOpen, setImportOpen] = useState(false);

  const query = useQuery({ queryKey: ADMIN_THEMES_KEY, queryFn: ({ signal }) => fetchAdminThemes(signal) });

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: ADMIN_THEMES_KEY, exact: true });
    void queryClient.invalidateQueries({ queryKey: PUBLIC_THEMES_KEY });
  };

  const actionMutation = useMutation({
    mutationFn: async (action: ThemeAction): Promise<unknown> => {
      switch (action.type) {
        case 'enabled':
          return setThemeEnabled(action.theme.id, action.enabled);
        case 'default':
          return setDefaultTheme(action.theme.id);
        case 'duplicate':
          return duplicateTheme(action.theme.id);
        case 'delete':
          return deleteTheme(action.theme.id);
      }
    },
    onSuccess: (_result, action) => {
      const name = action.theme.name;
      const message =
        action.type === 'enabled'
          ? `Theme '${name}' ${action.enabled ? 'enabled' : 'disabled'}.`
          : action.type === 'default'
            ? `'${name}' is now the default theme.`
            : action.type === 'duplicate'
              ? `Duplicated '${name}'.`
              : `Deleted '${name}'.`;
      if (action.type === 'delete') setDeleteTarget(null);
      notifications.show({ title: 'Themes Updated', message, color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err, action) => {
      if (action.type === 'delete') setDeleteTarget(null);
      notifications.show({ title: 'Theme update failed', message: errorMessage(err), color: 'ptbError' });
      invalidate();
    },
  });

  const resetMutation = useMutation({
    mutationFn: resetThemes,
    onSuccess: () => {
      setConfirmReset(false);
      notifications.show({ title: 'Themes Reset', message: 'Themes reset to the built-in presets.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => {
      setConfirmReset(false);
      notifications.show({ title: 'Reset failed', message: errorMessage(err), color: 'ptbError' });
    },
  });

  const templateMutation = useMutation({
    mutationFn: () => fetchThemeTemplate(),
    onSuccess: (template) => setEditing(template),
    onError: (err) => notifications.show({ title: 'Could not start a new theme', message: errorMessage(err), color: 'ptbError' }),
  });

  const busy = actionMutation.isPending || resetMutation.isPending;
  const themes = query.data;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <Stack gap={2}>
            <Group gap="xs">
              <Palette size={26} color="var(--ptb-primary)" />
              <Title order={2}>Theme Settings</Title>
              <HelpButton topic="themes" />
            </Group>
            <Text size="xs" c="dimmed">
              Create, edit, and manage color themes. Enabled themes are available to every user; the default applies to new visitors.
            </Text>
          </Stack>
          {!editing && (
            <Group gap="sm">
              <Button variant="outline" leftSection={<FileUp size={15} />} onClick={() => setImportOpen(true)}>
                Import
              </Button>
              <Button variant="outline" component="a" href={EXPORT_ALL_THEMES_URL} download leftSection={<Download size={15} />}>
                Export All
              </Button>
              <Button variant="outline" color="ptbWarning" leftSection={<RotateCcw size={15} />} disabled={busy} onClick={() => setConfirmReset(true)}>
                Reset to Presets
              </Button>
              <Button leftSection={<Plus size={15} />} loading={templateMutation.isPending} onClick={() => templateMutation.mutate()}>
                New Theme
              </Button>
            </Group>
          )}
        </Group>

        {editing ? (
          <ThemeEditor key={editing.id || 'new'} initial={editing} onClose={() => setEditing(null)} />
        ) : (
          <Card withBorder className="ptb-surface" padding="md">
            {query.isLoading ? (
              <Skeleton height={260} />
            ) : query.isError || !themes ? (
              <QueryErrorAlert title="Could not load themes" error={query.error} onRetry={() => void query.refetch()} />
            ) : themes.length === 0 ? (
              <Text c="dimmed" ta="center" py="lg">
                No themes found. Reset to presets to restore the built-in themes.
              </Text>
            ) : (
              <Table.ScrollContainer minWidth={820}>
                <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Theme</Table.Th>
                      <Table.Th>Colors</Table.Th>
                      <Table.Th>Enabled</Table.Th>
                      <Table.Th ta="right">Actions</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {themes.map((theme) => {
                      const palette = isDarkMode ? theme.darkPalette : theme.lightPalette;
                      const isActive = theme.id.toLowerCase() === activeThemeId.toLowerCase();
                      return (
                        <Table.Tr key={theme.id}>
                          <Table.Td>
                            <Group gap="xs">
                              <Text size="sm" fw={600}>
                                {theme.name}
                              </Text>
                              {theme.isDefault && (
                                <Badge size="xs" color="ptbPrimary">
                                  Default
                                </Badge>
                              )}
                              {theme.isBuiltIn && (
                                <Badge size="xs" variant="outline" color="gray">
                                  Built-in
                                </Badge>
                              )}
                              {isActive && (
                                <Badge size="xs" variant="light" color="ptbInfo">
                                  Your theme
                                </Badge>
                              )}
                            </Group>
                            {theme.description && (
                              <Text size="xs" c="dimmed">
                                {theme.description}
                              </Text>
                            )}
                          </Table.Td>
                          <Table.Td>
                            <Group gap={4}>
                              {SWATCH_KEYS.map((key) => (
                                <Tooltip key={key} label={`${key}: ${palette[key] ?? 'default'}`}>
                                  <Box
                                    w={18}
                                    h={18}
                                    style={{
                                      borderRadius: 4,
                                      border: '1px solid var(--ptb-lines-default)',
                                      background: palette[key] ?? 'transparent',
                                    }}
                                  />
                                </Tooltip>
                              ))}
                            </Group>
                          </Table.Td>
                          <Table.Td>
                            <Tooltip label="The default theme is always enabled" disabled={!theme.isDefault}>
                              <Box w="fit-content">
                                <Switch
                                  aria-label={`Enable ${theme.name}`}
                                  checked={theme.isEnabled}
                                  disabled={theme.isDefault || busy}
                                  onChange={(e) => actionMutation.mutate({ type: 'enabled', theme, enabled: e.currentTarget.checked })}
                                />
                              </Box>
                            </Tooltip>
                          </Table.Td>
                          <Table.Td>
                            <Group gap={4} justify="flex-end" wrap="nowrap">
                              <Tooltip label={theme.isEnabled ? 'Use on my session' : 'Enable the theme to use it'}>
                                <ActionIcon
                                  variant="subtle"
                                  aria-label={`Use ${theme.name} on my session`}
                                  disabled={!theme.isEnabled || isActive}
                                  onClick={() => selectTheme(theme.id)}
                                >
                                  <Shirt size={16} />
                                </ActionIcon>
                              </Tooltip>
                              <Tooltip label="Set as default">
                                <ActionIcon
                                  variant="subtle"
                                  color="ptbWarning"
                                  aria-label={`Set ${theme.name} as default`}
                                  disabled={theme.isDefault || busy}
                                  onClick={() => actionMutation.mutate({ type: 'default', theme })}
                                >
                                  <Star size={16} />
                                </ActionIcon>
                              </Tooltip>
                              <Tooltip label="Duplicate">
                                <ActionIcon
                                  variant="subtle"
                                  aria-label={`Duplicate ${theme.name}`}
                                  disabled={busy}
                                  onClick={() => actionMutation.mutate({ type: 'duplicate', theme })}
                                >
                                  <Copy size={16} />
                                </ActionIcon>
                              </Tooltip>
                              <Tooltip label="Export to JSON">
                                <ActionIcon variant="subtle" component="a" href={themeExportUrl(theme.id)} download aria-label={`Export ${theme.name}`}>
                                  <Download size={16} />
                                </ActionIcon>
                              </Tooltip>
                              <Tooltip label="Edit">
                                <ActionIcon variant="subtle" aria-label={`Edit ${theme.name}`} disabled={busy} onClick={() => setEditing(theme)}>
                                  <Pencil size={16} />
                                </ActionIcon>
                              </Tooltip>
                              <Tooltip label={theme.canDelete ? 'Delete' : 'The default theme cannot be deleted'}>
                                <ActionIcon
                                  variant="subtle"
                                  color="ptbError"
                                  aria-label={`Delete ${theme.name}`}
                                  disabled={!theme.canDelete || busy}
                                  onClick={() => setDeleteTarget(theme)}
                                >
                                  <Trash2 size={16} />
                                </ActionIcon>
                              </Tooltip>
                            </Group>
                          </Table.Td>
                        </Table.Tr>
                      );
                    })}
                  </Table.Tbody>
                </Table>
              </Table.ScrollContainer>
            )}
          </Card>
        )}
      </Stack>

      <ConfirmDialog
        opened={deleteTarget !== null}
        title="Delete Theme"
        message={`Delete the theme '${deleteTarget?.name ?? ''}'? Users who picked it will fall back to the default theme.`}
        confirmLabel="Delete"
        pending={actionMutation.isPending}
        onConfirm={() => deleteTarget && actionMutation.mutate({ type: 'delete', theme: deleteTarget })}
        onClose={() => setDeleteTarget(null)}
      />
      <ConfirmDialog
        opened={confirmReset}
        title="Reset Themes"
        message="Replace all themes with the built-in presets? Custom themes are removed and users on them fall back to the default theme."
        confirmLabel="Reset"
        pending={resetMutation.isPending}
        onConfirm={() => resetMutation.mutate()}
        onClose={() => setConfirmReset(false)}
      />
      <ImportThemesModal opened={importOpen} onClose={() => setImportOpen(false)} />
    </Container>
  );
}
