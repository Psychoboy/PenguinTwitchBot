import { Alert, Card, Container, Group, Skeleton, Stack, Tabs, Text, Title } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { Bot, Cloud, Info, MessagesSquare, Puzzle, SquarePlay } from 'lucide-react';
import { useSearchParams } from 'react-router-dom';
import { fetchIntegrationSettings } from '../../../api/accountsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { HelpButton } from '../../../components/help/HelpButton';
import { DiscordTab } from './integrations/DiscordTab';
import { SETTINGS_KEY } from './integrations/integrationShared';
import { OpenAiTab, WeatherTab, YoutubeTab } from './integrations/KeyIntegrationTabs';

const TABS = ['youtube', 'discord', 'weather', 'openai'] as const;
type TabId = (typeof TABS)[number];

function isTab(value: string | null): value is TabId {
  return value !== null && (TABS as readonly string[]).includes(value);
}

export function IntegrationSettingsPage() {
  return (
    <AdminAccessGuard role="streamer">
      <IntegrationSettingsContent />
    </AdminAccessGuard>
  );
}

function IntegrationSettingsContent() {
  const [searchParams, setSearchParams] = useSearchParams();
  const requested = searchParams.get('tab');
  const tab: TabId = isTab(requested) ? requested : 'youtube';
  const query = useQuery({ queryKey: SETTINGS_KEY, queryFn: ({ signal }) => fetchIntegrationSettings(signal) });
  const settings = query.data;

  const selectTab = (value: string | null) => {
    if (!isTab(value)) return;
    setSearchParams(value === 'youtube' ? {} : { tab: value }, { replace: true });
  };

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <Stack gap={2}>
            <Group gap="xs">
              <Puzzle size={26} color="var(--ptb-primary)" />
              <Title order={2}>Integration Settings</Title>
            </Group>
            <Text size="xs" c="dimmed">
              Configure external APIs and third-party services, and run live diagnostic test probes.
            </Text>
          </Stack>
          <HelpButton topic="integrations" label="Integrations Guide" />
        </Group>

        <Alert color="ptbInfo" variant="light" icon={<Info size={16} />}>
          Changes are applied when you save. Saved keys and tokens are never shown again; leave a key blank to keep it. Discord restarts
          automatically when the token changes.
        </Alert>

        {query.isLoading ? (
          <Skeleton height={360} />
        ) : query.isError || !settings ? (
          <QueryErrorAlert title="Could not load integration settings" error={query.error} onRetry={() => void query.refetch()} />
        ) : (
          <Card withBorder className="ptb-surface" padding="md">
            <Tabs value={tab} onChange={selectTab}>
              <Tabs.List mb="md">
                <Tabs.Tab value="youtube" leftSection={<SquarePlay size={14} />}>
                  YouTube
                </Tabs.Tab>
                <Tabs.Tab value="discord" leftSection={<MessagesSquare size={14} />}>
                  Discord
                </Tabs.Tab>
                <Tabs.Tab value="weather" leftSection={<Cloud size={14} />}>
                  Weather
                </Tabs.Tab>
                <Tabs.Tab value="openai" leftSection={<Bot size={14} />}>
                  OpenAI
                </Tabs.Tab>
              </Tabs.List>
              <Tabs.Panel value="youtube">
                <YoutubeTab settings={settings} />
              </Tabs.Panel>
              <Tabs.Panel value="discord">
                <DiscordTab settings={settings} />
              </Tabs.Panel>
              <Tabs.Panel value="weather">
                <WeatherTab settings={settings} />
              </Tabs.Panel>
              <Tabs.Panel value="openai">
                <OpenAiTab settings={settings} />
              </Tabs.Panel>
            </Tabs>
          </Card>
        )}
      </Stack>
    </Container>
  );
}
