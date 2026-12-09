import { Button, Group, Modal, Stack, Text } from '@mantine/core';
import { Images } from 'lucide-react';
import type { MediaFileDto } from '../api/liveToolsApi';
import { MediaLibraryView, type MediaLibraryScope } from './MediaLibraryView';

interface MediaBrowserModalProps {
  opened: boolean;
  title?: string;
  selectionMode?: boolean;
  scope?: MediaLibraryScope;
  imageVideoOnly?: boolean;
  audioOnly?: boolean;
  onSelect?: (file: MediaFileDto) => void;
  onClose: () => void;
}

export function MediaBrowserModal({
  opened,
  title = 'Media Library',
  selectionMode = true,
  scope,
  imageVideoOnly = false,
  audioOnly = false,
  onSelect,
  onClose,
}: MediaBrowserModalProps) {
  return (
    <Modal
      opened={opened}
      onClose={onClose}
      size="xl"
      centered
      title={
        <Group gap="xs">
          <Images size={18} color="var(--ptb-primary)" />
          <Text fw={700}>{title}</Text>
        </Group>
      }
    >
      <Stack gap="md">
        {opened && (
          <MediaLibraryView
            selectionMode={selectionMode}
            scope={scope}
            imageVideoOnly={imageVideoOnly}
            audioOnly={audioOnly}
            compact
            showUploadButton
            maxListHeight={480}
            onSelect={(file) => {
              onSelect?.(file);
              onClose();
            }}
          />
        )}
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>
            Close
          </Button>
        </Group>
      </Stack>
    </Modal>
  );
}
