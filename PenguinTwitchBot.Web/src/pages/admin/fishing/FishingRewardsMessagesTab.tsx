import {
  Accordion,
  ActionIcon,
  Alert,
  Button,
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
import { useMutation } from '@tanstack/react-query';
import { ExternalLink, Plus, RotateCcw, Save, Trash2, Wand2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  CATCH_REWARD_MODE_OPTIONS,
  FISH_RARITY_OPTIONS,
  saveFishingCatchRewards,
  saveFishingMessages,
  type FishingCatchRewardRuleDto,
  type FishingMessageSettingsDto,
  type FishingOptionDto,
  type FishTypeAdminDto,
} from '../../../api/fishingAdminApi';

interface FishingRewardsMessagesTabProps {
  catchRewards: FishingCatchRewardRuleDto[];
  messages: FishingMessageSettingsDto;
  defaultMessages: FishingMessageSettingsDto;
  pointTypes: FishingOptionDto[];
  fishTypes: FishTypeAdminDto[];
  onRefresh: () => void;
}

interface MessageFieldSpec {
  key: keyof FishingMessageSettingsDto;
  label: string;
  description: string;
}

const FRENZY_MESSAGE_FIELDS: MessageFieldSpec[] = [
  { key: 'frenzyStart', label: 'Frenzy Start', description: 'Placeholders: {name}, {minutes}, {bonus}' },
  { key: 'frenzyEnd', label: 'Frenzy End', description: 'Placeholders: {name}' },
  { key: 'frenzyStatusActive', label: 'Frenzy Status (Active)', description: 'Placeholders: {name}, {bonus}, {remaining}' },
  { key: 'frenzyStatusNone', label: 'Frenzy Status (None)', description: 'Placeholders: {modHint}' },
];

const TOURNAMENT_MESSAGE_FIELDS: MessageFieldSpec[] = [
  { key: 'quickTournamentStart', label: 'Quick Tournament Start', description: 'Placeholders: {name}, {minutes}, {category}, {frenzyNote}' },
  { key: 'tournamentFirstLeader', label: 'First Leader', description: 'Placeholders: {leader}, {tournament}, {score}' },
  { key: 'tournamentLeadChange', label: 'Lead Change', description: 'Placeholders: {leader}, {previousLeader}, {tournament}, {score}' },
  { key: 'tournamentTwoMinuteWarning', label: '2-Minute Warning', description: 'Placeholders: {tournament}, {leaderNote}' },
  { key: 'tournamentThirtySecondWarning', label: '30-Second Warning', description: 'Placeholders: {tournament}, {leaderNote}' },
  { key: 'tournamentEnd', label: 'Tournament End (With Winners)', description: 'Placeholders: {tournament}, {podium}' },
  { key: 'tournamentEndNoWinners', label: 'Tournament End (No Winners)', description: 'Placeholders: {tournament}' },
  { key: 'tournamentEndTts', label: 'Tournament End TTS', description: 'Placeholders: {tournament}, {podium}' },
  { key: 'tournamentEndTtsNoWinners', label: 'Tournament End TTS (No Winners)', description: 'Placeholders: {tournament}' },
];

const COMMAND_RESPONSE_FIELDS: MessageFieldSpec[] = [
  { key: 'statsResponse', label: 'Stats Response', description: 'Placeholders: {user}, {gold}, {catches}, {caughtSpecies}, {totalSpecies}, {percent}, {bestPart}' },
  { key: 'gearResponse', label: 'Gear Response', description: 'Placeholders: {user}, {gear}, {repairHint}' },
  { key: 'gearEmptyResponse', label: 'Gear Empty Response', description: 'Placeholders: {user}' },
  { key: 'repairSuccessResponse', label: 'Repair Success', description: 'Placeholders: {user}, {cost}, {gold}' },
  { key: 'repairNoneNeededResponse', label: 'Repair None Needed', description: 'Placeholders: {user}' },
  { key: 'dexSummaryResponse', label: 'Dex Summary', description: 'Placeholders: {user}, {caughtSpecies}, {totalSpecies}, {percent}, {people} (people fish per category, e.g. " | Subscribers: 3/40")' },
  { key: 'dexFishCaughtResponse', label: 'Dex Fish Caught', description: 'Placeholders: {user}, {fish}, {rarity}, {count}, {stars}, {weight}, {gold}' },
  { key: 'dexFishUncaughtResponse', label: 'Dex Fish Uncaught', description: 'Placeholders: {fish}, {rarity}, {categories}, {weight}, {gold}' },
];

function previewRulePayout(
  rule: FishingCatchRewardRuleDto,
  rarity: number,
  stars: number,
  weight: number,
  gold: number,
  isNewDex: boolean,
): number {
  if (!rule.enabled) return 0;
  if (rule.minRarity != null && rarity < rule.minRarity) return 0;
  if (rule.maxRarity != null && rarity > rule.maxRarity) return 0;
  let base: number;
  if (rule.mode === 0) {
    base = rule.flatAmount;
  } else {
    const starMult =
      stars >= 3 ? rule.star3Multiplier : stars === 2 ? rule.star2Multiplier : rule.star1Multiplier;
    const metric = rule.mode === 2 ? weight : gold;
    base = metric * rule.baseMultiplier * starMult;
  }
  if (isNewDex && rule.newDexBonusPercent > 0) {
    base *= 1 + rule.newDexBonusPercent / 100;
  }
  return roundHalfEven(base);
}

// Must match C# Math.Round (banker's rounding) in FishingCatchRewardCalculator.
export function roundHalfEven(value: number): number {
  const floor = Math.floor(value);
  const diff = value - floor;
  if (Math.abs(diff - 0.5) < 1e-9) return floor % 2 === 0 ? floor : floor + 1;
  return Math.round(value);
}

export function FishingRewardsMessagesTab({
  catchRewards,
  messages,
  defaultMessages,
  pointTypes,
  fishTypes,
  onRefresh,
}: FishingRewardsMessagesTabProps) {
  const [rules, setRules] = useState<FishingCatchRewardRuleDto[]>(catchRewards);
  const [msgDraft, setMsgDraft] = useState<FishingMessageSettingsDto>(messages);

  const allCategories = useMemo(() => {
    const set = new Set<string>();
    for (const f of fishTypes) {
      for (const c of f.categories) {
        if (c.trim()) set.add(c.trim());
      }
    }
    return Array.from(set).sort((a, b) => a.localeCompare(b));
  }, [fishTypes]);

  const defaultPointTypeId = pointTypes[0]?.id ?? '';
  const pointTypeNameMap = useMemo(
    () => new Map(pointTypes.map((p) => [p.id.toLowerCase(), p.name])),
    [pointTypes],
  );

  const saveRewardsMutation = useMutation({
    mutationFn: (submitted: FishingCatchRewardRuleDto[]) => saveFishingCatchRewards(submitted),
    onSuccess: (saved, submitted) => {
      setRules((current) => current === submitted ? saved : current);
      notifications.show({ color: 'ptbSuccess', message: 'Catch reward rules saved.' });
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to save catch reward rules.',
      }),
  });

  const saveMessagesMutation = useMutation({
    mutationFn: (submitted: FishingMessageSettingsDto) => saveFishingMessages(submitted),
    onSuccess: (saved, submitted) => {
      setMsgDraft((current) => current === submitted ? saved : current);
      notifications.show({ color: 'ptbSuccess', message: 'Fishing chat messages saved.' });
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to save chat messages.',
      }),
  });

  const addRule = (preset?: Partial<FishingCatchRewardRuleDto>) => {
    if (!defaultPointTypeId) return;
    setRules((prev) => [
      ...prev,
      {
        pointTypeId: defaultPointTypeId,
        mode: 1,
        minRarity: null,
        maxRarity: null,
        categoryFilter: null,
        flatAmount: 0,
        baseMultiplier: 10,
        star1Multiplier: 1,
        star2Multiplier: 2,
        star3Multiplier: 4,
        newDexBonusPercent: 0,
        personalBestBonusPercent: 0,
        enabled: true,
        ...preset,
      },
    ]);
  };

  const updateRule = (idx: number, patch: Partial<FishingCatchRewardRuleDto>) => {
    setRules((prev) => prev.map((r, i) => (i === idx ? { ...r, ...patch } : r)));
  };

  const renderMessageFields = (fields: MessageFieldSpec[]) => (
    <SimpleGrid cols={{ base: 1, md: 2 }} spacing="sm">
      {fields.map((field) => (
        <TextInput
          key={field.key}
          size="xs"
          label={field.label}
          description={field.description}
          value={msgDraft[field.key] ?? ''}
          onChange={(e) => {
            const val = e.currentTarget.value;
            setMsgDraft((prev) => ({ ...prev, [field.key]: val }));
          }}
          rightSection={
            <Tooltip label="Restore default">
              <ActionIcon
                size="sm"
                variant="subtle"
                color="gray"
                aria-label={`Reset ${field.label}`}
                onClick={() =>
                  setMsgDraft((prev) => ({ ...prev, [field.key]: defaultMessages[field.key] ?? '' }))
                }
              >
                <RotateCcw size={13} />
              </ActionIcon>
            </Tooltip>
          }
        />
      ))}
    </SimpleGrid>
  );

  const sampleMythicalText = rules
    .map((r) => {
      const amt = previewRulePayout(r, 5, 3, 25, 100, true);
      if (amt <= 0) return null;
      return `${amt.toLocaleString()} ${pointTypeNameMap.get(r.pointTypeId.toLowerCase()) ?? 'pts'}`;
    })
    .filter(Boolean)
    .join(', ');

  const sampleCommonText = rules
    .map((r) => {
      const amt = previewRulePayout(r, 0, 1, 2, 25, false);
      if (amt <= 0) return null;
      return `${amt.toLocaleString()} ${pointTypeNameMap.get(r.pointTypeId.toLowerCase()) ?? 'pts'}`;
    })
    .filter(Boolean)
    .join(', ');

  return (
    <Stack gap="md">
      {/* Multi-Point Catch Rewards */}
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Group justify="space-between" align="center" wrap="wrap" gap="xs">
            <div>
              <Text fw={700} size="sm">Built-In Multi-Point Catch Rewards</Text>
              <Text size="xs" c="dimmed">
                Automatically award channel points on catches based on rarity, stars, weight, gold, New Dex, or Personal Best.
              </Text>
            </div>
            <Group gap="xs">
              <Button
                size="xs"
                variant="light"
                leftSection={<Plus size={13} />}
                disabled={pointTypes.length === 0}
                onClick={() => addRule()}
              >
                Add Blank Rule
              </Button>
              <Button
                size="xs"
                leftSection={<Save size={13} />}
                loading={saveRewardsMutation.isPending}
                disabled={saveRewardsMutation.isPending}
                onClick={() => saveRewardsMutation.mutate(rules)}
              >
                Save Catch Reward Rules
              </Button>
            </Group>
          </Group>

          <Group gap="xs" wrap="wrap">
            <Button
              size="compact-xs"
              variant="outline"
              disabled={pointTypes.length === 0}
              onClick={() =>
                addRule({
                  mode: 1,
                  baseMultiplier: 1000,
                  star1Multiplier: 1,
                  star2Multiplier: 4,
                  star3Multiplier: 8,
                  newDexBonusPercent: 25,
                })
              }
            >
              + Gold &amp; Star-Scaled Payout (All Fish)
            </Button>
            <Button
              size="compact-xs"
              variant="outline"
              disabled={pointTypes.length === 0}
              onClick={() => addRule({ mode: 0, minRarity: 5, flatAmount: 50 })}
            >
              + Mythical Bonus Payout (Flat)
            </Button>
            <Button
              size="compact-xs"
              variant="outline"
              disabled={pointTypes.length === 0}
              onClick={() =>
                addRule({ mode: 0, minRarity: 4, flatAmount: 10, newDexBonusPercent: 50 })
              }
            >
              + Legendary+ Bonus (+50% New Dex)
            </Button>
          </Group>

          {rules.length > 0 && (
            <Alert color="ptbInfo" variant="light" py="xs">
              <Text size="xs">
                <b>Sample Payouts:</b> 100g 3-star Mythical (New Dex): <b>{sampleMythicalText || '0'}</b> · 25g 1-star Common: <b>{sampleCommonText || '0'}</b>
              </Text>
            </Alert>
          )}

          {rules.map((rule, idx) => (
            <Paper key={`rule-${idx}`} withBorder p="sm" radius="sm">
              <Stack gap="xs">
                <Group justify="space-between" wrap="wrap" gap="xs">
                  <Group gap="xs" wrap="wrap" style={{ flex: 1 }}>
                    <Select
                      size="xs"
                      label="Point Type"
                      allowDeselect={false}
                      data={pointTypes.map((p) => ({ value: p.id, label: p.name }))}
                      value={rule.pointTypeId || null}
                      onChange={(v) => v && updateRule(idx, { pointTypeId: v })}
                      w={170}
                    />
                    <Select
                      size="xs"
                      label="Mode"
                      allowDeselect={false}
                      data={[...CATCH_REWARD_MODE_OPTIONS]}
                      value={String(rule.mode)}
                      onChange={(v) => v !== null && updateRule(idx, { mode: Number.parseInt(v, 10) })}
                      w={140}
                    />
                    <Select
                      size="xs"
                      label="Min Rarity"
                      clearable
                      placeholder="Any"
                      data={FISH_RARITY_OPTIONS.map((o) => ({ value: o.value, label: o.label }))}
                      value={rule.minRarity != null ? String(rule.minRarity) : null}
                      onChange={(v) =>
                        updateRule(idx, { minRarity: v != null ? Number.parseInt(v, 10) : null })
                      }
                      w={130}
                    />
                    <Select
                      size="xs"
                      label="Category"
                      clearable
                      placeholder="All"
                      data={allCategories}
                      value={rule.categoryFilter ?? null}
                      onChange={(v) => updateRule(idx, { categoryFilter: v })}
                      w={150}
                    />
                  </Group>
                  <Group gap="xs" mt="md">
                    <Switch
                      size="xs"
                      label="Enabled"
                      checked={rule.enabled}
                      onChange={(e) => updateRule(idx, { enabled: e.currentTarget.checked })}
                    />
                    <ActionIcon
                      size="sm"
                      variant="subtle"
                      color="ptbError"
                      aria-label="Delete rule"
                      onClick={() => setRules((prev) => prev.filter((_, i) => i !== idx))}
                    >
                      <Trash2 size={14} />
                    </ActionIcon>
                  </Group>
                </Group>

                <SimpleGrid cols={{ base: 2, sm: 3, md: 6 }} spacing="xs">
                  {rule.mode === 0 ? (
                    <NumberInput
                      size="xs"
                      label="Flat Amount"
                      min={0}
                      allowDecimal={false}
                      value={rule.flatAmount}
                      onChange={(v) => typeof v === 'number' && updateRule(idx, { flatAmount: v })}
                    />
                  ) : (
                    <>
                      <NumberInput
                        size="xs"
                        label="Base Multiplier"
                        min={0}
                        step={1}
                        value={rule.baseMultiplier}
                        onChange={(v) =>
                          typeof v === 'number' && updateRule(idx, { baseMultiplier: v })
                        }
                      />
                      <NumberInput
                        size="xs"
                        label="1-Star Mult"
                        min={0}
                        step={0.5}
                        value={rule.star1Multiplier}
                        onChange={(v) =>
                          typeof v === 'number' && updateRule(idx, { star1Multiplier: v })
                        }
                      />
                      <NumberInput
                        size="xs"
                        label="2-Star Mult"
                        min={0}
                        step={0.5}
                        value={rule.star2Multiplier}
                        onChange={(v) =>
                          typeof v === 'number' && updateRule(idx, { star2Multiplier: v })
                        }
                      />
                      <NumberInput
                        size="xs"
                        label="3-Star Mult"
                        min={0}
                        step={0.5}
                        value={rule.star3Multiplier}
                        onChange={(v) =>
                          typeof v === 'number' && updateRule(idx, { star3Multiplier: v })
                        }
                      />
                    </>
                  )}
                  <NumberInput
                    size="xs"
                    label="New Dex Bonus %"
                    min={0}
                    max={500}
                    value={rule.newDexBonusPercent}
                    onChange={(v) =>
                      typeof v === 'number' && updateRule(idx, { newDexBonusPercent: v })
                    }
                  />
                  <NumberInput
                    size="xs"
                    label="PB Bonus %"
                    min={0}
                    max={500}
                    value={rule.personalBestBonusPercent}
                    onChange={(v) =>
                      typeof v === 'number' && updateRule(idx, { personalBestBonusPercent: v })
                    }
                  />
                </SimpleGrid>
              </Stack>
            </Paper>
          ))}
        </Stack>
      </Paper>

      {/* Fishing Automation Wizards */}
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Group justify="space-between" align="center" wrap="wrap">
            <div>
              <Text fw={700} size="sm">Fishing Automation Recipes</Text>
              <Text size="xs" c="dimmed">
                Wire Channel Point redemptions, Bits, or Commands to Fishing Multi-Cast, Quick Blitz Tournaments, or Frenzies in Actions Manager.
              </Text>
            </div>
            <Button
              component={Link}
              to="/actions/manage"
              size="xs"
              variant="outline"
              rightSection={<ExternalLink size={12} />}
            >
              Open Actions Manager
            </Button>
          </Group>
          <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
            {[
              {
                title: 'Fishing Multi-Cast / Event Cast',
                desc: 'Trigger bonus casts or multi-casts from Channel Points, Bits, or Subs.',
                recipeId: 'fishing-cast',
                label: 'Launch Multi-Cast Wizard',
              },
              {
                title: 'Quick Blitz Tournament',
                desc: 'Let viewers or mods launch a timed Fishing Blitz with automatic Frenzy.',
                recipeId: 'fishing-quick-tournament',
                label: 'Launch Blitz Wizard',
              },
              {
                title: 'Fishing Frenzy / Hotspot',
                desc: 'Trigger a stream-wide rarity multiplier or category hotspot automatically.',
                recipeId: 'fishing-frenzy',
                label: 'Launch Frenzy Wizard',
              },
            ].map((card) => (
              <Paper key={card.title} withBorder p="sm" radius="sm">
                <Stack gap="xs" justify="space-between" h="100%">
                  <div>
                    <Text fw={600} size="xs">{card.title}</Text>
                    <Text size="xs" c="dimmed">{card.desc}</Text>
                  </div>
                  <Button
                    component={Link}
                    to={`/actions/manage?recipe=${card.recipeId}`}
                    size="compact-xs"
                    variant="light"
                    leftSection={<Wand2 size={12} />}
                  >
                    {card.label}
                  </Button>
                </Stack>
              </Paper>
            ))}
          </SimpleGrid>
        </Stack>
      </Paper>

      {/* Fishing Chat Messages */}
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Group justify="space-between" align="center" wrap="wrap">
            <div>
              <Text fw={700} size="sm">Fishing Chat Messages</Text>
              <Text size="xs" c="dimmed">
                Clear any field to disable that chat announcement, or click the reset icon to restore default wording.
              </Text>
            </div>
            <Group gap="xs">
              <Button
                size="xs"
                variant="outline"
                leftSection={<RotateCcw size={13} />}
                onClick={() => setMsgDraft({ ...defaultMessages })}
              >
                Reset All
              </Button>
              <Button
                size="xs"
                leftSection={<Save size={13} />}
                loading={saveMessagesMutation.isPending}
                disabled={saveMessagesMutation.isPending}
                onClick={() => saveMessagesMutation.mutate(msgDraft)}
              >
                Save Messages
              </Button>
            </Group>
          </Group>

          <Accordion multiple variant="separated" defaultValue={['frenzy']}>
            <Accordion.Item value="frenzy">
              <Accordion.Control>Frenzy &amp; Hotspot Messages (4)</Accordion.Control>
              <Accordion.Panel>{renderMessageFields(FRENZY_MESSAGE_FIELDS)}</Accordion.Panel>
            </Accordion.Item>
            <Accordion.Item value="tournaments">
              <Accordion.Control>Quick Tournament &amp; Hype Announcements (9)</Accordion.Control>
              <Accordion.Panel>{renderMessageFields(TOURNAMENT_MESSAGE_FIELDS)}</Accordion.Panel>
            </Accordion.Item>
            <Accordion.Item value="commands">
              <Accordion.Control>Chat Command Responses (8)</Accordion.Control>
              <Accordion.Panel>{renderMessageFields(COMMAND_RESPONSE_FIELDS)}</Accordion.Panel>
            </Accordion.Item>
          </Accordion>
        </Stack>
      </Paper>
    </Stack>
  );
}
