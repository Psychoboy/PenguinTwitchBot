import { Anchor, Button, Group, Modal, Skeleton, Stack, Tabs, Text } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { DOCS_URL } from '../../api/docs';
import { fetchHelpTopic, helpTopicKey } from '../../api/helpApi';
import { MarkdownContent } from '../MarkdownContent';
import { QueryErrorAlert } from '../QueryErrorAlert';
import { HelpIcon } from './helpIcons';

interface HelpDialogProps {
  topic: string;
  opened: boolean;
  onClose: () => void;
}

export function HelpDialog({ topic, opened, onClose }: HelpDialogProps) {
  const query = useQuery({
    queryKey: helpTopicKey(topic),
    queryFn: ({ signal }) => fetchHelpTopic(topic, signal),
    enabled: opened,
    staleTime: Infinity,
  });
  const data = query.data;
  const [tab, setTab] = useState<string | null>('0');
  const docsPath = data?.tabs[data.tabs.length === 1 ? 0 : Number(tab)]?.docsPath;

  return (
    <Modal
      opened={opened}
      onClose={onClose}
      size="xl"
      centered
      title={
        <Group gap="xs" wrap="nowrap">
          <HelpIcon name={data?.icon} size={20} color="var(--ptb-primary)" />
          <Text fw={700}>{data?.title ?? 'Help Guide'}</Text>
        </Group>
      }
    >
      <Stack gap="md">
        {query.isLoading ? (
          <Stack gap="sm">
            <Skeleton height={24} width="60%" />
            <Skeleton height={220} />
          </Stack>
        ) : !data ? (
          <QueryErrorAlert title="Could not load this help guide" error={query.error} onRetry={() => void query.refetch()} />
        ) : data.tabs.length === 0 ? (
          <Text size="sm" c="dimmed">
            No documentation available for this topic.
          </Text>
        ) : data.tabs.length === 1 ? (
          <MarkdownContent html={data.tabs[0].html} />
        ) : (
          <Tabs value={tab} onChange={setTab} keepMounted={false}>
            <Tabs.List>
              {data.tabs.map((tab, index) => (
                <Tabs.Tab key={tab.title} value={String(index)} leftSection={<HelpIcon name={tab.icon} size={14} />}>
                  {tab.title}
                </Tabs.Tab>
              ))}
            </Tabs.List>
            {data.tabs.map((tab, index) => (
              <Tabs.Panel key={tab.title} value={String(index)} pt="md">
                <MarkdownContent html={tab.html} />
              </Tabs.Panel>
            ))}
          </Tabs>
        )}
        <Group justify="space-between">
          <Anchor size="sm" href={`${DOCS_URL}${docsPath ?? ''}`} target="_blank" rel="noreferrer">
            Open in the documentation
          </Anchor>
          <Button onClick={onClose}>Close</Button>
        </Group>
      </Stack>
    </Modal>
  );
}
