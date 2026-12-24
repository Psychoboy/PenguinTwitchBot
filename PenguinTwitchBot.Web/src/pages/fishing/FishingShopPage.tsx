import {
  Alert,
  Badge,
  Box,
  Button,
  Card,
  Container,
  Group,
  NumberInput,
  Paper,
  Progress,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Backpack,
  Coins,
  Info,
  Lock,
  LogIn,
  RefreshCw,
  Search,
  ShoppingCart,
  ArrowDown,
  ArrowLeftRight,
  ArrowUp,
  CircleCheck,
  Sparkles,
  Zap,
} from 'lucide-react';
import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  equipFishingItem,
  fetchFishingShop,
  purchaseFishingItem,
  sellFishingItem,
  unequipFishingItem,
  type FishingOwnedItemDto,
  type FishingShopItemDto,
} from '../../api/fishingApi';
import { useAppBootstrap } from '../../hooks/useAppBootstrap';
import { FishingNavBar } from './FishingNavBar';
import { ItemPreviewModal } from './ItemPreviewModal';
import { compareTierToEquipped, formatLocalDate, getTierColor, type TierComparison } from './fishingHelpers';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../components/QueryErrorAlert';

const SLOT_OPTIONS = [
  { value: '', label: 'All Slots' },
  { value: 'Rod', label: 'Rod' },
  { value: 'Reel', label: 'Reel' },
  { value: 'Line', label: 'Line' },
  { value: 'Lure', label: 'Lure' },
  { value: 'Bait', label: 'Bait' },
  { value: 'Hook', label: 'Hook' },
  { value: 'TackleBox', label: 'Tackle Box' },
  { value: 'Net', label: 'Net' },
  { value: 'Special', label: 'Special' },
];

const BOOST_OPTIONS = [
  { value: '', label: 'All Types' },
  { value: 'GeneralRarityBoost', label: 'Rarity Boost' },
  { value: 'StarBoost', label: 'Star Boost' },
  { value: 'WeightBoost', label: 'Weight Boost' },
  { value: 'SpecificFishBoost', label: 'Fish-Specific' },
  { value: 'SpecificCategoryBoost', label: 'Category-Specific' },
  { value: 'ExtraCatchChance', label: 'Extra Catch' },
  { value: 'PredatorChance', label: 'Predator' },
];

const ITEM_TYPE_OPTIONS = [
  { value: '', label: 'All Items' },
  { value: 'durability', label: 'Has Durability' },
  { value: 'unbreakable', label: 'Unbreakable Gear' },
  { value: 'consumable', label: 'Consumables (Uses)' },
  { value: 'unlimited', label: 'Standard Unlimited' },
];

type OwnedSort = 'newest' | 'oldest' | 'tier' | 'name';

