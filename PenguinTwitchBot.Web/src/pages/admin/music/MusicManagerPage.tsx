import { Alert, Card, Container, Group, Skeleton, Stack, Tabs, Title } from '@mantine/core';
import { Ban, Clock, ListMusic, Lock, Music } from 'lucide-react';
import { useLocation, useNavigate } from 'react-router-dom';
import { HelpButton } from '../../../components/help/HelpButton';
import { useAppBootstrap } from '../../../hooks/useAppBootstrap';
import { BannedSongsPanel } from './BannedSongsPanel';
import { MusicQueueWorkspace } from './MusicQueueWorkspace';
import { SongCooldownsPanel } from './SongCooldownsPanel';

function resolveTabFromPath(pathname: string): string {
  const clean = pathname.toLowerCase();
  if (clean.startsWith('/bannedsongs')) return 'banned';
  if (clean.startsWith('/songcooldowns')) return 'cooldowns';
  return 'queue';
}

const HELP_TOPICS: Record<string, string> = { queue: 'playlists', banned: 'banned-songs', cooldowns: 'song-cooldowns' };

export function MusicManagerPage() {
  const location = useLocation();
  const navigate = useNavigate();
  const { isEditorOrStreamer, isLoading } = useAppBootstrap();
  const activeTab = resolveTabFromPath(location.pathname);
  const helpTopic = HELP_TOPICS[activeTab];

  if (isLoading) {
    return (
      <Container fluid py="sm">
        <Skeleton height={320} />
      </Container>
    );
  }

  if (!isEditorOrStreamer) {
    return (
      <Container size="sm" py="xl">
        <Alert color="ptbWarning" icon={<Lock size={16} />} title="Access Restricted">
          Only Streamers and Editors can access the Music Manager.
        </Alert>
      </Container>
    );
  }

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group gap="xs">
          <Music size={26} color="var(--ptb-primary)" />
          <Title order={2}>Music Manager</Title>
          <HelpButton topic={helpTopic} />
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          <Tabs
            value={activeTab}
            onChange={(val) => {
              if (val === 'banned') navigate('/bannedsongs', { replace: true });
              else if (val === 'cooldowns') navigate('/songcooldowns', { replace: true });
              else navigate('/music', { replace: true });
            }}
          >
            <Tabs.List mb="md">
              <Tabs.Tab value="queue" leftSection={<ListMusic size={14} />}>
                Queue &amp; Playlists
              </Tabs.Tab>
              <Tabs.Tab value="banned" leftSection={<Ban size={14} />}>
                Banned Songs
              </Tabs.Tab>
              <Tabs.Tab value="cooldowns" leftSection={<Clock size={14} />}>
                Song Cooldowns
              </Tabs.Tab>
            </Tabs.List>

            <Tabs.Panel value="queue">
              <MusicQueueWorkspace allowPlaylistManagement />
            </Tabs.Panel>
            <Tabs.Panel value="banned">
              <BannedSongsPanel />
            </Tabs.Panel>
            <Tabs.Panel value="cooldowns">
              <SongCooldownsPanel />
            </Tabs.Panel>
          </Tabs>
        </Card>
      </Stack>
    </Container>
  );
}
