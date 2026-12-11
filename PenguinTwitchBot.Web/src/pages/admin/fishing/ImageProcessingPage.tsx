import {
  Alert,
  Badge,
  Button,
  Code,
  Group,
  List,
  Paper,
  Skeleton,
  Stack,
  Table,
  Text,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, Check, Image as ImageIcon, Play, RefreshCw } from 'lucide-react';
import { useState } from 'react';
import {
  fetchFishingImageStats,
  processAllFishingImages,
  type BatchImageProcessResponseDto,
} from '../../../api/fishingToolsApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { HelpButton } from '../../../components/help/HelpButton';

export function ImageProcessingPage() {
  return (
    <AdminAccessGuard>
      <ImageProcessingContent />
    </AdminAccessGuard>
  );
}

function ImageProcessingContent() {
  const queryClient = useQueryClient();
  const [result, setResult] = useState<BatchImageProcessResponseDto | null>(null);

  const statsQuery = useQuery({
    queryKey: ['admin-fishing-image-stats'],
    queryFn: ({ signal }) => fetchFishingImageStats(signal),
  });

  const processMutation = useMutation({
    mutationFn: processAllFishingImages,
    onMutate: () => setResult(null),
    onSuccess: async (res) => {
      setResult(res);
      // An in-flight stats GET could otherwise land after this and overwrite it with older counts.
      await queryClient.cancelQueries({ queryKey: ['admin-fishing-image-stats'] });
      queryClient.setQueryData(['admin-fishing-image-stats'], res.stats);
      notifications.show({
        color: res.failedCount === 0 ? 'ptbSuccess' : 'ptbWarning',
        message: `Processed ${res.processedCount} image(s)${res.failedCount > 0 ? ` (${res.failedCount} failed)` : ''}.`,
      });
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Batch image processing failed.',
      }),
  });

  return (
    <Stack gap="md">
      <Group gap="sm">
        <ImageIcon size={26} color="var(--ptb-primary)" />
        <div>
          <Title order={3}>Manage Images</Title>
          <Text size="xs" c="dimmed">
            Batch-generate optimized WebP fish image variants for overlays, leaderboards, and the Fish Dex.
          </Text>
        </div>
        <HelpButton topic="image-processing" />
      </Group>

      {/* Card 1: Batch Process Existing Images */}
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Text fw={700} size="sm">Batch Process Existing Images</Text>
          <Text size="xs" c="dimmed">
            Scans original fish images and generates four WebP variants for fast loading across overlays and pages:
          </Text>
          <List size="xs" spacing={4}>
            <List.Item><b>Thumbnail</b>: 100x100 (80% quality)</List.Item>
            <List.Item><b>Small</b>: 200x200 (85% quality)</List.Item>
            <List.Item><b>Medium</b>: 400x400 (90% quality)</List.Item>
            <List.Item><b>Large</b>: 800x800 (95% quality)</List.Item>
          </List>

          <Group>
            <Button
              size="xs"
              leftSection={<Play size={13} />}
              loading={processMutation.isPending}
              disabled={processMutation.isPending}
              onClick={() => processMutation.mutate()}
            >
              Process All Images
            </Button>
          </Group>

          {result && (
            <Stack gap="sm" mt="xs">
              <Alert
                color={result.failedCount === 0 ? 'ptbSuccess' : 'ptbWarning'}
                icon={result.failedCount === 0 ? <Check size={15} /> : <AlertCircle size={15} />}
              >
                Processed <b>{result.processedCount}</b> image(s)
                {result.failedCount > 0 ? `, with ${result.failedCount} failure(s).` : ' with no errors.'}
              </Alert>

              {result.processedImages.length > 0 && (
                <Table.ScrollContainer minWidth={540}>
                  <Table striped verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <Table.Th>Source File</Table.Th>
                        <Table.Th>Original Size</Table.Th>
                        <Table.Th>Created Variants</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {result.processedImages.map((img) => (
                        <Table.Tr key={img.fileName}>
                          <Table.Td><Text size="xs" ff="monospace">{img.fileName}</Text></Table.Td>
                          <Table.Td><Text size="xs">{img.originalWidth} x {img.originalHeight}</Text></Table.Td>
                          <Table.Td>
                            <Group gap={4} wrap="wrap">
                              {img.createdVariants.map((v) => (
                                <Badge key={v} size="xs" variant="light">{v}</Badge>
                              ))}
                            </Group>
                          </Table.Td>
                        </Table.Tr>
                      ))}
                    </Table.Tbody>
                  </Table>
                </Table.ScrollContainer>
              )}

              {result.failedImages.length > 0 && (
                <Stack gap="xs">
                  {result.failedImages.map((f) => (
                    <Alert key={f.fileName} color="ptbError" py="xs" title={f.fileName}>
                      <Text size="xs">{f.error}</Text>
                    </Alert>
                  ))}
                </Stack>
              )}
            </Stack>
          )}
        </Stack>
      </Paper>

      {/* Card 2: Image Size Reference */}
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="xs">
          <Text fw={700} size="sm">Image Size Reference</Text>
          <Text size="xs" c="dimmed">Generated WebP variants follow these URL conventions:</Text>
          <Group gap="xs" wrap="wrap">
            <Code>/fishes/salmon_thumbnail.webp</Code>
            <Code>/fishes/salmon_small.webp</Code>
            <Code>/fishes/salmon_medium.webp</Code>
            <Code>/fishes/salmon_large.webp</Code>
          </Group>
        </Stack>
      </Paper>

      {/* Card 3: Directory Information */}
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Group justify="space-between" align="center">
            <Text fw={700} size="sm">Directory Information</Text>
            <Button
              size="xs"
              variant="outline"
              leftSection={<RefreshCw size={13} />}
              loading={statsQuery.isFetching}
              onClick={() => void statsQuery.refetch()}
            >
              Refresh Stats
            </Button>
          </Group>

          {statsQuery.isLoading ? (
            <Skeleton height={90} />
          ) : statsQuery.isError && !statsQuery.data ? (
            <Alert color="ptbError" icon={<AlertCircle size={15} />}>
              <Group justify="space-between">
                <Text size="xs">
                  {statsQuery.error instanceof Error
                    ? statsQuery.error.message
                    : 'Failed to load image stats.'}
                </Text>
                <Button size="compact-xs" variant="light" onClick={() => void statsQuery.refetch()}>
                  Retry
                </Button>
              </Group>
            </Alert>
          ) : statsQuery.data ? (
            <Table verticalSpacing="xs" className="ptb-table">
              <Table.Tbody>
                <Table.Tr>
                  <Table.Td><Text size="xs" fw={600}>Images Directory</Text></Table.Td>
                  <Table.Td><Code>{statsQuery.data.directoryPath}</Code></Table.Td>
                </Table.Tr>
                <Table.Tr>
                  <Table.Td><Text size="xs" fw={600}>Total Files</Text></Table.Td>
                  <Table.Td><Text size="xs">{statsQuery.data.totalFiles.toLocaleString()}</Text></Table.Td>
                </Table.Tr>
                <Table.Tr>
                  <Table.Td><Text size="xs" fw={600}>Original Images</Text></Table.Td>
                  <Table.Td><Text size="xs">{statsQuery.data.originalImageCount.toLocaleString()}</Text></Table.Td>
                </Table.Tr>
              </Table.Tbody>
            </Table>
          ) : null}
        </Stack>
      </Paper>
    </Stack>
  );
}
