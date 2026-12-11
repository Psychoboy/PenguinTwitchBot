import {
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Group,
  Modal,
  Paper,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Tabs,
  Text,
  Title,
} from '@mantine/core';

import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Backpack,
  Coins,
  List,
  Lock,
  LogIn,
  RefreshCw,
  ShoppingCart,
} from 'lucide-react';
import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  applyFishingLoadout,
  deleteFishingLoadout,
  equipFishingItem,
  fetchFishingCatchRates,
  fetchFishingInventory,
  repairAllFishingEquipped,
  repairFishingItem,
  saveFishingLoadout,
  sellFishingItem,
  unequipFishingItem,
  type FishingOwnedItemDto,
} from '../../api/fishingApi';
import { useAppBootstrap } from '../../hooks/useAppBootstrap';
import { FishingNavBar } from './FishingNavBar';
import { ItemPreviewModal } from './ItemPreviewModal';
import { getRarityColor } from './fishingHelpers';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../components/QueryErrorAlert';
import { FishingEquipmentTab, FishingItemsTab } from './FishingInventoryTabs';

export function FishingInventoryPage() {
  const queryClient = useQueryClient();
  const { isAuthenticated, isLoading: authLoading } = useAppBootstrap();

  const [newLoadoutName, setNewLoadoutName] = useState('');

  const [equipSlotModal, setEquipSlotModal] = useState<string | null>(null);
  const [catchRatesOpen, setCatchRatesOpen] = useState(false);
  const [previewItemId, setPreviewItemId] = useState<string | null>(null);
  const [confirmSell, setConfirmSell] = useState<FishingOwnedItemDto | null>(null);
  const [confirmRepair, setConfirmRepair] = useState<FishingOwnedItemDto | null>(null);
  const [confirmRepairAll, setConfirmRepairAll] = useState(false);

  const invQuery = useQuery({
    queryKey: ['fishing-inventory'],
    queryFn: ({ signal }) => fetchFishingInventory(signal),
    enabled: isAuthenticated,
  });

  const catchRatesQuery = useQuery({
    queryKey: ['fishing-catch-rates'],
    queryFn: ({ signal }) => fetchFishingCatchRates(signal),
    enabled: isAuthenticated && catchRatesOpen,
  });

  const invalidateAll = () => {
    void queryClient.invalidateQueries({ queryKey: ['fishing-inventory'] });
    void queryClient.invalidateQueries({ queryKey: ['fishing-shop'] });
    void queryClient.invalidateQueries({ queryKey: ['fishing-status'] });
    void queryClient.invalidateQueries({ queryKey: ['fishing-catch-rates'] });
  };

  const equipMutation = useMutation({
    mutationFn: (id: string) => equipFishingItem(id),
    onSuccess: (res) => {
      setEquipSlotModal(null);
      notifications.show({ title: 'Equipped', message: res.message, color: 'ptbSuccess' });
      invalidateAll();
    },
    onError: (err) => {
      notifications.show({
        title: 'Equip Failed',
        message: err instanceof Error ? err.message : 'Unable to equip item.',
        color: 'ptbError',
      });
    },
  });

  const unequipMutation = useMutation({
    mutationFn: (id: string) => unequipFishingItem(id),
    onSuccess: (res) => {
      notifications.show({ title: 'Unequipped', message: res.message, color: 'ptbInfo' });
      invalidateAll();
    },
    onError: (err) => {
      notifications.show({
        title: 'Unequip Failed',
        message: err instanceof Error ? err.message : 'Unable to unequip item.',
        color: 'ptbError',
      });
    },
  });

  const sellMutation = useMutation({
    mutationFn: (id: string) => sellFishingItem(id),
    onSuccess: (res) => {
      setConfirmSell(null);
      notifications.show({ title: 'Sold', message: res.message, color: 'ptbSuccess' });
      invalidateAll();
    },
    onError: (err) => {
      notifications.show({
        title: 'Sell Failed',
        message: err instanceof Error ? err.message : 'Unable to sell item.',
        color: 'ptbError',
      });
    },
  });

  const repairMutation = useMutation({
    mutationFn: (id: string) => repairFishingItem(id),
    onSuccess: (res) => {
      setConfirmRepair(null);
      notifications.show({ title: 'Repaired', message: res.message, color: 'ptbSuccess' });
      invalidateAll();
    },
    onError: (err) => {
      notifications.show({
        title: 'Repair Failed',
        message: err instanceof Error ? err.message : 'Unable to repair item.',
        color: 'ptbError',
      });
    },
  });

  const repairAllMutation = useMutation({
    mutationFn: repairAllFishingEquipped,
    onSuccess: (res) => {
      setConfirmRepairAll(false);
      notifications.show({ title: 'Repaired All', message: res.message, color: 'ptbSuccess' });
      invalidateAll();
    },
    onError: (err) => {
      notifications.show({
        title: 'Repair All Failed',
        message: err instanceof Error ? err.message : 'Unable to repair equipped items.',
        color: 'ptbError',
      });
    },
  });

  const saveLoadoutMutation = useMutation({
    mutationFn: (name: string) => saveFishingLoadout(name),
    onSuccess: (saved) => {
      setNewLoadoutName('');
      notifications.show({ title: 'Loadout Saved', message: `Saved loadout '${saved.name}'!`, color: 'ptbSuccess' });
      invalidateAll();
    },
    onError: (err) => {
      notifications.show({
        title: 'Save Loadout Failed',
        message: err instanceof Error ? err.message : 'Unable to save loadout.',
        color: 'ptbError',
      });
    },
  });

  const applyLoadoutMutation = useMutation({
    mutationFn: (id: string) => applyFishingLoadout(id),
    onSuccess: (res) => {
      notifications.show({ title: 'Loadout Applied', message: res.message, color: 'ptbSuccess' });
      invalidateAll();
    },
    onError: (err) => {
      notifications.show({
        title: 'Apply Loadout Failed',
        message: err instanceof Error ? err.message : 'Unable to apply loadout.',
        color: 'ptbError',
      });
    },
  });

  const deleteLoadoutMutation = useMutation({
    mutationFn: (id: string) => deleteFishingLoadout(id),
    onSuccess: () => {
      notifications.show({ title: 'Loadout Deleted', message: 'Deleted loadout preset.', color: 'ptbInfo' });
      invalidateAll();
    },
    onError: (err) => {
      notifications.show({
        title: 'Delete Loadout Failed',
        message: err instanceof Error ? err.message : 'Unable to delete loadout.',
        color: 'ptbError',
      });
    },
  });

  const data = invQuery.data;
  const userGold = data?.userGold ?? 0;

  const totalEquippedRepairCost = useMemo(() => {
    if (!data) return 0;
    return Object.values(data.equippedBySlot).reduce((sum, item) => sum + item.repairCost, 0);
  }, [data]);

  const spareItemsForModal = useMemo(() => {
    if (!equipSlotModal || !data) return [];
    return data.allItems.filter(
      (i) => i.equipmentSlot === equipSlotModal && !i.isEquipped && !(i.maxUses != null && i.remainingUses === 0)
    );
  }, [equipSlotModal, data]);

  if (!authLoading && !isAuthenticated) {
    return (
      <Container size="sm" py="xl">
        <Card withBorder className="ptb-surface" padding="lg">
          <Stack align="center" gap="md">
            <Lock size={32} color="var(--ptb-primary)" />
            <Title order={3}>Sign In Required</Title>
            <Text size="sm" c="dimmed" ta="center">
              Sign in with Twitch to manage your fishing equipment and loadouts.
            </Text>
            <Button component="a" href="/signin?r=%2Ffishing%2Finventory" leftSection={<LogIn size={16} />}>
              Sign In with Twitch
            </Button>
          </Stack>
        </Card>
      </Container>
    );
  }

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <FishingNavBar activeTab="inventory" onDataChanged={() => void invQuery.refetch()} />

        <Group justify="center" gap="xs">
          <Backpack size={26} color="var(--ptb-primary)" />
          <Title order={2}>Fishing Inventory</Title>
        </Group>

        <Paper withBorder className="ptb-surface" p="sm" radius="md">
          <Group justify="space-between" align="center" wrap="wrap" gap="sm">
            <Group gap="xs">
              <Coins size={20} color="var(--ptb-warning)" />
              <Title order={4}>Gold: {userGold.toLocaleString()}</Title>
            </Group>
            <Group gap="xs">
              <Button
                size="xs"
                variant="light"
                leftSection={<RefreshCw size={14} />}
                loading={invQuery.isFetching}
                onClick={() => void invQuery.refetch()}
              >
                Refresh
              </Button>
              <Button component={Link} to="/fishing/shop" size="xs" leftSection={<ShoppingCart size={14} />}>
                Visit Shop
              </Button>
            </Group>
          </Group>
        </Paper>

        {invQuery.isLoading ? (
          <Stack gap="sm">
            <Skeleton height={120} />
            <Skeleton height={280} />
          </Stack>
        ) : invQuery.isError && !invQuery.data ? (
          <QueryErrorAlert
            title="Could not load inventory"
            error={invQuery.error}
            onRetry={() => void invQuery.refetch()}
          />
        ) : !data?.featureEnabled ? (
          <Alert color="ptbWarning">Fishing is currently disabled by the streamer.</Alert>
        ) : (
          <Card withBorder className="ptb-surface" padding="md">
            <Tabs defaultValue="equipment">
              <Tabs.List mb="md">
                <Tabs.Tab value="equipment" leftSection={<Backpack size={14} />}>
                  Equipment
                </Tabs.Tab>
                <Tabs.Tab value="all" leftSection={<List size={14} />}>
                  All Items ({data.allItems.length})
                </Tabs.Tab>
              </Tabs.List>

              <Tabs.Panel value="equipment">
                <FishingEquipmentTab
                  data={data}
                  userGold={userGold}
                  totalEquippedRepairCost={totalEquippedRepairCost}
                  loadoutName={newLoadoutName}
                  applyLoadoutPending={applyLoadoutMutation.isPending}
                  saveLoadoutPending={saveLoadoutMutation.isPending}
                  unequipPending={unequipMutation.isPending}
                  onLoadoutNameChange={setNewLoadoutName}
                  onApplyLoadout={(id) => applyLoadoutMutation.mutate(id)}
                  onDeleteLoadout={(id) => deleteLoadoutMutation.mutate(id)}
                  onSaveLoadout={(name) => saveLoadoutMutation.mutate(name)}
                  onEquip={(id) => equipMutation.mutate(id)}
                  onUnequip={(id) => unequipMutation.mutate(id)}
                  onRepair={setConfirmRepair}
                  onOpenEquipSlot={setEquipSlotModal}
                  onShowCatchRates={() => setCatchRatesOpen(true)}
                  onRepairAll={() => setConfirmRepairAll(true)}
                />
              </Tabs.Panel>

              <Tabs.Panel value="all">
                <FishingItemsTab
                  items={data.allItems}
                  slots={data.allSlots}
                  userGold={userGold}
                  equipPending={equipMutation.isPending}
                  unequipPending={unequipMutation.isPending}
                  onPreview={setPreviewItemId}
                  onSell={setConfirmSell}
                  onRepair={setConfirmRepair}
                  onEquip={(id) => equipMutation.mutate(id)}
                  onUnequip={(id) => unequipMutation.mutate(id)}
                />
              </Tabs.Panel>
            </Tabs>
          </Card>
        )}
      </Stack>

      <Modal
        closeOnClickOutside={!equipMutation.isPending}
        closeOnEscape={!equipMutation.isPending}
        withCloseButton={!equipMutation.isPending}
        opened={Boolean(equipSlotModal)}
        onClose={() => setEquipSlotModal(null)}
        title={`Equip ${equipSlotModal ?? ''} Item`}
        size="md"
        centered
      >
        {spareItemsForModal.length === 0 ? (
          <Alert color="ptbInfo">No items for this slot. Visit the shop!</Alert>
        ) : (
          <Stack gap="xs">
            {spareItemsForModal.map((item) => (
              <Paper key={item.id} withBorder className="ptb-surface" p="sm" radius="sm">
                <Group justify="space-between" align="center" wrap="wrap" gap="xs">
                  <div>
                    <Group gap={6}>
                      <Text fw={600} size="sm">{item.name}</Text>
                      {item.isBroken && <Badge size="xs" color="ptbError">BROKEN</Badge>}
                    </Group>
                    <Group gap={4} mt={4}>
                      {item.boosts.map((b, idx) => (
                        <Badge key={idx} size="xs" variant="outline" color="ptbInfo">
                          {b.boostTypeDisplay} {b.formattedPercent}
                        </Badge>
                      ))}
                    </Group>
                  </div>
                  <Group gap="xs">
                    {item.repairCost > 0 && (
                      <Button
                        size="compact-xs"
                        color="ptbWarning"
                        disabled={userGold < item.repairCost}
                        onClick={() => setConfirmRepair(item)}
                      >
                        Repair ({item.repairCost}g)
                      </Button>
                    )}
                    <Button
                      size="compact-xs"
                      loading={equipMutation.isPending}
                      onClick={() => equipMutation.mutate(item.id)}
                    >
                      Equip
                    </Button>
                  </Group>
                </Group>
              </Paper>
            ))}
          </Stack>
        )}
      </Modal>

      <Modal
        opened={catchRatesOpen}
        onClose={() => setCatchRatesOpen(false)}
        title="Your Current Catch Rates"
        size="lg"
        centered
      >
        {catchRatesQuery.isLoading ? (
          <Skeleton height={160} />
        ) : catchRatesQuery.isError && !catchRatesQuery.data ? (
          <QueryErrorAlert title="Unable to load catch rates" error={catchRatesQuery.error} onRetry={() => void catchRatesQuery.refetch()} />
        ) : catchRatesQuery.data ? (
          <Stack gap="md">
            <SimpleGrid cols={{ base: 2, sm: 3 }} spacing="xs">
              {catchRatesQuery.data.rarityProbabilities.map((r) => (
                <Paper key={r.rarity} withBorder className="ptb-surface" p="xs" radius="sm">
                  <Stack align="center" gap={2}>
                    <Badge size="xs" color={getRarityColor(r.rarity)} variant="light">
                      {r.rarity}
                    </Badge>
                    <Text fw={700}>{r.chance.toFixed(1)}%</Text>
                  </Stack>
                </Paper>
              ))}
            </SimpleGrid>

            {catchRatesQuery.data.boostModeActive && (
              <Alert color="ptbInfo" py="xs">
                <strong>Global Boost Active!</strong> {catchRatesQuery.data.boostModeMultiplier.toFixed(1)}x multiplier
              </Alert>
            )}

            {catchRatesQuery.data.itemsEquipped.length > 0 && (
              <div>
                <Text fw={600} size="xs" mb={4}>Equipped Items:</Text>
                <Group gap={4} wrap="wrap">
                  {catchRatesQuery.data.itemsEquipped.map((name) => (
                    <Badge key={name} size="xs" color="ptbSuccess" variant="light">
                      {name}
                    </Badge>
                  ))}
                </Group>
              </div>
            )}

            {catchRatesQuery.data.topFish.length > 0 && (
              <div>
                <Text fw={600} size="sm" mb="xs">Top Catchable Fish:</Text>
                <Table verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Fish</Table.Th>
                      <Table.Th>Rarity</Table.Th>
                      <Table.Th ta="right">Chance</Table.Th>
                      <Table.Th ta="right">Est. Casts</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {catchRatesQuery.data.topFish.slice(0, 5).map((f) => (
                      <Table.Tr key={f.fishTypeId}>
                        <Table.Td><Text fw={600} size="xs">{f.fishName}</Text></Table.Td>
                        <Table.Td>
                          <Badge size="xs" color={getRarityColor(f.rarity)} variant="light">
                            {f.rarity}
                          </Badge>
                        </Table.Td>
                        <Table.Td ta="right"><Text size="xs">{f.overallChance.toFixed(2)}%</Text></Table.Td>
                        <Table.Td ta="right"><Text size="xs">~{Math.round(f.expectedAttemptsForOneCatch)}</Text></Table.Td>
                      </Table.Tr>
                    ))}
                  </Table.Tbody>
                </Table>
              </div>
            )}
          </Stack>
        ) : null}
      </Modal>

      <ItemPreviewModal shopItemId={previewItemId} onClose={() => setPreviewItemId(null)} />

      <ConfirmDialog
        opened={Boolean(confirmSell)}
        title="Confirm Sale"
        message={<>Are you sure you want to sell <strong>{confirmSell?.name}</strong> for <strong>{confirmSell?.sellPrice.toLocaleString()} gold</strong>? This action cannot be undone.</>}
        confirmLabel="Sell"
        pending={sellMutation.isPending}
        onConfirm={() => confirmSell && sellMutation.mutate(confirmSell.id)}
        onClose={() => setConfirmSell(null)}
      />

      <ConfirmDialog
        opened={Boolean(confirmRepair)}
        title="Confirm Repair"
        message={<>Repair <strong>{confirmRepair?.name}</strong> to 100% durability for <strong>{confirmRepair?.repairCost.toLocaleString()} gold</strong>?</>}
        confirmLabel="Repair"
        confirmColor="ptbWarning"
        pending={repairMutation.isPending}
        onConfirm={() => confirmRepair && repairMutation.mutate(confirmRepair.id)}
        onClose={() => setConfirmRepair(null)}
      />

      <ConfirmDialog
        opened={confirmRepairAll}
        title="Confirm Repair All"
        message={<>Repair all equipped gear for <strong>{totalEquippedRepairCost.toLocaleString()} gold</strong>?</>}
        confirmLabel="Repair All"
        confirmColor="ptbWarning"
        pending={repairAllMutation.isPending}
        onConfirm={() => repairAllMutation.mutate()}
        onClose={() => setConfirmRepairAll(false)}
      />
    </Container>
  );
}
