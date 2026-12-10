import {
  Accordion,
  ActionIcon,
  Badge,
  Button,
  Group,
  Modal,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Table,
  Text,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import {
  Copy,
  ExternalLink,
  Play,
  Plus,
  RefreshCw,
  RotateCcw,
  Save,
  Sparkles,
  Square,
  Trash2,
  Zap,
} from 'lucide-react';
import { useMemo, useRef, useState } from 'react';
import {
  cleanOrphanedTournamentCategories,
  cloneAndStartTournament,
  deleteFishingTournament,
  duplicateFishingTournament,
  endFishingTournament,
  getScoreCategoryLabel,
  getTournamentStatusLabel,
  launchQuickTournament,
  reopenFishingTournament,
  saveQuickTournamentTemplate,
  startFishingTournament,
  TOURNAMENT_SCORE_CATEGORY_OPTIONS,
  type FishingOptionDto,
  type FishingTournamentAdminDto,
  type FishTypeAdminDto,
  type QuickTournamentRewardEntryDto,
} from '../../../api/fishingAdminApi';

interface FishingTournamentsTabProps {
  tournaments: FishingTournamentAdminDto[];
  quickTournamentRewards: QuickTournamentRewardEntryDto[];
  fishTypes: FishTypeAdminDto[];
  pointTypes: FishingOptionDto[];
  onRefresh: () => void;
}

const CATEGORY_THEME_PREFIX = 'cat:';

export function findDuplicatePayoutRows(rows: QuickTournamentRewardEntryDto[]): Set<number> {
  const seen = new Set<string>();
  const dupes = new Set<number>();
  rows.forEach((r, i) => {
    const key = `${r.placement}|${r.pointTypeId}`;
    if (seen.has(key)) dupes.add(i);
    else seen.add(key);
  });
  return dupes;
}

export function FishingTournamentsTab({
  tournaments,
  quickTournamentRewards,
  fishTypes,
  pointTypes,
  onRefresh,
}: FishingTournamentsTabProps) {
  // Quick launcher state
  const [theme, setTheme] = useState('Random');
  const [scoreOverride, setScoreOverride] = useState<string | null>(null);
  const [durationMinutes, setDurationMinutes] = useState<number>(10);
  const [pairWithFrenzy, setPairWithFrenzy] = useState(true);
  const [frenzyMultiplier, setFrenzyMultiplier] = useState<number | string>(1.75);
  const [customName, setCustomName] = useState('');
  const [payoutTemplate, setPayoutTemplateState] =
    useState<QuickTournamentRewardEntryDto[]>(quickTournamentRewards);
  const templateRevRef = useRef(0);
  const updatePayoutTemplate = (
    updater: (prev: QuickTournamentRewardEntryDto[]) => QuickTournamentRewardEntryDto[],
  ) => {
    templateRevRef.current += 1;
    setPayoutTemplateState(updater);
  };
  const duplicateTemplateRows = useMemo(() => findDuplicatePayoutRows(payoutTemplate), [payoutTemplate]);

  // Confirm modal state
  const [confirmAction, setConfirmAction] = useState<{
    kind: 'duplicate' | 'end' | 'reopen' | 'delete';
    tournament: FishingTournamentAdminDto;
  } | null>(null);

  const enabledCategories = useMemo(() => {
    const set = new Set<string>();
    for (const f of fishTypes) {
      if (!f.enabled) continue;
      for (const c of f.categories) {
        if (c.trim()) set.add(c.trim());
      }
    }
    return Array.from(set).sort((a, b) => a.localeCompare(b));
  }, [fishTypes]);

  const defaultPointTypeId = pointTypes[0]?.id ?? '';

  const quickLaunchMutation = useMutation({
    mutationFn: () =>
      launchQuickTournament({
        theme: theme.startsWith(CATEGORY_THEME_PREFIX) ? theme.slice(CATEGORY_THEME_PREFIX.length) : theme,
        themeIsCategory: theme.startsWith(CATEGORY_THEME_PREFIX),
        durationMinutes,
        customName: customName.trim() || null,
        scoreCategoryOverride: scoreOverride ? Number.parseInt(scoreOverride, 10) : null,
        pairWithFrenzy,
        frenzyMultiplier:
          typeof frenzyMultiplier === 'number'
            ? frenzyMultiplier
            : Number.parseFloat(String(frenzyMultiplier)) || 1.75,
        // An empty list means no payouts; null would fall back to the saved template.
        rewardOverrides: payoutTemplate,
      }),
    onSuccess: (result) => {
      notifications.show(
        result.warning
          ? { color: 'ptbWarning', message: `Launched '${result.tournament.name}'. ${result.warning}` }
          : { color: 'ptbSuccess', message: `Launched tournament '${result.tournament.name}'!` },
      );
      setCustomName('');
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to launch tournament.',
      }),
  });

  const saveTemplateMutation = useMutation({
    mutationFn: (vars: { rows: QuickTournamentRewardEntryDto[]; rev: number }) =>
      saveQuickTournamentTemplate(vars.rows),
    onSuccess: (saved, vars) => {
      if (templateRevRef.current === vars.rev) setPayoutTemplateState(saved);
      notifications.show({ color: 'ptbSuccess', message: 'Saved default payout template.' });
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to save payout template.',
      }),
  });

  const cleanOrphanedMutation = useMutation({
    mutationFn: cleanOrphanedTournamentCategories,
    onSuccess: (res) => {
      notifications.show({
        color: 'ptbInfo',
        message: `Cleaned ${res.removedCount} orphaned category reference(s).`,
      });
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Cleanup failed.',
      }),
  });

  const quickRowActionMutation = useMutation({
    mutationFn: async (vars: { kind: 'clone-start' | 'start'; id: string }) =>
      vars.kind === 'clone-start' ? cloneAndStartTournament(vars.id, 10) : startFishingTournament(vars.id),
    onSuccess: (t) => {
      notifications.show({ color: 'ptbSuccess', message: `Tournament '${t.name}' is now live!` });
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Tournament action failed.',
      }),
  });

  const confirmMutation = useMutation({
    mutationFn: async (action: NonNullable<typeof confirmAction>) => {
      if (action.kind === 'duplicate') return duplicateFishingTournament(action.tournament.id);
      if (action.kind === 'end') return endFishingTournament(action.tournament.id);
      if (action.kind === 'reopen') return reopenFishingTournament(action.tournament.id);
      return deleteFishingTournament(action.tournament.id);
    },
    onSuccess: (_, action) => {
      setConfirmAction(null);
      notifications.show({
        color: action.kind === 'delete' ? 'ptbWarning' : 'ptbSuccess',
        message: `Completed '${action.kind}' for '${action.tournament.name}'.`,
      });
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Tournament action failed.',
      }),
  });

  const quickLabel =
    durationMinutes <= 15 ? 'Blitz' : durationMinutes <= 45 ? 'Derby' : 'Tournament';

  return (
    <Stack gap="md">
      {/* Quick / Blitz Downtime Launcher */}
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Group justify="space-between" align="center" wrap="wrap" gap="xs">
            <div>
              <Text fw={700} size="sm">Quick / Blitz Tournament Launcher</Text>
              <Text size="xs" c="dimmed">
                Launch a timed fishing event with optional paired Frenzy and multi-point podium payouts.
              </Text>
            </div>
            <Group gap="xs">
              <Button
                component="a"
                href="/fishing-tournaments.html"
                target="_blank"
                rel="noreferrer"
                size="xs"
                variant="outline"
                rightSection={<ExternalLink size={12} />}
              >
                Open Overlay
              </Button>
              <Button
                size="xs"
                leftSection={<Zap size={13} />}
                loading={quickLaunchMutation.isPending}
                disabled={quickLaunchMutation.isPending || duplicateTemplateRows.size > 0}
                onClick={() => quickLaunchMutation.mutate()}
              >
                Launch {durationMinutes}m {quickLabel}
              </Button>
            </Group>
          </Group>

          <SimpleGrid cols={{ base: 1, sm: 2, md: 4 }} spacing="xs">
            <Select
              size="xs"
              label="Theme / Category"
              allowDeselect={false}
              data={[
                { value: 'Random', label: 'Random Category' },
                { value: 'AllFish', label: 'All Fish' },
                ...enabledCategories.map((c) => ({ value: `${CATEGORY_THEME_PREFIX}${c}`, label: c })),
              ]}
              value={theme}
              onChange={(v) => v && setTheme(v)}
            />
            <Select
              size="xs"
              label="Score Category"
              clearable
              placeholder="Auto / Random"
              data={TOURNAMENT_SCORE_CATEGORY_OPTIONS.filter((o) => o.value !== '0').map((o) => ({
                value: o.value,
                label: o.label,
              }))}
              value={scoreOverride}
              onChange={setScoreOverride}
            />
            <Stack gap={4}>
              <NumberInput
                size="xs"
                label="Duration (minutes)"
                min={1}
                max={240}
                allowDecimal={false}
                value={durationMinutes}
                onChange={(v) => typeof v === 'number' && setDurationMinutes(v)}
              />
              <Group gap={4}>
                {[5, 10, 15, 30].map((m) => (
                  <Button
                    key={m}
                    size="compact-xs"
                    variant={durationMinutes === m ? 'filled' : 'outline'}
                    onClick={() => setDurationMinutes(m)}
                  >
                    {m}m
                  </Button>
                ))}
              </Group>
            </Stack>
            <TextInput
              size="xs"
              label="Custom Name (optional)"
              placeholder="Auto-named if blank"
              value={customName}
              onChange={(e) => setCustomName(e.currentTarget.value)}
            />
          </SimpleGrid>

          <Group gap="md" align="center" wrap="wrap">
            <Switch
              size="xs"
              label="Pair with Fishing Frenzy"
              checked={pairWithFrenzy}
              onChange={(e) => setPairWithFrenzy(e.currentTarget.checked)}
            />
            {pairWithFrenzy && (
              <NumberInput
                size="xs"
                label="Frenzy Multiplier"
                min={1.1}
                max={10.0}
                step={0.25}
                decimalScale={2}
                suffix="x"
                value={frenzyMultiplier}
                onChange={setFrenzyMultiplier}
                w={140}
              />
            )}
          </Group>

          <Accordion variant="separated">
            <Accordion.Item value="payout-template">
              <Accordion.Control>
                <Text size="xs" fw={600}>
                  Default Multi-Point Payout Template ({payoutTemplate.length} rows)
                </Text>
              </Accordion.Control>
              <Accordion.Panel>
                <Stack gap="xs">
                  {payoutTemplate.map((row, idx) => (
                    <Group key={`tpl-${idx}`} gap="xs" align="flex-end" wrap="wrap">
                      <Select
                        size="xs"
                        label="Place"
                        allowDeselect={false}
                        data={['1', '2', '3', '4', '5'].map((p) => ({ value: p, label: `#${p}` }))}
                        value={String(row.placement)}
                        error={duplicateTemplateRows.has(idx) ? 'Duplicate' : undefined}
                        onChange={(v) =>
                          v &&
                          updatePayoutTemplate((prev) =>
                            prev.map((r, i) =>
                              i === idx ? { ...r, placement: Number.parseInt(v, 10) } : r,
                            ),
                          )
                        }
                        w={85}
                      />
                      <Select
                        size="xs"
                        label="Point Type"
                        allowDeselect={false}
                        data={pointTypes.map((p) => ({ value: p.id, label: p.name }))}
                        value={row.pointTypeId || null}
                        onChange={(v) =>
                          v &&
                          updatePayoutTemplate((prev) =>
                            prev.map((r, i) => (i === idx ? { ...r, pointTypeId: v } : r)),
                          )
                        }
                        w={170}
                      />
                      <NumberInput
                        size="xs"
                        label="Points"
                        min={0}
                        allowDecimal={false}
                        value={row.points}
                        onChange={(v) =>
                          typeof v === 'number' &&
                          updatePayoutTemplate((prev) =>
                            prev.map((r, i) => (i === idx ? { ...r, points: v } : r)),
                          )
                        }
                        w={120}
                      />
                      <NumberInput
                        size="xs"
                        label="Bonus Gold"
                        placeholder="Optional"
                        min={0}
                        allowDecimal={false}
                        value={row.goldAmount ?? ''}
                        onChange={(v) =>
                          updatePayoutTemplate((prev) =>
                            prev.map((r, i) =>
                              i === idx ? { ...r, goldAmount: typeof v === 'number' ? v : null } : r,
                            ),
                          )
                        }
                        w={115}
                      />
                      <ActionIcon
                        size="sm"
                        variant="subtle"
                        color="ptbError"
                        aria-label="Remove payout row"
                        onClick={() =>
                          updatePayoutTemplate((prev) => prev.filter((_, i) => i !== idx))
                        }
                      >
                        <Trash2 size={14} />
                      </ActionIcon>
                    </Group>
                  ))}
                  {duplicateTemplateRows.size > 0 && (
                    <Text size="xs" c="red">
                      Some placements have more than one row for the same point type. Combine them into one row
                      before saving or launching.
                    </Text>
                  )}
                  {payoutTemplate.length === 0 && (
                    <Text size="xs" c="dimmed">
                      No payout rows: a launch now awards no points. Add rows (or reload the page to restore the
                      saved template) to pay winners.
                    </Text>
                  )}
                  <Group gap="xs">
                    <Button
                      size="compact-xs"
                      variant="light"
                      leftSection={<Plus size={12} />}
                      disabled={pointTypes.length === 0}
                      onClick={() =>
                        updatePayoutTemplate((prev) => [
                          ...prev,
                          {
                            placement: Math.min(5, prev.length + 1),
                            pointTypeId: defaultPointTypeId,
                            points: 1000,
                            goldAmount: null,
                          },
                        ])
                      }
                    >
                      Add Point Payout
                    </Button>
                    <Button
                      size="compact-xs"
                      leftSection={<Save size={12} />}
                      loading={saveTemplateMutation.isPending}
                      disabled={saveTemplateMutation.isPending || duplicateTemplateRows.size > 0}
                      onClick={() =>
                        saveTemplateMutation.mutate({ rows: payoutTemplate, rev: templateRevRef.current })
                      }
                    >
                      Save Default Template
                    </Button>
                  </Group>
                </Stack>
              </Accordion.Panel>
            </Accordion.Item>
          </Accordion>
        </Stack>
      </Paper>

      {/* Active & Past Tournaments Table */}
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Group justify="space-between" align="center" wrap="wrap" gap="xs">
            <Text fw={700} size="sm">Active &amp; Past Tournaments ({tournaments.length})</Text>
            <Group gap="xs">
              <Button
                size="xs"
                variant="outline"
                leftSection={<Sparkles size={13} />}
                loading={cleanOrphanedMutation.isPending}
                onClick={() => cleanOrphanedMutation.mutate()}
              >
                Clean Orphaned Categories
              </Button>
              <Button size="xs" variant="subtle" leftSection={<RefreshCw size={13} />} onClick={onRefresh}>
                Refresh
              </Button>
            </Group>
          </Group>

          <Table.ScrollContainer minWidth={780}>
            <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Name</Table.Th>
                  <Table.Th>Status</Table.Th>
                  <Table.Th>Scoring</Table.Th>
                  <Table.Th>Eligible Fish</Table.Th>
                  <Table.Th>Categories</Table.Th>
                  <Table.Th>Rewards</Table.Th>
                  <Table.Th ta="right">Actions</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {tournaments.length === 0 ? (
                  <Table.Tr>
                    <Table.Td colSpan={7}>
                      <Text size="sm" c="dimmed" ta="center" py="md">
                        No fishing tournaments yet. Launch a Quick Blitz above.
                      </Text>
                    </Table.Td>
                  </Table.Tr>
                ) : (
                  tournaments.map((t) => (
                    <Table.Tr key={t.id}>
                      <Table.Td>
                        <Text size="xs" fw={700}>{t.name}</Text>
                        {t.description && (
                          <Text size="10px" c="dimmed" lineClamp={1}>{t.description}</Text>
                        )}
                      </Table.Td>
                      <Table.Td>
                        <Badge
                          size="xs"
                          variant="light"
                          color={
                            t.status === 2
                              ? 'ptbSuccess'
                              : t.status === 1
                                ? 'ptbInfo'
                                : t.status === 3
                                  ? 'gray'
                                  : 'ptbWarning'
                          }
                        >
                          {getTournamentStatusLabel(t.status)}
                        </Badge>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs">{getScoreCategoryLabel(t.primaryScoreCategory)}</Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs">{t.effectiveEligibleFishCount}</Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs">{t.eligibleCategories.length}</Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs">{t.rewardRules.length}</Text>
                      </Table.Td>
                      <Table.Td ta="right">
                        <Group gap={4} justify="flex-end" wrap="nowrap">
                          <Tooltip label="Clone & Launch 10m Quick Blitz">
                            <ActionIcon
                              size="sm"
                              variant="subtle"
                              color="ptbInfo"
                              disabled={quickRowActionMutation.isPending}
                              onClick={() =>
                                quickRowActionMutation.mutate({ kind: 'clone-start', id: t.id })
                              }
                            >
                              <Zap size={13} />
                            </ActionIcon>
                          </Tooltip>
                          <Tooltip label="Duplicate as Draft">
                            <ActionIcon
                              size="sm"
                              variant="subtle"
                              onClick={() => setConfirmAction({ kind: 'duplicate', tournament: t })}
                            >
                              <Copy size={13} />
                            </ActionIcon>
                          </Tooltip>
                          {(t.status === 0 || t.status === 1) && (
                            <Tooltip label="Start Tournament">
                              <ActionIcon
                                size="sm"
                                variant="subtle"
                                color="ptbSuccess"
                                disabled={quickRowActionMutation.isPending}
                                onClick={() =>
                                  quickRowActionMutation.mutate({ kind: 'start', id: t.id })
                                }
                              >
                                <Play size={13} />
                              </ActionIcon>
                            </Tooltip>
                          )}
                          {(t.status === 1 || t.status === 2) && (
                            <Tooltip label="End Tournament">
                              <ActionIcon
                                size="sm"
                                variant="subtle"
                                color="ptbWarning"
                                onClick={() => setConfirmAction({ kind: 'end', tournament: t })}
                              >
                                <Square size={13} />
                              </ActionIcon>
                            </Tooltip>
                          )}
                          {(t.status === 3 || t.status === 4) && (
                            <Tooltip label="Reopen Tournament">
                              <ActionIcon
                                size="sm"
                                variant="subtle"
                                color="ptbInfo"
                                onClick={() => setConfirmAction({ kind: 'reopen', tournament: t })}
                              >
                                <RotateCcw size={13} />
                              </ActionIcon>
                            </Tooltip>
                          )}
                          <Tooltip label="Delete Tournament">
                            <ActionIcon
                              size="sm"
                              variant="subtle"
                              color="ptbError"
                              onClick={() => setConfirmAction({ kind: 'delete', tournament: t })}
                            >
                              <Trash2 size={13} />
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

      {/* Confirm Action Modal */}
      <Modal
        opened={Boolean(confirmAction)}
        onClose={() => {
          if (!confirmMutation.isPending) setConfirmAction(null);
        }}
        closeOnClickOutside={!confirmMutation.isPending}
        closeOnEscape={!confirmMutation.isPending}
        withCloseButton={!confirmMutation.isPending}
        title="Confirm Tournament Action"
        size="sm"
        centered
      >
        <Stack gap="md">
          <Text size="sm">
            {confirmAction?.kind === 'duplicate'
              ? `Create a draft copy of '${confirmAction.tournament.name}'?`
              : confirmAction?.kind === 'end'
                ? `End tournament '${confirmAction.tournament.name}' now and settle rewards?`
                : confirmAction?.kind === 'reopen'
                  ? `Reopen tournament '${confirmAction.tournament.name}'? This resets it to Scheduled and clears linked catches from the prior run.`
                  : `Delete tournament '${confirmAction?.tournament.name}'? This cannot be undone.`}
          </Text>
          <Group justify="flex-end" gap="xs">
            <Button
              size="xs"
              variant="default"
              disabled={confirmMutation.isPending}
              onClick={() => setConfirmAction(null)}
            >
              Cancel
            </Button>
            <Button
              size="xs"
              color={confirmAction?.kind === 'delete' ? 'ptbError' : 'ptbPrimary'}
              loading={confirmMutation.isPending}
              disabled={confirmMutation.isPending}
              onClick={() => confirmAction && confirmMutation.mutate(confirmAction)}
            >
              Confirm
            </Button>
          </Group>
        </Stack>
      </Modal>
    </Stack>
  );
}
