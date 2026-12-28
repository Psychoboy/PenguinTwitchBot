import {
  ActionIcon,
  Autocomplete,
  FileButton,
  Group,
  Image,
  Paper,
  Stack,
  Text,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Copy, FolderOpen, ImageOff, Plus, Upload, X } from 'lucide-react';
import { useEffect, useId, useMemo, useRef, useState } from 'react';
import { fetchMediaEmotes, uploadMediaFile } from '../api/liveToolsApi';
import { MediaBrowserModal } from './MediaBrowserModal';
import {
  MEDIA_ACCEPT_ALL,
  MEDIA_ACCEPT_AUDIO,
  MEDIA_ACCEPT_IMAGE,
  MEDIA_ACCEPT_IMAGE_VIDEO,
  MEDIA_ACCEPT_VIDEO,
} from './MediaLibraryView';

interface MediaUrlPickerProps {
  label: string;
  value: string;
  onChange: (next: string) => void;
  helperText?: string;
  placeholder?: string;
  required?: boolean;
  kind?: 'all' | 'image' | 'video' | 'audio' | 'image-video';
  allowBrowse?: boolean;
  allowEmotes?: boolean;
  allowMultiple?: boolean;
  showPreview?: boolean;
  entityKey?: string;
  /** Labels `%Variable%` tokens as filled in at run time. Only for fields that replace variables. */
  allowVariables?: boolean;
}

