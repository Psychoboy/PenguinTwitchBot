import {
  Alert,
  Badge,
  Box,
  Button,
  Card,
  Divider,
  Group,
  Menu,
  Paper,
  Progress,
  Select,
  SimpleGrid,
  Stack,
  Table,
  Text,
  TextInput,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { ArrowLeftRight, BarChart3, Bookmark, Info, Play, Plus, Save, Search, Trash2, Wrench } from 'lucide-react';
import { useMemo, useState } from 'react';
import type { FishingInventoryStateDto, FishingOwnedItemDto } from '../../api/fishingApi';
import { getTierColor } from './fishingHelpers';

interface FishingEquipmentTabProps {
  data: FishingInventoryStateDto;
  userGold: number;
  totalEquippedRepairCost: number;
  loadoutName: string;
  applyLoadoutPending: boolean;
  saveLoadoutPending: boolean;
  unequipPending: boolean;
  onLoadoutNameChange: (name: string) => void;
  onApplyLoadout: (loadoutId: string) => void;
  onDeleteLoadout: (loadoutId: string) => void;
  onSaveLoadout: (name: string) => void;
  onEquip: (itemId: string) => void;
  onUnequip: (itemId: string) => void;
  onRepair: (item: FishingOwnedItemDto) => void;
  onOpenEquipSlot: (slot: string) => void;
  onShowCatchRates: () => void;
  onRepairAll: () => void;
}

export function FishingEquipmentTab({
  data,
  userGold,
  totalEquippedRepairCost,
  loadoutName,
  applyLoadoutPending,
  saveLoadoutPending,
  unequipPending,
  onLoadoutNameChange,
  onApplyLoadout,
  onDeleteLoadout,
  onSaveLoadout,
  onEquip,
  onUnequip,
  onRepair,
  onOpenEquipSlot,
  onShowCatchRates,
  onRepairAll,
}: FishingEquipmentTabProps) {
  return (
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
                  loading={applyLoadoutPending}
                  onClick={() => onApplyLoadout(loadout.id)}
                >
                  {loadout.name}
                </Button>
                <Button
                  size="compact-xs"
                  variant="subtle"
                  color="ptbError"
                  onClick={() => onDeleteLoadout(loadout.id)}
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
              value={loadoutName}
              onChange={(e) => onLoadoutNameChange(e.currentTarget.value)}
            />
            <Button
              size="xs"
              color="ptbSecondary"
              leftSection={<Save size={14} />}
              loading={saveLoadoutPending}
              disabled={!loadoutName.trim() || Object.keys(data.equippedBySlot).length === 0}
              onClick={() => onSaveLoadout(loadoutName.trim())}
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
                          loading={unequipPending}
                          onClick={() => onUnequip(equipped.id)}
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
                                  onClick={() => onEquip(spare.id)}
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
                          onClick={() => onRepair(equipped)}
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
                      onClick={() => onOpenEquipSlot(slot)}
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
            onClick={onShowCatchRates}
          >
            View Current Catch Rates
          </Button>
          {totalEquippedRepairCost > 0 && (
            <Button
              color="ptbWarning"
              leftSection={<Wrench size={16} />}
              disabled={userGold < totalEquippedRepairCost}
              onClick={onRepairAll}
            >
              Repair All Equipped ({totalEquippedRepairCost.toLocaleString()}g)
            </Button>
          )}
        </Group>
      )}
    </Stack>
  );
}

interface FishingItemsTabProps {
  items: FishingOwnedItemDto[];
  slots: string[];
  userGold: number;
  equipPending: boolean;
  unequipPending: boolean;
  onPreview: (shopItemId: string) => void;
  onSell: (item: FishingOwnedItemDto) => void;
  onRepair: (item: FishingOwnedItemDto) => void;
  onEquip: (itemId: string) => void;
  onUnequip: (itemId: string) => void;
}

export function FishingItemsTab({
  items,
  slots,
  userGold,
  equipPending,
  unequipPending,
  onPreview,
  onSell,
  onRepair,
  onEquip,
  onUnequip,
}: FishingItemsTabProps) {
  const [filterSlot, setFilterSlot] = useState('');
  const [filterStatus, setFilterStatus] = useState('');
  const [searchInput, setSearchInput] = useState('');
  const [debouncedSearch] = useDebouncedValue(searchInput, 300);

  const filteredItems = useMemo(() => {
    const term = debouncedSearch.trim().toLowerCase();
    return items.filter((item) => {
      if (filterSlot && item.equipmentSlot !== filterSlot) return false;
      if (filterStatus === 'equipped' && !item.isEquipped) return false;
      if (filterStatus === 'unequipped' && item.isEquipped) return false;
      if (term) {
        const hay = `${item.name} ${item.description ?? ''} ${item.targetFishName ?? ''}`.toLowerCase();
        if (!hay.includes(term)) return false;
      }
      return true;
    });
  }, [items, filterSlot, filterStatus, debouncedSearch]);

  return (
    <Stack gap="md">
      <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
        <Select
          label="Equipment Slot"
          size="xs"
          value={filterSlot}
          onChange={(v) => setFilterSlot(v ?? '')}
          data={[
            { value: '', label: 'All Slots' },
            ...slots.map((s) => ({ value: s, label: s })),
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
          {items.length === 0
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
                        onClick={() => onPreview(item.shopItemId)}
                      >
                        Preview
                      </Button>
                      {item.canSell && (
                        <Button size="xs" variant="subtle" onClick={() => onSell(item)}>
                          Sell ({item.sellPrice}g)
                        </Button>
                      )}
                      {item.repairCost > 0 && (
                        <Button
                          size="xs"
                          variant="subtle"
                          color="ptbWarning"
                          disabled={userGold < item.repairCost}
                          onClick={() => onRepair(item)}
                        >
                          Repair ({item.repairCost}g)
                        </Button>
                      )}
                      {!item.isEquipped && !isDepleted ? (
                        <Button
                          size="xs"
                          variant="light"
                          color="ptbSuccess"
                          loading={equipPending}
                          onClick={() => onEquip(item.id)}
                        >
                          Equip
                        </Button>
                      ) : item.isEquipped ? (
                        <Button
                          size="xs"
                          variant="light"
                          color="ptbError"
                          loading={unequipPending}
                          onClick={() => onUnequip(item.id)}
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
                          onClick={() => onPreview(item.shopItemId)}
                        >
                          Preview
                        </Button>
                        {item.canSell && (
                          <Button
                            size="compact-xs"
                            variant="subtle"
                            onClick={() => onSell(item)}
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
                            onClick={() => onRepair(item)}
                          >
                            Repair ({item.repairCost}g)
                          </Button>
                        )}
                        {!item.isEquipped && !isDepleted ? (
                          <Button
                            size="compact-xs"
                            variant="subtle"
                            color="ptbSuccess"
                            loading={equipPending}
                            onClick={() => onEquip(item.id)}
                          >
                            Equip
                          </Button>
                        ) : item.isEquipped ? (
                          <Button
                            size="compact-xs"
                            variant="subtle"
                            color="ptbError"
                            loading={unequipPending}
                            onClick={() => onUnequip(item.id)}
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
  );
}
