import { Container, Group, Stack, Tabs, Text, Title } from '@mantine/core';
import { CalendarClock, Database, Palette, Server, SlidersHorizontal } from 'lucide-react';
import { useSearchParams } from 'react-router-dom';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { FeatureServicesTab } from './FeatureServicesTab';
import { GeneralSettingsTab } from './GeneralSettingsTab';
import { RetentionTab } from './RetentionTab';
import { ScheduledJobsTab } from './ScheduledJobsTab';
import { HelpButton } from '../../../components/help/HelpButton';

const TABS = ['general', 'retention', 'features', 'jobs'] as const;
type TabId = (typeof TABS)[number];

function isTab(value: string | null): value is TabId {
  return value !== null && (TABS as readonly string[]).includes(value);
}

export function AppSettingsPage() {
  return (
    <AdminAccessGuard role="streamer">
      <AppSettingsContent />
    </AdminAccessGuard>
  );
}

function AppSettingsContent() {
  const [searchParams, setSearchParams] = useSearchParams();
  const requested = searchParams.get('tab');
  const tab: TabId = isTab(requested) ? requested : 'general';

  const selectTab = (value: string | null) => {
    if (!isTab(value)) return;
    setSearchParams(value === 'general' ? {} : { tab: value }, { replace: true });
  };

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Stack gap={2}>
          <Group gap="xs">
            <SlidersHorizontal size={26} color="var(--ptb-primary)" />
            <Title order={2}>Bot Settings</Title>
            <HelpButton topic="app-settings" />
          </Group>
          <Text size="xs" c="dimmed">
            Configure bot-wide branding, data retention policies, feature services, and scheduled tasks.
          </Text>
        </Stack>

        <Tabs value={tab} onChange={selectTab}>
          <Tabs.List mb="md">
            <Tabs.Tab value="general" leftSection={<Palette size={14} />}>
              General &amp; Branding
            </Tabs.Tab>
            <Tabs.Tab value="retention" leftSection={<Database size={14} />}>
              Data Retention
            </Tabs.Tab>
            <Tabs.Tab value="features" leftSection={<Server size={14} />}>
              Feature Services
            </Tabs.Tab>
            <Tabs.Tab value="jobs" leftSection={<CalendarClock size={14} />}>
              Scheduled Jobs
            </Tabs.Tab>
          </Tabs.List>
          <Tabs.Panel value="general">
            <GeneralSettingsTab />
          </Tabs.Panel>
          <Tabs.Panel value="retention">
            <RetentionTab />
          </Tabs.Panel>
          <Tabs.Panel value="features">
            <FeatureServicesTab />
          </Tabs.Panel>
          <Tabs.Panel value="jobs">
            <ScheduledJobsTab />
          </Tabs.Panel>
        </Tabs>
      </Stack>
    </Container>
  );
}
