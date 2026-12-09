import {
  Alert,
  Badge,
  Box,
  Button,
  Card,
  Container,
  Divider,
  Group,
  Menu,
  Modal,
  Paper,
  Progress,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Tabs,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertCircle,
  ArrowLeftRight,
  Backpack,
  BarChart3,
  Bookmark,
  Coins,
  Info,
  List,
  Lock,
  LogIn,
  Play,
  Plus,
  RefreshCw,
  Save,
  Search,
  ShoppingCart,
  Trash2,
  Wrench,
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
} from '../../api/client';
import type { FishingOwnedItemDto } from '../../api/types';
import { useAppBootstrap } from '../../hooks/useAppBootstrap';
import { FishingNavBar } from './FishingNavBar';
import { ItemPreviewModal } from './ItemPreviewModal';
import { getRarityColor, getTierColor } from './fishingHelpers';

export function FishingInventoryPage() {
  const queryClient = useQueryClient();
  const { isAuthenticated, isLoading: authLoading } = useAppBootstrap();

  const [newLoadoutName, setNewLoadoutName] = useState('');
  const [filterSlot, setFilterSlot] = useState('');
  const [filterStatus, setFilterStatus] = useState('');
  const [searchInput, setSearchInput] = useState('');
  const [debouncedSearch] = useDebouncedValue(searchInput, 300);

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

  const filteredItems = useMemo(() => {
    const term = debouncedSearch.trim().toLowerCase();
    return (data?.allItems ?? []).filter((item) => {
      if (filterSlot && item.equipmentSlot !== filterSlot) return false;
      if (filterStatus === 'equipped' && !item.isEquipped) return false;
      if (filterStatus === 'unequipped' && item.isEquipped) return false;
      if (term) {
        const hay = `${item.name} ${item.description ?? ''} ${item.targetFishName ?? ''}`.toLowerCase();
        if (!hay.includes(term)) return false;
      }
      return true;
    });
  }, [data?.allItems, filterSlot, filterStatus, debouncedSearch]);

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
    <Container size="xl" py="sm">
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
        ) : invQuery.isError ? (
          <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load inventory">
            {invQuery.error instanceof Error ? invQuery.error.message : 'Unexpected error'}
          </Alert>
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
                <Stack gap="md">
                  <Paper withBorder className="ptb-surface" p="sm" radius="md">
                    <Group justify="space-between" align="center" wrap="wrap" gap="sm">
                      <Group gap="xs">
                        <Bookmark size={16} color="var(--ptb-secondary)" />
                        <Text fw={600} size="sm">Loadout Presets</Text>
                      </Group>
                      <Group gap="xs" wrap="wrap">
                        {data.loadouts.map((loadout) => (
                          <Group key={loadout.id} gap={2}>
                            <Button
                              size="compact-xs"
                              variant="outline"
                              leftSection={<Play size={12} />}
                              loading={applyLoadoutMutation.isPending}
                              onClick={() => applyLoadoutMutation.mutate(loadout.id)}
                            >
                              {loadout.name}
                            </Button>
                            <Button
                              size="compact-xs"
                              variant="subtle"
                              color="ptbError"
                              onClick={() => deleteLoadoutMutation.mutate(loadout.id)}
                              aria-label={`Delete loadout ${loadout.name}`}
                            >
                              <Trash2 size={12} />
                            </Button>
                          </Group>
                        ))}
                        <TextInput
                          size="xs"
                          w={180}
                          placeholder="Preset name (e.g. Saltwater)"
                          value={newLoadoutName}
                          onChange={(e) => setNewLoadoutName(e.currentTarget.value)}
                        />
                        <Button
                          size="xs"
                          color="ptbSecondary"
                          leftSection={<Save size={14} />}
                          loading={saveLoadoutMutation.isPending}
                          disabled={!newLoadoutName.trim() || Object.keys(data.equippedBySlot).length === 0}
                          onClick={() => saveLoadoutMutation.mutate(newLoadoutName.trim())}
                        >
                          Save Loadout
                        </Button>
                      </Group>
                    </Group>
                  </Paper>

                  <SimpleGrid cols={{ base: 1, sm: 2, md: 3, lg: 4 }} spacing="md">
                    {data.allSlots.map((slot) => {
                      const equipped = data.equippedBySlot[slot];
                      const spares = data.allItems.filter(
                        (i) => i.equipmentSlot === slot && !i.isEquipped && !(i.maxUses != null && i.remainingUses === 0)
                      );
                      const durPct =
                        equipped?.maxDurability != null && equipped.maxDurability > 0
                          ? Math.round(((equipped.currentDurability ?? equipped.maxDurability) / equipped.maxDurability) * 100)
                          : null;

                      return (
                        <Card
                          key={slot}
                          withBorder
                          className="ptb-surface"
                          padding="sm"
                          style={{
                            borderStyle: equipped ? 'solid' : 'dashed',
                            borderWidth: equipped ? 2 : 1,
                            borderColor: equipped
                              ? equipped.isBroken
                                ? 'var(--ptb-error)'
                                : 'var(--ptb-primary)'
                              : 'var(--ptb-lines-default)',
                          }}
                        >
                          <Stack gap="xs" justify="space-between" h="100%">
                            <Stack gap="xs">
                              <Group justify="space-between" align="center">
                                <Text fw={600} size="sm">{slot}</Text>
                                <Group gap={4}>
                                  {spares.length > 0 && (
                                    <Badge size="xs" color="ptbInfo" variant="light">
                                      {spares.length} spare
                                    </Badge>
                                  )}
                                  {equipped ? (
                                    equipped.isBroken ? (
                                      <Badge size="xs" color="ptbError">BROKEN</Badge>
                                    ) : (
                                      <Badge size="xs" color="ptbPrimary" variant="outline">Equipped</Badge>
                                    )
                                  ) : (
                                    <Badge size="xs" color="gray" variant="light">Empty</Badge>
                                  )}
                                </Group>
                              </Group>

                              <Divider color="var(--ptb-divider)" />

                              {equipped ? (
                                <Stack gap={6}>
                                  <Text fw={600} size="sm">{equipped.name}</Text>
                                  {equipped.targetFishName && (
                                    <Text size="xs" c="dimmed">Targets: <strong>{equipped.targetFishName}</strong></Text>
                                  )}
                                  <Group gap={4} wrap="wrap">
                                    {equipped.boosts.map((b, idx) => (
                                      <Badge key={idx} size="xs" variant="outline" color="ptbInfo">
                                        {b.boostTypeDisplay} {b.formattedPercent}
                                      </Badge>
                                    ))}
                                  </Group>
                                  <Group justify="space-between">
                                    <Text size="xs" c="dimmed">
                                      Uses: <strong>{equipped.remainingUses >= 0 ? equipped.remainingUses : 'Unlimited'}</strong>
                                    </Text>
                                    {equipped.disableBreaking && (
                                      <Badge size="xs" color="ptbInfo" variant="light">Unbreakable</Badge>
                                    )}
                                  </Group>
                                  {durPct !== null && (
                                    <Stack gap={2}>
                                      <Group justify="space-between">
                                        <Text size="xs" c="dimmed">
                                          Durability: {(equipped.currentDurability ?? equipped.maxDurability ?? 0).toFixed(1)} / {equipped.maxDurability}
                                        </Text>
                                        <Text size="xs" fw={600}>{durPct}%</Text>
                                      </Group>
                                      <Progress
                                        value={durPct}
                                        size="xs"
                                        color={equipped.isBroken ? 'ptbError' : durPct < 30 ? 'ptbWarning' : 'ptbSuccess'}
                                      />
                                    </Stack>
                                  )}
                                </Stack>
                              ) : (
                                <Text size="xs" c="dimmed" ta="center" py="md">
                                  No {slot} equipped
                                </Text>
                              )}
                            </Stack>

                            <div>
                              <Divider color="var(--ptb-divider)" mb="xs" />
                              {equipped ? (
                                <Group justify="space-between" gap={4} wrap="wrap">
                                  <Group gap={4}>
                                    <Button
                                      size="compact-xs"
                                      variant="subtle"
                                      color="ptbError"
                                      loading={unequipMutation.isPending}
                                      onClick={() => unequipMutation.mutate(equipped.id)}
                                    >
                                      Unequip
                                    </Button>
                                    {spares.length > 0 && (
                                      <Menu shadow="md" width={220}>
                                        <Menu.Target>
                                          <Button
                                            size="compact-xs"
                                            variant="outline"
                                            leftSection={<ArrowLeftRight size={12} />}
                                          >
                                            Swap
                                          </Button>
                                        </Menu.Target>
                                        <Menu.Dropdown>
                                          {spares.map((spare) => (
                                            <Menu.Item
                                              key={spare.id}
                                              onClick={() => equipMutation.mutate(spare.id)}
                                            >
                                              {spare.name}
                                              {spare.maxUses != null ? ` (${spare.remainingUses} uses)` : ''}
                                            </Menu.Item>
                                          ))}
                                        </Menu.Dropdown>
                                      </Menu>
                                    )}
                                  </Group>
                                  {equipped.repairCost > 0 && (
                                    <Button
                                      size="compact-xs"
                                      color="ptbWarning"
                                      leftSection={<Wrench size={12} />}
                                      disabled={userGold < equipped.repairCost}
                                      onClick={() => setConfirmRepair(equipped)}
                                    >
                                      Repair ({equipped.repairCost}g)
                                    </Button>
                                  )}
                                </Group>
                              ) : (
                                <Button
                                  size="compact-xs"
                                  variant="outline"
                                  fullWidth
                                  leftSection={<Plus size={12} />}
                                  onClick={() => setEquipSlotModal(slot)}
                                >
                                  Equip
                                </Button>
                              )}
                            </div>
                          </Stack>
                        </Card>
                      );
                    })}
                  </SimpleGrid>

                  {Object.keys(data.equippedBySlot).length > 0 && (
                    <Group grow wrap="wrap">
                      <Button
                        color="ptbInfo"
                        leftSection={<BarChart3 size={16} />}
                        onClick={() => setCatchRatesOpen(true)}
                      >
                        View Current Catch Rates
                      </Button>
                      {totalEquippedRepairCost > 0 && (
                        <Button
                          color="ptbWarning"
                          leftSection={<Wrench size={16} />}
                          disabled={userGold < totalEquippedRepairCost}
                          onClick={() => setConfirmRepairAll(true)}
                        >
                          Repair All Equipped ({totalEquippedRepairCost.toLocaleString()}g)
                        </Button>
                      )}
                    </Group>
                  )}
                </Stack>
              </Tabs.Panel>

              <Tabs.Panel value="all">
                <Stack gap="md">
                  <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
                    <Select
                      label="Equipment Slot"
                      size="xs"
                      value={filterSlot}
                      onChange={(v) => setFilterSlot(v ?? '')}
                      data={[
                        { value: '', label: 'All Slots' },
                        ...data.allSlots.map((s) => ({ value: s, label: s })),
                      ]}
                    />
                    <Select
                      label="Status"
                      size="xs"
                      value={filterStatus}
                      onChange={(v) => setFilterStatus(v ?? '')}
                      data={[
                        { value: '', label: 'All Items' },
                        { value: 'equipped', label: 'Equipped' },
                        { value: 'unequipped', label: 'Unequipped' },
                      ]}
                    />
                    <TextInput
                      label="Search"
                      size="xs"
                      placeholder="Search items..."
                      leftSection={<Search size={14} />}
                      value={searchInput}
                      onChange={(e) => setSearchInput(e.currentTarget.value)}
                    />
                  </SimpleGrid>

                  {filteredItems.length === 0 ? (
                    <Alert color="ptbInfo">
                      {data.allItems.length === 0
                        ? 'No items yet. Visit the shop!'
                        : 'No items match your filters.'}
                    </Alert>
                  ) : (
                    <>
                      <Stack gap="sm" hiddenFrom="md">
                        {filteredItems.map((item) => {
                          const isDepleted = item.maxUses != null && item.remainingUses === 0;
                          const durPct =
                            item.maxDurability != null && item.maxDurability > 0
                              ? Math.round(((item.currentDurability ?? item.maxDurability) / item.maxDurability) * 100)
                              : null;

                          return (
                            <Paper key={item.id} withBorder className="ptb-surface" p="sm" radius="md">
                              <Stack gap="xs">
                                <Group justify="space-between" align="flex-start" wrap="wrap" gap="xs">
                                  <div style={{ minWidth: 0 }}>
                                    <Text fw={600} size="sm">{item.name}</Text>
                                    <Group gap={4} mt={4} wrap="wrap">
                                      <Badge size="xs" variant="light" color={item.equipmentSlot ? 'ptbSecondary' : 'gray'}>
                                        {item.equipmentSlot ?? 'Permanent'}
                                      </Badge>
                                      {item.maxUses == null && (
                                        <Badge size="xs" color={getTierColor(item.tier)} variant="light">
                                          {item.tier}
                                        </Badge>
                                      )}
                                      {item.isBroken ? (
                                        <Badge size="xs" color="ptbError">Broken</Badge>
                                      ) : item.isEquipped ? (
                                        <Badge size="xs" color="ptbSuccess">Equipped</Badge>
                                      ) : isDepleted ? (
                                        <Badge size="xs" color="ptbError" variant="light">Depleted</Badge>
                                      ) : (
                                        <Badge size="xs" color="gray" variant="light">In Inventory</Badge>
                                      )}
                                    </Group>
                                  </div>
                                </Group>
                                {item.description && <Text size="xs" c="dimmed">{item.description}</Text>}
                                <Group gap={4} wrap="wrap">
                                  {item.boosts.map((b, idx) => (
                                    <Badge
                                      key={idx}
                                      size="xs"
                                      variant="outline"
                                      color={b.amount < 0 ? 'ptbError' : 'ptbSuccess'}
                                      className="ptb-badge-wrap"
                                    >
                                      {b.boostTypeDisplay} {b.formattedPercent}
                                    </Badge>
                                  ))}
                                </Group>
                                <Group gap="xs" wrap="wrap">
                                  <Text size="xs" c="dimmed">
                                    Uses:{' '}
                                    <strong>
                                      {item.remainingUses >= 0
                                        ? `${item.remainingUses} / ${item.maxUses ?? 0}`
                                        : 'Unlimited'}
                                    </strong>
                                  </Text>
                                </Group>
                                {durPct !== null && (
                                  <Stack gap={2}>
                                    <Text size="xs" c="dimmed">
                                      Durability: {(item.currentDurability ?? item.maxDurability ?? 0).toFixed(1)} / {item.maxDurability} ({durPct}%)
                                    </Text>
                                    <Progress
                                      value={durPct}
                                      size="xs"
                                      color={item.isBroken ? 'ptbError' : durPct < 30 ? 'ptbWarning' : 'ptbSuccess'}
                                    />
                                  </Stack>
                                )}
                                <Group gap="xs" wrap="wrap" pt={4}>
                                  <Button
                                    size="xs"
                                    variant="subtle"
                                    color="ptbInfo"
                                    leftSection={<Info size={12} />}
                                    onClick={() => setPreviewItemId(item.shopItemId)}
                                  >
                                    Preview
                                  </Button>
                                  {item.canSell && (
                                    <Button size="xs" variant="subtle" onClick={() => setConfirmSell(item)}>
                                      Sell ({item.sellPrice}g)
                                    </Button>
                                  )}
                                  {item.repairCost > 0 && (
                                    <Button
                                      size="xs"
                                      variant="subtle"
                                      color="ptbWarning"
                                      disabled={userGold < item.repairCost}
                                      onClick={() => setConfirmRepair(item)}
                                    >
                                      Repair ({item.repairCost}g)
                                    </Button>
                                  )}
                                  {!item.isEquipped && !isDepleted ? (
                                    <Button
                                      size="xs"
                                      variant="light"
                                      color="ptbSuccess"
                                      loading={equipMutation.isPending}
                                      onClick={() => equipMutation.mutate(item.id)}
                                    >
                                      Equip
                                    </Button>
                                  ) : item.isEquipped ? (
                                    <Button
                                      size="xs"
                                      variant="light"
                                      color="ptbError"
                                      loading={unequipMutation.isPending}
                                      onClick={() => unequipMutation.mutate(item.id)}
                                    >
                                      Unequip
                                    </Button>
                                  ) : null}
                                </Group>
                              </Stack>
                            </Paper>
                          );
                        })}
                      </Stack>

                      <Box visibleFrom="md">
                        <Table.ScrollContainer minWidth={780}>
                          <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                        <Table.Thead>
                          <Table.Tr>
                            <Table.Th>Item</Table.Th>
                            <Table.Th>Slot</Table.Th>
                            <Table.Th>Boost</Table.Th>
                            <Table.Th>Uses</Table.Th>
                            <Table.Th>Durability</Table.Th>
                            <Table.Th>Status</Table.Th>
                            <Table.Th ta="right">Actions</Table.Th>
                          </Table.Tr>
                        </Table.Thead>
                        <Table.Tbody>
                          {filteredItems.map((item) => {
                            const isDepleted = item.maxUses != null && item.remainingUses === 0;
                            const durPct =
                              item.maxDurability != null && item.maxDurability > 0
                                ? Math.round(((item.currentDurability ?? item.maxDurability) / item.maxDurability) * 100)
                                : null;

                            return (
                              <Table.Tr key={item.id}>
                                <Table.Td>
                                  <Stack gap={2}>
                                    <Group gap={6}>
                                      <Text fw={600} size="sm">{item.name}</Text>
                                      {item.maxUses == null && (
                                        <Badge size="xs" color={getTierColor(item.tier)} variant="light">
                                          {item.tier}
                                        </Badge>
                                      )}
                                    </Group>
                                    {item.description && (
                                      <Text size="xs" c="dimmed">{item.description}</Text>
                                    )}
                                  </Stack>
                                </Table.Td>
                                <Table.Td>
                                  <Badge size="xs" variant="light" color={item.equipmentSlot ? 'ptbSecondary' : 'gray'}>
                                    {item.equipmentSlot ?? 'Permanent'}
                                  </Badge>
                                </Table.Td>
                                <Table.Td>
                                  <Group gap={4} wrap="wrap">
                                    {item.boosts.map((b, idx) => (
                                      <Badge key={idx} size="xs" variant="outline" color={b.amount < 0 ? 'ptbError' : 'ptbSuccess'}>
                                        {b.boostTypeDisplay} {b.formattedPercent}
                                      </Badge>
                                    ))}
                                  </Group>
                                </Table.Td>
                                <Table.Td>
                                  {item.remainingUses >= 0 ? (
                                    <Text size="xs">{item.remainingUses} / {item.maxUses ?? 0}</Text>
                                  ) : (
                                    <Badge size="xs" color="ptbSuccess" variant="light">Unlimited</Badge>
                                  )}
                                </Table.Td>
                                <Table.Td>
                                  {durPct !== null ? (
                                    <Stack gap={2} maw={120}>
                                      <Text size="xs" c="dimmed">
                                        {(item.currentDurability ?? item.maxDurability ?? 0).toFixed(1)} / {item.maxDurability} ({durPct}%)
                                      </Text>
                                      <Progress
                                        value={durPct}
                                        size="xs"
                                        color={item.isBroken ? 'ptbError' : durPct < 30 ? 'ptbWarning' : 'ptbSuccess'}
                                      />
                                    </Stack>
                                  ) : item.disableBreaking ? (
                                    <Badge size="xs" color="ptbInfo" variant="light">Unbreakable</Badge>
                                  ) : (
                                    <Text size="xs" c="dimmed">-</Text>
                                  )}
                                </Table.Td>
                                <Table.Td>
                                  {item.isBroken ? (
                                    <Badge size="xs" color="ptbError">Broken</Badge>
                                  ) : item.isEquipped ? (
                                    <Badge size="xs" color="ptbSuccess">Equipped</Badge>
                                  ) : isDepleted ? (
                                    <Badge size="xs" color="ptbError" variant="light">Depleted</Badge>
                                  ) : (
                                    <Badge size="xs" color="gray" variant="light">In Inventory</Badge>
                                  )}
                                </Table.Td>
                                <Table.Td>
                                  <Group gap={4} justify="flex-end" wrap="nowrap">
                                    <Button
                                      size="compact-xs"
                                      variant="subtle"
                                      color="ptbInfo"
                                      leftSection={<Info size={12} />}
                                      onClick={() => setPreviewItemId(item.shopItemId)}
                                    >
                                      Preview
                                    </Button>
                                    {item.canSell && (
                                      <Button
                                        size="compact-xs"
                                        variant="subtle"
                                        onClick={() => setConfirmSell(item)}
                                      >
                                        Sell ({item.sellPrice}g)
                                      </Button>
                                    )}
                                    {item.repairCost > 0 && (
                                      <Button
                                        size="compact-xs"
                                        variant="subtle"
                                        color="ptbWarning"
                                        disabled={userGold < item.repairCost}
                                        onClick={() => setConfirmRepair(item)}
                                      >
                                        Repair ({item.repairCost}g)
                                      </Button>
                                    )}
                                    {!item.isEquipped && !isDepleted ? (
                                      <Button
                                        size="compact-xs"
                                        variant="subtle"
                                        color="ptbSuccess"
                                        loading={equipMutation.isPending}
                                        onClick={() => equipMutation.mutate(item.id)}
                                      >
                                        Equip
                                      </Button>
                                    ) : item.isEquipped ? (
                                      <Button
                                        size="compact-xs"
                                        variant="subtle"
                                        color="ptbError"
                                        loading={unequipMutation.isPending}
                                        onClick={() => unequipMutation.mutate(item.id)}
                                      >
                                        Unequip
                                      </Button>
                                    ) : null}
                                  </Group>
                                </Table.Td>
                              </Table.Tr>
                            );
                          })}
                        </Table.Tbody>
                      </Table>
                    </Table.ScrollContainer>
                      </Box>
                    </>
                  )}
                </Stack>
              </Tabs.Panel>
            </Tabs>
          </Card>
        )}
      </Stack>

      <Modal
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
        ) : catchRatesQuery.isError ? (
          <Alert color="ptbError">
            {catchRatesQuery.error instanceof Error ? catchRatesQuery.error.message : 'Unable to load catch rates.'}
          </Alert>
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

      <Modal opened={Boolean(confirmSell)} onClose={() => setConfirmSell(null)} title="Confirm Sale" centered>
        {confirmSell && (
          <Stack gap="md">
            <Text size="sm">
              Are you sure you want to sell <strong>{confirmSell.name}</strong> for{' '}
              <strong>{confirmSell.sellPrice.toLocaleString()} gold</strong>? This action cannot be undone.
            </Text>
            <Group justify="flex-end">
              <Button variant="default" onClick={() => setConfirmSell(null)}>Cancel</Button>
              <Button
                color="ptbError"
                loading={sellMutation.isPending}
                onClick={() => sellMutation.mutate(confirmSell.id)}
              >
                Sell
              </Button>
            </Group>
          </Stack>
        )}
      </Modal>

      <Modal opened={Boolean(confirmRepair)} onClose={() => setConfirmRepair(null)} title="Confirm Repair" centered>
        {confirmRepair && (
          <Stack gap="md">
            <Text size="sm">
              Repair <strong>{confirmRepair.name}</strong> to 100% durability for{' '}
              <strong>{confirmRepair.repairCost.toLocaleString()} gold</strong>?
            </Text>
            <Group justify="flex-end">
              <Button variant="default" onClick={() => setConfirmRepair(null)}>Cancel</Button>
              <Button
                color="ptbWarning"
                loading={repairMutation.isPending}
                onClick={() => repairMutation.mutate(confirmRepair.id)}
              >
                Repair
              </Button>
            </Group>
          </Stack>
        )}
      </Modal>

      <Modal opened={confirmRepairAll} onClose={() => setConfirmRepairAll(false)} title="Confirm Repair All" centered>
        <Stack gap="md">
          <Text size="sm">
            Repair all equipped gear for <strong>{totalEquippedRepairCost.toLocaleString()} gold</strong>?
          </Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setConfirmRepairAll(false)}>Cancel</Button>
            <Button
              color="ptbWarning"
              loading={repairAllMutation.isPending}
              onClick={() => repairAllMutation.mutate()}
            >
              Repair All
            </Button>
          </Group>
        </Stack>
      </Modal>
    </Container>
  );
}
