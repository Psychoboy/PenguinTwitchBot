import {
  ActionIcon,
  Button,
  FileButton,
  Group,
  Image,
  Modal,
  SimpleGrid,
  Skeleton,
  Stack,
  Text,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { FolderOpen, Upload } from 'lucide-react';
import { useState } from 'react';
import { fetchMediaFiles, uploadMediaFile } from '../api/liveToolsApi';

interface MediaUrlPickerProps {
  label: string;
  value: string;
  onChange: (next: string) => void;
  helperText?: string;
  kind?: 'image' | 'video' | 'audio';
}

export function MediaUrlPicker({
  label,
  value,
  onChange,
  helperText,
  kind = 'image',
}: MediaUrlPickerProps) {
  const queryClient = useQueryClient();
  const [browseOpen, setBrowseOpen] = useState(false);

  const mediaQuery = useQuery({
    queryKey: ['media-files', kind],
    queryFn: ({ signal }) => fetchMediaFiles(kind, signal),
    enabled: browseOpen,
  });

  const uploadMutation = useMutation({
    mutationFn: (file: File) => uploadMediaFile(file),
    onSuccess: (res) => {
      onChange(res.relativeUrl);
      notifications.show({ title: 'Uploaded', message: `Uploaded ${res.fileName}`, color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['media-files'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Upload Failed',
        message: err instanceof Error ? err.message : 'Unable to upload file.',
        color: 'ptbError',
      });
    },
  });

  const accept = kind === 'image' ? 'image/*' : kind === 'video' ? 'video/*' : kind === 'audio' ? 'audio/*' : '*/*';

  return (
    <>
      <Group align="flex-end" gap="xs" wrap="nowrap">
        <TextInput
          style={{ flex: 1 }}
          label={label}
          description={helperText}
          value={value}
          onChange={(e) => onChange(e.currentTarget.value)}
          placeholder="https://... or /media/..."
        />
        <FileButton
          accept={accept}
          onChange={(file) => {
            if (file) uploadMutation.mutate(file);
          }}
        >
          {(props) => (
            <Tooltip label="Upload file">
              <ActionIcon
                {...props}
                variant="light"
                size="lg"
                loading={uploadMutation.isPending}
                aria-label={`Upload ${kind}`}
              >
                <Upload size={16} />
              </ActionIcon>
            </Tooltip>
          )}
        </FileButton>
        <Tooltip label="Browse media library">
          <ActionIcon variant="light" size="lg" onClick={() => setBrowseOpen(true)} aria-label="Browse media">
            <FolderOpen size={16} />
          </ActionIcon>
        </Tooltip>
      </Group>

      <Modal opened={browseOpen} onClose={() => setBrowseOpen(false)} title="Media Library" size="lg" centered>
        <Stack gap="md">
          {mediaQuery.isLoading ? (
            <Skeleton height={160} />
          ) : (mediaQuery.data ?? []).length === 0 ? (
            <Text size="sm" c="dimmed">
              No uploaded media files found.
            </Text>
          ) : (
            <SimpleGrid cols={{ base: 2, sm: 3 }} spacing="sm">
              {(mediaQuery.data ?? []).map((file) => (
                <Button
                  key={file.fileName}
                  variant="subtle"
                  h="auto"
                  p="xs"
                  onClick={() => {
                    onChange(file.relativeUrl);
                    setBrowseOpen(false);
                  }}
                >
                  <Stack gap={4} align="center" w="100%">
                    {file.isImage && (
                      <Image src={file.relativeUrl} h={72} w="100%" fit="contain" radius="xs" alt={file.fileName} />
                    )}
                    <Text size="xs" truncate w="100%">
                      {file.fileName}
                    </Text>
                  </Stack>
                </Button>
              ))}
            </SimpleGrid>
          )}
        </Stack>
      </Modal>
    </>
  );
}
