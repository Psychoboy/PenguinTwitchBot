import { Button, Code, Group, Modal, Paper, SimpleGrid, Skeleton, Stack, Tabs, Text } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { CircleHelp } from 'lucide-react';
import { useState } from 'react';
import { fetchMarkdownGuide, MARKDOWN_GUIDE_KEY, type MarkdownGuideExampleDto } from '../../api/helpApi';
import { MarkdownContent } from '../MarkdownContent';
import { QueryErrorAlert } from '../QueryErrorAlert';
import { HelpIcon } from './helpIcons';

interface MarkdownGuideDialogProps {
  opened: boolean;
  onClose: () => void;
}

export function MarkdownGuideDialog({ opened, onClose }: MarkdownGuideDialogProps) {
  const query = useQuery({
    queryKey: MARKDOWN_GUIDE_KEY,
    queryFn: ({ signal }) => fetchMarkdownGuide(signal),
    enabled: opened,
    staleTime: Infinity,
  });
  const guide = query.data;

  return (
    <Modal
      opened={opened}
      onClose={onClose}
      size="xl"
      centered
      title={
        <Group gap="xs" wrap="nowrap">
          <HelpIcon name={guide?.icon ?? 'MenuBook'} size={20} color="var(--ptb-primary)" />
          <Text fw={700}>{guide?.title ?? 'Markdown Guide'}</Text>
        </Group>
      }
    >
      <Stack gap="md">
        {query.isLoading ? (
          <Skeleton height={260} />
        ) : query.isError || !guide ? (
          <QueryErrorAlert title="Could not load the Markdown guide" error={query.error} onRetry={() => void query.refetch()} />
        ) : (
          <Tabs defaultValue="0" keepMounted={false}>
            <Tabs.List>
              {guide.sections.map((section, index) => (
                <Tabs.Tab key={section.title} value={String(index)} leftSection={<HelpIcon name={section.icon} size={14} />}>
                  {section.title}
                </Tabs.Tab>
              ))}
            </Tabs.List>
            {guide.sections.map((section, index) => (
              <Tabs.Panel key={section.title} value={String(index)} pt="md">
                <Stack gap="sm">
                  <Text size="sm" c="dimmed">
                    {section.intro}
                  </Text>
                  {section.examples.map((example) => (
                    <ExampleCard key={example.title} example={example} />
                  ))}
                </Stack>
              </Tabs.Panel>
            ))}
          </Tabs>
        )}
        <Group justify="flex-end">
          <Button onClick={onClose}>Close</Button>
        </Group>
      </Stack>
    </Modal>
  );
}

function ExampleCard({ example }: { example: MarkdownGuideExampleDto }) {
  return (
    <Paper withBorder p="sm" className="ptb-surface">
      <Text size="sm" fw={600} c="ptbPrimary">
        {example.title}
      </Text>
      {example.description && (
        <Text size="xs" c="dimmed" mb="xs">
          {example.description}
        </Text>
      )}
      <SimpleGrid cols={{ base: 1, md: 2 }} spacing="sm">
        <Stack gap={4}>
          <Text size="xs" tt="uppercase" c="dimmed">
            Markdown Syntax
          </Text>
          <Code block style={{ whiteSpace: 'pre-wrap', wordBreak: 'break-word' }}>
            {example.markdown}
          </Code>
        </Stack>
        <Stack gap={4}>
          <Text size="xs" tt="uppercase" c="dimmed">
            Rendered Preview
          </Text>
          <Paper withBorder p="xs" mih={48}>
            <MarkdownContent html={example.html} />
          </Paper>
        </Stack>
      </SimpleGrid>
    </Paper>
  );
}

export function MarkdownHelpLink({ label = 'Markdown formatting guide' }: { label?: string }) {
  const [opened, setOpened] = useState(false);
  return (
    <>
      <Button variant="subtle" size="compact-xs" leftSection={<CircleHelp size={13} />} onClick={() => setOpened(true)} td="underline">
        {label}
      </Button>
      <MarkdownGuideDialog opened={opened} onClose={() => setOpened(false)} />
    </>
  );
}