function normalizeTwitchUrl(url: string): string {
  const trimmed = url.trim();
  if (!trimmed) return '';
  if (trimmed.toLowerCase().includes('static-cdn.jtvnw.net/emoticons/v2/')) {
    return trimmed.replace(/\/static\//i, '/default/');
  }
  return trimmed;
}

function parseMediaTokens(raw: string): string[] {
  return raw
    .split(/[,\n]+/)
    .map((t) => t.trim())
    .filter((t) => t.length > 0);
}

function resolvePreview(
  token: string,
  emoteMap: Record<string, string>,
): { url: string | null; isEmote: boolean } {
  const clean = normalizeTwitchUrl(token);
  if (!clean) return { url: null, isEmote: false };
  if (/^https?:\/\//i.test(clean) || clean.startsWith('/')) {
    return { url: clean, isEmote: false };
  }
  if (/\.(png|jpe?g|webp|gif|svg)$/i.test(clean)) {
    return { url: clean.startsWith('/') ? clean : `/${clean}`, isEmote: false };
  }
  const direct = emoteMap[clean];
  if (direct) return { url: direct, isEmote: true };
  const lower = clean.toLowerCase();
  for (const [k, v] of Object.entries(emoteMap)) {
    if (k.toLowerCase() === lower && v) {
      return { url: v, isEmote: true };
    }
  }
  return { url: null, isEmote: false };
}

export function MediaUrlPicker({
  label,
  value,
  onChange,
  helperText,
  placeholder,
  required = false,
  kind = 'image',
  allowBrowse = true,
  allowEmotes = false,
  allowMultiple = false,
  showPreview = true,
  entityKey,
  allowVariables = false,
}: MediaUrlPickerProps) {
  const queryClient = useQueryClient();
  const [browseOpen, setBrowseOpen] = useState(false);
  const [newItemInput, setNewItemInput] = useState('');
  const helperTextId = useId();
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

  const emotesQuery = useQuery({
    queryKey: ['media-emotes'],
    queryFn: ({ signal }) => fetchMediaEmotes(signal),
    enabled: allowEmotes,
    staleTime: 5 * 60_000,
  });

  const emoteMap = useMemo(() => emotesQuery.data ?? {}, [emotesQuery.data]);
  const emoteNames = useMemo(() => Object.keys(emoteMap), [emoteMap]);

  const items = useMemo(
    () => (allowMultiple ? parseMediaTokens(value) : []),
    [allowMultiple, value],
  );

  const addTokens = (raw: string) => {
    const tokens = parseMediaTokens(raw).map(normalizeTwitchUrl).filter(Boolean);
    if (tokens.length === 0) return;
    const next = [...items];
    for (const token of tokens) {
      if (!next.some((existing) => existing.toLowerCase() === token.toLowerCase())) {
        next.push(token);
      }
    }
    onChange(next.join(', '));
  };

  const removeToken = (token: string) => {
    onChange(items.filter((i) => i.toLowerCase() !== token.toLowerCase()).join(', '));
  };

  const uploadMutation = useMutation({
    mutationFn: (vars: { file: File; targetEntityKey?: string }) => uploadMediaFile(vars.file),
    onSuccess: (res, vars) => {
      resetFileRef.current?.();
      void queryClient.invalidateQueries({ queryKey: ['media-files'] });
      if (!mountedRef.current || vars.targetEntityKey !== entityKeyRef.current) {
        notifications.show({
          title: 'Uploaded',
          message: `Uploaded '${res.fileName}' to Media Library.`,
          color: 'ptbInfo',
        });
        return;
      }
      if (allowMultiple) {
        addTokens(res.relativeUrl);
        notifications.show({ title: 'Uploaded', message: `Uploaded and added '${res.fileName}' to list.`, color: 'ptbSuccess' });
      } else {
        onChange(res.relativeUrl);
        notifications.show({ title: 'Uploaded', message: `Uploaded '${res.fileName}'.`, color: 'ptbSuccess' });
      }
    },
    onError: (err) => {
      resetFileRef.current?.();
      notifications.show({
        title: 'Upload Failed',
        message: err instanceof Error ? err.message : 'Unable to upload file.',
        color: 'ptbError',
      });
    },
  });

  const accept =
    kind === 'image'
      ? MEDIA_ACCEPT_IMAGE
      : kind === 'video'
        ? MEDIA_ACCEPT_VIDEO
        : kind === 'audio'
          ? MEDIA_ACCEPT_AUDIO
          : kind === 'image-video'
            ? MEDIA_ACCEPT_IMAGE_VIDEO
            : MEDIA_ACCEPT_ALL;

  const copyText = async (text: string) => {
    if (!text.trim()) return;
    try {
      await navigator.clipboard.writeText(text);
      notifications.show({ message: `Copied '${text}' to clipboard.`, color: 'ptbInfo' });
    } catch {
      notifications.show({ message: text, color: 'ptbInfo' });
    }
  };

  const singleResolved = useMemo(
    () => (!allowMultiple && showPreview && kind !== 'audio' ? resolvePreview(value, emoteMap) : { url: null, isEmote: false }),
    [allowMultiple, showPreview, kind, value, emoteMap],
  );

  const renderEmoteOption = ({ option }: { option: { value: string } }) => {
    const url = emoteMap[option.value];
    return (
      <Group gap="xs" wrap="nowrap">
        {url && <Image src={url} h={22} w={22} fit="contain" alt="" />}
        <Text size="sm">{option.value}</Text>
      </Group>
    );
  };

  return (
    <Stack gap={6}>
      {allowMultiple ? (
        <>
          <Group align="flex-end" gap="xs" wrap="nowrap">
            <Autocomplete
              style={{ flex: 1 }}
              label={label}
              aria-describedby={helperText ? helperTextId : undefined}
              placeholder={placeholder ?? 'Enter emote name or image URL...'}
              data={allowEmotes ? emoteNames : []}
              limit={50}
              renderOption={allowEmotes ? renderEmoteOption : undefined}
              value={newItemInput}
              onChange={setNewItemInput}
              onKeyDown={(e) => {
                if (e.key === 'Enter' && newItemInput.trim()) {
                  e.preventDefault();
                  addTokens(newItemInput);
                  setNewItemInput('');
                }
              }}
            />
            <Tooltip label="Add to list (or press Enter)">
              <ActionIcon
                variant="filled"
                color="ptbPrimary"
                size="lg"
                disabled={!newItemInput.trim()}
                onClick={() => {
                  addTokens(newItemInput);
                  setNewItemInput('');
                }}
                aria-label="Add media item"
              >
                <Plus size={16} />
              </ActionIcon>
            </Tooltip>
            {allowBrowse && (
              <Tooltip label="Browse Media Library">
                <ActionIcon variant="outline" size="lg" onClick={() => setBrowseOpen(true)} aria-label="Browse media library">
                  <FolderOpen size={16} />
                </ActionIcon>
              </Tooltip>
            )}
            <FileButton
              resetRef={resetFileRef}
              accept={accept}
              onChange={(file) => {
                if (file) uploadMutation.mutate({ file, targetEntityKey: entityKey });
              }}
            >
              {(props) => (
                <Tooltip label="Upload File">
                  <ActionIcon
                    {...props}
                    variant="outline"
                    color="ptbPrimary"
                    size="lg"
                    loading={uploadMutation.isPending}
                    aria-label="Upload media file"
                  >
                    <Upload size={16} />
                  </ActionIcon>
                </Tooltip>
              )}
            </FileButton>
          </Group>
          {helperText && (
            <Text id={helperTextId} size="xs" c="dimmed">
              {helperText}
            </Text>
          )}

          {items.length > 0 ? (
            <Stack gap="xs">
              {items.map((token) => {
                const resolved = resolvePreview(token, emoteMap);
                return (
                  <Paper key={token} withBorder p="xs" radius="sm">
                    <Group gap="sm" wrap="nowrap">
                      {resolved.url ? (
                        <Image src={resolved.url} alt={token} h={44} w={64} fit="contain" radius="xs" />
                      ) : (
                        <ImageOff size={20} style={{ opacity: 0.5 }} />
                      )}
                      <div style={{ flex: 1, minWidth: 0 }}>
                        <Text size="xs" fw={600} truncate>
                          {token}
                        </Text>
                        <Text size="xs" c="dimmed">
                          {resolved.isEmote
                            ? 'Twitch / Channel Emote'
                            : resolved.url
                              ? 'Image preview'
                              : allowVariables && token.includes('%')
                                ? 'Variable, filled in when the action runs'
                                : 'Could not resolve emote or image URL'}
                        </Text>
                      </div>
                      <Tooltip label="Copy Emote or URL">
                        <ActionIcon size="sm" variant="subtle" onClick={() => void copyText(token)} aria-label={`Copy ${token}`}>
                          <Copy size={14} />
                        </ActionIcon>
                      </Tooltip>
                      <Tooltip label="Remove from list">
                        <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => removeToken(token)} aria-label={`Remove ${token}`}>
                          <X size={14} />
                        </ActionIcon>
                      </Tooltip>
                    </Group>
                  </Paper>
                );
              })}
            </Stack>
          ) : (
            <Text size="xs" c="dimmed" fs="italic">
              No custom images or emotes added.
            </Text>
          )}
        </>
      ) : (
        <>
          <Group align="flex-end" gap="xs" wrap="nowrap">
            <Autocomplete
              style={{ flex: 1 }}
              label={label}
              aria-describedby={helperText ? helperTextId : undefined}
              required={required}
              placeholder={placeholder ?? 'https://... or /media/...'}
              data={allowEmotes ? emoteNames : []}
              limit={50}
              renderOption={allowEmotes ? renderEmoteOption : undefined}
              value={value}
              onChange={onChange}
            />
            {allowBrowse && (
              <Tooltip label="Browse Media Library">
                <ActionIcon variant="outline" size="lg" onClick={() => setBrowseOpen(true)} aria-label="Browse media">
                  <FolderOpen size={16} />
                </ActionIcon>
              </Tooltip>
            )}
            <FileButton
              resetRef={resetFileRef}
              accept={accept}
              onChange={(file) => {
                if (file) uploadMutation.mutate({ file, targetEntityKey: entityKey });
              }}
            >
              {(props) => (
                <Tooltip label="Upload file">
                  <ActionIcon
                    {...props}
                    variant="outline"
                    color="ptbPrimary"
                    size="lg"
                    loading={uploadMutation.isPending}
                    aria-label={`Upload ${kind}`}
                  >
                    <Upload size={16} />
                  </ActionIcon>
                </Tooltip>
              )}
            </FileButton>
          </Group>
          {helperText && (
            <Text id={helperTextId} size="xs" c="dimmed">
              {helperText}
            </Text>
          )}

          {showPreview && value.trim() && kind !== 'audio' && (
            <Paper withBorder p="xs" radius="sm">
              <Group gap="sm" wrap="nowrap">
                {singleResolved.url ? (
                  <Image src={singleResolved.url} alt={value} h={48} w={80} fit="contain" radius="xs" />
                ) : (
                  <ImageOff size={20} style={{ opacity: 0.5 }} />
                )}
                <div style={{ flex: 1, minWidth: 0 }}>
                  <Text size="xs" fw={600} truncate>
                    {value}
                  </Text>
                  <Text size="xs" c="dimmed">
                    {singleResolved.isEmote
                      ? 'Twitch / Channel Emote'
                      : singleResolved.url
                        ? 'Image preview'
                        : 'Could not resolve emote or image URL'}
                  </Text>
                </div>
                <Tooltip label="Copy URL to Clipboard">
                  <ActionIcon size="sm" variant="subtle" onClick={() => void copyText(value)} aria-label="Copy URL">
                    <Copy size={14} />
                  </ActionIcon>
                </Tooltip>
                <Tooltip label="Clear Image">
                  <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => onChange('')} aria-label="Clear URL">
                    <X size={14} />
                  </ActionIcon>
                </Tooltip>
              </Group>
            </Paper>
          )}
        </>
      )}

      <MediaBrowserModal
        opened={browseOpen}
        title="Select Media"
        selectionMode
        scope={kind}
        onSelect={(file) => {
          if (allowMultiple) {
            addTokens(file.relativeUrl);
          } else {
            onChange(file.relativeUrl);
          }
        }}
        onClose={() => setBrowseOpen(false)}
      />
    </Stack>
  );
}
