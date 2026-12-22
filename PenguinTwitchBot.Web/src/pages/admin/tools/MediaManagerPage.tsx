import { Button, Container, FileButton, Group, NumberInput, Paper, Stack, Text, Title } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Images, Upload } from 'lucide-react';
import { useRef, useState } from 'react';
import { fetchMediaSettings, saveMediaSettings, uploadMediaFile } from '../../../api/liveToolsApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { MEDIA_ACCEPT_ALL, MediaLibraryView } from '../../../components/MediaLibraryView';

export function MediaManagerPage() {
  const queryClient = useQueryClient();
  const resetFileRef = useRef<() => void>(null);

  const uploadMutation = useMutation({
    mutationFn: (file: File) => uploadMediaFile(file),
    onSuccess: (res) => {
      resetFileRef.current?.();
      notifications.show({
        title: 'Uploaded',
        message: `Uploaded '${res.fileName}' successfully.`,
        color: 'ptbSuccess',
      });
      void queryClient.invalidateQueries({ queryKey: ['media-files'] });
    },
    onError: (err) => {
      resetFileRef.current?.();
      notifications.show({
        title: 'Upload Failed',
        message: err instanceof Error ? err.message : 'Failed to upload media file.',
        color: 'ptbError',
      });
    },
  });

  return (
    <AdminAccessGuard>
      <Container fluid px="md" py="md">
        <Stack gap="md">
          <Group justify="space-between" align="flex-start" wrap="wrap" gap="sm">
            <Stack gap={2}>
              <Group gap="xs">
                <Images size={28} color="var(--ptb-primary)" />
                <Title order={2}>Media Library</Title>
              </Group>
              <Text size="sm" c="dimmed">
                Manage uploaded images, gifs, videos, and sounds. Copy relative URLs for use across giveaways, markdown notes, alerts, and overlays.
              </Text>
            </Stack>

            <FileButton
              resetRef={resetFileRef}
              accept={MEDIA_ACCEPT_ALL}
              onChange={(file) => {
                if (file) uploadMutation.mutate(file);
              }}
            >
              {(props) => (
                <Button
                  {...props}
                  leftSection={<Upload size={16} />}
                  loading={uploadMutation.isPending}
                >
                  Upload Media
                </Button>
              )}
            </FileButton>
          </Group>

          <UploadLimitSetting />

          <Paper withBorder p="md" radius="sm">
            <MediaLibraryView showCounts />
          </Paper>
        </Stack>
      </Container>
    </AdminAccessGuard>
  );
}

function UploadLimitSetting() {
  const queryClient = useQueryClient();
  const settingsQuery = useQuery({ queryKey: ['media-settings'], queryFn: ({ signal }) => fetchMediaSettings(signal) });
  const [draft, setDraft] = useState<number | null>(null);
  const saved = settingsQuery.data?.maxUploadSizeMb;
  const value = draft ?? saved;

  const saveMutation = useMutation({
    mutationFn: (mb: number) => saveMediaSettings(mb),
    onSuccess: (result) => {
      queryClient.setQueryData(['media-settings'], result);
      setDraft(null);
      notifications.show({ color: 'ptbSuccess', message: `Max upload size set to ${result.maxUploadSizeMb} MB.` });
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        title: 'Save Failed',
        message: err instanceof Error ? err.message : 'Failed to save the upload limit.',
      }),
  });

  if (!settingsQuery.data) return null;

  return (
    <Paper withBorder p="md" radius="sm">
      <Group align="flex-end" gap="sm" wrap="wrap">
        <NumberInput
          size="xs"
          w={180}
          label="Max Upload Size (MB)"
          min={1}
          max={settingsQuery.data.maxAllowedUploadSizeMb}
          allowDecimal={false}
          value={value}
          onChange={(v) => typeof v === 'number' && setDraft(v)}
        />
        <Button
          size="xs"
          disabled={draft == null || draft === saved}
          loading={saveMutation.isPending}
          onClick={() => draft != null && saveMutation.mutate(draft)}
        >
          Save
        </Button>
        <Text size="xs" c="dimmed" maw={520}>
          Largest file you can upload anywhere in the bot: media, alerts, sounds and fish. Behind nginx, also raise
          client_max_body_size, which allows only 1 MB unless you change it.
        </Text>
      </Group>
    </Paper>
  );
}
