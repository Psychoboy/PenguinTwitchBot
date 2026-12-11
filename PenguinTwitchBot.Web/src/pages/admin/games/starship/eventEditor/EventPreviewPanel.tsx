import {
  Alert,
  Button,
  Group,
  NumberInput,
  Paper,
  Stack,
  Table,
  Text,
} from '@mantine/core';
import {
  Check,
  Eye,
} from 'lucide-react';
import { type StarshipEventEditor } from './useStarshipEventEditor';

export function EventPreviewPanel({ editor }: { editor: StarshipEventEditor }) {
  const {
    sampleSeed,
    setSampleSeed,
    previewResult,
    setPreviewResult,
    previewSeqRef,
    previewMutation,
    triggerPreview,
  } = editor;

  return (
    <Stack gap="sm">
      <Group align="flex-end" gap="sm">
        <NumberInput
          size="xs"
          label="Sample Seed"
          min={-2147483648}
          max={2147483647}
          allowDecimal={false}
          value={sampleSeed}
          onChange={(v) => {
            if (typeof v === 'number') {
              previewSeqRef.current += 1;
              setSampleSeed(v);
              setPreviewResult(null);
            }
          }}
          w={140}
        />
        <Button
          size="xs"
          leftSection={<Eye size={14} />}
          loading={previewMutation.isPending}
          disabled={previewMutation.isPending}
          onClick={triggerPreview}
        >
          Validate & Preview Event
        </Button>
      </Group>

      {previewResult && previewResult.valid && (
        <Stack gap="sm">
          <Alert color="ptbSuccess" icon={<Check size={15} />} py="xs">
            Event configuration is valid!
            {previewResult.shipSummary ? ` (${previewResult.shipSummary})` : ''}
          </Alert>
          <Paper withBorder p="sm" radius="sm">
            <Text fw={700} size="sm">{previewResult.renderedTitle}</Text>
            <Text size="xs" mt={4}>{previewResult.renderedDescription}</Text>
            {previewResult.sampleSuccessStory && (
              <Text size="xs" c="ptbSuccess" mt={6}>
                <b>On Success:</b> {previewResult.sampleSuccessStory}
              </Text>
            )}
            {previewResult.sampleFailureStory && (
              <Text size="xs" c="ptbWarning" mt={2}>
                <b>On Failure:</b> {previewResult.sampleFailureStory}
              </Text>
            )}
          </Paper>

          {previewResult.reachablePaths.length > 0 && (
            <Paper withBorder p="sm" radius="sm">
              <Text fw={600} size="xs" mb={6}>
                Reachable Paths ({previewResult.reachablePaths.length})
              </Text>
              <Stack gap={4}>
                {previewResult.reachablePaths.map((p, i) => (
                  <Text key={`rp-${i}`} size="xs" ff="monospace">
                    {p}
                  </Text>
                ))}
              </Stack>
            </Paper>
          )}

          {previewResult.choices.length > 0 && (
            <Table striped verticalSpacing={4} className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Step</Table.Th>
                  <Table.Th>Option</Table.Th>
                  <Table.Th>Effect</Table.Th>
                  <Table.Th>Story</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {previewResult.choices.map((c, idx) => (
                  <Table.Tr key={`pc-${idx}`}>
                    <Table.Td><Text size="xs">{c.stepId}</Text></Table.Td>
                    <Table.Td>
                      <Text size="xs" fw={c.isDefault ? 700 : 400}>
                        {c.label}{c.isDefault ? ' (default)' : ''}
                      </Text>
                    </Table.Td>
                    <Table.Td>
                      <Text size="xs" c="dimmed">
                        {c.effect}{c.nextStepId ? ` -> ${c.nextStepId}` : ''}
                      </Text>
                    </Table.Td>
                    <Table.Td><Text size="xs">{c.story}</Text></Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          )}
        </Stack>
      )}
    </Stack>
  );
}
