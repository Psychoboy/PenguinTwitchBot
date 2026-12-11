import { Card, Container, Group, Stack, Tabs, Text, Title } from '@mantine/core';
import { CalendarClock, Coins, HandCoins, Receipt, SlidersHorizontal, Trophy, UsersRound, Wallet } from 'lucide-react';
import { useState, type ReactNode } from 'react';
import { useSearchParams } from 'react-router-dom';
import { AdminAccessGuard } from '../../../../components/AdminAccessGuard';
import { ProviderSettingsBrowser } from '../ProviderSettingsBrowser';
import { PointTypesTab } from './PointTypesTab';
import { MaxBetTab, MiscAssignmentsTab, PassivePointsTab, TaxTab, TopTab } from './PointValueTabs';
import { HelpButton } from '../../../../components/help/HelpButton';

const TABS = ['types', 'misc', 'max-bet', 'tax', 'top', 'passive', 'activities'] as const;
type TabId = (typeof TABS)[number];

function isTab(value: string | null): value is TabId {
  return value !== null && (TABS as readonly string[]).includes(value);
}

export function PointSettingsPage() {
  return (
    <AdminAccessGuard>
      <PointSettingsContent />
    </AdminAccessGuard>
  );
}

function PointSettingsContent() {
  const [searchParams, setSearchParams] = useSearchParams();
  const requested = searchParams.get('tab');
  const tab: TabId = isTab(requested) ? requested : 'types';
  const [visited, setVisited] = useState<ReadonlySet<TabId>>(() => new Set([tab]));
  if (!visited.has(tab)) setVisited(new Set([...visited, tab]));
  const panel = (value: TabId, content: ReactNode) => (
    <Tabs.Panel value={value}>{visited.has(value) ? content : null}</Tabs.Panel>
  );

  const selectTab = (value: string | null) => {
    if (!isTab(value)) return;
    setSearchParams(value === 'types' ? {} : { tab: value }, { replace: true });
  };

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Stack gap={2}>
          <Group gap="xs">
            <Coins size={26} color="var(--ptb-primary)" />
            <Title order={2}>Point Settings</Title>
            <HelpButton topic="point-settings" />
          </Group>
          <Text size="xs" c="dimmed">
            Manage point types and the remaining miscellaneous point mappings. Dedicated games and reward settings have their own
            point-type controls.
          </Text>
        </Stack>

        <Card withBorder className="ptb-surface" padding="md">
          <Tabs value={tab} onChange={selectTab}>
            <Tabs.List mb="md">
              <Tabs.Tab value="types" leftSection={<Wallet size={14} />}>Point Types</Tabs.Tab>
              <Tabs.Tab value="misc" leftSection={<SlidersHorizontal size={14} />}>Misc Point Assignments</Tabs.Tab>
              <Tabs.Tab value="max-bet" leftSection={<HandCoins size={14} />}>Max Bet</Tabs.Tab>
              <Tabs.Tab value="tax" leftSection={<Receipt size={14} />}>Tax</Tabs.Tab>
              <Tabs.Tab value="top" leftSection={<Trophy size={14} />}>Top Leaderboards</Tabs.Tab>
              <Tabs.Tab value="passive" leftSection={<CalendarClock size={14} />}>Passive Points</Tabs.Tab>
              <Tabs.Tab value="activities" leftSection={<UsersRound size={14} />}>Point Activities</Tabs.Tab>
            </Tabs.List>

            {panel('types', <PointTypesTab />)}
            {panel('misc', <MiscAssignmentsTab />)}
            {panel('max-bet', <MaxBetTab />)}
            {panel('tax', <TaxTab />)}
            {panel('top', <TopTab />)}
            {panel('passive', <PassivePointsTab />)}
            {panel(
              'activities',
              <Stack gap="md">
                <Text size="xs" c="dimmed">
                  Configure activity rewards and moderator-run point distribution. These settings are shared across point types.
                </Text>
                <ProviderSettingsBrowser
                  group="activities"
                  hideDisabledFeatures={false}
                  backLabel="All Point Activities"
                  emptyText="No point activities are available."
                />
              </Stack>
            )}
          </Tabs>
        </Card>
      </Stack>
    </Container>
  );
}
