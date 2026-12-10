import { Alert, Button, Card, Checkbox, FileButton, Group, Modal, Stack, Text, Textarea, TextInput } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { CircleAlert, CircleCheck, FileUp } from 'lucide-react';
import { useEffect, useState } from 'react';
import {
  importThemes,
  parseThemeImport,
  THEME_IMPORT_MAX_BYTES,
  THEME_TEXT_LIMITS,
  toSaveRequest,
  type AdminThemeDto,
} from '../../../api/themesAdminApi';
import { usePtbTheme } from '../../../theme/ThemeProvider';
import { ADMIN_THEMES_KEY, errorMessage, PUBLIC_THEMES_KEY } from './themeEditorShared';

interface ImportThemesModalProps {
  opened: boolean;
  onClose: () => void;
}

export function ImportThemesModal({ opened, onClose }: ImportThemesModalProps) {
  const [locked, setLocked] = useState(false);
  return (
    <Modal
      opened={opened}
      onClose={() => !locked && onClose()}
      title="Import Themes"
      size="lg"
      centered
      closeOnClickOutside={false}
      closeOnEscape={!locked}
      withCloseButton={!locked}
    >
      {opened && <ImportThemesForm onClose={onClose} onLockChange={setLocked} />}
    </Modal>
  );
}

function ImportThemesForm({ onClose, onLockChange }: { onClose: () => void; onLockChange: (locked: boolean) => void }) {
  const queryClient = useQueryClient();
  const { selectTheme } = usePtbTheme();
  const [json, setJson] = useState('');
  const [fileName, setFileName] = useState<string | null>(null);
  const [fileError, setFileError] = useState<string | null>(null);
  const [parsed, setParsed] = useState<AdminThemeDto[]>([]);
  const [applyAfterImport, setApplyAfterImport] = useState(true);

  const parseMutation = useMutation({
    mutationFn: parseThemeImport,
    onMutate: () => setParsed([]),
    onSuccess: (themes) => setParsed(themes),
  });

  const importMutation = useMutation({
    mutationFn: () => importThemes(parsed.map((t) => ({ ...toSaveRequest(t), name: t.name.trim(), isDefault: false }))),
    onSuccess: (imported) => {
      void queryClient.invalidateQueries({ queryKey: ADMIN_THEMES_KEY, exact: true });
      void queryClient.invalidateQueries({ queryKey: PUBLIC_THEMES_KEY });
      notifications.show({ title: 'Themes Imported', message: `Imported ${imported.length} theme(s).`, color: 'ptbSuccess' });
      if (applyAfterImport && imported[0]?.isEnabled) selectTheme(imported[0].id);
      onClose();
    },
    onError: (err) => notifications.show({ title: 'Import failed', message: errorMessage(err), color: 'ptbError' }),
  });

  const busy = parseMutation.isPending || importMutation.isPending;

  useEffect(() => {
    onLockChange(importMutation.isPending);
    return () => onLockChange(false);
  }, [importMutation.isPending, onLockChange]);

  const onFile = async (file: File | null) => {
    if (!file) return;
    setFileError(null);
    setParsed([]);
    if (file.size > THEME_IMPORT_MAX_BYTES) {
      setFileError('Theme files can be at most 5 MB.');
      return;
    }
    try {
      const text = await file.text();
      setFileName(file.name);
      setJson(text);
      parseMutation.mutate(text);
    } catch (err) {
      setFileError(`Error reading file: ${errorMessage(err)}`);
    }
  };

  const editParsed = (index: number, patch: Partial<AdminThemeDto>) =>
    setParsed((current) => current.map((t, i) => (i === index ? { ...t, ...patch } : t)));

  const hasBlankName = parsed.some((t) => !t.name.trim());
  const error = fileError ?? (parseMutation.isError ? errorMessage(parseMutation.error) : null);

  return (
    <Stack gap="md">
      <Stack gap={6}>
        <Text size="sm" c="dimmed">
          Choose a theme JSON file exported from this bot, or paste the JSON below.
        </Text>
        <Group gap="sm">
          <FileButton onChange={(f) => void onFile(f)} accept=".json,application/json" disabled={busy}>
            {(props) => (
              <Button {...props} variant="outline" leftSection={<FileUp size={15} />}>
                Choose File
              </Button>
            )}
          </FileButton>
          {fileName && (
            <Text size="sm" c="dimmed" style={{ wordBreak: 'break-all' }}>
              {fileName}
            </Text>
          )}
        </Group>
      </Stack>

      <Textarea
        label="Theme JSON"
        autosize
        minRows={4}
        maxRows={10}
        ff="monospace"
        value={json}
        disabled={busy}
        onChange={(e) => {
          setJson(e.currentTarget.value);
          setFileName(null);
          setParsed([]);
          parseMutation.reset();
        }}
      />
      <Group>
        <Button variant="outline" disabled={busy || !json.trim()} loading={parseMutation.isPending} onClick={() => parseMutation.mutate(json)}>
          Parse JSON
        </Button>
      </Group>

      {error && (
        <Alert color="ptbError" variant="light" icon={<CircleAlert size={16} />}>
          {error}
        </Alert>
      )}

      {parsed.length > 0 && (
        <Stack gap="sm">
          <Alert color="ptbSuccess" variant="light" icon={<CircleCheck size={16} />}>
            Found {parsed.length} theme(s). Review the names before importing.
          </Alert>
          {parsed.map((theme, index) => (
            <Card key={index} withBorder padding="sm">
              <Stack gap="xs">
                <TextInput
                  label="Theme Name"
                  required
                  maxLength={THEME_TEXT_LIMITS.name}
                  value={theme.name}
                  error={!theme.name.trim() ? 'Theme name is required.' : null}
                  disabled={importMutation.isPending}
                  onChange={(e) => editParsed(index, { name: e.currentTarget.value })}
                />
                <TextInput
                  label="Description"
                  maxLength={THEME_TEXT_LIMITS.description}
                  value={theme.description}
                  disabled={importMutation.isPending}
                  onChange={(e) => editParsed(index, { description: e.currentTarget.value })}
                />
              </Stack>
            </Card>
          ))}
          <Checkbox
            label="Switch my session to the first imported theme"
            checked={applyAfterImport}
            disabled={importMutation.isPending}
            onChange={(e) => setApplyAfterImport(e.currentTarget.checked)}
          />
        </Stack>
      )}

      <Group justify="flex-end">
        <Button variant="default" disabled={importMutation.isPending} onClick={onClose}>
          Cancel
        </Button>
        <Button
          disabled={parsed.length === 0 || hasBlankName || parseMutation.isPending}
          loading={importMutation.isPending}
          onClick={() => importMutation.mutate()}
        >
          Import
        </Button>
      </Group>
    </Stack>
  );
}
