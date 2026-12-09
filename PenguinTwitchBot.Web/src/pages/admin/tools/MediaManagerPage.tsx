import { Button, Container, FileButton, Group, Paper, Stack, Text, Title } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Images, Upload } from 'lucide-react';
import { useRef } from 'react';
import { uploadMediaFile } from '../../../api/liveToolsApi';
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

          <Paper withBorder p="md" radius="sm">
            <MediaLibraryView showCounts />
          </Paper>
        </Stack>
      </Container>
    </AdminAccessGuard>
  );
}
