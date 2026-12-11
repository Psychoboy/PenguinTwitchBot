import {
  Accordion,
  ActionIcon,
  Autocomplete,
  Badge,
  Box,
  Button,
  Divider,
  FileButton,
  Grid,
  Group,
  NumberInput,
  Paper,
  Slider,
  Stack,
  Switch,
  Text,
  Textarea,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Images, Music, Play, Square, Timer, Tv, Upload, X } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import {
  fetchActionMediaAssets,
  uploadAlertCompanionAudioFile,
  uploadAlertMediaFile,
} from '../../../../api/actionsAdminApi';
import { MediaBrowserModal } from '../../../../components/MediaBrowserModal';
import { AlertCssGenerator } from './AlertCssGenerator';

export interface AlertSubActionValues {
  Text: string;
  File: string;
  AudioFile: string;
  Duration: number;
  Volume: number;
  CSS: string;
  AlertChannel: string;
  Enabled: boolean;
}

interface AlertSubActionEditorProps {
  values: AlertSubActionValues;
  onChange: (patch: Partial<AlertSubActionValues>) => void;
}

function getBaseFileName(fileName: string): string {
  const dot = fileName.lastIndexOf('.');
  return dot > 0 ? fileName.slice(0, dot) : fileName;
}

export function AlertSubActionEditor({ values, onChange }: AlertSubActionEditorProps) {
  const queryClient = useQueryClient();
  const [isPreviewing, setIsPreviewing] = useState(false);
  const [frameReady, setFrameReady] = useState(false);
  const [previewRemaining, setPreviewRemaining] = useState(0);
  const [isPlayingCompanion, setIsPlayingCompanion] = useState(false);
  const [mediaBrowserMode, setMediaBrowserMode] = useState<'image-video' | 'audio' | null>(null);
  const iframeRef = useRef<HTMLIFrameElement | null>(null);
  const audioRef = useRef<HTMLAudioElement | null>(null);
  const previewAudioRef = useRef<HTMLAudioElement | null>(null);
  const previewHasPreparedAudioRef = useRef(false);
  const previewAudioStartedRef = useRef(false);
  const audioSeqRef = useRef(0);

  const mediaQuery = useQuery({
    queryKey: ['admin-action-media-assets'],
    queryFn: ({ signal }) => fetchActionMediaAssets(signal),
    staleTime: 60_000,
  });

  const alertMediaFiles = mediaQuery.data?.alertMediaFiles ?? [];
  const isMediaLibraryFile = values.File.toLowerCase().startsWith('/media/');
  const companionFile = !isMediaLibraryFile && values.File
    ? mediaQuery.data?.companionAudioMap[values.File] ?? null
    : null;
  const companionUrl = companionFile
    ? mediaQuery.data?.companionAudioPreviewUrls[companionFile] ?? null
    : null;

  const stopCompanionAudio = () => {
    if (audioRef.current) {
      audioRef.current.pause();
      audioRef.current.src = '';
      audioRef.current = null;
    }
    setIsPlayingCompanion(false);
  };

  const stopAlertPreview = () => {
    previewHasPreparedAudioRef.current = false;
    previewAudioStartedRef.current = false;
    if (previewAudioRef.current) {
      previewAudioRef.current.pause();
      previewAudioRef.current.src = '';
      previewAudioRef.current = null;
    }
    setIsPreviewing(false);
    setFrameReady(false);
    setPreviewRemaining(0);
  };

  useEffect(() => {
    return () => {
      if (audioRef.current) {
        audioRef.current.pause();
        audioRef.current.src = '';
        audioRef.current = null;
      }
      if (previewAudioRef.current) {
        previewAudioRef.current.pause();
        previewAudioRef.current.src = '';
        previewAudioRef.current = null;
      }
    };
  }, []);

  // Listen for /alerts.html?preview=1 ready handshake and send current alert payload
  useEffect(() => {
    if (!isPreviewing) return;

    const sendPayload = () => {
      const target = iframeRef.current?.contentWindow;
      if (!target) return;
      const hasPreparedAudio = previewHasPreparedAudioRef.current && previewAudioRef.current !== null;
      target.postMessage(
        {
          type: 'alert_preview',
          alert: {
            file: values.File,
            audioFile: hasPreparedAudio ? '' : values.AudioFile,
            suppressAudio: hasPreparedAudio,
            duration: values.Duration,
            volume: values.Volume,
            css: values.CSS,
            text: values.Text,
          },
        },
        window.location.origin,
      );
    };

    const handleMessage = (event: MessageEvent) => {
      if (event.origin !== window.location.origin || !event.data) return;
      if (event.data.type === 'alert_preview_ready') {
        setFrameReady(true);
        sendPayload();
      } else if (event.data.type === 'alert_preview_displaying') {
        const audio = previewAudioRef.current;
        if (audio) {
          previewAudioStartedRef.current = true;
          audio.muted = false;
          audio.currentTime = 0;
          void audio.play().catch((err) => {
            notifications.show({
              color: 'ptbWarning',
              message: err instanceof Error ? `Preview audio could not play: ${err.message}` : 'Preview audio could not play.',
            });
          });
        }
      }
    };

    window.addEventListener('message', handleMessage);
    return () => window.removeEventListener('message', handleMessage);
  }, [isPreviewing, values.AudioFile, values.CSS, values.Duration, values.File, values.Text, values.Volume]);

  // Countdown timer while preview is running
  useEffect(() => {
    if (!isPreviewing) return;
    const timer = window.setTimeout(() => {
      if (previewRemaining <= 1) {
        previewHasPreparedAudioRef.current = false;
        previewAudioStartedRef.current = false;
        if (previewAudioRef.current) {
          previewAudioRef.current.pause();
          previewAudioRef.current.src = '';
          previewAudioRef.current = null;
        }
        setIsPreviewing(false);
        setPreviewRemaining(0);
      } else {
        setPreviewRemaining((prev) => Math.max(0, prev - 1));
      }
    }, 1000);
    return () => window.clearTimeout(timer);
  }, [isPreviewing, previewRemaining]);

  const uploadMediaMutation = useMutation({
    mutationFn: (file: File) => uploadAlertMediaFile(file),
    onSuccess: (res) => {
      queryClient.invalidateQueries({ queryKey: ['admin-action-media-assets'] });
      onChange({ File: res.fileName });
      notifications.show({ color: 'ptbSuccess', message: `Media "${res.fileName}" uploaded.` });
    },
    onError: (err) => notifications.show({ color: 'ptbError', message: err instanceof Error ? err.message : 'Upload failed.' }),
  });

  const uploadCompanionMutation = useMutation({
    mutationFn: (file: File) => uploadAlertCompanionAudioFile(values.File, file),
    onSuccess: (res) => {
      queryClient.invalidateQueries({ queryKey: ['admin-action-media-assets'] });
      notifications.show({ color: 'ptbSuccess', message: `Companion audio "${res.fileName}" paired with alert.` });
    },
    onError: (err) => notifications.show({ color: 'ptbError', message: err instanceof Error ? err.message : 'Upload failed.' }),
  });

  const handleToggleCompanion = () => {
    if (isPlayingCompanion) {
      stopCompanionAudio();
      return;
    }
    if (!companionUrl) return;
    stopCompanionAudio();
    audioSeqRef.current += 1;
    const seq = audioSeqRef.current;
    const audio = new Audio(`${companionUrl}?t=${seq}`);
    audioRef.current = audio;
    setIsPlayingCompanion(true);
    audio.onended = () => {
      if (audioSeqRef.current === seq) {
        setIsPlayingCompanion(false);
        audioRef.current = null;
      }
    };
    audio.onerror = () => {
      if (audioSeqRef.current === seq) {
        setIsPlayingCompanion(false);
        audioRef.current = null;
      }
    };
    void audio.play().catch(() => {
      if (audioSeqRef.current === seq) {
        setIsPlayingCompanion(false);
        audioRef.current = null;
      }
    });
  };

  const startPreview = () => {
    stopCompanionAudio();
    stopAlertPreview();

    const previewAudioUrl = values.AudioFile.trim() || companionUrl || '';
    previewHasPreparedAudioRef.current = Boolean(previewAudioUrl);
    previewAudioStartedRef.current = false;
    if (previewAudioUrl) {
      audioSeqRef.current += 1;
      const sep = previewAudioUrl.includes('?') ? '&' : '?';
      const audio = new Audio(`${previewAudioUrl}${sep}t=${audioSeqRef.current}`);
      audio.volume = Math.max(0, Math.min(1, values.Volume ?? 0.8));
      audio.preload = 'auto';
      // Unlock audio element synchronously inside the user click gesture; actual playback starts on alert_preview_displaying
      audio.muted = true;
      previewAudioRef.current = audio;
      void audio.play().then(() => {
        if (previewAudioRef.current === audio && !previewAudioStartedRef.current) {
          audio.pause();
          audio.currentTime = 0;
          audio.muted = false;
        }
      }).catch(() => {
        if (previewAudioRef.current === audio && !previewAudioStartedRef.current) {
          audio.muted = false;
        }
      });
    }

    setFrameReady(false);
    setPreviewRemaining(Math.max(1, Math.round(values.Duration || 5)) + 1);
    setIsPreviewing(true);
  };

  return (
    <Stack gap="md">
      <TextInput
        label="Alert Text (Optional)"
        description="Text to display on screen during the alert"
        value={values.Text}
        onChange={(e) => onChange({ Text: e.currentTarget.value })}
      />

      <Stack gap={6}>
        <Text size="xs" fw={600} c="dimmed">
          Media File (Image or Video)
        </Text>
        {mediaQuery.isError && (
          <Group gap="xs">
            <Text size="xs" c="ptbError">
              Could not load the media library.
            </Text>
            <Button size="compact-xs" variant="subtle" onClick={() => void mediaQuery.refetch()}>
              Retry
            </Button>
          </Group>
        )}
        <Group align="flex-end" gap="xs" wrap="wrap">
          <Autocomplete
            style={{ flex: 1, minWidth: 220 }}
            placeholder="Search or select image/video..."
            data={alertMediaFiles}
            value={values.File}
            onChange={(val) => {
              stopAlertPreview();
              stopCompanionAudio();
              onChange({ File: val });
            }}
          />
          <Button
            variant="outline"
            size="sm"
            leftSection={<Images size={14} />}
            onClick={() => {
              stopAlertPreview();
              stopCompanionAudio();
              setMediaBrowserMode('image-video');
            }}
          >
            Browse Media Library
          </Button>
          <FileButton
            accept=".gif,.png,.jpg,.jpeg,.webp,.webm,.mp4,.ogg,.ogv"
            onChange={(uploaded) => {
              if (uploaded) {
                stopAlertPreview();
                stopCompanionAudio();
                uploadMediaMutation.mutate(uploaded);
              }
            }}
          >
            {(props) => (
              <Button
                {...props}
                variant="outline"
                size="sm"
                leftSection={<Upload size={14} />}
                loading={uploadMediaMutation.isPending}
              >
                Upload Legacy Media
              </Button>
            )}
          </FileButton>
        </Group>
        <Text size="xs" c="dimmed">
          Supports wwwroot/gifs legacy files (with companion-audio matching) or /media/... Media Library paths.
        </Text>
      </Stack>

      {values.File.trim() && !isMediaLibraryFile && !values.AudioFile.trim() && (
        <Paper withBorder p="sm" radius="md">
          <Group justify="space-between" wrap="wrap" gap="xs">
            <Group gap="xs" wrap="nowrap">
              <Music size={18} />
              <div>
                <Text size="sm" fw={600}>
                  {companionFile ? `Companion Sound: ${companionFile}` : 'Companion Sound (Optional)'}
                </Text>
                <Text size="xs" c="dimmed">
                  {companionFile
                    ? 'Automatically played with this alert. Matched by filename before extension.'
                    : `Upload a sound effect to play alongside "${getBaseFileName(values.File)}".`}
                </Text>
              </div>
            </Group>
            <Group gap="xs">
              {companionFile && companionUrl && (
                <Tooltip label={isPlayingCompanion ? 'Stop Sound' : 'Preview Sound'}>
                  <ActionIcon
                    variant="filled"
                    color={isPlayingCompanion ? 'ptbError' : 'ptbSecondary'}
                    size="md"
                    onClick={handleToggleCompanion}
                    aria-label={isPlayingCompanion ? 'Stop companion sound' : 'Preview companion sound'}
                  >
                    {isPlayingCompanion ? <Square size={14} /> : <Play size={14} />}
                  </ActionIcon>
                </Tooltip>
              )}
              <FileButton
                accept=".mp3,.wav,.ogg,.aac,.webm,.opus,.m4a"
                onChange={(uploaded) => {
                  if (uploaded) {
                    stopAlertPreview();
                    stopCompanionAudio();
                    uploadCompanionMutation.mutate(uploaded);
                  }
                }}
              >
                {(props) => (
                  <Button
                    {...props}
                    variant="outline"
                    color="ptbSecondary"
                    size="xs"
                    leftSection={<Upload size={14} />}
                    loading={uploadCompanionMutation.isPending}
                  >
                    {companionFile ? 'Replace Sound' : 'Upload Sound'}
                  </Button>
                )}
              </FileButton>
            </Group>
          </Group>
        </Paper>
      )}

      <Paper withBorder p="sm" radius="md">
        <Stack gap="xs">
          <Group justify="space-between" align="flex-start">
            <div>
              <Text size="sm" fw={600}>Explicit Audio (Optional)</Text>
              <Text size="xs" c="dimmed">
                Optional relative URL to an audio file (for example /media/sound.mp3). Overrides companion audio.
              </Text>
            </div>
            <Group gap="xs">
              {values.AudioFile && (
                <Tooltip label="Clear selected audio">
                  <ActionIcon
                    variant="subtle"
                    color="ptbError"
                    onClick={() => {
                      stopAlertPreview();
                      onChange({ AudioFile: '' });
                    }}
                    aria-label="Clear explicit audio"
                  >
                    <X size={15} />
                  </ActionIcon>
                </Tooltip>
              )}
              <Button
                variant="outline"
                color="ptbSecondary"
                size="xs"
                leftSection={<Music size={14} />}
                onClick={() => {
                  stopAlertPreview();
                  stopCompanionAudio();
                  setMediaBrowserMode('audio');
                }}
              >
                {values.AudioFile ? 'Change Audio' : 'Select Audio'}
              </Button>
            </Group>
          </Group>
          <TextInput
            placeholder="/media/example.mp3"
            value={values.AudioFile}
            onChange={(e) => {
              stopAlertPreview();
              onChange({ AudioFile: e.currentTarget.value });
            }}
          />
        </Stack>
      </Paper>

      <Grid gap="md">
        <Grid.Col span={{ base: 12, sm: 6 }}>
          <NumberInput
            label="Duration (seconds)"
            description="How long the alert stays visible (1 - 60s)"
            min={1}
            max={60}
            allowDecimal={false}
            value={values.Duration}
            onChange={(v) => onChange({ Duration: typeof v === 'number' ? v : 5 })}
          />
        </Grid.Col>
        <Grid.Col span={{ base: 12, sm: 6 }}>
          <Stack gap={6} pt={4}>
            <Group justify="space-between">
              <Text size="xs" c="dimmed">Audio Volume</Text>
              <Text size="xs" fw={600}>{Math.round((values.Volume ?? 1) * 100)}%</Text>
            </Group>
            <Slider
              min={0}
              max={1}
              step={0.05}
              value={values.Volume ?? 1}
              onChange={(v) => onChange({ Volume: v })}
              label={(v) => `${Math.round(v * 100)}%`}
            />
          </Stack>
        </Grid.Col>
      </Grid>

      <Stack gap="xs">
        <Text size="sm" fw={600}>Text Styling</Text>
        <Accordion variant="contained" radius="md">
          <Accordion.Item value="css">
            <Accordion.Control>Advanced: Custom CSS</Accordion.Control>
            <Accordion.Panel>
              <Textarea
                label="Custom CSS"
                description="Inline CSS applied directly to the alert text."
                rows={2}
                value={values.CSS}
                onChange={(e) => onChange({ CSS: e.currentTarget.value })}
              />
            </Accordion.Panel>
          </Accordion.Item>
        </Accordion>

        <AlertCssGenerator
          css={values.CSS}
          sampleText={values.Text}
          onCssChange={(nextCss) => onChange({ CSS: nextCss })}
        />
      </Stack>

      <Grid gap="md" align="center">
        <Grid.Col span={{ base: 12, sm: 8 }}>
          <TextInput
            label="Alert Channel (Optional)"
            description="Route to specific overlay channel; leave blank for default"
            value={values.AlertChannel}
            onChange={(e) => onChange({ AlertChannel: e.currentTarget.value })}
          />
        </Grid.Col>
        <Grid.Col span={{ base: 12, sm: 4 }}>
          <Switch
            label="Enabled"
            color="ptbSuccess"
            checked={values.Enabled}
            onChange={(e) => onChange({ Enabled: e.currentTarget.checked })}
          />
        </Grid.Col>
      </Grid>

      <Divider />

      <Stack gap="xs">
        <Group justify="space-between" wrap="wrap">
          <div>
            <Text size="sm" fw={600}>Alert Preview</Text>
            <Text size="xs" c="dimmed">
              Simulate how this alert appears on the OBS overlay with custom CSS and synced audio.
            </Text>
          </div>
          <Group gap="xs">
            {isPreviewing ? (
              <>
                <Badge variant="light" leftSection={<Timer size={12} />}>
                  Playing: {previewRemaining}s
                </Badge>
                <Button
                  size="xs"
                  variant="outline"
                  color="ptbError"
                  leftSection={<Square size={12} />}
                  onClick={stopAlertPreview}
                >
                  Stop Preview
                </Button>
              </>
            ) : (
              <Button
                size="xs"
                leftSection={<Play size={12} />}
                disabled={!values.Text.trim() && !values.File.trim() && !values.AudioFile.trim()}
                onClick={startPreview}
              >
                Preview Alert
              </Button>
            )}
          </Group>
        </Group>

        <Box
          style={{
            width: '100%',
            height: 260,
            backgroundColor: '#0a0a0a',
            backgroundImage: 'radial-gradient(rgba(255, 255, 255, 0.08) 1px, transparent 0)',
            backgroundSize: '16px 16px',
            border: '2px dashed rgba(255, 255, 255, 0.2)',
            borderRadius: 8,
            position: 'relative',
            overflow: 'hidden',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
          }}
        >
          {isPreviewing ? (
            <iframe
              ref={iframeRef}
              src="/alerts.html?preview=1"
              title="Alert preview"
              allow="autoplay"
              style={{
                position: 'absolute',
                inset: 0,
                width: '100%',
                height: '100%',
                border: 0,
                background: 'transparent',
                colorScheme: 'normal',
                opacity: frameReady ? 1 : 0,
                transition: 'opacity 120ms ease',
              }}
            />
          ) : (
            <Stack align="center" gap={4} style={{ opacity: 0.6 }}>
              <Tv size={28} />
              <Text size="sm" c="dimmed">Alert preview is idle</Text>
              <Text size="xs" c="dimmed">
                Click "Preview Alert" to test animation, styling, and audio
              </Text>
            </Stack>
          )}
        </Box>
      </Stack>

      <MediaBrowserModal
        opened={mediaBrowserMode !== null}
        title={mediaBrowserMode === 'audio' ? 'Select Alert Audio' : 'Browse Media Library'}
        selectionMode
        imageVideoOnly={mediaBrowserMode === 'image-video'}
        audioOnly={mediaBrowserMode === 'audio'}
        onSelect={(file) => {
          if (mediaBrowserMode === 'audio') {
            onChange({ AudioFile: file.relativeUrl });
          } else {
            onChange({ File: file.relativeUrl });
          }
        }}
        onClose={() => setMediaBrowserMode(null)}
      />
    </Stack>
  );
}
