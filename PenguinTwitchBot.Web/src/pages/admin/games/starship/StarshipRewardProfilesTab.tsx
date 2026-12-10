import {
  Accordion,
  ActionIcon,
  Alert,
  Badge,
  Button,
  Checkbox,
  Divider,
  Group,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Text,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { ArrowDown, ArrowUp, Check, Copy, Eye, GripVertical, Plus, Save, Trash2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import type {
  StarshipExpeditionSettingsDto,
  StarshipMetadataDto,
  StarshipOptionDto,
  StarshipRewardActionDto,
  StarshipRewardProfileDto,
  StarshipRewardTierDto,
} from '../../../../api/starshipApi';
import { useDragReorder } from '../../../../hooks/useDragReorder';

function newId(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID().replace(/-/g, '');
  }
  return `${Date.now().toString(16)}${Math.random().toString(16).slice(2, 10)}`;
}

export function formatRewardProfilePreview(
  profile: StarshipRewardProfileDto,
  pointTypes: StarshipOptionDto[],
): string {
  const ptName = (id: string) =>
    pointTypes.find((p) => p.id.toLowerCase() === id.toLowerCase())?.name ?? 'No point type';
  const tiers = profile.tiers.filter((t) => t.enabled && t.weight > 0);
  const total = Math.max(1, tiers.reduce((sum, t) => sum + t.weight, 0));
  const odds = tiers
    .map(
      (t) =>
        `${t.name} ${((100 * t.weight) / total).toFixed(1)}%: ${t.rewards
          .map((r) => `${r.minimum}-${r.maximum} ${ptName(r.pointTypeId)} (${r.chancePercent}%)`)
          .join(', ')}`,
    )
    .join('; ');
  const loss = profile.lossRules
    .map(
      (r) =>
        `${ptName(r.pointTypeId)}: up to ${r.percent}%, max ${r.maximumPerEvent ?? 'Unlimited'}`,
    )
    .join('; ');
  return `Success ${profile.successChancePercent}% / Failure ${100 - profile.successChancePercent}%. ${odds || 'No payouts'}. Unbanked loss: ${loss || 'None'}.`;
}

interface RewardProfileEditorProps {
  profile: StarshipRewardProfileDto;
  pointTypes: StarshipOptionDto[];
  actions: StarshipOptionDto[];
  onChange: (next: StarshipRewardProfileDto) => void;
}

export function StarshipRewardProfileEditor({
  profile,
  pointTypes,
  actions,
  onChange,
}: RewardProfileEditorProps) {
  const firstPointType = pointTypes[0]?.id ?? '';
  const firstAction = actions[0]?.id ?? '';
  const ptOptions = pointTypes.map((p) => ({ value: p.id, label: p.name }));
  const actionOptions = actions.map((a) => ({ value: a.id, label: a.name }));

  const tierDrag = useDragReorder(profile.tiers, (reordered) => {
    onChange({ ...profile, tiers: reordered });
  });

  const totalWeight = profile.tiers
    .filter((t) => t.enabled)
    .reduce((sum, t) => sum + Math.max(0, t.weight), 0);

  const updateTier = (idx: number, patch: Partial<StarshipRewardTierDto>) => {
    onChange({
      ...profile,
      tiers: profile.tiers.map((t, i) => (i === idx ? { ...t, ...patch } : t)),
    });
  };

  const moveTier = (idx: number, dir: -1 | 1) => {
    const target = idx + dir;
    if (target < 0 || target >= profile.tiers.length) return;
    const next = [...profile.tiers];
    const [moved] = next.splice(idx, 1);
    next.splice(target, 0, moved);
    onChange({ ...profile, tiers: next });
  };

  const renderActions = (
    entries: StarshipRewardActionDto[],
    outcomeLabel: string,
    onUpdate: (next: StarshipRewardActionDto[]) => void,
  ) => (
    <Stack gap="xs">
      {entries.map((entry, idx) => (
        <Group key={`act-${idx}`} gap="xs" wrap="wrap" align="flex-end">
          <Select
            size="xs"
            label="Action"
            allowDeselect={false}
            data={actionOptions}
            value={entry.actionId || null}
            onChange={(v) =>
              v && onUpdate(entries.map((a, i) => (i === idx ? { ...a, actionId: v } : a)))
            }
            style={{ flex: 2, minWidth: 180 }}
          />
          <Select
            size="xs"
            label="When"
            allowDeselect={false}
            data={[
              { value: 'Immediate', label: `On ${outcomeLabel}` },
              { value: 'AfterBank', label: 'After Bank' },
            ]}
            value={entry.timing || 'Immediate'}
            onChange={(v) =>
              v && onUpdate(entries.map((a, i) => (i === idx ? { ...a, timing: v } : a)))
            }
            style={{ flex: 1, minWidth: 140 }}
          />
          <Tooltip label="Remove action">
            <ActionIcon
              size="sm"
              variant="subtle"
              color="ptbError"
              aria-label="Remove action"
              onClick={() => onUpdate(entries.filter((_, i) => i !== idx))}
            >
              <Trash2 size={14} />
            </ActionIcon>
          </Tooltip>
        </Group>
      ))}
      <Group>
        <Button
          size="compact-xs"
          variant="light"
          leftSection={<Plus size={12} />}
          disabled={entries.length >= 5 || actions.length === 0}
          onClick={() =>
            onUpdate([...entries, { actionId: firstAction, timing: 'Immediate' }])
          }
        >
          Add {outcomeLabel} Action
        </Button>
      </Group>
    </Stack>
  );

  return (
    <Stack gap="sm">
      {pointTypes.length === 0 && (
        <Alert color="ptbWarning" variant="light" py="xs">
          No point types are configured. Create a point type before adding payouts, limits, or loss rules.
        </Alert>
      )}

      <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
        <TextInput
          size="xs"
          label="Profile Name"
          value={profile.name}
          onChange={(e) => onChange({ ...profile, name: e.currentTarget.value })}
        />
        <NumberInput
          size="xs"
          label="Success Chance (%)"
          min={0}
          max={100}
          allowDecimal={false}
          value={profile.successChancePercent}
          onChange={(v) => typeof v === 'number' && onChange({ ...profile, successChancePercent: v })}
        />
        <Group align="flex-end" pb={4}>
          <Switch
            size="sm"
            label="Enabled"
            checked={profile.enabled}
            onChange={(e) => onChange({ ...profile, enabled: e.currentTarget.checked })}
          />
        </Group>
      </SimpleGrid>

      <Stack gap="xs">
        {profile.tiers.map((tier, idx) => {
          const odds = tier.enabled && totalWeight > 0 ? (100 * tier.weight) / totalWeight : 0;
          return (
            <Paper key={tier.id || idx} withBorder p="sm" radius="sm" {...tierDrag.getItemProps(idx)}>
              <Stack gap="xs">
                <Group justify="space-between" wrap="wrap" gap="xs">
                  <Group gap="xs">
                    <span
                      {...tierDrag.getHandleProps(idx)}
                      title="Drag to reorder"
                      style={{ cursor: 'grab', display: 'inline-flex', alignItems: 'center' }}
                    >
                      <GripVertical size={14} />
                    </span>
                    <Badge
                      size="sm"
                      style={{ backgroundColor: tier.color || '#2ec4b6', color: '#111' }}
                    >
                      {tier.name || 'Tier'} ({odds.toFixed(1)}%)
                    </Badge>
                  </Group>
                  <Group gap={4}>
                    <Tooltip label="Move tier up">
                      <ActionIcon
                        size="xs"
                        variant="subtle"
                        disabled={idx === 0}
                        aria-label="Move tier up"
                        onClick={() => moveTier(idx, -1)}
                      >
                        <ArrowUp size={13} />
                      </ActionIcon>
                    </Tooltip>
                    <Tooltip label="Move tier down">
                      <ActionIcon
                        size="xs"
                        variant="subtle"
                        disabled={idx === profile.tiers.length - 1}
                        aria-label="Move tier down"
                        onClick={() => moveTier(idx, 1)}
                      >
                        <ArrowDown size={13} />
                      </ActionIcon>
                    </Tooltip>
                    <Tooltip label="Remove tier">
                      <ActionIcon
                        size="xs"
                        variant="subtle"
                        color="ptbError"
                        disabled={profile.tiers.length <= 1}
                        aria-label="Remove tier"
                        onClick={() =>
                          onChange({
                            ...profile,
                            tiers: profile.tiers.filter((_, i) => i !== idx),
                          })
                        }
                      >
                        <Trash2 size={13} />
                      </ActionIcon>
                    </Tooltip>
                  </Group>
                </Group>

                <SimpleGrid cols={{ base: 1, sm: 4 }} spacing="xs">
                  <TextInput
                    size="xs"
                    label="Tier Name"
                    maxLength={24}
                    value={tier.name}
                    onChange={(e) => updateTier(idx, { name: e.currentTarget.value })}
                  />
                  <NumberInput
                    size="xs"
                    label="Relative Weight"
                    min={0}
                    max={1000}
                    allowDecimal={false}
                    value={tier.weight}
                    onChange={(v) => typeof v === 'number' && updateTier(idx, { weight: v })}
                  />
                  <div>
                    <Text size="xs" fw={500} mb={4}>
                      Badge Color
                    </Text>
                    <input
                      type="color"
                      aria-label="Tier badge color"
                      value={tier.color || '#2ec4b6'}
                      onChange={(e) => updateTier(idx, { color: e.currentTarget.value })}
                      style={{ width: 48, height: 30, border: 'none', background: 'transparent', cursor: 'pointer' }}
                    />
                  </div>
                  <Group align="flex-end" pb={4}>
                    <Switch
                      size="xs"
                      label="Enabled"
                      checked={tier.enabled}
                      onChange={(e) => updateTier(idx, { enabled: e.currentTarget.checked })}
                    />
                  </Group>
                </SimpleGrid>

                {tier.rewards.map((reward, rIdx) => (
                  <Group key={`rew-${rIdx}`} gap="xs" align="flex-end" wrap="wrap">
                    <Select
                      size="xs"
                      label="Point Type"
                      allowDeselect={false}
                      data={ptOptions}
                      value={reward.pointTypeId || null}
                      onChange={(v) =>
                        v &&
                        updateTier(idx, {
                          rewards: tier.rewards.map((r, i) =>
                            i === rIdx ? { ...r, pointTypeId: v } : r,
                          ),
                        })
                      }
                      style={{ flex: 2, minWidth: 160 }}
                    />
                    <NumberInput
                      size="xs"
                      label="Minimum"
                      min={0}
                      allowDecimal={false}
                      value={reward.minimum}
                      onChange={(v) =>
                        typeof v === 'number' &&
                        updateTier(idx, {
                          rewards: tier.rewards.map((r, i) =>
                            i === rIdx ? { ...r, minimum: v } : r,
                          ),
                        })
                      }
                      w={95}
                    />
                    <NumberInput
                      size="xs"
                      label="Maximum"
                      min={0}
                      allowDecimal={false}
                      value={reward.maximum}
                      onChange={(v) =>
                        typeof v === 'number' &&
                        updateTier(idx, {
                          rewards: tier.rewards.map((r, i) =>
                            i === rIdx ? { ...r, maximum: v } : r,
                          ),
                        })
                      }
                      w={95}
                    />
                    <NumberInput
                      size="xs"
                      label="Chance (%)"
                      min={1}
                      max={100}
                      allowDecimal={false}
                      value={reward.chancePercent}
                      onChange={(v) =>
                        typeof v === 'number' &&
                        updateTier(idx, {
                          rewards: tier.rewards.map((r, i) =>
                            i === rIdx ? { ...r, chancePercent: v } : r,
                          ),
                        })
                      }
                      w={90}
                    />
                    <Tooltip label="Remove reward">
                      <ActionIcon
                        size="sm"
                        variant="subtle"
                        color="ptbError"
                        aria-label="Remove reward"
                        onClick={() =>
                          updateTier(idx, {
                            rewards: tier.rewards.filter((_, i) => i !== rIdx),
                          })
                        }
                      >
                        <Trash2 size={14} />
                      </ActionIcon>
                    </Tooltip>
                  </Group>
                ))}

                <Group gap="xs">
                  <Button
                    size="compact-xs"
                    variant="light"
                    leftSection={<Plus size={12} />}
                    disabled={pointTypes.length === 0 || tier.rewards.length >= 6}
                    onClick={() =>
                      updateTier(idx, {
                        rewards: [
                          ...tier.rewards,
                          {
                            pointTypeId: firstPointType,
                            minimum: 5,
                            maximum: 10,
                            chancePercent: 100,
                          },
                        ],
                      })
                    }
                  >
                    Add Points Reward
                  </Button>
                </Group>

                {renderActions(tier.actions, 'Success', (next) => updateTier(idx, { actions: next }))}
              </Stack>
            </Paper>
          );
        })}
      </Stack>

      <Group>
        <Button
          size="xs"
          variant="light"
          leftSection={<Plus size={13} />}
          disabled={profile.tiers.length >= 8}
          onClick={() =>
            onChange({
              ...profile,
              tiers: [
                ...profile.tiers,
                {
                  id: newId(),
                  name: `Tier ${profile.tiers.length + 1}`,
                  weight: 1,
                  color: '#2ec4b6',
                  enabled: true,
                  rewards: [],
                  actions: [],
                },
              ],
            })
          }
        >
          Add Rarity Tier
        </Button>
      </Group>

      <Divider label="Failure Actions" labelPosition="left" />
      {renderActions(profile.failureActions, 'Failure', (next) =>
        onChange({ ...profile, failureActions: next }),
      )}

      <Divider label="Point Limits" labelPosition="left" />
      <Stack gap="xs">
        {profile.caps.map((cap, idx) => (
          <Group key={`cap-${idx}`} gap="xs" align="flex-end" wrap="wrap">
            <Select
              size="xs"
              label="Point Type"
              allowDeselect={false}
              data={ptOptions}
              value={cap.pointTypeId || null}
              onChange={(v) =>
                v &&
                onChange({
                  ...profile,
                  caps: profile.caps.map((c, i) => (i === idx ? { ...c, pointTypeId: v } : c)),
                })
              }
              style={{ flex: 2, minWidth: 160 }}
            />
            <NumberInput
              size="xs"
              label="Max Per Event"
              placeholder="Unlimited"
              min={0}
              allowDecimal={false}
              value={cap.maximumPerEvent ?? ''}
              onChange={(v) =>
                onChange({
                  ...profile,
                  caps: profile.caps.map((c, i) =>
                    i === idx ? { ...c, maximumPerEvent: typeof v === 'number' ? v : null } : c,
                  ),
                })
              }
              w={125}
            />
            <NumberInput
              size="xs"
              label="Max Per Voyage"
              placeholder="Unlimited"
              min={0}
              allowDecimal={false}
              value={cap.maximumUnbankedPerVoyage ?? ''}
              onChange={(v) =>
                onChange({
                  ...profile,
                  caps: profile.caps.map((c, i) =>
                    i === idx
                      ? { ...c, maximumUnbankedPerVoyage: typeof v === 'number' ? v : null }
                      : c,
                  ),
                })
              }
              w={135}
            />
            <Tooltip label="Remove limit">
              <ActionIcon
                size="sm"
                variant="subtle"
                color="ptbError"
                aria-label="Remove limit"
                onClick={() =>
                  onChange({ ...profile, caps: profile.caps.filter((_, i) => i !== idx) })
                }
              >
                <Trash2 size={14} />
              </ActionIcon>
            </Tooltip>
          </Group>
        ))}
        <Group>
          <Button
            size="compact-xs"
            variant="light"
            leftSection={<Plus size={12} />}
            disabled={pointTypes.length === 0}
            onClick={() =>
              onChange({
                ...profile,
                caps: [
                  ...profile.caps,
                  {
                    pointTypeId: firstPointType,
                    maximumPerEvent: null,
                    maximumUnbankedPerVoyage: null,
                  },
                ],
              })
            }
          >
            Add Point Limit
          </Button>
        </Group>
      </Stack>

      <Divider label="Failure Loss Rules" labelPosition="left" />
      <Stack gap="xs">
        {profile.lossRules.map((rule, idx) => (
          <Group key={`loss-${idx}`} gap="xs" align="flex-end" wrap="wrap">
            <Select
              size="xs"
              label="Point Type"
              allowDeselect={false}
              data={ptOptions}
              value={rule.pointTypeId || null}
              onChange={(v) =>
                v &&
                onChange({
                  ...profile,
                  lossRules: profile.lossRules.map((r, i) =>
                    i === idx ? { ...r, pointTypeId: v } : r,
                  ),
                })
              }
              style={{ flex: 2, minWidth: 160 }}
            />
            <NumberInput
              size="xs"
              label="Unbanked Loss (%)"
              min={0}
              max={100}
              allowDecimal={false}
              value={rule.percent}
              onChange={(v) =>
                typeof v === 'number' &&
                onChange({
                  ...profile,
                  lossRules: profile.lossRules.map((r, i) =>
                    i === idx ? { ...r, percent: v } : r,
                  ),
                })
              }
              w={130}
            />
            <NumberInput
              size="xs"
              label="Max Loss Per Event"
              placeholder="Unlimited"
              min={0}
              allowDecimal={false}
              value={rule.maximumPerEvent ?? ''}
              onChange={(v) =>
                onChange({
                  ...profile,
                  lossRules: profile.lossRules.map((r, i) =>
                    i === idx ? { ...r, maximumPerEvent: typeof v === 'number' ? v : null } : r,
                  ),
                })
              }
              w={140}
            />
            <Tooltip label="Remove loss rule">
              <ActionIcon
                size="sm"
                variant="subtle"
                color="ptbError"
                aria-label="Remove loss rule"
                onClick={() =>
                  onChange({
                    ...profile,
                    lossRules: profile.lossRules.filter((_, i) => i !== idx),
                  })
                }
              >
                <Trash2 size={14} />
              </ActionIcon>
            </Tooltip>
          </Group>
        ))}
        <Group>
          <Button
            size="compact-xs"
            variant="light"
            leftSection={<Plus size={12} />}
            disabled={pointTypes.length === 0 || profile.lossRules.length >= 6}
            onClick={() =>
              onChange({
                ...profile,
                lossRules: [
                  ...profile.lossRules,
                  { pointTypeId: firstPointType, percent: 10, maximumPerEvent: null },
                ],
              })
            }
          >
            Add Loss Rule
          </Button>
        </Group>
      </Stack>
    </Stack>
  );
}

interface StarshipRewardProfilesTabProps {
  settings: StarshipExpeditionSettingsDto;
  metadata: StarshipMetadataDto;
  pointTypes: StarshipOptionDto[];
  actions: StarshipOptionDto[];
  saving: boolean;
  onPatch: (patch: Partial<StarshipExpeditionSettingsDto>) => void;
  onSave: () => void;
}

export function StarshipRewardProfilesTab({
  settings,
  metadata,
  pointTypes,
  actions,
  saving,
  onPatch,
  onSave,
}: StarshipRewardProfilesTabProps) {
  const [bulkProfileIds, setBulkProfileIds] = useState<string[]>([]);
  const [bulkRarity, setBulkRarity] = useState<string>('');
  const [bulkPointTypeId, setBulkPointTypeId] = useState<string>('');
  const [bulkAddMode, setBulkAddMode] = useState(false);
  const [bulkMin, setBulkMin] = useState<number | string>('');
  const [bulkMax, setBulkMax] = useState<number | string>('');
  const [bulkChance, setBulkChance] = useState<number | string>('');
  const [bulkPreview, setBulkPreview] = useState<{
    message: string;
    profilesRef: StarshipRewardProfileDto[];
  } | null>(null);
  const activeBulkPreview =
    bulkPreview && bulkPreview.profilesRef === settings.rewardProfiles
      ? bulkPreview.message
      : null;

  const rarityOptions = useMemo(() => {
    const names = new Set<string>();
    for (const p of settings.rewardProfiles) {
      for (const t of p.tiers) {
        if (t.name.trim()) names.add(t.name.trim());
      }
    }
    return Array.from(names).map((n) => ({ value: n, label: n }));
  }, [settings.rewardProfiles]);

  const profileSelectOptions = [
    { value: '', label: 'No rewards' },
    ...settings.rewardProfiles.map((p) => ({ value: p.id, label: p.name })),
  ];

  const getBinding = (eventType: string) => {
    const lower = eventType.toLowerCase();
    const catalogEntry = settings.eventCatalog.find((e) => e.eventType.toLowerCase() === lower);
    if (catalogEntry && catalogEntry.rewardProfileId !== undefined && catalogEntry.rewardProfileId !== null) {
      return catalogEntry.rewardProfileId;
    }
    const explicitEntry = Object.entries(settings.eventRewardProfileIds).find(
      ([k]) => k.toLowerCase() === lower,
    );
    if (explicitEntry !== undefined) return explicitEntry[1];
    return (
      settings.rewardProfiles.find((p) => p.eventType.toLowerCase() === lower)?.id ?? ''
    );
  };

  const setBinding = (eventType: string, profileId: string) => {
    const lower = eventType.toLowerCase();
    const nextBindings = { ...settings.eventRewardProfileIds };
    for (const k of Object.keys(nextBindings)) {
      if (k.toLowerCase() === lower) delete nextBindings[k];
    }
    nextBindings[eventType] = profileId;
    onPatch({
      eventRewardProfileIds: nextBindings,
      eventCatalog: settings.eventCatalog.map((ev) =>
        ev.eventType.toLowerCase() === lower ? { ...ev, rewardProfileId: profileId } : ev,
      ),
    });
  };

  const addProfile = () => {
    const next: StarshipRewardProfileDto = {
      id: newId(),
      name: `Reward Profile ${settings.rewardProfiles.length + 1}`,
      eventType: '',
      enabled: true,
      successChancePercent: 70,
      tiers: [
        {
          id: 'common',
          name: 'Common',
          weight: 1,
          color: '#2ec4b6',
          enabled: true,
          rewards: [],
          actions: [],
        },
      ],
      failureActions: [],
      caps: [],
      lossRules: [],
    };
    onPatch({ rewardProfiles: [...settings.rewardProfiles, next] });
  };

  const cloneProfile = (source: StarshipRewardProfileDto) => {
    const clone: StarshipRewardProfileDto = JSON.parse(JSON.stringify(source));
    clone.id = newId();
    clone.eventType = '';
    clone.name = `${source.name.slice(0, 70)} Copy`;
    onPatch({ rewardProfiles: [...settings.rewardProfiles, clone] });
  };

  const removeProfile = (profileId: string) => {
    const lowerId = profileId.toLowerCase();
    const nextBindings = { ...settings.eventRewardProfileIds };
    for (const k of Object.keys(nextBindings)) {
      if (nextBindings[k]?.toLowerCase() === lowerId) nextBindings[k] = '';
    }
    setBulkProfileIds((prev) => prev.filter((id) => id.toLowerCase() !== lowerId));
    setBulkPreview(null);
    onPatch({
      rewardProfiles: settings.rewardProfiles.filter((p) => p.id.toLowerCase() !== lowerId),
      eventRewardProfileIds: nextBindings,
      eventCatalog: settings.eventCatalog.map((ev) =>
        ev.rewardProfileId?.toLowerCase() === lowerId
          ? { ...ev, rewardProfileId: '' }
          : ev,
      ),
    });
  };

  const previewBulk = () => {
    if (bulkProfileIds.length === 0 || !bulkRarity) return;
    let count = 0;
    for (const p of settings.rewardProfiles) {
      if (!bulkProfileIds.includes(p.id)) continue;
      for (const tier of p.tiers) {
        if (tier.name.toLowerCase() !== bulkRarity.toLowerCase()) continue;
        if (bulkAddMode) {
          if (
            bulkPointTypeId &&
            tier.rewards.length < 6 &&
            !tier.rewards.some((r) => r.pointTypeId === bulkPointTypeId)
          ) {
            count += 1;
          }
        } else {
          for (const r of tier.rewards) {
            if (!bulkPointTypeId || r.pointTypeId === bulkPointTypeId) count += 1;
          }
        }
      }
    }
    setBulkPreview({
      profilesRef: settings.rewardProfiles,
      message:
        count === 0
          ? 'No matching tiers or reward entries found.'
          : `Ready to ${bulkAddMode ? 'add payouts to' : 'update'} ${count} ${bulkAddMode ? 'tier(s)' : 'reward entry(s)'} across ${bulkProfileIds.length} profile(s).`,
    });
  };

  const applyBulk = () => {
    const minVal = typeof bulkMin === 'number' ? bulkMin : null;
    const maxVal = typeof bulkMax === 'number' ? bulkMax : null;
    const chanceVal = typeof bulkChance === 'number' ? bulkChance : null;

    if (bulkAddMode && (!bulkPointTypeId || minVal === null || maxVal === null || maxVal < minVal)) {
      notifications.show({
        color: 'ptbError',
        message: 'Select a point type and enter valid Min/Max values to add.',
      });
      return;
    }

    if (!bulkAddMode) {
      if (minVal === null && maxVal === null && chanceVal === null) {
        notifications.show({
          color: 'ptbError',
          message: 'Enter at least one field (Minimum, Maximum, or Chance %) to update.',
        });
        return;
      }
      if (minVal !== null && maxVal !== null && maxVal < minVal) {
        notifications.show({
          color: 'ptbError',
          message: 'Maximum cannot be less than Minimum.',
        });
        return;
      }
      for (const p of settings.rewardProfiles) {
        if (!bulkProfileIds.includes(p.id)) continue;
        for (const t of p.tiers) {
          if (t.name.toLowerCase() !== bulkRarity.toLowerCase()) continue;
          for (const r of t.rewards) {
            if (bulkPointTypeId && r.pointTypeId !== bulkPointTypeId) continue;
            const nextMin = minVal ?? r.minimum;
            const nextMax = maxVal ?? r.maximum;
            if (nextMax < nextMin) {
              notifications.show({
                color: 'ptbError',
                message: `Bulk update would set Maximum (${nextMax}) below Minimum (${nextMin}) in '${p.name}' (${t.name}).`,
              });
              return;
            }
          }
        }
      }
    }

    let affected = 0;
    const nextProfiles = settings.rewardProfiles.map((p) => {
      if (!bulkProfileIds.includes(p.id)) return p;
      return {
        ...p,
        tiers: p.tiers.map((t) => {
          if (t.name.toLowerCase() !== bulkRarity.toLowerCase()) return t;
          if (bulkAddMode) {
            if (
              !bulkPointTypeId ||
              t.rewards.length >= 6 ||
              t.rewards.some((r) => r.pointTypeId === bulkPointTypeId)
            ) {
              return t;
            }
            affected += 1;
            return {
              ...t,
              rewards: [
                ...t.rewards,
                {
                  pointTypeId: bulkPointTypeId,
                  minimum: minVal!,
                  maximum: maxVal!,
                  chancePercent: chanceVal ?? 100,
                },
              ],
            };
          }
          return {
            ...t,
            rewards: t.rewards.map((r) => {
              if (bulkPointTypeId && r.pointTypeId !== bulkPointTypeId) return r;
              affected += 1;
              return {
                ...r,
                minimum: minVal ?? r.minimum,
                maximum: maxVal ?? r.maximum,
                chancePercent: chanceVal ?? r.chancePercent,
              };
            }),
          };
        }),
      };
    });

    if (affected === 0) {
      notifications.show({ color: 'ptbWarning', message: 'No matching reward entries updated.' });
      return;
    }

    onPatch({ rewardProfiles: nextProfiles });
    setBulkPreview(null);
    notifications.show({
      color: 'ptbSuccess',
      message: `Applied bulk edit to ${affected} item(s). Click Save Reward Profiles to persist.`,
    });
  };

  return (
    <Stack gap="md">
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Group justify="space-between" align="center" wrap="wrap">
            <div>
              <Text fw={700} size="sm">
                Built-In Event Reward Bindings
              </Text>
              <Text size="xs" c="dimmed">
                Choose which shared reward profile each built-in event uses. Custom events choose their profile in the Event Catalog.
              </Text>
            </div>
            <Button
              size="xs"
              leftSection={<Save size={13} />}
              loading={saving}
              disabled={saving}
              onClick={onSave}
            >
              Save Reward Profiles
            </Button>
          </Group>

          <SimpleGrid cols={{ base: 1, sm: 2, lg: 4 }} spacing="sm">
            {metadata.rewardEventTypes.map((eventType) => (
              <Select
                key={eventType}
                size="xs"
                label={eventType}
                allowDeselect={false}
                data={profileSelectOptions}
                value={getBinding(eventType)}
                onChange={(v) => v !== null && setBinding(eventType, v)}
              />
            ))}
          </SimpleGrid>
        </Stack>
      </Paper>

      <Accordion variant="separated">
        <Accordion.Item value="bulk">
          <Accordion.Control>
            <Text size="sm" fw={600}>
              Bulk Edit Rarity Rewards
            </Text>
          </Accordion.Control>
          <Accordion.Panel>
            <Stack gap="sm">
              <Switch
                size="xs"
                label="Add reward to tiers instead of updating existing rewards"
                checked={bulkAddMode}
                onChange={(e) => {
                  setBulkAddMode(e.currentTarget.checked);
                  setBulkPreview(null);
                }}
              />
              <Group gap="sm" wrap="wrap">
                {settings.rewardProfiles.map((p) => (
                  <Checkbox
                    key={p.id}
                    size="xs"
                    label={p.name}
                    checked={bulkProfileIds.includes(p.id)}
                    onChange={(e) => {
                      const checked = e.currentTarget.checked;
                      setBulkProfileIds((prev) =>
                        checked ? [...prev, p.id] : prev.filter((id) => id !== p.id),
                      );
                      setBulkPreview(null);
                    }}
                  />
                ))}
              </Group>
              <SimpleGrid cols={{ base: 1, sm: 2, md: 5 }} spacing="xs">
                <Select
                  size="xs"
                  label="Rarity"
                  data={rarityOptions}
                  value={bulkRarity || null}
                  onChange={(v) => {
                    setBulkRarity(v ?? '');
                    setBulkPreview(null);
                  }}
                />
                <Select
                  size="xs"
                  label="Point Type"
                  allowDeselect={!bulkAddMode ? false : undefined}
                  data={[
                    ...(bulkAddMode ? [] : [{ value: '', label: 'All point types' }]),
                    ...pointTypes.map((p) => ({ value: p.id, label: p.name })),
                  ]}
                  value={bulkAddMode ? bulkPointTypeId || null : bulkPointTypeId}
                  onChange={(v) => {
                    setBulkPointTypeId(v ?? '');
                    setBulkPreview(null);
                  }}
                />
                <NumberInput
                  size="xs"
                  label="Minimum"
                  min={0}
                  allowDecimal={false}
                  value={bulkMin}
                  onChange={(v) => {
                    setBulkMin(v);
                    setBulkPreview(null);
                  }}
                />
                <NumberInput
                  size="xs"
                  label="Maximum"
                  min={0}
                  allowDecimal={false}
                  value={bulkMax}
                  onChange={(v) => {
                    setBulkMax(v);
                    setBulkPreview(null);
                  }}
                />
                <NumberInput
                  size="xs"
                  label="Chance (%)"
                  min={1}
                  max={100}
                  allowDecimal={false}
                  value={bulkChance}
                  onChange={(v) => {
                    setBulkChance(v);
                    setBulkPreview(null);
                  }}
                />
              </SimpleGrid>
              <Group gap="xs">
                <Button
                  size="xs"
                  variant="outline"
                  leftSection={<Eye size={13} />}
                  disabled={bulkProfileIds.length === 0 || !bulkRarity}
                  onClick={previewBulk}
                >
                  Preview Changes
                </Button>
                {activeBulkPreview && (
                  <Button size="xs" leftSection={<Check size={13} />} onClick={applyBulk}>
                    Apply to Unsaved Settings
                  </Button>
                )}
              </Group>
              {activeBulkPreview && (
                <Alert color="ptbInfo" variant="light" py="xs">
                  {activeBulkPreview}
                </Alert>
              )}
            </Stack>
          </Accordion.Panel>
        </Accordion.Item>
      </Accordion>

      <Accordion variant="separated">
        {settings.rewardProfiles.map((profile, idx) => (
          <Accordion.Item key={profile.id} value={profile.id}>
            <Accordion.Control>
              <Group justify="space-between" pr="sm">
                <Text size="sm" fw={600}>
                  {profile.name}
                  {profile.eventType ? ` (${profile.eventType})` : ''}
                </Text>
                <Badge size="xs" color={profile.enabled ? 'ptbSuccess' : 'gray'} variant="light">
                  {profile.successChancePercent}% success · {profile.tiers.length} tiers
                </Badge>
              </Group>
            </Accordion.Control>
            <Accordion.Panel>
              <Stack gap="sm">
                <StarshipRewardProfileEditor
                  profile={profile}
                  pointTypes={pointTypes}
                  actions={actions}
                  onChange={(next) =>
                    onPatch({
                      rewardProfiles: settings.rewardProfiles.map((p, i) =>
                        i === idx ? next : p,
                      ),
                    })
                  }
                />
                <Alert color="ptbInfo" variant="light" py="xs">
                  {formatRewardProfilePreview(profile, pointTypes)}
                </Alert>
                <Group gap="xs">
                  <Button
                    size="xs"
                    variant="outline"
                    leftSection={<Copy size={13} />}
                    onClick={() => cloneProfile(profile)}
                  >
                    Clone Profile
                  </Button>
                  {!profile.eventType && (
                    <Button
                      size="xs"
                      variant="outline"
                      color="ptbError"
                      leftSection={<Trash2 size={13} />}
                      onClick={() => removeProfile(profile.id)}
                    >
                      Delete Profile
                    </Button>
                  )}
                </Group>
              </Stack>
            </Accordion.Panel>
          </Accordion.Item>
        ))}
      </Accordion>

      <Group justify="space-between">
        <Button size="xs" variant="light" leftSection={<Plus size={14} />} onClick={addProfile}>
          Add Reward Profile
        </Button>
        <Button
          size="xs"
          leftSection={<Save size={13} />}
          loading={saving}
          disabled={saving}
          onClick={onSave}
        >
          Save Reward Profiles
        </Button>
      </Group>
    </Stack>
  );
}
