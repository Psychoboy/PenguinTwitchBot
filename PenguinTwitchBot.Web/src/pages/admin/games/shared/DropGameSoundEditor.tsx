import {
  ActionIcon,
  Button,
  Divider,
  FileButton,
  Grid,
  Group,
  Paper,
  Select,
  Stack,
  Switch,
  Text,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { FileAudio, Images, Play, Square, Upload, Volume2, VolumeX, X } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import type { DropGameSoundConfigDto, DropGameSoundOverrideDto } from '../../../../api/gamesAdminApi';
import { uploadMediaFile } from '../../../../api/liveToolsApi';
import { MediaBrowserModal } from '../../../../components/MediaBrowserModal';
import { MEDIA_ACCEPT_AUDIO } from '../../../../components/MediaLibraryView';
import { clampDb, dbToGain, dbToLegacyPercent, legacyPercentToDb } from './audioDecibels';
import { DecibelVolumeSlider } from './DecibelVolumeSlider';

type OverrideMode = 'Inherit' | 'Custom' | 'Mute';

interface DropGameSoundEditorProps {
  title: string;
  helperText?: string;
  soundConfig?: DropGameSoundConfigDto;
  onSoundConfigChange?: (next: DropGameSoundConfigDto) => void;
  soundOverride?: DropGameSoundOverrideDto;
  onSoundOverrideChange?: (next: DropGameSoundOverrideDto) => void;
  isThemeOverride?: boolean;
  overrideLabel?: string;
  inheritLabel?: string;
  customLabel?: string;
  muteLabel?: string;
  fallbackInfo?: string;
  entityKey?: string;
}

function getOverrideMode(ov?: DropGameSoundOverrideDto): OverrideMode {
  if (!ov || !ov.override) return 'Inherit';
  return ov.enabled ? 'Custom' : 'Mute';
}

function getEffectiveDb(volumeDb: number | null | undefined, volumePercent: number): number {
  return typeof volumeDb === 'number' && Number.isFinite(volumeDb)
    ? clampDb(volumeDb)
    : legacyPercentToDb(volumePercent ?? 50);
}

function getCleanFileName(url: string): string {
  const parts = url.split('/');
  const last = parts[parts.length - 1] || url;
  try {
    return decodeURIComponent(last);
  } catch {
    return last;
  }
}

export function DropGameSoundEditor({
  title,
  helperText,
  soundConfig,
  onSoundConfigChange,
  soundOverride,
  onSoundOverrideChange,
  isThemeOverride = false,
  overrideLabel = 'Theme Sound',
  inheritLabel = 'Inherit Overall',
  customLabel = 'Custom Sound',
  muteLabel = 'Mute for Theme',
  fallbackInfo,
  entityKey,
}: DropGameSoundEditorProps) {
  const queryClient = useQueryClient();
  const [browserOpen, setBrowserOpen] = useState(false);
  const [isPlaying, setIsPlaying] = useState(false);
  const audioRef = useRef<HTMLAudioElement | null>(null);
  const seqRef = useRef(0);
  const resetFileRef = useRef<() => void>(null);
  const entityKeyRef = useRef(entityKey);
  const mountedRef = useRef(true);

  useEffect(() => {
    entityKeyRef.current = entityKey;
  }, [entityKey]);

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
    };
  }, []);

  const overrideMode = getOverrideMode(soundOverride);
  const isActive = isThemeOverride ? overrideMode === 'Custom' : Boolean(soundConfig?.enabled);
  const currentFile = isThemeOverride ? (soundOverride?.audioFile ?? '') : (soundConfig?.audioFile ?? '');
  const currentDb = isThemeOverride
    ? getEffectiveDb(soundOverride?.volumeDb, soundOverride?.volume ?? 50)
    : getEffectiveDb(soundConfig?.volumeDb, soundConfig?.volume ?? 50);

  const stopPreview = () => {
    seqRef.current += 1;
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

  const updateFile = (nextUrl: string) => {
    if (isThemeOverride && soundOverride && onSoundOverrideChange) {
      onSoundOverrideChange({ ...soundOverride, audioFile: nextUrl });
    } else if (soundConfig && onSoundConfigChange) {
      onSoundConfigChange({ ...soundConfig, audioFile: nextUrl });
    }
  };

  const updateVolumeDb = (nextDb: number) => {
    const clamped = clampDb(nextDb);
    const legacyPct = dbToLegacyPercent(clamped);
    if (audioRef.current) {
      audioRef.current.volume = dbToGain(clamped);
    }
    if (isThemeOverride && soundOverride && onSoundOverrideChange) {
      onSoundOverrideChange({ ...soundOverride, volumeDb: clamped, volume: legacyPct });
    } else if (soundConfig && onSoundConfigChange) {
      onSoundConfigChange({ ...soundConfig, volumeDb: clamped, volume: legacyPct });
    }
  };

  const uploadMutation = useMutation({
    mutationFn: (vars: { file: File; targetEntityKey?: string }) => uploadMediaFile(vars.file),
    onSuccess: (res, vars) => {
      resetFileRef.current?.();
      void queryClient.invalidateQueries({ queryKey: ['media-files'] });
      if (!mountedRef.current || vars.targetEntityKey !== entityKeyRef.current) {
        notifications.show({
          color: 'ptbInfo',
          message: `Uploaded '${res.fileName}' to Media Library.`,
        });
        return;
      }
      updateFile(res.relativeUrl);
      notifications.show({ color: 'ptbSuccess', message: `Uploaded '${res.fileName}'.` });
    },
    onError: (err) => {
      resetFileRef.current?.();
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Unable to upload audio file.',
      });
    },
  });

  const togglePreview = () => {
    if (isPlaying) {
      stopPreview();
      return;
    }
    if (!currentFile.trim()) return;
    stopPreview();
    const seq = ++seqRef.current;
    const sep = currentFile.includes('?') ? '&' : '?';
    const audio = new Audio(`${currentFile}${sep}t=${seq}`);
    audio.volume = dbToGain(currentDb);
    audioRef.current = audio;
    setIsPlaying(true);
    audio.onended = () => {
      if (seqRef.current === seq) {
        audioRef.current = null;
        setIsPlaying(false);
      }
    };
    audio.onerror = () => {
      if (seqRef.current === seq) {
        audioRef.current = null;
        setIsPlaying(false);
      }
    };
    void audio.play().catch(() => {
      if (seqRef.current === seq) {
        audioRef.current = null;
        setIsPlaying(false);
      }
    });
  };

  return (
    <Paper withBorder p="sm" radius="sm">
      <Stack gap="xs">
        <Group justify="space-between" align="center" wrap="wrap" gap="xs">
          <Group gap="xs" wrap="nowrap">
            {isActive ? (
              <Volume2 size={18} color="var(--ptb-primary)" />
            ) : (
              <VolumeX size={18} style={{ opacity: 0.5 }} />
            )}
            <div>
              <Text size="sm" fw={600}>{title}</Text>
              {helperText && (
                <Text size="xs" c="dimmed">{helperText}</Text>
              )}
            </div>
          </Group>

          {isThemeOverride ? (
            <Select
              size="xs"
              w={180}
              aria-label={overrideLabel}
              data={[
                { value: 'Inherit', label: inheritLabel },
                { value: 'Custom', label: customLabel },
                { value: 'Mute', label: muteLabel },
              ]}
              value={overrideMode}
              onChange={(val) => {
                if (!val || !soundOverride || !onSoundOverrideChange) return;
                stopPreview();
                if (val === 'Inherit') {
                  onSoundOverrideChange({ ...soundOverride, override: false, enabled: true });
                } else if (val === 'Custom') {
                  onSoundOverrideChange({ ...soundOverride, override: true, enabled: true });
                } else {
                  onSoundOverrideChange({ ...soundOverride, override: true, enabled: false });
                }
              }}
            />
          ) : (
            <Switch
              size="xs"
              label={soundConfig?.enabled ? 'Enabled' : 'Disabled'}
              checked={Boolean(soundConfig?.enabled)}
              onChange={(e) => {
                if (!soundConfig || !onSoundConfigChange) return;
                const enabled = e.currentTarget.checked;
                if (!enabled) stopPreview();
                onSoundConfigChange({ ...soundConfig, enabled });
              }}
            />
          )}
        </Group>

        {isActive && (
          <>
            <Divider />
            <Grid align="center" gap="xs">
              <Grid.Col span={{ base: 12, md: 7 }}>
                <Paper
                  withBorder
                  px="sm"
                  py={6}
                  radius="sm"
                  style={{
                    backgroundColor: 'var(--ptb-background-gray, rgba(128,128,128,0.08))',
                    minHeight: 38,
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'space-between',
                    gap: 8,
                  }}
                >
                  {currentFile.trim() ? (
                    <>
                      <Group gap="xs" wrap="nowrap" style={{ minWidth: 0, overflow: 'hidden' }}>
                        <FileAudio size={15} color="var(--ptb-primary)" />
                        <Text size="xs" fw={500} truncate>
                          {getCleanFileName(currentFile)}
                        </Text>
                      </Group>
                      <Tooltip label="Clear sound">
                        <ActionIcon
                          size="xs"
                          variant="subtle"
                          onClick={() => {
                            stopPreview();
                            updateFile('');
                          }}
                          aria-label="Clear sound"
                        >
                          <X size={13} />
                        </ActionIcon>
                      </Tooltip>
                    </>
                  ) : (
                    <Text size="xs" c="dimmed" fs="italic">
                      No sound selected (click Media Manager to select)
                    </Text>
                  )}
                </Paper>
              </Grid.Col>

              <Grid.Col span={{ base: 12, md: 5 }}>
                <Group gap="xs" justify="flex-end" wrap="wrap">
                  <Tooltip label={isPlaying ? 'Stop Preview' : 'Preview Audio'}>
                    <ActionIcon
                      variant="filled"
                      color={isPlaying ? 'ptbError' : 'ptbPrimary'}
                      size="lg"
                      disabled={!currentFile.trim() || uploadMutation.isPending}
                      onClick={togglePreview}
                      aria-label={isPlaying ? 'Stop preview' : 'Preview audio'}
                    >
                      {isPlaying ? <Square size={15} /> : <Play size={15} />}
                    </ActionIcon>
                  </Tooltip>

                  <Button
                    size="xs"
                    variant="light"
                    color="ptbInfo"
                    leftSection={<Images size={14} />}
                    disabled={uploadMutation.isPending}
                    onClick={() => setBrowserOpen(true)}
                  >
                    Media Manager
                  </Button>

                  <FileButton
                    resetRef={resetFileRef}
                    accept={MEDIA_ACCEPT_AUDIO}
                    onChange={(file) => {
                      if (file) uploadMutation.mutate({ file, targetEntityKey: entityKey });
                    }}
                  >
                    {(props) => (
                      <Button
                        {...props}
                        size="xs"
                        variant="outline"
                        leftSection={<Upload size={14} />}
                        loading={uploadMutation.isPending}
                      >
                        Upload
                      </Button>
                    )}
                  </FileButton>
                </Group>
              </Grid.Col>

              <Grid.Col span={12}>
                <DecibelVolumeSlider label="Volume" valueDb={currentDb} onChange={updateVolumeDb} />
              </Grid.Col>
            </Grid>
          </>
        )}

        {isThemeOverride && overrideMode === 'Inherit' && (
          <Text size="xs" c="dimmed">
            {fallbackInfo?.trim() || 'Inheriting overall game sound setting.'}
          </Text>
        )}

        {isThemeOverride && overrideMode === 'Mute' && (
          <Text size="xs" c="ptbError">
            Explicitly silenced for this theme.
          </Text>
        )}
      </Stack>

      <MediaBrowserModal
        opened={browserOpen}
        title={`Select ${title}`}
        selectionMode
        scope="audio"
        onSelect={(file) => {
          stopPreview();
          updateFile(file.relativeUrl);
        }}
        onClose={() => setBrowserOpen(false)}
      />
    </Paper>
  );
}
