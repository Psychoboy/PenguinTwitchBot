import {
  ActionIcon,
  Box,
  Button,
  FileButton,
  Group,
  Select,
  Stack,
  Switch,
  Text,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Play, Square, Upload } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { fetchActionMediaAssets } from '../../../../api/actionsAdminApi';
import { uploadAudioCommandFile } from '../../../../api/commandsAdminApi';

interface PlaySoundSubActionEditorProps {
  file: string;
  enabled: boolean;
  onFileChange: (file: string) => void;
  onEnabledChange: (enabled: boolean) => void;
}

export function PlaySoundSubActionEditor({
  file,
  enabled,
  onFileChange,
  onEnabledChange,
}: PlaySoundSubActionEditorProps) {
  const queryClient = useQueryClient();
  const [isPlaying, setIsPlaying] = useState(false);
  const audioRef = useRef<HTMLAudioElement | null>(null);
  const previewSeqRef = useRef(0);

  const mediaQuery = useQuery({
    queryKey: ['admin-action-media-assets'],
    queryFn: ({ signal }) => fetchActionMediaAssets(signal),
    staleTime: 60_000,
  });

  const stopPreview = () => {
    if (audioRef.current) {
      audioRef.current.pause();
      audioRef.current.src = '';
      audioRef.current = null;
    }
    setIsPlaying(false);
  };

  useEffect(() => {
    return () => {
      if (audioRef.current) {
        audioRef.current.pause();
        audioRef.current.src = '';
        audioRef.current = null;
      }
    };
  }, []);

  const uploadMutation = useMutation({
    mutationFn: (uploaded: File) => uploadAudioCommandFile(uploaded),
    onSuccess: (res) => {
      queryClient.invalidateQueries({ queryKey: ['admin-action-media-assets'] });
      onFileChange(res.baseName);
      notifications.show({ color: 'ptbSuccess', message: `Uploaded "${res.fileName}".` });
    },
    onError: (err) => notifications.show({ color: 'ptbError', message: err instanceof Error ? err.message : 'Upload failed.' }),
  });

  const audioFiles = mediaQuery.data?.audioFiles ?? [];
  const previewUrl = file ? mediaQuery.data?.audioFilePreviewUrls[file] : undefined;

  const selectOptions = (() => {
    const set = new Set(audioFiles);
    if (file && !set.has(file)) {
      return [file, ...audioFiles];
    }
    return audioFiles;
  })();

  const handleTogglePlay = () => {
    if (isPlaying) {
      stopPreview();
      return;
    }
    if (!previewUrl) {
      notifications.show({ color: 'ptbWarning', message: 'Preview URL not available for this audio file.' });
      return;
    }
    stopPreview();
    previewSeqRef.current += 1;
    const seq = previewSeqRef.current;
    const audio = new Audio(`${previewUrl}?t=${seq}`);
    audioRef.current = audio;
    setIsPlaying(true);
    audio.onended = () => {
      if (previewSeqRef.current === seq) {
        setIsPlaying(false);
        audioRef.current = null;
      }
    };
    audio.onerror = () => {
      if (previewSeqRef.current === seq) {
        setIsPlaying(false);
        audioRef.current = null;
        notifications.show({ color: 'ptbError', message: 'Failed to play audio preview.' });
      }
    };
    void audio.play().catch(() => {
      if (previewSeqRef.current === seq) {
        setIsPlaying(false);
        audioRef.current = null;
      }
    });
  };

  return (
    <Stack gap="md">
      <Stack gap={4}>
        <Select
          label="Sound File"
          description="Pick a sound from the media library, or upload a new one."
          placeholder="Search or select a sound file..."
          required
          searchable
          clearable
          data={selectOptions}
          value={file || null}
          onChange={(v) => {
            stopPreview();
            onFileChange(v ?? '');
          }}
          inputContainer={(input) => (
            <Group gap="xs" wrap="nowrap">
              <Box flex={1}>{input}</Box>
              <Tooltip label={isPlaying ? 'Stop Preview' : 'Play Preview'}>
                <ActionIcon
                  variant="filled"
                  color={isPlaying ? 'ptbError' : 'ptbPrimary'}
                  size="lg"
                  disabled={!file || !previewUrl}
                  onClick={handleTogglePlay}
                  aria-label={isPlaying ? 'Stop sound preview' : 'Play sound preview'}
                >
                  {isPlaying ? <Square size={16} /> : <Play size={16} />}
                </ActionIcon>
              </Tooltip>
              <FileButton
                accept=".mp3,.wav,.ogg,.aac,.webm,.opus,.m4a"
                onChange={(uploaded) => {
                  if (uploaded) uploadMutation.mutate(uploaded);
                }}
              >
                {(props) => (
                  <Button
                    {...props}
                    variant="outline"
                    size="sm"
                    leftSection={<Upload size={14} />}
                    loading={uploadMutation.isPending}
                  >
                    Upload Sound
                  </Button>
                )}
              </FileButton>
            </Group>
          )}
        />
        {mediaQuery.isError && (
          <Group gap="xs">
            <Text size="xs" c="ptbError">
              Could not load the sound list.
            </Text>
            <Button size="compact-xs" variant="subtle" onClick={() => void mediaQuery.refetch()}>
              Retry
            </Button>
          </Group>
        )}
      </Stack>

      <Switch
        label="Enabled"
        color="ptbSuccess"
        checked={enabled}
        onChange={(e) => onEnabledChange(e.currentTarget.checked)}
      />
    </Stack>
  );
}
