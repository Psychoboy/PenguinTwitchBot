import { Box, Loader, Paper, Stack, Tabs, Text, Textarea } from '@mantine/core';
import { useMutation } from '@tanstack/react-query';
import { Eye, PenLine } from 'lucide-react';
import { useEffect, useState } from 'react';
import { previewMarkdown } from '../api/liveToolsApi';
import { MarkdownContent } from './MarkdownContent';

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
  const [tab, setTab] = useState<string | null>('write');
  const [previewHtml, setPreviewHtml] = useState<string>('');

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

  const { mutate: runPreview } = previewMutation;

  useEffect(() => {
    if (tab !== 'preview') return;
    runPreview({ markdown: value, safe, pointTypeId, pointsPerEntry });
  }, [tab, value, safe, pointTypeId, pointsPerEntry, runPreview]);

  const handleTabChange = (next: string | null) => {
    setTab(next);
  };

  return (
    <Stack gap={6}>
      <Text size="sm" fw={500}>
        {label}
      </Text>
      <Tabs value={tab} onChange={handleTabChange} variant="outline">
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
            onChange={(e) => onChange(e.currentTarget.value)}
            minRows={minRows}
            autosize
            maxRows={16}
            description={helperText}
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
    </Stack>
  );
}
