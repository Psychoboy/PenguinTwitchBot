import {
  ActionIcon,
  Alert,
  Autocomplete,
  Badge,
  Button,
  Checkbox,
  Group,
  Modal,
  NumberInput,
  Paper,
  Radio,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Table,
  Text,
  Textarea,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import { Coins, DollarSign, Edit, Plus, Search, Sparkles, Trash2 } from 'lucide-react';
import { useMemo, useRef, useState } from 'react';
import {
  applyPriceMultiplier,
  applyRecommendedPrices,
  calculateRecommendedPrices,
  createShopItem,
  deleteShopItem,
  EQUIPMENT_SLOT_OPTIONS,
  FISHING_BOOST_TYPE_OPTIONS,
  formatBoostAmount,
  generateDefaultShopItems,
  getBoostTypeLabel,
  getEquipmentSlotLabel,
  updateShopItem,
  type FishingShopItemAdminDto,
  type FishTypeAdminDto,
} from '../../../api/fishingAdminApi';

interface FishingShopItemsTabProps {
  shopItems: FishingShopItemAdminDto[];
  fishTypes: FishTypeAdminDto[];
  onRefresh: () => void;
}

interface ShopItemDraft {
  id: string | null;
  name: string;
  description: string;
  cost: number | string;
  boostType: number;
  boostAmount: number | string;
  boostType2: number | null;
  boostAmount2: number | string;
  boostType3: number | null;
  boostAmount3: number | string;
  targetFishTypeId: string | null;
  targetCategory: string;
  equipmentSlot: number | null;
  hasMaxUses: boolean;
  maxUses: number | string;
  disableBreaking: boolean;
  hasDurability: boolean;
  maxDurability: number | string;
  durabilityLossPerUse: number | string;
  isAdminOnly: boolean;
  enabled: boolean;
}

export function FishingShopItemsTab({
  shopItems,
  fishTypes,
  onRefresh,
}: FishingShopItemsTabProps) {
  const [filterSlot, setFilterSlot] = useState<string>('All');
  const [filterBoost, setFilterBoost] = useState<string>('');
  const [filterConsumable, setFilterConsumable] = useState<string>('');
  const [search, setSearch] = useState('');
  const [updateExistingDefaults, setUpdateExistingDefaults] = useState(false);

  const [draft, setDraft] = useState<ShopItemDraft | null>(null);
  const [deleteTarget, setDeleteTarget] = useState<FishingShopItemAdminDto | null>(null);

  // Price update modal
  const [priceModalOpen, setPriceModalOpen] = useState(false);
  const [priceMode, setPriceMode] = useState<'recommended' | 'multiplier'>('recommended');
  const [targetWeeks, setTargetWeeks] = useState<number | string>(26);
  const [recommendedPrices, setRecommendedPrices] = useState<Record<string, number> | null>(null);
  const pricingSeqRef = useRef(0);
  const invalidateRecommendations = () => {
    pricingSeqRef.current += 1;
    setRecommendedPrices(null);
  };
  const [multiplier, setMultiplier] = useState<number | string>(2.0);
  const [permanentOnly, setPermanentOnly] = useState(true);
  const [specificSlot, setSpecificSlot] = useState<string>('');

  const editorSessionRef = useRef(0);
  const draftRevRef = useRef(0);

  const allCategories = useMemo(() => {
    const set = new Set<string>();
    for (const f of fishTypes) {
      for (const c of f.categories) {
        if (c.trim()) set.add(c.trim());
      }
    }
    return Array.from(set).sort((a, b) => a.localeCompare(b));
  }, [fishTypes]);

  const fishNameById = useMemo(
    () => new Map(fishTypes.map((f) => [f.id.toLowerCase(), f.name])),
    [fishTypes],
  );

  const filteredItems = useMemo(() => {
    const q = search.trim().toLowerCase();
    return [...shopItems]
      .sort((a, b) => a.name.localeCompare(b.name, undefined, { sensitivity: 'base' }))
      .filter((item) => {
        if (filterSlot === 'Permanent' && item.equipmentSlot != null) return false;
        if (filterSlot !== 'All' && filterSlot !== 'Permanent') {
          if (String(item.equipmentSlot ?? '') !== filterSlot) return false;
        }
        if (filterBoost) {
          const b = Number.parseInt(filterBoost, 10);
          if (item.boostType !== b && item.boostType2 !== b && item.boostType3 !== b) {
            return false;
          }
        }
        if (filterConsumable === 'limited' && item.maxUses == null) return false;
        if (filterConsumable === 'unlimited' && item.maxUses != null) return false;
        if (!q) return true;
        const targetFishName = item.targetFishTypeId
          ? fishNameById.get(item.targetFishTypeId.toLowerCase()) ?? ''
          : '';
        return (
          item.name.toLowerCase().includes(q) ||
          item.description.toLowerCase().includes(q) ||
          (item.targetCategory ?? '').toLowerCase().includes(q) ||
          targetFishName.toLowerCase().includes(q)
        );
      });
  }, [shopItems, filterSlot, filterBoost, filterConsumable, search, fishNameById]);

  const closeModal = () => {
    editorSessionRef.current += 1;
    setDraft(null);
  };

  const openCreate = () => {
    editorSessionRef.current += 1;
    draftRevRef.current += 1;
    setDraft({
      id: null,
      name: '',
      description: '',
      cost: 100,
      boostType: 0,
      boostAmount: 0.05,
      boostType2: null,
      boostAmount2: 0.05,
      boostType3: null,
      boostAmount3: 0.05,
      targetFishTypeId: null,
      targetCategory: '',
      equipmentSlot: null,
      hasMaxUses: false,
      maxUses: 10,
      disableBreaking: false,
      hasDurability: false,
      maxDurability: 100,
      durabilityLossPerUse: 1.0,
      isAdminOnly: false,
      enabled: true,
    });
  };

  const openEdit = (item: FishingShopItemAdminDto) => {
    editorSessionRef.current += 1;
    draftRevRef.current += 1;
    setDraft({
      id: item.id,
      name: item.name,
      description: item.description,
      cost: item.cost,
      boostType: item.boostType,
      boostAmount: item.boostAmount,
      boostType2: item.boostType2 ?? null,
      boostAmount2: item.boostAmount2 ?? 0.05,
      boostType3: item.boostType3 ?? null,
      boostAmount3: item.boostAmount3 ?? 0.05,
      targetFishTypeId: item.targetFishTypeId ?? null,
      targetCategory: item.targetCategory ?? '',
      equipmentSlot: item.equipmentSlot ?? null,
      hasMaxUses: item.maxUses != null,
      maxUses: item.maxUses ?? 10,
      disableBreaking: item.disableBreaking,
      hasDurability: item.maxDurability != null,
      maxDurability: item.maxDurability ?? 100,
      durabilityLossPerUse: item.durabilityLossPerUse ?? 1.0,
      isAdminOnly: item.isAdminOnly,
      enabled: item.enabled,
    });
  };

  const patchDraft = (patch: Partial<ShopItemDraft>) => {
    draftRevRef.current += 1;
    setDraft((prev) => (prev ? { ...prev, ...patch } : prev));
  };

  const usesSpecificFish = (d: ShopItemDraft) =>
    d.boostType === 1 || d.boostType2 === 1 || d.boostType3 === 1;
  const usesSpecificCategory = (d: ShopItemDraft) =>
    d.boostType === 4 || d.boostType2 === 4 || d.boostType3 === 4;

  const parseNum = (v: number | string, fallback: number) => {
    if (typeof v === 'number' && Number.isFinite(v)) return v;
    const parsed = Number.parseFloat(String(v));
    return Number.isFinite(parsed) ? parsed : fallback;
  };

  const saveMutation = useMutation({
    mutationFn: (vars: { snapshot: ShopItemDraft; sessionId: number; draftRev: number }) => {
      const s = vars.snapshot;
      const payload: Omit<FishingShopItemAdminDto, 'id'> = {
        name: s.name.trim(),
        description: s.description.trim(),
        cost: Math.max(1, Math.round(parseNum(s.cost, 100))),
        boostType: s.boostType,
        boostAmount: parseNum(s.boostAmount, 0.05),
        boostType2: s.boostType2,
        boostAmount2: s.boostType2 != null ? parseNum(s.boostAmount2, 0.05) : null,
        boostType3: s.boostType3,
        boostAmount3: s.boostType3 != null ? parseNum(s.boostAmount3, 0.05) : null,
        targetFishTypeId: usesSpecificFish(s) ? s.targetFishTypeId : null,
        targetCategory: usesSpecificCategory(s) ? s.targetCategory.trim() || null : null,
        equipmentSlot: s.equipmentSlot,
        maxUses: s.hasMaxUses ? Math.max(1, Math.round(parseNum(s.maxUses, 10))) : null,
        disableBreaking: s.disableBreaking,
        maxDurability: s.hasDurability ? Math.max(1, Math.round(parseNum(s.maxDurability, 100))) : null,
        durabilityLossPerUse: s.hasDurability ? Math.max(0.01, parseNum(s.durabilityLossPerUse, 1.0)) : null,
        isAdminOnly: s.isAdminOnly,
        enabled: s.enabled,
      };
      return s.id ? updateShopItem(s.id, payload) : createShopItem(payload);
    },
    onSuccess: (saved, vars) => {
      notifications.show({ color: 'ptbSuccess', message: `Shop item '${saved.name}' saved.` });
      onRefresh();
      if (vars.sessionId === editorSessionRef.current) {
        if (vars.draftRev === draftRevRef.current) {
          closeModal();
        } else {
          setDraft((prev) => (prev ? { ...prev, id: saved.id } : prev));
        }
      }
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to save shop item.',
      }),
  });

  const deleteMutation = useMutation({
    mutationFn: (item: FishingShopItemAdminDto) => deleteShopItem(item.id),
    onSuccess: (_, item) => {
      setDeleteTarget(null);
      notifications.show({ color: 'ptbInfo', message: `Deleted shop item '${item.name}'.` });
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to delete shop item.',
      }),
  });

  const generateDefaultsMutation = useMutation({
    mutationFn: () => generateDefaultShopItems(updateExistingDefaults),
    onSuccess: (res) => {
      notifications.show({
        color: 'ptbSuccess',
        message: `Generated/updated ${res.count} default shop item(s).`,
      });
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to generate default items.',
      }),
  });

  const calcPricesMutation = useMutation({
    mutationFn: (vars: { weeks: number; seq: number }) => calculateRecommendedPrices(vars.weeks),
    onSuccess: (res, vars) => {
      if (vars.seq === pricingSeqRef.current) setRecommendedPrices(res);
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to calculate recommended prices.',
      }),
  });

  const applyPricesMutation = useMutation({
    mutationFn: async () => {
      if (priceMode === 'recommended') {
        if (!recommendedPrices || Object.keys(recommendedPrices).length === 0) {
          throw new Error('Calculate recommended prices first.');
        }
        return applyRecommendedPrices(recommendedPrices);
      }
      const mult = parseNum(multiplier, 2.0);
      return applyPriceMultiplier({
        multiplier: mult,
        permanentOnly,
        equipmentSlot: specificSlot ? Number.parseInt(specificSlot, 10) : null,
      });
    },
    onSuccess: (res) => {
      notifications.show({
        color: 'ptbSuccess',
        message: `Updated prices for ${res.updatedCount} shop item(s).`,
      });
      setPriceModalOpen(false);
      invalidateRecommendations();
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to update prices.',
      }),
  });

  return (
    <Stack gap="md">
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Group justify="space-between" align="center" wrap="wrap" gap="xs">
            <Group gap="xs" wrap="wrap">
              <Button size="xs" leftSection={<Plus size={14} />} onClick={openCreate}>
                Add Shop Item
              </Button>
              <Button
                size="xs"
                variant="outline"
                leftSection={<Sparkles size={13} />}
                loading={generateDefaultsMutation.isPending}
                disabled={generateDefaultsMutation.isPending}
                onClick={() => generateDefaultsMutation.mutate()}
              >
                Generate Default Items
              </Button>
              <Switch
                size="xs"
                label="Update existing defaults"
                checked={updateExistingDefaults}
                onChange={(e) => setUpdateExistingDefaults(e.currentTarget.checked)}
              />
            </Group>
            <Button
              size="xs"
              variant="light"
              leftSection={<DollarSign size={13} />}
              onClick={() => {
                invalidateRecommendations();
                setPriceModalOpen(true);
              }}
            >
              Update Item Prices
            </Button>
          </Group>

          <SimpleGrid cols={{ base: 1, sm: 2, md: 4 }} spacing="xs">
            <Select
              size="xs"
              label="Equipment Slot"
              allowDeselect={false}
              data={[
                { value: 'All', label: 'All Slots' },
                { value: 'Permanent', label: 'Permanent Only' },
                ...EQUIPMENT_SLOT_OPTIONS,
              ]}
              value={filterSlot}
              onChange={(v) => v !== null && setFilterSlot(v)}
            />
            <Select
              size="xs"
              label="Boost Type"
              clearable
              placeholder="All Boost Types"
              data={[...FISHING_BOOST_TYPE_OPTIONS]}
              value={filterBoost || null}
              onChange={(v) => setFilterBoost(v ?? '')}
            />
            <Select
              size="xs"
              label="Consumable"
              clearable
              placeholder="All Items"
              data={[
                { value: 'unlimited', label: 'Unlimited Uses' },
                { value: 'limited', label: 'Limited Uses' },
              ]}
              value={filterConsumable || null}
              onChange={(v) => setFilterConsumable(v ?? '')}
            />
            <TextInput
              size="xs"
              label="Search"
              placeholder="Name, description, target..."
              leftSection={<Search size={13} />}
              value={search}
              onChange={(e) => setSearch(e.currentTarget.value)}
            />
          </SimpleGrid>

          <Table.ScrollContainer minWidth={920}>
            <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Name</Table.Th>
                  <Table.Th>Description</Table.Th>
                  <Table.Th>Cost</Table.Th>
                  <Table.Th>Boosts</Table.Th>
                  <Table.Th>Slot</Table.Th>
                  <Table.Th>Uses</Table.Th>
                  <Table.Th>Durability</Table.Th>
                  <Table.Th>Access</Table.Th>
                  <Table.Th>Enabled</Table.Th>
                  <Table.Th ta="right">Actions</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {filteredItems.length === 0 ? (
                  <Table.Tr>
                    <Table.Td colSpan={10}>
                      <Text size="sm" c="dimmed" ta="center" py="md">
                        {shopItems.length === 0
                          ? 'No shop items configured yet.'
                          : 'No shop items match your filters.'}
                      </Text>
                    </Table.Td>
                  </Table.Tr>
                ) : (
                  filteredItems.map((item) => (
                    <Table.Tr key={item.id}>
                      <Table.Td>
                        <Text size="xs" fw={700}>{item.name}</Text>
                        {item.maxUses != null && (
                          <Badge size="xs" color="ptbError" variant="light" mt={2}>
                            Limited Use
                          </Badge>
                        )}
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs" c="dimmed" lineClamp={2} maw={220}>
                          {item.description}
                        </Text>
                      </Table.Td>
                      <Table.Td>
                        <Group gap={4} wrap="nowrap">
                          <Coins size={13} color="var(--mantine-color-yellow-5)" />
                          <Text size="xs" fw={600}>{item.cost.toLocaleString()}</Text>
                        </Group>
                      </Table.Td>
                      <Table.Td>
                        <Stack gap={2}>
                          <Badge size="xs" variant="light" color="ptbInfo">
                            {getBoostTypeLabel(item.boostType)}: {formatBoostAmount(item.boostAmount)}
                          </Badge>
                          {item.boostType2 != null && item.boostAmount2 != null && (
                            <Badge size="xs" variant="light" color="ptbInfo">
                              {getBoostTypeLabel(item.boostType2)}: {formatBoostAmount(item.boostAmount2)}
                            </Badge>
                          )}
                          {item.boostType3 != null && item.boostAmount3 != null && (
                            <Badge size="xs" variant="light" color="ptbInfo">
                              {getBoostTypeLabel(item.boostType3)}: {formatBoostAmount(item.boostAmount3)}
                            </Badge>
                          )}
                        </Stack>
                      </Table.Td>
                      <Table.Td>
                        <Badge size="xs" variant="outline" color={item.equipmentSlot == null ? 'gray' : 'cyan'}>
                          {getEquipmentSlotLabel(item.equipmentSlot)}
                        </Badge>
                      </Table.Td>
                      <Table.Td>
                        <Badge size="xs" variant="light" color={item.maxUses != null ? 'ptbWarning' : 'ptbSuccess'}>
                          {item.maxUses != null ? `${item.maxUses} uses` : 'Unlimited'}
                        </Badge>
                      </Table.Td>
                      <Table.Td>
                        {item.disableBreaking ? (
                          <Badge size="xs" variant="light" color="ptbInfo">Unbreakable</Badge>
                        ) : item.maxDurability != null ? (
                          <Badge size="xs" variant="light">
                            {item.maxDurability} HP (-{item.durabilityLossPerUse ?? 1})
                          </Badge>
                        ) : (
                          <Text size="xs" c="dimmed">Standard</Text>
                        )}
                      </Table.Td>
                      <Table.Td>
                        <Badge size="xs" variant="light" color={item.isAdminOnly ? 'ptbWarning' : 'gray'}>
                          {item.isAdminOnly ? 'Admin' : 'Public'}
                        </Badge>
                      </Table.Td>
                      <Table.Td>
                        <Checkbox checked={item.enabled} readOnly size="xs" aria-label="Enabled" />
                      </Table.Td>
                      <Table.Td ta="right">
                        <Group gap={4} justify="flex-end" wrap="nowrap">
                          <Tooltip label="Edit item">
                            <ActionIcon
                              size="sm"
                              variant="subtle"
                              aria-label={`Edit ${item.name}`}
                              onClick={() => openEdit(item)}
                            >
                              <Edit size={14} />
                            </ActionIcon>
                          </Tooltip>
                          <Tooltip label="Delete item">
                            <ActionIcon
                              size="sm"
                              variant="subtle"
                              color="ptbError"
                              aria-label={`Delete ${item.name}`}
                              onClick={() => setDeleteTarget(item)}
                            >
                              <Trash2 size={14} />
                            </ActionIcon>
                          </Tooltip>
                        </Group>
                      </Table.Td>
                    </Table.Tr>
                  ))
                )}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        </Stack>
      </Paper>

      {/* Add / Edit Shop Item Modal */}
      <Modal
        opened={Boolean(draft)}
        onClose={() => {
          if (!saveMutation.isPending) closeModal();
        }}
        closeOnClickOutside={false}
        closeOnEscape={!saveMutation.isPending}
        withCloseButton={!saveMutation.isPending}
        title={draft?.id ? `Edit Shop Item: ${draft.name}` : 'Add Shop Item'}
        size="lg"
        centered
      >
        {draft && (
          <Stack gap="sm">
            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
              <TextInput
                size="xs"
                label="Item Name"
                required
                value={draft.name}
                onChange={(e) => patchDraft({ name: e.currentTarget.value })}
              />
              <NumberInput
                size="xs"
                label="Cost (Gold)"
                min={1}
                allowDecimal={false}
                value={draft.cost}
                onChange={(v) => patchDraft({ cost: v })}
              />
            </SimpleGrid>

            <Textarea
              size="xs"
              label="Description"
              minRows={2}
              value={draft.description}
              onChange={(e) => patchDraft({ description: e.currentTarget.value })}
            />

            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
              <Select
                size="xs"
                label="Primary Boost Type"
                allowDeselect={false}
                data={[...FISHING_BOOST_TYPE_OPTIONS]}
                value={String(draft.boostType)}
                onChange={(v) => v !== null && patchDraft({ boostType: Number.parseInt(v, 10) })}
              />
              <NumberInput
                size="xs"
                label="Primary Boost Amount"
                description="Decimal (0.05 = +5%, -0.10 = -10%)."
                min={-0.8}
                max={5.0}
                step={0.01}
                decimalScale={2}
                value={draft.boostAmount}
                onChange={(v) => patchDraft({ boostAmount: v })}
              />
              <Select
                size="xs"
                label="Secondary Boost Type (optional)"
                clearable
                placeholder="None"
                data={[...FISHING_BOOST_TYPE_OPTIONS]}
                value={draft.boostType2 != null ? String(draft.boostType2) : null}
                onChange={(v) =>
                  patchDraft({ boostType2: v != null ? Number.parseInt(v, 10) : null })
                }
              />
              {draft.boostType2 != null && (
                <NumberInput
                  size="xs"
                  label="Secondary Boost Amount"
                  min={-0.8}
                  max={5.0}
                  step={0.01}
                  decimalScale={2}
                  value={draft.boostAmount2}
                  onChange={(v) => patchDraft({ boostAmount2: v })}
                />
              )}
              <Select
                size="xs"
                label="Tertiary Boost Type (optional)"
                clearable
                placeholder="None"
                data={[...FISHING_BOOST_TYPE_OPTIONS]}
                value={draft.boostType3 != null ? String(draft.boostType3) : null}
                onChange={(v) =>
                  patchDraft({ boostType3: v != null ? Number.parseInt(v, 10) : null })
                }
              />
              {draft.boostType3 != null && (
                <NumberInput
                  size="xs"
                  label="Tertiary Boost Amount"
                  min={-0.8}
                  max={5.0}
                  step={0.01}
                  decimalScale={2}
                  value={draft.boostAmount3}
                  onChange={(v) => patchDraft({ boostAmount3: v })}
                />
              )}
            </SimpleGrid>

            {usesSpecificFish(draft) && (
              <Select
                size="xs"
                label="Target Fish (required for Specific Fish Boost)"
                searchable
                allowDeselect={false}
                data={fishTypes.map((f) => ({ value: f.id, label: f.name }))}
                value={draft.targetFishTypeId}
                onChange={(v) => patchDraft({ targetFishTypeId: v })}
              />
            )}

            {usesSpecificCategory(draft) && (
              <Autocomplete
                size="xs"
                label="Target Category (required for Specific Category Boost)"
                data={allCategories}
                value={draft.targetCategory}
                onChange={(v) => patchDraft({ targetCategory: v })}
              />
            )}

            <Select
              size="xs"
              label="Equipment Slot"
              clearable
              placeholder="None (Permanent Boost)"
              data={[...EQUIPMENT_SLOT_OPTIONS]}
              value={draft.equipmentSlot != null ? String(draft.equipmentSlot) : null}
              onChange={(v) =>
                patchDraft({ equipmentSlot: v != null ? Number.parseInt(v, 10) : null })
              }
            />

            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
              <Stack gap="xs">
                <Checkbox
                  size="xs"
                  label="Limited Uses (Consumable)"
                  checked={draft.hasMaxUses}
                  onChange={(e) => patchDraft({ hasMaxUses: e.currentTarget.checked })}
                />
                {draft.hasMaxUses && (
                  <NumberInput
                    size="xs"
                    label="Max Uses"
                    min={1}
                    allowDecimal={false}
                    value={draft.maxUses}
                    onChange={(v) => patchDraft({ maxUses: v })}
                  />
                )}
              </Stack>

              <Stack gap="xs">
                <Checkbox
                  size="xs"
                  label="Has Durability System"
                  checked={draft.hasDurability}
                  onChange={(e) => patchDraft({ hasDurability: e.currentTarget.checked })}
                />
                {draft.hasDurability && (
                  <Group gap="xs" grow>
                    <NumberInput
                      size="xs"
                      label="Max Durability"
                      min={1}
                      allowDecimal={false}
                      value={draft.maxDurability}
                      onChange={(v) => patchDraft({ maxDurability: v })}
                    />
                    <NumberInput
                      size="xs"
                      label="Loss / Use"
                      min={0.01}
                      step={0.5}
                      decimalScale={2}
                      value={draft.durabilityLossPerUse}
                      onChange={(v) => patchDraft({ durabilityLossPerUse: v })}
                    />
                  </Group>
                )}
              </Stack>
            </SimpleGrid>

            <Group gap="md" wrap="wrap">
              <Switch
                size="xs"
                label="Disable Breaking / Unbreakable"
                checked={draft.disableBreaking}
                onChange={(e) => patchDraft({ disableBreaking: e.currentTarget.checked })}
              />
              <Switch
                size="xs"
                label="Admin Only (hidden from viewer shop)"
                checked={draft.isAdminOnly}
                onChange={(e) => patchDraft({ isAdminOnly: e.currentTarget.checked })}
              />
              <Switch
                size="xs"
                label="Enabled"
                checked={draft.enabled}
                onChange={(e) => patchDraft({ enabled: e.currentTarget.checked })}
              />
            </Group>

            <Group justify="flex-end" gap="xs" pt="xs">
              <Button
                size="xs"
                variant="default"
                disabled={saveMutation.isPending}
                onClick={closeModal}
              >
                Cancel
              </Button>
              <Button
                size="xs"
                loading={saveMutation.isPending}
                disabled={!draft.name.trim() || saveMutation.isPending}
                onClick={() =>
                  saveMutation.mutate({
                    snapshot: draft,
                    sessionId: editorSessionRef.current,
                    draftRev: draftRevRef.current,
                  })
                }
              >
                Save Shop Item
              </Button>
            </Group>
          </Stack>
        )}
      </Modal>

      {/* Update Item Prices Modal */}
      <Modal
        opened={priceModalOpen}
        onClose={() => {
          if (!applyPricesMutation.isPending) setPriceModalOpen(false);
        }}
        closeOnClickOutside={!applyPricesMutation.isPending}
        closeOnEscape={!applyPricesMutation.isPending}
        withCloseButton={!applyPricesMutation.isPending}
        title="Update Shop Item Prices"
        size="lg"
        centered
      >
        <Stack gap="md">
          <Radio.Group
            value={priceMode}
            onChange={(v) => setPriceMode(v as 'recommended' | 'multiplier')}
          >
            <Group gap="md">
              <Radio value="recommended" label="Recommended Dynamic Pricing" size="xs" />
              <Radio value="multiplier" label="Custom Price Multiplier" size="xs" />
            </Group>
          </Radio.Group>

          {priceMode === 'recommended' ? (
            <Stack gap="sm">
              <Group align="flex-end" gap="xs">
                <NumberInput
                  size="xs"
                  label="Weeks to Earn Every Set (1-260)"
                  min={1}
                  max={260}
                  allowDecimal={false}
                  value={targetWeeks}
                  onChange={(v) => {
                    setTargetWeeks(v);
                    invalidateRecommendations();
                  }}
                  w={220}
                />
                <Button
                  size="xs"
                  variant="light"
                  loading={calcPricesMutation.isPending}
                  onClick={() => {
                    invalidateRecommendations();
                    calcPricesMutation.mutate({
                      weeks: Math.round(parseNum(targetWeeks, 26)),
                      seq: pricingSeqRef.current,
                    });
                  }}
                >
                  Calculate Pricing from Current Data
                </Button>
              </Group>
              {recommendedPrices && (
                <Alert color="ptbInfo" py="xs">
                  Calculated recommended prices for {Object.keys(recommendedPrices).length} item(s). Click Apply Prices below to persist.
                </Alert>
              )}
            </Stack>
          ) : (
            <Stack gap="sm">
              <NumberInput
                size="xs"
                label="Price Multiplier (0.1x - 10.0x)"
                min={0.1}
                max={10.0}
                step={0.1}
                decimalScale={2}
                suffix="x"
                value={multiplier}
                onChange={setMultiplier}
                w={200}
              />
              <Switch
                size="xs"
                label="Update Permanent Items Only"
                checked={permanentOnly}
                onChange={(e) => setPermanentOnly(e.currentTarget.checked)}
              />
              <Select
                size="xs"
                label="Specific Equipment Slot (optional)"
                clearable
                placeholder="All eligible slots"
                data={[...EQUIPMENT_SLOT_OPTIONS]}
                value={specificSlot || null}
                onChange={(v) => setSpecificSlot(v ?? '')}
                w={240}
              />
            </Stack>
          )}

          <Group justify="flex-end" gap="xs">
            <Button
              size="xs"
              variant="default"
              disabled={applyPricesMutation.isPending}
              onClick={() => setPriceModalOpen(false)}
            >
              Cancel
            </Button>
            <Button
              size="xs"
              loading={applyPricesMutation.isPending}
              disabled={
                applyPricesMutation.isPending ||
                (priceMode === 'recommended' && (!recommendedPrices || calcPricesMutation.isPending))
              }
              onClick={() => applyPricesMutation.mutate()}
            >
              Apply Prices
            </Button>
          </Group>
        </Stack>
      </Modal>

      {/* Delete Shop Item Modal */}
      <Modal
        opened={Boolean(deleteTarget)}
        onClose={() => {
          if (!deleteMutation.isPending) setDeleteTarget(null);
        }}
        closeOnClickOutside={!deleteMutation.isPending}
        closeOnEscape={!deleteMutation.isPending}
        withCloseButton={!deleteMutation.isPending}
        title="Delete Shop Item"
        size="sm"
        centered
      >
        <Stack gap="md">
          <Text size="sm">
            Delete shop item <b>{deleteTarget?.name}</b>? This cannot be undone.
          </Text>
          <Group justify="flex-end" gap="xs">
            <Button
              size="xs"
              variant="default"
              disabled={deleteMutation.isPending}
              onClick={() => setDeleteTarget(null)}
            >
              Cancel
            </Button>
            <Button
              size="xs"
              color="ptbError"
              loading={deleteMutation.isPending}
              disabled={deleteMutation.isPending}
              onClick={() => deleteTarget && deleteMutation.mutate(deleteTarget)}
            >
              Delete Item
            </Button>
          </Group>
        </Stack>
      </Modal>
    </Stack>
  );
}
