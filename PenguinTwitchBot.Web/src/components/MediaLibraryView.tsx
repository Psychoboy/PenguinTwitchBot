import {
  ActionIcon,
  Alert,
  Box,
  Button,
  Card,
  Center,
  FileButton,
  Group,
  Image,
  Modal,
  ScrollArea,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Text,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertCircle,
  Check,
  Copy,
  File as FileIcon,
  FolderOpen,
  LayoutGrid,
  List,
  Play,
  Search,
  Square,
  Trash2,
  Upload,
  Video,
  X,
} from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import {
  deleteMediaFile,
  fetchMediaFiles,
  uploadMediaFile,
  type MediaFileDto,
} from '../api/liveToolsApi';

export type MediaTypeFilter = 'all' | 'images' | 'videos' | 'audio';
export type MediaLibraryScope = 'all' | 'image' | 'video' | 'audio' | 'image-video';

export const MEDIA_ACCEPT_ALL = '.png,.jpg,.jpeg,.gif,.webp,.webm,.mp4,.ogg,.ogv,.mp3,.wav,.aac,.opus,.m4a';
export const MEDIA_ACCEPT_IMAGE = '.png,.jpg,.jpeg,.gif,.webp';
export const MEDIA_ACCEPT_VIDEO = '.webm,.mp4,.ogg,.ogv';
export const MEDIA_ACCEPT_IMAGE_VIDEO = '.png,.jpg,.jpeg,.gif,.webp,.webm,.mp4,.ogg,.ogv';
export const MEDIA_ACCEPT_AUDIO = '.mp3,.wav,.ogg,.aac,.opus,.webm,.m4a';

export function formatMediaBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

function formatLocalDate(iso: string, includeTime: boolean): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '';
  return includeTime
    ? date.toLocaleString(undefined, { month: 'short', day: 'numeric', year: 'numeric', hour: 'numeric', minute: '2-digit' })
    : date.toLocaleDateString(undefined, { month: 'short', day: 'numeric', year: 'numeric' });
}

interface MediaLibraryViewProps {
  selectionMode?: boolean;
  scope?: MediaLibraryScope;
  imageVideoOnly?: boolean;
  audioOnly?: boolean;
  compact?: boolean;
  showCounts?: boolean;
  showUploadButton?: boolean;
  maxListHeight?: number;
  onSelect?: (file: MediaFileDto) => void;
}

