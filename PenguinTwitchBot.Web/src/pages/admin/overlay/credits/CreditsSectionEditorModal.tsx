import {
  ActionIcon,
  Badge,
  Button,
  Checkbox,
  Divider,
  Group,
  Modal,
  MultiSelect,
  NumberInput,
  Paper,
  ScrollArea,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Text,
  TextInput,
} from '@mantine/core';
import { Plus, Trash2 } from 'lucide-react';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { fetchScoredGames } from '../../../../api/gameRecordsApi';
import { MediaUrlPicker } from '../../../../components/MediaUrlPicker';
import { SEASON_BOARD_TITLES } from '../../../fishing/fishingHelpers';
import { CREDIT_SECTION_SOURCES, type CreditsSectionConfig } from './creditsTypes';

interface CreditsSectionEditorModalProps {
  opened: boolean;
  initial: CreditsSectionConfig;
  isNew: boolean;
  onClose: () => void;
  onSave: (section: CreditsSectionConfig) => void;
}

const PRESETS: Array<{ label: string; title: string; sources: string[]; template: string; sort?: string; aggregation?: string }> = [
  { label: 'All Subscribers', title: 'Subscribers', sources: ['NewSubscribers', 'Resubscribers'], template: '{name} x{amount}' },
  { label: 'Sub Gifters', title: 'Sub Gifters', sources: ['SubGifters'], template: '{name} x{amount}' },
  { label: 'All Bits', title: 'Cheers & Bits', sources: ['CheersAndBits', 'BitsPowerUps'], template: '{name} - {amount} bits' },
  { label: 'Incoming Raids', title: 'Raids', sources: ['IncomingRaids'], template: '{name} x{amount}' },
  { label: 'Top Supporters', title: 'Top Supporters', sources: ['TopSupporters'], template: '{name}' },
  { label: 'Game Leaders', title: 'Game Leaders', sources: ['OverlayGameLeaders'], template: '{name} - {detail}', sort: 'MostRecent', aggregation: 'IndividualEvents' },
  { label: 'Fishing Leaders', title: 'Fishing Leaders', sources: ['FishingSeasonLeaders'], template: '{name} - {detail}' },
  { label: 'Custom Cast', title: 'Special Thanks', sources: ['CustomStatic'], template: '{name} - {detail}' },
];

