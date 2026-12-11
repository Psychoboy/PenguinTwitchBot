import { Box, Button, Group, Loader, Paper, Stack, Tabs, Text, Textarea } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Eye, Images, PenLine } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { previewMarkdown, uploadMediaFile } from '../api/liveToolsApi';
import { MarkdownContent } from './MarkdownContent';
import { MarkdownHelpLink } from './help/MarkdownGuideDialog';
import { MediaBrowserModal } from './MediaBrowserModal';

function escapeMarkdownLabel(label: string): string {
  return label.replace(/([\\[\]])/g, '\\$1');
}

interface MarkdownEditorProps {
  label: string;
  value: string;
  onChange: (next: string) => void;
  minRows?: number;
  helperText?: string;
  safe?: boolean;
  pointTypeId?: string | null;
  pointsPerEntry?: number;
}

export function MarkdownEditor({
  label,
  value,
  onChange,
  minRows = 5,
  helperText,
  safe = false,
  pointTypeId,
  pointsPerEntry,
}: MarkdownEditorProps) {
  const queryClient = useQueryClient();
  const [tab, setTab] = useState<string | null>('write');
  const [previewHtml, setPreviewHtml] = useState<string>('');
  const [mediaOpen, setMediaOpen] = useState(false);
  const latestValueRef = useRef(value);
  const onChangeRef = useRef(onChange);

  useEffect(() => {
    latestValueRef.current = value;
  }, [value]);

  useEffect(() => {
    onChangeRef.current = onChange;
  }, [onChange]);

  const appendSnippet = (snippet: string) => {
    const current = latestValueRef.current;
    const next = current ? `${current}\n${snippet}` : snippet;
    latestValueRef.current = next;
    onChangeRef.current(next);
  };

  const previewMutation = useMutation({
    mutationFn: (vars: {
      markdown: string;
      safe: boolean;
      pointTypeId?: string | null;
      pointsPerEntry?: number;
    }) =>
      previewMarkdown(vars.markdown, {
        safe: vars.safe,
        pointTypeId: vars.pointTypeId,
        pointsPerEntry: vars.pointsPerEntry,
      }),
    onSuccess: (res) => setPreviewHtml(res.html),
  });

  const uploadMutation = useMutation({
    mutationFn: (file: File) => uploadMediaFile(file),
    onSuccess: (res) => {
      const snippet = `![${escapeMarkdownLabel(res.baseName)}](${res.relativeUrl})`;
      appendSnippet(snippet);
      notifications.show({ message: `Uploaded and inserted '${res.fileName}'.`, color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['media-files'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Upload Failed',
        message: err instanceof Error ? err.message : 'Unable to upload dropped image.',
        color: 'ptbError',
      });
    },
  });

  const { mutate: runPreview } = previewMutation;

  useEffect(() => {
    if (tab !== 'preview') return;
    runPreview({ markdown: value, safe, pointTypeId, pointsPerEntry });
  }, [tab, value, safe, pointTypeId, pointsPerEntry, runPreview]);

  const handleDrop = (e: React.DragEvent<HTMLTextAreaElement>) => {
    const file = e.dataTransfer?.files?.[0];
    if (!file || !file.type.startsWith('image/')) return;
    e.preventDefault();
    uploadMutation.mutate(file);
  };

  return (
    <Stack gap={6}>
      <Group justify="space-between" align="center" wrap="wrap" gap="xs">
        <Text size="sm" fw={500}>
          {label}
        </Text>
        <Group gap="xs">
          <MarkdownHelpLink />
          <Button
            size="xs"
            variant="subtle"
            leftSection={<Images size={13} />}
            loading={uploadMutation.isPending}
            onClick={() => setMediaOpen(true)}
          >
            Insert Media
          </Button>
        </Group>
      </Group>

      <Tabs value={tab} onChange={setTab} variant="outline">
        <Tabs.List>
          <Tabs.Tab value="write" leftSection={<PenLine size={13} />}>
            Write
          </Tabs.Tab>
          <Tabs.Tab value="preview" leftSection={<Eye size={13} />}>
            Preview
          </Tabs.Tab>
        </Tabs.List>

        <Tabs.Panel value="write" pt="xs">
          <Textarea
            value={value}
            onChange={(e) => {
              const next = e.currentTarget.value;
              latestValueRef.current = next;
              onChange(next);
            }}
            onDrop={handleDrop}
            onDragOver={(e) => {
              if (e.dataTransfer?.types?.includes('Files')) {
                e.preventDefault();
              }
            }}
            minRows={minRows}
            autosize
            maxRows={16}
            description={helperText ?? 'Supports Markdown. Drop an image here or click Insert Media.'}
            aria-label={label}
          />
        </Tabs.Panel>

        <Tabs.Panel value="preview" pt="xs">
          <Paper withBorder p="md" className="ptb-surface" mih={120}>
            {previewMutation.isPending ? (
              <Box py="md" ta="center">
                <Loader size="sm" />
              </Box>
            ) : previewMutation.isError ? (
              <Text size="sm" c="ptbError">
                Unable to render Markdown preview.
              </Text>
            ) : !value.trim() ? (
              <Text size="sm" c="dimmed">
                Nothing to preview.
              </Text>
            ) : (
              <MarkdownContent html={previewHtml} />
            )}
          </Paper>
        </Tabs.Panel>
      </Tabs>

      <MediaBrowserModal
        opened={mediaOpen}
        title="Insert Media"
        selectionMode
        imageVideoOnly
        onSelect={(file) => {
          const snippet = file.isImage
            ? `![${escapeMarkdownLabel(file.baseName)}](${file.relativeUrl})`
            : `[${escapeMarkdownLabel(file.fileName)}](${file.relativeUrl})`;
          appendSnippet(snippet);
        }}
        onClose={() => setMediaOpen(false)}
      />
    </Stack>
  );
}