export function MediaLibraryView({
  selectionMode = false,
  scope,
  imageVideoOnly = false,
  audioOnly = false,
  compact = false,
  showCounts = false,
  showUploadButton = false,
  maxListHeight,
  onSelect,
}: MediaLibraryViewProps) {
  const effectiveScope: MediaLibraryScope =
    scope ?? (audioOnly ? 'audio' : imageVideoOnly ? 'image-video' : 'all');
  const queryClient = useQueryClient();
  const [searchQuery, setSearchQuery] = useState('');
  const [filter, setFilter] = useState<MediaTypeFilter>(
    effectiveScope === 'audio'
      ? 'audio'
      : effectiveScope === 'image'
        ? 'images'
        : effectiveScope === 'video'
          ? 'videos'
          : 'all',
  );
  const [isGridView, setIsGridView] = useState(true);
  const [playingUrl, setPlayingUrl] = useState<string | null>(null);
  const [confirmDelete, setConfirmDelete] = useState<MediaFileDto | null>(null);

  const audioRef = useRef<HTMLAudioElement | null>(null);
  const playSeqRef = useRef(0);
  const resetFileRef = useRef<() => void>(null);

  const stopAudio = () => {
    playSeqRef.current += 1;
    if (audioRef.current) {
      audioRef.current.pause();
      audioRef.current.src = '';
      audioRef.current = null;
    }
    setPlayingUrl(null);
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

  const apiKind = effectiveScope === 'all' ? undefined : effectiveScope;

  const mediaQuery = useQuery({
    queryKey: ['media-files', effectiveScope],
    queryFn: ({ signal }) => fetchMediaFiles(apiKind, signal),
  });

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

  const deleteMutation = useMutation({
    mutationFn: (file: MediaFileDto) => deleteMediaFile(file.fileName),
    onSuccess: (_, file) => {
      if (playingUrl && playingUrl.toLowerCase() === file.relativeUrl.toLowerCase()) {
        stopAudio();
      }
      setConfirmDelete(null);
      notifications.show({
        title: 'Deleted',
        message: `Deleted '${file.fileName}'.`,
        color: 'ptbWarning',
      });
      void queryClient.invalidateQueries({ queryKey: ['media-files'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Delete Failed',
        message: err instanceof Error ? err.message : 'Failed to delete media file.',
        color: 'ptbError',
      });
    },
  });

  const allFiles = useMemo(() => mediaQuery.data ?? [], [mediaQuery.data]);

  const scopedFiles = useMemo(
    () =>
      allFiles.filter((f) => {
        if (effectiveScope === 'image') return f.isImage;
        if (effectiveScope === 'video') return f.isVideo;
        if (effectiveScope === 'audio') return f.isAudio;
        if (effectiveScope === 'image-video') return f.isImage || f.isVideo;
        return true;
      }),
    [allFiles, effectiveScope],
  );

  const counts = useMemo(
    () => ({
      all: scopedFiles.length,
      images: scopedFiles.filter((f) => f.isImage).length,
      videos: scopedFiles.filter((f) => f.isVideo).length,
      audio: scopedFiles.filter((f) => f.isAudio).length,
    }),
    [scopedFiles],
  );

  const filteredFiles = useMemo(() => {
    const q = searchQuery.trim().toLowerCase();
    return scopedFiles.filter((f) => {
      if (filter === 'images' && !f.isImage) return false;
      if (filter === 'videos' && !f.isVideo) return false;
      if (filter === 'audio' && !f.isAudio) return false;
      if (q && !f.fileName.toLowerCase().includes(q)) return false;
      return true;
    });
  }, [scopedFiles, filter, searchQuery]);

  // Stop playing audio if the currently playing file is filtered out
  useEffect(() => {
    if (!playingUrl) return;
    const stillVisible = filteredFiles.some((f) => f.relativeUrl.toLowerCase() === playingUrl.toLowerCase());
    if (!stillVisible) {
      if (audioRef.current) {
        audioRef.current.pause();
        audioRef.current.src = '';
        audioRef.current = null;
      }
      const id = window.setTimeout(() => setPlayingUrl(null), 0);
      return () => window.clearTimeout(id);
    }
  }, [filteredFiles, playingUrl]);

  const isPlayingFile = (file: MediaFileDto) =>
    Boolean(playingUrl && playingUrl.toLowerCase() === file.relativeUrl.toLowerCase());

  const toggleAudioPreview = (file: MediaFileDto) => {
    if (isPlayingFile(file)) {
      stopAudio();
      return;
    }
    stopAudio();
    const seq = ++playSeqRef.current;
    const audio = new Audio(`${file.relativeUrl}?t=${seq}`);
    audioRef.current = audio;
    setPlayingUrl(file.relativeUrl);
    audio.onended = () => {
      if (playSeqRef.current === seq) {
        audioRef.current = null;
        setPlayingUrl(null);
      }
    };
    audio.onerror = () => {
      if (playSeqRef.current === seq) {
        audioRef.current = null;
        setPlayingUrl(null);
      }
    };
    void audio.play().catch(() => {
      if (playSeqRef.current === seq) {
        audioRef.current = null;
        setPlayingUrl(null);
      }
    });
  };

  const copyUrl = async (relativeUrl: string) => {
    let copied = false;
    if (navigator.clipboard?.writeText) {
      try {
        await navigator.clipboard.writeText(relativeUrl);
        copied = true;
      } catch {
        copied = false;
      }
    }
    if (!copied) {
      const legacyCopy = (window as Window & { copyToClipboard?: (text: string) => Promise<boolean> | boolean }).copyToClipboard;
      if (typeof legacyCopy === 'function') {
        try {
          copied = Boolean(await legacyCopy(relativeUrl));
        } catch {
          copied = false;
        }
      }
    }
    if (copied) {
      notifications.show({ message: `Copied '${relativeUrl}' to clipboard.`, color: 'ptbInfo' });
    } else {
      notifications.show({ message: `URL: ${relativeUrl}`, color: 'ptbInfo' });
    }
  };

  const handleSelect = (file: MediaFileDto) => {
    stopAudio();
    onSelect?.(file);
  };

  const accept =
    effectiveScope === 'image'
      ? MEDIA_ACCEPT_IMAGE
      : effectiveScope === 'video'
        ? MEDIA_ACCEPT_VIDEO
        : effectiveScope === 'audio'
          ? MEDIA_ACCEPT_AUDIO
          : effectiveScope === 'image-video'
            ? MEDIA_ACCEPT_IMAGE_VIDEO
            : MEDIA_ACCEPT_ALL;

  const content = (
    <>
      {mediaQuery.isLoading ? (
        <SimpleGrid cols={{ base: 2, sm: 3, md: 4 }} spacing="sm">
          {Array.from({ length: 8 }).map((_, i) => (
            <Skeleton key={i} height={compact ? 170 : 220} radius="sm" />
          ))}
        </SimpleGrid>
      ) : mediaQuery.isError ? (
        <Alert color="ptbError" icon={<AlertCircle size={16} />}>
          <Group justify="space-between" wrap="wrap" gap="xs">
            <Text size="sm">
              {mediaQuery.error instanceof Error ? mediaQuery.error.message : 'Failed to load media files.'}
            </Text>
            <Button size="xs" variant="light" color="ptbError" onClick={() => void mediaQuery.refetch()}>
              Retry
            </Button>
          </Group>
        </Alert>
      ) : filteredFiles.length === 0 ? (
        <Center py="xl">
          <Stack align="center" gap="xs">
            <FolderOpen size={compact ? 40 : 56} style={{ opacity: 0.45 }} />
            <Text size={compact ? 'md' : 'lg'} fw={600} c="dimmed">
              No media files found
            </Text>
            <Text size="xs" c="dimmed" ta="center">
              Click &quot;Upload Media&quot; or drag and drop images directly into the Markdown editor.
            </Text>
          </Stack>
        </Center>
      ) : isGridView ? (
        <SimpleGrid
          cols={compact ? { base: 2, sm: 3, md: 4 } : { base: 1, sm: 2, md: 3, lg: 4 }}
          spacing={compact ? 'sm' : 'md'}
        >
          {filteredFiles.map((file) => {
            const playing = isPlayingFile(file);
            return (
              <Card key={file.fileName} withBorder padding={0} radius="sm" style={{ display: 'flex', flexDirection: 'column' }}>
                <Box
                  style={{
                    height: compact ? 120 : 160,
                    backgroundColor: 'var(--ptb-background-gray, rgba(128,128,128,0.1))',
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'center',
                    padding: 10,
                    overflow: 'hidden',
                  }}
                >
                  {file.isImage ? (
                    <Image
                      src={file.relativeUrl}
                      alt={file.fileName}
                      mah="100%"
                      maw="100%"
                      fit="contain"
                      radius="xs"
                      loading="lazy"
                    />
                  ) : file.isVideo ? (
                    <Video size={compact ? 36 : 48} color="var(--ptb-primary)" />
                  ) : file.isAudio ? (
                    <Stack align="center" gap={4}>
                      <Tooltip label={playing ? 'Stop Preview' : 'Play Preview'}>
                        <ActionIcon
                          size="lg"
                          radius="xl"
                          variant="filled"
                          color={playing ? 'ptbError' : 'ptbPrimary'}
                          onClick={() => toggleAudioPreview(file)}
                          aria-label={playing ? `Stop ${file.fileName}` : `Play ${file.fileName}`}
                        >
                          {playing ? <Square size={16} /> : <Play size={16} />}
                        </ActionIcon>
                      </Tooltip>
                      <Text size="xs" c={playing ? 'var(--ptb-primary)' : 'dimmed'}>
                        {playing ? 'Playing...' : 'Audio'}
                      </Text>
                    </Stack>
                  ) : (
                    <FileIcon size={compact ? 36 : 48} style={{ opacity: 0.6 }} />
                  )}
                </Box>

                <Stack gap={2} p={compact ? 'xs' : 'sm'} style={{ flex: 1 }}>
                  <Tooltip label={file.fileName}>
                    <Text size="sm" fw={600} truncate>
                      {file.fileName}
                    </Text>
                  </Tooltip>
                  <Text size="xs" c="dimmed">
                    {formatMediaBytes(file.sizeBytes)} &bull; {formatLocalDate(file.lastModifiedUtc, !compact)}
                  </Text>
                  {!compact && (
                    <Text size="xs" style={{ wordBreak: 'break-all', color: 'var(--ptb-primary)' }}>
                      {file.relativeUrl}
                    </Text>
                  )}
                </Stack>

                <Group
                  justify="space-between"
                  p="xs"
                  gap="xs"
                  style={{ borderTop: '1px solid var(--ptb-lines-default, rgba(255,255,255,0.12))' }}
                >
                  <Group gap={6}>
                    {selectionMode && (
                      <Button
                        size="xs"
                        leftSection={<Check size={12} />}
                        onClick={() => handleSelect(file)}
                      >
                        Select
                      </Button>
                    )}
                    {file.isAudio && (
                      <Tooltip label={playing ? 'Stop Preview' : 'Play Preview'}>
                        <ActionIcon
                          size="sm"
                          variant="subtle"
                          color={playing ? 'ptbError' : 'ptbPrimary'}
                          onClick={() => toggleAudioPreview(file)}
                          aria-label={playing ? `Stop ${file.fileName}` : `Play ${file.fileName}`}
                        >
                          {playing ? <Square size={14} /> : <Play size={14} />}
                        </ActionIcon>
                      </Tooltip>
                    )}
                    {!selectionMode && (
                      <Button
                        size="xs"
                        variant="outline"
                        leftSection={<Copy size={12} />}
                        onClick={() => void copyUrl(file.relativeUrl)}
                      >
                        Copy URL
                      </Button>
                    )}
                  </Group>

                  <Group gap={4}>
                    {selectionMode && (
                      <Tooltip label="Copy URL to Clipboard">
                        <ActionIcon
                          size="sm"
                          variant="subtle"
                          onClick={() => void copyUrl(file.relativeUrl)}
                          aria-label={`Copy URL for ${file.fileName}`}
                        >
                          <Copy size={14} />
                        </ActionIcon>
                      </Tooltip>
                    )}
                    <Tooltip label="Delete File">
                      <ActionIcon
                        size="sm"
                        variant="subtle"
                        color="ptbError"
                        onClick={() => setConfirmDelete(file)}
                        aria-label={`Delete ${file.fileName}`}
                      >
                        <Trash2 size={14} />
                      </ActionIcon>
                    </Tooltip>
                  </Group>
                </Group>
              </Card>
            );
          })}
        </SimpleGrid>
      ) : (
        <Table striped highlightOnHover withTableBorder verticalSpacing="xs">
          <Table.Thead>
            <Table.Tr>
              <Table.Th w={60}>Preview</Table.Th>
              <Table.Th>Name</Table.Th>
              {!compact && <Table.Th>Relative URL</Table.Th>}
              <Table.Th w={100}>Size</Table.Th>
              <Table.Th w={compact ? 120 : 170}>Modified</Table.Th>
              <Table.Th w={selectionMode ? 180 : 130} ta="right">Actions</Table.Th>
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {filteredFiles.map((file) => {
              const playing = isPlayingFile(file);
              return (
                <Table.Tr key={file.fileName}>
                  <Table.Td>
                    {file.isImage ? (
                      <Image
                        src={file.relativeUrl}
                        alt={file.fileName}
                        h={36}
                        w={36}
                        fit="contain"
                        radius="xs"
                        loading="lazy"
                      />
                    ) : file.isVideo ? (
                      <Video size={18} color="var(--ptb-primary)" />
                    ) : file.isAudio ? (
                      <Tooltip label={playing ? 'Stop Preview' : 'Play Preview'}>
                        <ActionIcon
                          size="sm"
                          variant="subtle"
                          color={playing ? 'ptbError' : 'ptbPrimary'}
                          onClick={() => toggleAudioPreview(file)}
                          aria-label={playing ? `Stop ${file.fileName}` : `Play ${file.fileName}`}
                        >
                          {playing ? <Square size={14} /> : <Play size={14} />}
                        </ActionIcon>
                      </Tooltip>
                    ) : (
                      <FileIcon size={18} />
                    )}
                  </Table.Td>
                  <Table.Td>
                    <Text size="sm" fw={500} truncate maw={280}>
                      {file.fileName}
                    </Text>
                    {compact && (
                      <Text size="xs" c="dimmed" truncate maw={280}>
                        {file.relativeUrl}
                      </Text>
                    )}
                  </Table.Td>
                  {!compact && (
                    <Table.Td>
                      <Text size="xs" style={{ color: 'var(--ptb-primary)' }}>
                        {file.relativeUrl}
                      </Text>
                    </Table.Td>
                  )}
                  <Table.Td>
                    <Text size="xs">{formatMediaBytes(file.sizeBytes)}</Text>
                  </Table.Td>
                  <Table.Td>
                    <Text size="xs" c="dimmed">
                      {formatLocalDate(file.lastModifiedUtc, !compact)}
                    </Text>
                  </Table.Td>
                  <Table.Td ta="right">
                    <Group gap={4} justify="flex-end" wrap="nowrap">
                      {selectionMode && (
                        <Button size="xs" onClick={() => handleSelect(file)}>
                          Select
                        </Button>
                      )}
                      {file.isAudio && (
                        <Tooltip label={playing ? 'Stop Preview' : 'Play Preview'}>
                          <ActionIcon
                            size="sm"
                            variant="subtle"
                            color={playing ? 'ptbError' : 'ptbPrimary'}
                            onClick={() => toggleAudioPreview(file)}
                            aria-label={playing ? `Stop ${file.fileName}` : `Play ${file.fileName}`}
                          >
                            {playing ? <Square size={14} /> : <Play size={14} />}
                          </ActionIcon>
                        </Tooltip>
                      )}
                      <Tooltip label="Copy URL to Clipboard">
                        <ActionIcon
                          size="sm"
                          variant="subtle"
                          onClick={() => void copyUrl(file.relativeUrl)}
                          aria-label={`Copy URL for ${file.fileName}`}
                        >
                          <Copy size={14} />
                        </ActionIcon>
                      </Tooltip>
                      <Tooltip label="Delete File">
                        <ActionIcon
                          size="sm"
                          variant="subtle"
                          color="ptbError"
                          onClick={() => setConfirmDelete(file)}
                          aria-label={`Delete ${file.fileName}`}
                        >
                          <Trash2 size={14} />
                        </ActionIcon>
                      </Tooltip>
                    </Group>
                  </Table.Td>
                </Table.Tr>
              );
            })}
          </Table.Tbody>
        </Table>
      )}
    </>
  );

  return (
    <Stack gap="md">
      <Group justify="space-between" wrap="wrap" gap="xs">
        <TextInput
          style={{ flex: '1 1 220px', minWidth: 160 }}
          size={compact ? 'xs' : 'sm'}
          placeholder={compact ? 'Search media files...' : 'Search files by name...'}
          leftSection={<Search size={15} />}
          rightSection={
            searchQuery ? (
              <ActionIcon size="xs" variant="subtle" onClick={() => setSearchQuery('')} aria-label="Clear search">
                <X size={13} />
              </ActionIcon>
            ) : null
          }
          value={searchQuery}
          onChange={(e) => setSearchQuery(e.currentTarget.value)}
        />

        <Group gap="xs" wrap="wrap">
          <Button.Group>
            {(effectiveScope === 'all' || effectiveScope === 'image-video') && (
              <Button
                size={compact ? 'xs' : 'sm'}
                variant={filter === 'all' ? 'filled' : 'outline'}
                onClick={() => setFilter('all')}
              >
                {showCounts ? `All (${counts.all})` : 'All'}
              </Button>
            )}
            {(effectiveScope === 'all' || effectiveScope === 'image-video' || effectiveScope === 'image') && (
              <Button
                size={compact ? 'xs' : 'sm'}
                variant={filter === 'images' ? 'filled' : 'outline'}
                onClick={() => setFilter('images')}
              >
                {showCounts ? `Images (${counts.images})` : 'Images'}
              </Button>
            )}
            {(effectiveScope === 'all' || effectiveScope === 'image-video' || effectiveScope === 'video') && (
              <Button
                size={compact ? 'xs' : 'sm'}
                variant={filter === 'videos' ? 'filled' : 'outline'}
                onClick={() => setFilter('videos')}
              >
                {showCounts ? `Videos (${counts.videos})` : 'Videos'}
              </Button>
            )}
            {(effectiveScope === 'all' || effectiveScope === 'audio') && (
              <Button
                size={compact ? 'xs' : 'sm'}
                variant={filter === 'audio' ? 'filled' : 'outline'}
                onClick={() => setFilter('audio')}
              >
                {showCounts ? `Audio (${counts.audio})` : 'Audio'}
              </Button>
            )}
          </Button.Group>

          <Tooltip label={isGridView ? 'Switch to List View' : 'Switch to Grid View'}>
            <ActionIcon
              variant="outline"
              size={compact ? 'md' : 'lg'}
              onClick={() => setIsGridView((v) => !v)}
              aria-label="Toggle grid or list view"
            >
              {isGridView ? <List size={16} /> : <LayoutGrid size={16} />}
            </ActionIcon>
          </Tooltip>

          {showUploadButton && (
            <FileButton
              resetRef={resetFileRef}
              accept={accept}
              onChange={(file) => {
                if (file) uploadMutation.mutate(file);
              }}
            >
              {(props) => (
                <Button
                  {...props}
                  size={compact ? 'xs' : 'sm'}
                  leftSection={<Upload size={14} />}
                  loading={uploadMutation.isPending}
                >
                  Upload Media
                </Button>
              )}
            </FileButton>
          )}
        </Group>
      </Group>

      {maxListHeight ? (
        <ScrollArea.Autosize mah={maxListHeight} offsetScrollbars>
          {content}
        </ScrollArea.Autosize>
      ) : (
        content
      )}

      <Modal
        opened={Boolean(confirmDelete)}
        onClose={() => setConfirmDelete(null)}
        title="Delete Media File"
        centered
        size="sm"
      >
        {confirmDelete && (
          <Stack gap="md">
            <Text size="sm">
              Are you sure you want to permanently delete <strong>{confirmDelete.fileName}</strong>?
            </Text>
            <Group justify="flex-end">
              <Button variant="default" onClick={() => setConfirmDelete(null)}>
                Cancel
              </Button>
              <Button
                color="ptbError"
                loading={deleteMutation.isPending}
                onClick={() => deleteMutation.mutate(confirmDelete)}
              >
                Delete
              </Button>
            </Group>
          </Stack>
        )}
      </Modal>
    </Stack>
  );
}