export function CreditsSectionEditorModal({
  opened,
  initial,
  isNew,
  onClose,
  onSave,
}: CreditsSectionEditorModalProps) {
  const [edit, setEdit] = useState<CreditsSectionConfig>(() => ({
    ...initial,
    sourceTypes: [...(initial.sourceTypes ?? [])],
    staticEntries: [...(initial.staticEntries ?? [])],
  }));

  const toggleSource = (key: string, checked: boolean) => {
    setEdit((prev) => ({
      ...prev,
      sourceTypes: checked
        ? Array.from(new Set([...prev.sourceTypes, key]))
        : prev.sourceTypes.filter((s) => s !== key),
    }));
  };

  const groups = Array.from(
    CREDIT_SECTION_SOURCES.reduce((map, src) => {
      const list = map.get(src.group) ?? [];
      list.push(src);
      map.set(src.group, list);
      return map;
    }, new Map<string, Array<(typeof CREDIT_SECTION_SOURCES)[number]>>()),
  );

  const gamesQuery = useQuery({ queryKey: ['scored-games'], queryFn: ({ signal }) => fetchScoredGames(signal), staleTime: Infinity });

  const hasSource = (k: string) => edit.sourceTypes.includes(k);

  return (
    <Modal opened={opened} onClose={onClose} title={isNew ? 'Add Credits Section' : `Edit Section: ${edit.title}`} centered size="xl">
      <ScrollArea.Autosize mah="72vh" pr="xs">
        <Stack gap="md">
          <Paper withBorder p="sm">
            <Text fw={600} size="xs" mb={6}>Quick Grouping Presets</Text>
            <Group gap="xs" wrap="wrap">
              {PRESETS.map((p) => (
                <Button
                  key={p.label}
                  size="compact-xs"
                  variant="outline"
                  onClick={() =>
                    setEdit((prev) => ({
                      ...prev,
                      title: p.title,
                      sourceTypes: [...p.sources],
                      entryFormatTemplate: p.template,
                      sortMode: p.sort ?? 'HighestAmount',
                      aggregationMode: p.aggregation ?? 'CombineByUserSum',
                    }))
                  }
                >
                  {p.label}
                </Button>
              ))}
            </Group>
          </Paper>

          <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
            <TextInput label="Section Header Title" required value={edit.title} onChange={(e) => setEdit({ ...edit, title: e.currentTarget.value })} />
            <TextInput label="Section Subtitle (optional)" value={edit.subtitle ?? ''} onChange={(e) => setEdit({ ...edit, subtitle: e.currentTarget.value || null })} />
          </SimpleGrid>
          <MediaUrlPicker
            label="Header Image URL (optional)"
            kind="image"
            value={edit.headerImageUrl ?? ''}
            onChange={(v) => setEdit({ ...edit, headerImageUrl: v || null })}
          />

          <Paper withBorder p="sm">
            <Group justify="space-between" mb="xs">
              <Text fw={600} size="xs">Included Sources</Text>
              <Badge size="xs" variant="light">{edit.sourceTypes.length} selected</Badge>
            </Group>
            <Stack gap="xs">
              {groups.map(([grp, items]) => (
                <div key={grp}>
                  <Text size="10px" fw={700} tt="uppercase" c="var(--ptb-primary)" mb={4}>{grp}</Text>
                  <SimpleGrid cols={{ base: 1, sm: 2 }} spacing={4}>
                    {items.map((src) => (
                      <Checkbox
                        key={src.key}
                        size="xs"
                        label={src.label}
                        checked={hasSource(src.key)}
                        onChange={(e) => toggleSource(src.key, e.currentTarget.checked)}
                      />
                    ))}
                  </SimpleGrid>
                </div>
              ))}
            </Stack>
          </Paper>

          <Paper withBorder p="sm">
            <Text fw={600} size="xs" mb="xs">Visibility, Layout &amp; Avatars</Text>
            <Stack gap="sm">
              <Group gap="lg" wrap="wrap">
                <Switch size="xs" label="Section Enabled" checked={edit.enabled} onChange={(e) => setEdit({ ...edit, enabled: e.currentTarget.checked })} />
                <Switch size="xs" label="Hide automatically when empty" checked={edit.hideWhenEmpty} onChange={(e) => setEdit({ ...edit, hideWhenEmpty: e.currentTarget.checked })} />
              </Group>
              {!edit.hideWhenEmpty && (
                <TextInput label="Empty Fallback Text" value={edit.emptyFallbackText ?? ''} onChange={(e) => setEdit({ ...edit, emptyFallbackText: e.currentTarget.value || null })} />
              )}
              <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
                <Select
                  size="xs"
                  label="Layout Override"
                  data={[
                    { value: 'InheritTheme', label: 'Inherit Theme' },
                    { value: 'SingleColumn', label: 'Single Column' },
                    { value: 'Grid2', label: '2-Column Grid' },
                    { value: 'Grid3', label: '3-Column Grid' },
                    { value: 'Grid4', label: '4-Column Grid' },
                    { value: 'InlinePills', label: 'Inline Pills' },
                    { value: 'AvatarCards', label: 'Avatar Cards' },
                    { value: 'ClassicCast', label: 'Classic Cast' },
                  ]}
                  value={edit.layoutOverride}
                  onChange={(v) => v && setEdit({ ...edit, layoutOverride: v })}
                />
                <Select
                  size="xs"
                  label="Avatar Visibility"
                  data={[
                    { value: 'InheritTheme', label: 'Inherit Theme' },
                    { value: 'Show', label: 'Always Show' },
                    { value: 'Hide', label: 'Hide' },
                  ]}
                  value={edit.avatarMode}
                  onChange={(v) => v && setEdit({ ...edit, avatarMode: v })}
                />
                <NumberInput
                  size="xs"
                  label="Avatar Size Override (px)"
                  min={16}
                  max={160}
                  allowDecimal={false}
                  value={edit.avatarSizePxOverride ?? ''}
                  onChange={(v) => setEdit({ ...edit, avatarSizePxOverride: typeof v === 'number' ? v : null })}
                />
              </SimpleGrid>
            </Stack>
          </Paper>

          <Paper withBorder p="sm">
            <Text fw={600} size="xs" mb="xs">Formatting, Grouping &amp; Filtering</Text>
            <Stack gap="sm">
              <Group align="flex-end" wrap="wrap">
                <TextInput
                  size="xs"
                  label="Entry Format Template"
                  style={{ flex: 1, minWidth: 200 }}
                  value={edit.entryFormatTemplate}
                  onChange={(e) => setEdit({ ...edit, entryFormatTemplate: e.currentTarget.value })}
                />
                <Switch size="xs" label="Show {amount}" checked={edit.showAmount} onChange={(e) => setEdit({ ...edit, showAmount: e.currentTarget.checked })} />
              </Group>
              <Group gap={4}>
                <Text size="11px" c="dimmed">Insert token:</Text>
                {['{name}', '{amount}', '{detail}', '{tier}'].map((tok) => (
                  <Button key={tok} size="compact-xs" variant="subtle" onClick={() => setEdit({ ...edit, entryFormatTemplate: `${edit.entryFormatTemplate}${tok}` })}>
                    {tok}
                  </Button>
                ))}
              </Group>
              <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                <Select
                  size="xs"
                  label="User Aggregation"
                  data={[
                    { value: 'CombineByUserSum', label: 'Combine by User (Sum Amount)' },
                    { value: 'UniqueUsersLatest', label: 'Unique Users (Keep Latest)' },
                    { value: 'UniqueUsersHighest', label: 'Unique Users (Keep Highest)' },
                    { value: 'IndividualEvents', label: 'Individual Events' },
                  ]}
                  value={edit.aggregationMode}
                  onChange={(v) => v && setEdit({ ...edit, aggregationMode: v })}
                />
                <Select
                  size="xs"
                  label="Sort Order"
                  data={[
                    { value: 'HighestAmount', label: 'Highest Amount First' },
                    { value: 'MostRecent', label: 'Most Recent First' },
                    { value: 'OldestFirst', label: 'Chronological (Oldest)' },
                    { value: 'Alphabetical', label: 'Alphabetical (A-Z)' },
                    { value: 'Random', label: 'Random Shuffle' },
                  ]}
                  value={edit.sortMode}
                  onChange={(v) => v && setEdit({ ...edit, sortMode: v })}
                />
              </SimpleGrid>
              <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
                <NumberInput size="xs" label="Minimum Amount" min={0} value={edit.minAmount ?? ''} onChange={(v) => setEdit({ ...edit, minAmount: typeof v === 'number' ? v : null })} />
                <NumberInput size="xs" label="Max Entries (0 = unlimited)" min={0} max={5000} allowDecimal={false} value={edit.maxEntries} onChange={(v) => setEdit({ ...edit, maxEntries: typeof v === 'number' ? v : 0 })} />
                <TextInput size="xs" label="Detail Substring Filter" value={edit.detailFilter ?? ''} onChange={(e) => setEdit({ ...edit, detailFilter: e.currentTarget.value || null })} />
              </SimpleGrid>
              {hasSource('FishingTopAnglers') && (
                <Select
                  size="xs"
                  label="Fishing Rank Metric"
                  data={[
                    { value: 'Gold', label: 'Total Gold Earned' },
                    { value: 'MaxWeight', label: 'Heaviest Catch (lbs)' },
                    { value: 'CatchCount', label: 'Total Catches' },
                  ]}
                  value={edit.fishingRankBy}
                  onChange={(v) => v && setEdit({ ...edit, fishingRankBy: v })}
                />
              )}
              {(hasSource('OverlayGameLeaders') || hasSource('NewGameRecords')) && (
                <MultiSelect
                  size="xs"
                  label="Games"
                  description="Leave empty to include every game."
                  clearable
                  data={(gamesQuery.data ?? []).map((x) => ({ value: x.key, label: x.name }))}
                  value={edit.games}
                  onChange={(games) => setEdit({ ...edit, games })}
                />
              )}
              {hasSource('OverlayGameLeaders') && (
                <Switch
                  size="xs"
                  label="Show the top players of each game, not only the leader"
                  checked={edit.showTopPlayers}
                  onChange={(e) => setEdit({ ...edit, showTopPlayers: e.currentTarget.checked })}
                />
              )}
              {hasSource('FishingSeasonLeaders') && (
                <Select
                  size="xs"
                  label="Season Leaderboard"
                  allowDeselect={false}
                  data={Object.entries(SEASON_BOARD_TITLES).map(([value, label]) => ({ value, label }))}
                  value={edit.seasonBoard}
                  onChange={(v) => v && setEdit({ ...edit, seasonBoard: v })}
                />
              )}
              {(hasSource('Moderators') || hasSource('Vips')) && (
                <Switch
                  size="xs"
                  label="Include all channel Mods/VIPs (even if silent this stream)"
                  checked={edit.includeAllChannelRoleMembers}
                  onChange={(e) => setEdit({ ...edit, includeAllChannelRoleMembers: e.currentTarget.checked })}
                />
              )}
              <TextInput size="xs" label="Custom CSS Class (optional)" value={edit.customCssClass ?? ''} onChange={(e) => setEdit({ ...edit, customCssClass: e.currentTarget.value || null })} />
            </Stack>
          </Paper>

          {hasSource('CustomStatic') && (
            <Paper withBorder p="sm">
              <Group justify="space-between" mb="xs">
                <Text fw={600} size="xs">Static Cast Entries ({edit.staticEntries.length})</Text>
                <Button
                  size="compact-xs"
                  variant="light"
                  leftSection={<Plus size={12} />}
                  onClick={() => setEdit({ ...edit, staticEntries: [...edit.staticEntries, { name: '', role: '' }] })}
                >
                  Add Cast Row
                </Button>
              </Group>
              <Stack gap="xs">
                {edit.staticEntries.map((row, idx) => (
                  <Group key={`static-${idx}`} gap="xs" align="flex-end">
                    <TextInput
                      size="xs"
                      label="Name"
                      style={{ flex: 1 }}
                      value={row.name}
                      onChange={(e) => {
                        const next = edit.staticEntries.map((r, i) => (i === idx ? { ...r, name: e.currentTarget.value } : r));
                        setEdit({ ...edit, staticEntries: next });
                      }}
                    />
                    <TextInput
                      size="xs"
                      label="Role / Detail"
                      style={{ flex: 1 }}
                      value={row.role}
                      onChange={(e) => {
                        const next = edit.staticEntries.map((r, i) => (i === idx ? { ...r, role: e.currentTarget.value } : r));
                        setEdit({ ...edit, staticEntries: next });
                      }}
                    />
                    <ActionIcon
                      size="sm"
                      variant="subtle"
                      color="ptbError"
                      onClick={() => setEdit({ ...edit, staticEntries: edit.staticEntries.filter((_, i) => i !== idx) })}
                      aria-label="Remove cast row"
                    >
                      <Trash2 size={14} />
                    </ActionIcon>
                  </Group>
                ))}
              </Stack>
            </Paper>
          )}
        </Stack>
      </ScrollArea.Autosize>
      <Divider my="sm" />
      <Group justify="flex-end">
        <Button variant="default" onClick={onClose}>Cancel</Button>
        <Button disabled={!edit.title.trim()} onClick={() => onSave(edit)}>
          {isNew ? 'Add Section' : 'Save Section'}
        </Button>
      </Group>
    </Modal>
  );
}
