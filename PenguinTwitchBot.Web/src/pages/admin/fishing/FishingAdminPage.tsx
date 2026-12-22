import {
  Alert,
  Button,
  Group,
  Skeleton,
  Stack,
  Tabs,
  Text,
  Title,
} from '@mantine/core';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertCircle,
  Fish,
  Flame,
  FlaskConical,
  Gift,
  RefreshCw,
  Settings,
  ShoppingBag,
  Trophy,
  UserRound,
  Users,
} from 'lucide-react';
import { useState } from 'react';
import { fetchFishingAdminState } from '../../../api/fishingAdminApi';
import { FishingFishTypesTab } from './FishingFishTypesTab';
import { FishingOverlayFrenzyTab } from './FishingOverlayFrenzyTab';
import { FishingPeopleFishTab, PEOPLE_FISH_QUERY_KEY } from './FishingPeopleFishTab';
import { FishingPlayersTab } from './FishingPlayersTab';
import { FishingRewardsMessagesTab } from './FishingRewardsMessagesTab';
import { FishingSettingsTab } from './FishingSettingsTab';
import { FishingShopItemsTab } from './FishingShopItemsTab';
import { FishingSimulatorTab } from './FishingSimulatorTab';
import { FishingTournamentsTab } from './FishingTournamentsTab';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { HelpButton } from '../../../components/help/HelpButton';

export function FishingAdminPage() {
  return (
    <AdminAccessGuard>
      <FishingAdminContent />
    </AdminAccessGuard>
  );
}

function FishingAdminContent() {
  const queryClient = useQueryClient();
  const [activeTab, setActiveTab] = useState<string | null>('fish');

  const query = useQuery({
    queryKey: ['admin-fishing-state'],
    queryFn: ({ signal }) => fetchFishingAdminState(signal),
  });

  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: ['admin-fishing-state'] });
  };
  const refreshAll = () => {
    refresh();
    void queryClient.invalidateQueries({ queryKey: PEOPLE_FISH_QUERY_KEY });
  };

  if (query.isLoading) {
    return (
      <Stack gap="md">
        <Skeleton height={44} />
        <Skeleton height={360} />
      </Stack>
    );
  }

  if (!query.data) {
    return (
      <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Failed to load Fishing Admin">
        <Stack gap="xs">
          <Text size="sm">
            {query.error instanceof Error
              ? query.error.message
              : 'Could not load fishing administration settings.'}
          </Text>
          <Group>
            <Button size="xs" variant="light" onClick={() => void query.refetch()}>
              Retry
            </Button>
          </Group>
        </Stack>
      </Alert>
    );
  }

  const data = query.data;

  return (
    <Stack gap="md">
      <Group justify="space-between" align="center" wrap="wrap" gap="sm">
        <Group gap="sm">
          <Fish size={26} color="var(--ptb-primary)" />
          <div>
            <Title order={3}>Manage Fish &amp; Shop</Title>
            <Text size="xs" c="dimmed">
              Configure fish species, tournaments, shop items, overlay &amp; frenzy, catch rewards, chat messages, and players.
            </Text>
          </div>
          <HelpButton topic="fishing-admin" />
        </Group>
        <Button
          size="xs"
          variant="outline"
          leftSection={<RefreshCw size={13} />}
          loading={query.isFetching}
          onClick={() => void query.refetch()}
        >
          Refresh
        </Button>
      </Group>

      {query.isError && (
        <Alert color="ptbWarning" icon={<AlertCircle size={16} />} title="Refresh failed">
          <Group justify="space-between" gap="xs">
            <Text size="sm">
              {query.error instanceof Error ? query.error.message : 'Could not refresh fishing administration settings.'}{' '}
              Showing the last loaded data.
            </Text>
            <Button size="xs" variant="light" onClick={() => void query.refetch()}>
              Retry
            </Button>
          </Group>
        </Alert>
      )}

      <Tabs value={activeTab} onChange={setActiveTab} keepMounted={false}>
        <Tabs.List mb="md">
          <Tabs.Tab value="fish" leftSection={<Fish size={14} />}>
            Fish Types ({data.fishTypes.length})
          </Tabs.Tab>
          <Tabs.Tab value="people" leftSection={<UserRound size={14} />}>
            People Fish
          </Tabs.Tab>
          <Tabs.Tab value="tournaments" leftSection={<Trophy size={14} />}>
            Tournaments ({data.tournaments.length})
          </Tabs.Tab>
          <Tabs.Tab value="shop" leftSection={<ShoppingBag size={14} />}>
            Shop Items ({data.shopItems.length})
          </Tabs.Tab>
          <Tabs.Tab value="overlay" leftSection={<Flame size={14} />}>
            Overlay &amp; Frenzy
          </Tabs.Tab>
          <Tabs.Tab value="rewards" leftSection={<Gift size={14} />}>
            Rewards &amp; Messages
          </Tabs.Tab>
          <Tabs.Tab value="settings" leftSection={<Settings size={14} />}>
            Settings
          </Tabs.Tab>
          <Tabs.Tab value="simulator" leftSection={<FlaskConical size={14} />}>
            Simulator
          </Tabs.Tab>
          <Tabs.Tab value="players" leftSection={<Users size={14} />}>
            Players ({data.players.length})
          </Tabs.Tab>
        </Tabs.List>

        <Tabs.Panel value="fish">
          <FishingFishTypesTab
            fishTypes={data.fishTypes}
            settings={data.settings}
            onRefresh={refreshAll}
          />
        </Tabs.Panel>

        <Tabs.Panel value="people">
          <FishingPeopleFishTab onRefresh={refresh} />
        </Tabs.Panel>

        <Tabs.Panel value="tournaments">
          <FishingTournamentsTab
            tournaments={data.tournaments}
            quickTournamentRewards={data.quickTournamentRewards}
            fishTypes={data.fishTypes}
            pointTypes={data.pointTypes}
            onRefresh={refresh}
          />
        </Tabs.Panel>

        <Tabs.Panel value="shop">
          <FishingShopItemsTab
            shopItems={data.shopItems}
            fishTypes={data.fishTypes}
            onRefresh={refresh}
          />
        </Tabs.Panel>

        <Tabs.Panel value="overlay">
          <FishingOverlayFrenzyTab
            settings={data.settings}
            overlayDisplay={data.overlayDisplay}
            overlayKey={data.overlayKey}
            activeFrenzy={data.activeFrenzy}
            fishTypes={data.fishTypes}
            onRefresh={refresh}
          />
        </Tabs.Panel>

        <Tabs.Panel value="rewards">
          <FishingRewardsMessagesTab
            catchRewards={data.catchRewards}
            messages={data.messages}
            defaultMessages={data.defaultMessages}
            pointTypes={data.pointTypes}
            fishTypes={data.fishTypes}
            onRefresh={refresh}
          />
        </Tabs.Panel>

        <Tabs.Panel value="settings">
          <FishingSettingsTab
            settings={data.settings}
            activeFishCommandName={data.activeFishCommandName}
            hasConflictingFishActionCommand={data.hasConflictingFishActionCommand}
            onRefresh={refresh}
          />
        </Tabs.Panel>

        <Tabs.Panel value="simulator">
          <FishingSimulatorTab shopItems={data.shopItems} />
        </Tabs.Panel>

        <Tabs.Panel value="players">
          <FishingPlayersTab
            players={data.players}
            shopItems={data.shopItems}
            onRefresh={refresh}
          />
        </Tabs.Panel>
      </Tabs>
    </Stack>
  );
}