export function FishingShopPage() {
  const queryClient = useQueryClient();
  const { isAuthenticated, isLoading: authLoading } = useAppBootstrap();

  const [filterSlot, setFilterSlot] = useState('');
  const [filterBoost, setFilterBoost] = useState('');
  const [filterItemType, setFilterItemType] = useState('');
  const [searchInput, setSearchInput] = useState('');
  const [debouncedSearch] = useDebouncedValue(searchInput, 300);
  const [canAffordOnly, setCanAffordOnly] = useState(false);
  const [upgradesOnly, setUpgradesOnly] = useState(false);
  const [quantities, setQuantities] = useState<Record<string, number>>({});
  const [ownedSort, setOwnedSort] = useState<OwnedSort>('newest');
  const [previewItemId, setPreviewItemId] = useState<string | null>(null);
  const [confirmBuy, setConfirmBuy] = useState<{ item: FishingShopItemDto; quantity: number } | null>(null);
  const [confirmSell, setConfirmSell] = useState<FishingOwnedItemDto | null>(null);

  const shopQuery = useQuery({
    queryKey: ['fishing-shop'],
    queryFn: ({ signal }) => fetchFishingShop(signal),
    enabled: isAuthenticated,
  });

  const invalidateAll = () => {
    void queryClient.invalidateQueries({ queryKey: ['fishing-shop'] });
    void queryClient.invalidateQueries({ queryKey: ['fishing-inventory'] });
    void queryClient.invalidateQueries({ queryKey: ['fishing-status'] });
  };

  const purchaseMutation = useMutation({
    mutationFn: ({ id, quantity, equip }: { id: string; quantity: number; equip: boolean }) =>
      purchaseFishingItem(id, quantity, equip),
    onSuccess: (res) => {
      setConfirmBuy(null);
      notifications.show({ title: 'Purchase Complete', message: res.message, color: 'ptbSuccess' });
      invalidateAll();
    },
    onError: (err) => {
      notifications.show({
        title: 'Purchase Failed',
        message: err instanceof Error ? err.message : 'Unable to purchase item.',
        color: 'ptbError',
      });
    },
  });

  const equipMutation = useMutation({
    mutationFn: (id: string) => equipFishingItem(id),
    onSuccess: (res) => {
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
      notifications.show({ title: 'Item Sold', message: res.message, color: 'ptbSuccess' });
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

  const data = shopQuery.data;
  const userGold = data?.userGold ?? 0;

  const equippedBySlot = useMemo(() => {
    const map = new Map<string, FishingOwnedItemDto>();
    for (const owned of data?.ownedItems ?? []) {
      if (owned.isEquipped && owned.equipmentSlot) {
        map.set(owned.equipmentSlot, owned);
      }
    }
    return map;
  }, [data?.ownedItems]);

  const filteredItems = useMemo(() => {
    const term = debouncedSearch.trim().toLowerCase();
    return (data?.items ?? []).filter((item) => {
      if (filterSlot && item.equipmentSlot !== filterSlot) return false;
      if (filterBoost && !item.boosts.some((b) => b.boostType === filterBoost)) return false;
      if (filterItemType === 'durability' && item.maxDurability == null) return false;
      if (filterItemType === 'unbreakable' && !item.disableBreaking) return false;
      if (filterItemType === 'consumable' && item.maxUses == null) return false;
      if (filterItemType === 'unlimited' && (item.maxUses != null || item.maxDurability != null || item.disableBreaking)) return false;
      if (canAffordOnly && item.cost > userGold) return false;
      if (upgradesOnly) {
        const eq = item.equipmentSlot ? equippedBySlot.get(item.equipmentSlot) : undefined;
        if (eq && compareTierToEquipped(item, eq, eq.shopItemId === item.id) !== 'Upgrade') return false;
      }
      if (term) {
        const hay = `${item.name} ${item.description ?? ''} ${item.targetFishName ?? ''} ${item.targetCategory ?? ''}`.toLowerCase();
        if (!hay.includes(term)) return false;
      }
      return true;
    });
  }, [data?.items, filterSlot, filterBoost, filterItemType, debouncedSearch, canAffordOnly, upgradesOnly, userGold, equippedBySlot]);

  const sortedOwned = useMemo(() => {
    const list = [...(data?.ownedItems ?? [])];
    list.sort((a, b) => {
      switch (ownedSort) {
        case 'oldest':
          return a.purchasedAtUtc.localeCompare(b.purchasedAtUtc);
        case 'tier':
          return b.tierValue - a.tierValue || a.name.localeCompare(b.name);
        case 'name':
          return a.name.localeCompare(b.name);
        default:
          return b.purchasedAtUtc.localeCompare(a.purchasedAtUtc);
      }
    });
    return list;
  }, [data?.ownedItems, ownedSort]);

  if (!authLoading && !isAuthenticated) {
    return (
      <Container size="sm" py="xl">
        <Card withBorder className="ptb-surface" padding="lg">
          <Stack align="center" gap="md">
            <Lock size={32} color="var(--ptb-primary)" />
            <Title order={3}>Sign In Required</Title>
            <Text size="sm" c="dimmed" ta="center">
              Sign in with Twitch to browse the Fishing Shop and purchase gear.
            </Text>
            <Button component="a" href="/signin?r=%2Ffishing%2Fshop" leftSection={<LogIn size={16} />}>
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
        <FishingNavBar activeTab="shop" onDataChanged={() => void shopQuery.refetch()} />

        <Group justify="center" gap="xs">
          <ShoppingCart size={26} color="var(--ptb-primary)" />
          <Title order={2}>Fishing Shop</Title>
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
                loading={shopQuery.isFetching}
                onClick={() => void shopQuery.refetch()}
              >
                Refresh
              </Button>
              <Button component={Link} to="/fishing/inventory" size="xs" leftSection={<Backpack size={14} />}>
                View Inventory
              </Button>
            </Group>
          </Group>
        </Paper>

        {shopQuery.isLoading ? (
          <Stack gap="sm">
            <Skeleton height={110} />
            <Skeleton height={280} />
          </Stack>
        ) : shopQuery.isError && !shopQuery.data ? (
          <QueryErrorAlert title="Could not load shop" error={shopQuery.error} onRetry={() => void shopQuery.refetch()} />
        ) : !data?.featureEnabled ? (
          <Alert color="ptbWarning">Fishing is currently disabled by the streamer.</Alert>
        ) : (
          <>
            <Paper withBorder className="ptb-surface" p="sm" radius="md">
              <Stack gap="sm">
                <SimpleGrid cols={{ base: 1, sm: 2, md: 4 }} spacing="sm">
                  <Select
                    label="Equipment Slot"
                    size="xs"
                    data={SLOT_OPTIONS}
                    value={filterSlot}
                    onChange={(v) => setFilterSlot(v ?? '')}
                  />
                  <Select
                    label="Boost Type"
                    size="xs"
                    data={BOOST_OPTIONS}
                    value={filterBoost}
                    onChange={(v) => setFilterBoost(v ?? '')}
                  />
                  <Select
                    label="Item Type"
                    size="xs"
                    data={ITEM_TYPE_OPTIONS}
                    value={filterItemType}
                    onChange={(v) => setFilterItemType(v ?? '')}
                  />
                  <TextInput
                    label="Search"
                    size="xs"
                    placeholder="Item or target fish..."
                    leftSection={<Search size={14} />}
                    value={searchInput}
                    onChange={(e) => setSearchInput(e.currentTarget.value)}
                  />
                </SimpleGrid>
                <Group gap="md" wrap="wrap">
                  <Switch
                    size="xs"
                    checked={canAffordOnly}
                    onChange={(e) => setCanAffordOnly(e.currentTarget.checked)}
                    label="Can Afford Only"
                  />
                  <Switch
                    size="xs"
                    checked={upgradesOnly}
                    onChange={(e) => setUpgradesOnly(e.currentTarget.checked)}
                    label="Upgrades Only"
                  />
                </Group>
              </Stack>
            </Paper>

            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Title order={4}>Available Items ({filteredItems.length})</Title>
                {filteredItems.length === 0 ? (
                  <Alert color="ptbInfo">No shop items match your current filters.</Alert>
                ) : (
                  <>
                    <Stack gap="sm" hiddenFrom="md">
                      {filteredItems.map((item) => {
                        const qty = item.maxUses != null ? (quantities[item.id] ?? 1) : 1;
                        const totalCost = item.cost * qty;
                        const cannotAfford = userGold < totalCost;
                        const equippedInSlot = item.equipmentSlot ? equippedBySlot.get(item.equipmentSlot) : undefined;
                        const comparison = compareTierToEquipped(item, equippedInSlot, equippedInSlot?.shopItemId === item.id);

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
                                    {comparison && <TierComparisonBadge comparison={comparison} />}
                                  </Group>
                                </div>
                                <Text fw={700} size="sm" style={{ color: 'var(--ptb-warning)', flexShrink: 0 }}>
                                  {item.cost.toLocaleString()}g
                                </Text>
                              </Group>

                              {item.description && (
                                <Text size="xs" c="dimmed">{item.description}</Text>
                              )}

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
                                {item.maxDurability != null ? (
                                  <Badge size="xs" variant="outline" color="ptbInfo">
                                    {item.maxDurability} Dur (-{item.durabilityLossPerUse ?? 1}/use)
                                  </Badge>
                                ) : item.disableBreaking ? (
                                  <Badge size="xs" variant="outline" color="ptbSuccess">Unbreakable</Badge>
                                ) : item.maxUses != null ? (
                                  <Badge size="xs" variant="outline" color="ptbWarning">{item.maxUses} uses</Badge>
                                ) : null}
                              </Group>

                              {item.targetFishName && (
                                <Text size="xs" c="dimmed">Targets: <strong>{item.targetFishName}</strong></Text>
                              )}
                              {item.targetCategory && (
                                <Text size="xs" c="dimmed">Category: <strong>{item.targetCategory}</strong></Text>
                              )}

                              <Group gap="xs" wrap="wrap" pt={4}>
                                {item.maxUses != null && (
                                  <NumberInput
                                    size="xs"
                                    w={68}
                                    min={1}
                                    max={99}
                                    allowDecimal={false}
                                    value={qty}
                                    onChange={(v) =>
                                      setQuantities((prev) => ({
                                        ...prev,
                                        [item.id]: typeof v === 'number' && v >= 1 ? Math.trunc(v) : 1,
                                      }))
                                    }
                                    aria-label={`Quantity for ${item.name}`}
                                  />
                                )}
                                <Button
                                  size="xs"
                                  variant="outline"
                                  color="ptbInfo"
                                  leftSection={<Info size={12} />}
                                  onClick={() => setPreviewItemId(item.id)}
                                >
                                  Preview
                                </Button>
                                <Button
                                  size="xs"
                                  disabled={cannotAfford || purchaseMutation.isPending}
                                  onClick={() => setConfirmBuy({ item, quantity: qty })}
                                >
                                  {cannotAfford ? 'Need Gold' : 'Buy'}
                                </Button>
                                {item.equipmentSlot && (
                                  <Button
                                    size="xs"
                                    color="ptbSuccess"
                                    leftSection={<Zap size={12} />}
                                    disabled={cannotAfford || purchaseMutation.isPending}
                                    onClick={() =>
                                      purchaseMutation.mutate({ id: item.id, quantity: qty, equip: true })
                                    }
                                  >
                                    Buy &amp; Equip
                                  </Button>
                                )}
                              </Group>
                            </Stack>
                          </Paper>
                        );
                      })}
                    </Stack>

                    <Box visibleFrom="md">
                      <Table.ScrollContainer minWidth={820}>
                        <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                      <Table.Thead>
                        <Table.Tr>
                          <Table.Th>Item</Table.Th>
                          <Table.Th>Slot</Table.Th>
                          <Table.Th>Boost / Effect</Table.Th>
                          <Table.Th>Durability / Uses</Table.Th>
                          <Table.Th>Cost</Table.Th>
                          <Table.Th ta="right">Actions</Table.Th>
                        </Table.Tr>
                      </Table.Thead>
                      <Table.Tbody>
                        {filteredItems.map((item) => {
                          const qty = item.maxUses != null ? (quantities[item.id] ?? 1) : 1;
                          const totalCost = item.cost * qty;
                          const cannotAfford = userGold < totalCost;
                          const equippedInSlot = item.equipmentSlot ? equippedBySlot.get(item.equipmentSlot) : undefined;
                          const comparison = compareTierToEquipped(item, equippedInSlot, equippedInSlot?.shopItemId === item.id);

                          return (
                            <Table.Tr key={item.id}>
                              <Table.Td>
                                <Stack gap={2}>
                                  <Group gap={6} wrap="wrap">
                                    <Text fw={600} size="sm">{item.name}</Text>
                                    {item.maxUses == null && (
                                      <Badge size="xs" color={getTierColor(item.tier)} variant="light">
                                        {item.tier}
                                      </Badge>
                                    )}
                                    {comparison && <TierComparisonBadge comparison={comparison} />}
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
                                <Stack gap={4}>
                                  <Group gap={4} wrap="wrap">
                                    {item.boosts.map((b, idx) => (
                                      <Badge
                                        key={idx}
                                        size="xs"
                                        variant="outline"
                                        color={b.amount < 0 ? 'ptbError' : 'ptbSuccess'}
                                      >
                                        {b.boostTypeDisplay} {b.formattedPercent}
                                      </Badge>
                                    ))}
                                  </Group>
                                  {item.targetFishName && (
                                    <Text size="xs" c="dimmed">Targets: <strong>{item.targetFishName}</strong></Text>
                                  )}
                                  {item.targetCategory && (
                                    <Text size="xs" c="dimmed">Category: <strong>{item.targetCategory}</strong></Text>
                                  )}
                                </Stack>
                              </Table.Td>
                              <Table.Td>
                                {item.maxDurability != null ? (
                                  <Stack gap={0}>
                                    <Badge size="xs" variant="outline" color="ptbInfo">
                                      {item.maxDurability} Durability
                                    </Badge>
                                    <Text size="xs" c="dimmed">-{item.durabilityLossPerUse ?? 1}/use</Text>
                                  </Stack>
                                ) : item.disableBreaking ? (
                                  <Badge size="xs" variant="outline" color="ptbSuccess">Unbreakable</Badge>
                                ) : item.maxUses != null ? (
                                  <Badge size="xs" variant="outline" color="ptbWarning">{item.maxUses} uses</Badge>
                                ) : (
                                  <Text size="xs" c="dimmed">Standard</Text>
                                )}
                              </Table.Td>
                              <Table.Td>
                                <Text fw={700} size="sm" style={{ color: 'var(--ptb-warning)' }}>
                                  {item.cost.toLocaleString()}g
                                </Text>
                              </Table.Td>
                              <Table.Td>
                                <Group gap={6} justify="flex-end" wrap="nowrap">
                                  {item.maxUses != null && (
                                    <NumberInput
                                      size="xs"
                                      w={64}
                                      min={1}
                                      max={99}
                                      allowDecimal={false}
                                      value={qty}
                                      onChange={(v) =>
                                        setQuantities((prev) => ({
                                          ...prev,
                                          [item.id]: typeof v === 'number' && v >= 1 ? Math.trunc(v) : 1,
                                        }))
                                      }
                                      aria-label={`Quantity for ${item.name}`}
                                    />
                                  )}
                                  <Button
                                    size="compact-xs"
                                    variant="outline"
                                    color="ptbInfo"
                                    leftSection={<Info size={12} />}
                                    onClick={() => setPreviewItemId(item.id)}
                                  >
                                    Preview
                                  </Button>
                                  <Button
                                    size="compact-xs"
                                    disabled={cannotAfford || purchaseMutation.isPending}
                                    onClick={() => setConfirmBuy({ item, quantity: qty })}
                                  >
                                    {cannotAfford ? 'Need Gold' : 'Buy'}
                                  </Button>
                                  {item.equipmentSlot && (
                                    <Button
                                      size="compact-xs"
                                      color="ptbSuccess"
                                      leftSection={<Zap size={12} />}
                                      disabled={cannotAfford || purchaseMutation.isPending}
                                      onClick={() =>
                                        purchaseMutation.mutate({ id: item.id, quantity: qty, equip: true })
                                      }
                                    >
                                      Buy &amp; Equip
                                    </Button>
                                  )}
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
            </Card>

            {sortedOwned.length > 0 && (
              <Card withBorder className="ptb-surface" padding="md">
                <Stack gap="sm">
                  <Group justify="space-between" align="center" wrap="wrap">
                    <Title order={4}>Your Items ({sortedOwned.length})</Title>
                    <Select
                      size="xs"
                      w={200}
                      value={ownedSort}
                      onChange={(v) => setOwnedSort((v as OwnedSort) ?? 'newest')}
                      data={[
                        { value: 'newest', label: 'Newest Purchase' },
                        { value: 'oldest', label: 'Oldest Purchase' },
                        { value: 'tier', label: 'Tier: High to Low' },
                        { value: 'name', label: 'Name (A-Z)' },
                      ]}
                      aria-label="Sort your items"
                    />
                  </Group>
                  <Table.ScrollContainer minWidth={760}>
                    <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                      <Table.Thead>
                        <Table.Tr>
                          <Table.Th>Item</Table.Th>
                          <Table.Th>Slot</Table.Th>
                          <Table.Th>Durability / Uses</Table.Th>
                          <Table.Th>Status</Table.Th>
                          <Table.Th>Purchased</Table.Th>
                          <Table.Th ta="right">Actions</Table.Th>
                        </Table.Tr>
                      </Table.Thead>
                      <Table.Tbody>
                        {sortedOwned.map((owned) => {
                          const isDepleted = owned.maxUses != null && owned.remainingUses === 0;
                          const durPct =
                            owned.maxDurability != null && owned.maxDurability > 0
                              ? Math.round(((owned.currentDurability ?? owned.maxDurability) / owned.maxDurability) * 100)
                              : null;
                          const ownedComparison = compareTierToEquipped(
                            owned,
                            owned.equipmentSlot ? equippedBySlot.get(owned.equipmentSlot) : undefined,
                            owned.isEquipped,
                          );

                          return (
                            <Table.Tr key={owned.id}>
                              <Table.Td>
                                <Group gap={6}>
                                  <Text fw={600} size="sm">{owned.name}</Text>
                                  {owned.maxUses == null && (
                                    <Badge size="xs" color={getTierColor(owned.tier)} variant="light">
                                      {owned.tier}
                                    </Badge>
                                  )}
                                  {ownedComparison && <TierComparisonBadge comparison={ownedComparison} />}
                                </Group>
                              </Table.Td>
                              <Table.Td>
                                <Badge size="xs" variant="light" color={owned.equipmentSlot ? 'ptbSecondary' : 'gray'}>
                                  {owned.equipmentSlot ?? 'Permanent'}
                                </Badge>
                              </Table.Td>
                              <Table.Td>
                                {durPct !== null ? (
                                  <Stack gap={2} maw={120}>
                                    <Text size="xs" c="dimmed">
                                      {(owned.currentDurability ?? owned.maxDurability ?? 0).toFixed(1)} / {owned.maxDurability} ({durPct}%)
                                    </Text>
                                    <Progress
                                      value={durPct}
                                      size="xs"
                                      color={owned.isBroken ? 'ptbError' : durPct < 30 ? 'ptbWarning' : 'ptbSuccess'}
                                    />
                                  </Stack>
                                ) : owned.disableBreaking ? (
                                  <Badge size="xs" variant="outline" color="ptbSuccess">Unbreakable</Badge>
                                ) : owned.remainingUses >= 0 ? (
                                  <Text size="xs">{owned.remainingUses} / {owned.maxUses ?? 0}</Text>
                                ) : (
                                  <Text size="xs" style={{ color: 'var(--ptb-success)' }}>Unlimited</Text>
                                )}
                              </Table.Td>
                              <Table.Td>
                                {owned.isBroken ? (
                                  <Badge size="xs" color="ptbError">Broken</Badge>
                                ) : owned.isEquipped ? (
                                  <Badge size="xs" color="ptbSuccess">Equipped</Badge>
                                ) : isDepleted ? (
                                  <Badge size="xs" color="ptbError" variant="light">Depleted</Badge>
                                ) : (
                                  <Badge size="xs" color="gray" variant="light">In Bag</Badge>
                                )}
                              </Table.Td>
                              <Table.Td><Text size="xs" c="dimmed">{formatLocalDate(owned.purchasedAtUtc)}</Text></Table.Td>
                              <Table.Td>
                                <Group gap={6} justify="flex-end">
                                  {isDepleted ? (
                                    <Text size="xs" c="dimmed">Depleted</Text>
                                  ) : owned.isEquipped ? (
                                    <Button
                                      size="compact-xs"
                                      variant="subtle"
                                      color="ptbError"
                                      loading={unequipMutation.isPending}
                                      onClick={() => unequipMutation.mutate(owned.id)}
                                    >
                                      Unequip
                                    </Button>
                                  ) : (
                                    <>
                                      {owned.canSell && (
                                        <Button
                                          size="compact-xs"
                                          variant="subtle"
                                          color="ptbInfo"
                                          onClick={() => setConfirmSell(owned)}
                                        >
                                          Sell ({owned.sellPrice}g)
                                        </Button>
                                      )}
                                      <Button
                                        size="compact-xs"
                                        variant="subtle"
                                        color="ptbSuccess"
                                        loading={equipMutation.isPending}
                                        onClick={() => equipMutation.mutate(owned.id)}
                                      >
                                        Equip
                                      </Button>
                                    </>
                                  )}
                                </Group>
                              </Table.Td>
                            </Table.Tr>
                          );
                        })}
                      </Table.Tbody>
                    </Table>
                  </Table.ScrollContainer>
                </Stack>
              </Card>
            )}
          </>
        )}
      </Stack>

      <ItemPreviewModal shopItemId={previewItemId} onClose={() => setPreviewItemId(null)} />

      <ConfirmDialog
        opened={Boolean(confirmBuy)}
        title="Confirm Purchase"
        message={<>Buy {confirmBuy?.quantity} {confirmBuy?.item.name} {confirmBuy?.quantity === 1 ? 'item' : 'items'} for <strong>{((confirmBuy?.item.cost ?? 0) * (confirmBuy?.quantity ?? 0)).toLocaleString()} gold</strong>?</>}
        confirmLabel="Buy"
        confirmColor="ptbPrimary"
        pending={purchaseMutation.isPending}
        onConfirm={() =>
          confirmBuy &&
          purchaseMutation.mutate({
            id: confirmBuy.item.id,
            quantity: confirmBuy.quantity,
            equip: false,
          })
        }
        onClose={() => setConfirmBuy(null)}
      />

      <ConfirmDialog
        opened={Boolean(confirmSell)}
        title="Confirm Sale"
        message={<>Are you sure you want to sell <strong>{confirmSell?.name}</strong> for <strong>{confirmSell?.sellPrice.toLocaleString()} gold</strong>? This action cannot be undone.</>}
        confirmLabel="Sell"
        pending={sellMutation.isPending}
        onConfirm={() => confirmSell && sellMutation.mutate(confirmSell.id)}
        onClose={() => setConfirmSell(null)}
      />
    </Container>
  );
}

const TIER_COMPARISON_STYLE: Record<TierComparison, { color: string; icon: React.ReactNode }> = {
  New: { color: 'ptbInfo', icon: <Sparkles size={10} /> },
  Equipped: { color: 'ptbSuccess', icon: <CircleCheck size={10} /> },
  Upgrade: { color: 'ptbSuccess', icon: <ArrowUp size={10} /> },
  Downgrade: { color: 'ptbError', icon: <ArrowDown size={10} /> },
  Sidegrade: { color: 'gray', icon: <ArrowLeftRight size={10} /> },
};

function TierComparisonBadge({ comparison }: { comparison: TierComparison }) {
  const style = TIER_COMPARISON_STYLE[comparison];
  return (
    <Badge size="xs" variant="outline" color={style.color} leftSection={style.icon}>
      {comparison}
    </Badge>
  );
}
