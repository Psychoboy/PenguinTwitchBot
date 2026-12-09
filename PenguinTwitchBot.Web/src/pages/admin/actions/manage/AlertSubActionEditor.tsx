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
import { Music, Play, Square, Timer, Tv, Upload, X } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import {
  fetchActionMediaAssets,
  uploadAlertCompanionAudioFile,
  uploadAlertMediaFile,
} from '../../../../api/actionsAdminApi';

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
  const [previewRemaining, setPreviewRemaining] = useState(0);
  const [isPlayingCompanion, setIsPlayingCompanion] = useState(false);
  const iframeRef = useRef<HTMLIFrameElement | null>(null);
  const audioRef = useRef<HTMLAudioElement | null>(null);
  const audioSeqRef = useRef(0);

  const mediaQuery = useQuery({
    queryKey: ['admin-action-media-assets'],
    queryFn: ({ signal }) => fetchActionMediaAssets(signal),
    staleTime: 60_000,
  });

  const stopCompanionAudio = () => {
    if (audioRef.current) {
      audioRef.current.pause();
      audioRef.current.src = '';
      audioRef.current = null;
    }
    setIsPlayingCompanion(false);
  };

  const stopAlertPreview = () => {
    setIsPreviewing(false);
    setPreviewRemaining(0);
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

  // Listen for /alerts.html?preview=1 ready handshake and send current alert payload
  useEffect(() => {
    if (!isPreviewing) return;

    const sendPayload = () => {
      const target = iframeRef.current?.contentWindow;
      if (!target) return;
      target.postMessage(
        {
          type: 'alert_preview',
          alert: {
            file: values.File,
            audioFile: values.AudioFile,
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
      if (
        event.origin === window.location.origin &&
        event.data &&
        event.data.type === 'alert_preview_ready'
      ) {
        sendPayload();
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

  const alertMediaFiles = mediaQuery.data?.alertMediaFiles ?? [];
  const isMediaLibraryFile = values.File.toLowerCase().startsWith('/media/');
  const companionFile = !isMediaLibraryFile && values.File
    ? mediaQuery.data?.companionAudioMap[values.File] ?? null
    : null;
  const companionUrl = companionFile
    ? mediaQuery.data?.companionAudioPreviewUrls[companionFile] ?? null
    : null;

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
    setPreviewRemaining(Math.max(1, Math.round(values.Duration || 5)));
    setIsPreviewing(true);
  };

  return (
    <Stack gap="md">
      <TextInput
        label="Alert Text"
        description="Text to display on screen during the alert"
        required
        value={values.Text}
        onChange={(e) => onChange({ Text: e.currentTarget.value })}
      />

      <Stack gap={6}>
        <Text size="xs" fw={600} c="dimmed">
          Media File (Image or Video)
        </Text>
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

      <Accordion variant="contained" radius="md">
        <Accordion.Item value="css">
          <Accordion.Control>Advanced: Custom CSS</Accordion.Control>
          <Accordion.Panel>
            <Textarea
              label="Custom CSS"
              description="Inline CSS applied directly to the alert text."
              rows={3}
              value={values.CSS}
              onChange={(e) => onChange({ CSS: e.currentTarget.value })}
            />
          </Accordion.Panel>
        </Accordion.Item>
      </Accordion>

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
                disabled={!values.Text.trim() && !values.File.trim()}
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
              style={{
                position: 'absolute',
                inset: 0,
                width: '100%',
                height: '100%',
                border: 0,
                background: 'transparent',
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
    </Stack>
  );
}
