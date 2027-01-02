import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Checkbox,
  Group,
  MultiSelect,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Stack,
  TagsInput,
  Text,
  TextInput,
} from '@mantine/core';
import { Plus, Trash2 } from 'lucide-react';
import type { CustomPowerUpOptionDto, TwitchEventMetaDto } from '../../../../api/actionsAdminApi';

export interface TwitchEventConfigModel {
  EventName: string;
  MinAmount?: number | null;
  MaxAmount?: number | null;
  MinViewers?: number | null;
  MaxViewers?: number | null;
  MinGiftAmount?: number | null;
  MaxGiftAmount?: number | null;
  RewardTitles?: string[];
  SubscriptionTiers?: string[];
  ExcludeGiftedSubs?: boolean;
  IsAutomatic?: boolean | null;
  MinAdDuration?: number | null;
  MaxAdDuration?: number | null;
  SecondsRemaining?: number | null;
  EndStatuses?: string[];
  BitsTypes?: string[];
  PowerUpTypes?: string[];
  CustomPowerUpTitles?: string[];
  CustomPowerUpRewardIds?: string[];
  NoticeTypes?: string[];
  SubTiers?: string[];
  MinCumulativeMonths?: number | null;
  MaxCumulativeMonths?: number | null;
  MinCommunityGiftCount?: number | null;
  MaxCommunityGiftCount?: number | null;
  MinRaidViewers?: number | null;
  MaxRaidViewers?: number | null;
  MinCharityAmount?: number | null;
  MaxCharityAmount?: number | null;
  MinBitsBadgeTier?: number | null;
  MaxBitsBadgeTier?: number | null;
  MinWatchStreak?: number | null;
  MaxWatchStreak?: number | null;
  AnnouncementColors?: string[];
}

const NOTICE_TYPE_OPTIONS: Array<{ value: string; label: string }> = [
  { value: 'sub', label: 'Sub' },
  { value: 'resub', label: 'Resub' },
  { value: 'sub_gift', label: 'Sub Gift' },
  { value: 'community_sub_gift', label: 'Community Sub Gift' },
  { value: 'gift_paid_upgrade', label: 'Gift Paid Upgrade' },
  { value: 'prime_paid_upgrade', label: 'Prime Paid Upgrade' },
  { value: 'raid', label: 'Raid' },
  { value: 'unraid', label: 'Unraid' },
  { value: 'pay_it_forward', label: 'Pay It Forward' },
  { value: 'announcement', label: 'Announcement' },
  { value: 'bits_badge_tier', label: 'Bits Badge Tier' },
  { value: 'charity_donation', label: 'Charity Donation' },
  { value: 'watch_streak', label: 'Watch Streak' },
];

const ANNOUNCEMENT_COLORS = [
  { value: 'blue', label: 'Blue' },
  { value: 'green', label: 'Green' },
  { value: 'orange', label: 'Orange' },
  { value: 'purple', label: 'Purple' },
  { value: 'primary', label: 'Primary' },
];

interface TwitchEventTriggerPanelProps {
  events: TwitchEventMetaDto[];
  channelPointRewards: string[];
  customPowerUps: CustomPowerUpOptionDto[];
  config: TwitchEventConfigModel;
  onChange: (next: TwitchEventConfigModel) => void;
}

function toggleArrayItem(list: string[] | undefined, value: string, checked: boolean): string[] {
  const arr = list ?? [];
  if (checked) return arr.includes(value) ? arr : [...arr, value];
  return arr.filter((v) => v !== value);
}

interface CustomPowerUpFilterProps {
  powerUps: CustomPowerUpOptionDto[];
  config: TwitchEventConfigModel;
  onPatch: (partial: Partial<TwitchEventConfigModel>) => void;
}

function CustomPowerUpFilter({ powerUps, config, onPatch }: CustomPowerUpFilterProps) {
  const ids = config.CustomPowerUpRewardIds ?? [];
  const titles = config.CustomPowerUpTitles ?? [];

  if (powerUps.length === 0) {
    return (
      <Stack gap="xs">
        <TagsInput
          size="xs"
          label="Custom Power-up Names"
          description="No Power-ups were found on Twitch. Type a name and press Enter."
          value={titles}
          onChange={(v) => onPatch({ CustomPowerUpTitles: v })}
        />
        <TagsInput
          size="xs"
          label="Custom Power-up IDs"
          description="IDs still match after a rename. If you enter names too, a Power-up must match both."
          value={ids}
          onChange={(v) => onPatch({ CustomPowerUpRewardIds: v })}
        />
      </Stack>
    );
  }

  // Triggers saved by name show as the matching Power-up, and switch to its ID on the next change
  const titleIds: string[] = [];
  const missingTitles: string[] = [];
  for (const title of titles) {
    const matches = powerUps.filter((p) => p.title.toLowerCase() === title.trim().toLowerCase());
    if (matches.length === 0) missingTitles.push(title);
    titleIds.push(...matches.map((p) => p.id));
  }
  const isMissing = (id: string) => !powerUps.some((p) => p.id === id);
  // A trigger with both saved only runs for Power-ups that match both
  const both = ids.length > 0 && titles.length > 0;
  const value = both
    ? ids.filter((id) => titleIds.includes(id) || isMissing(id))
    : Array.from(new Set([...ids, ...titleIds]));
  const missingIds = value.filter(isMissing);

  return (
    <Stack gap="xs">
      <MultiSelect
        size="xs"
        label="Custom Power-ups"
        placeholder={ids.length === 0 && titles.length === 0 ? 'Any Power-up' : undefined}
        searchable
        clearable
        data={[
          ...powerUps.map((p) => ({ value: p.id, label: `${p.title} (${p.bits} bits)` })),
          ...missingIds.map((id) => ({ value: id, label: `Not on Twitch (${id})` })),
        ]}
        value={value}
        onChange={(v) => onPatch({ CustomPowerUpRewardIds: v, CustomPowerUpTitles: [] })}
      />
      {missingTitles.length > 0 && (
        <Alert color="ptbWarning" variant="light" py="xs">
          Not on Twitch: {missingTitles.join(', ')}. Choose a Power-up above to replace it.
        </Alert>
      )}
    </Stack>
  );
}

export function TwitchEventTriggerPanel({
  events,
  channelPointRewards,
  customPowerUps,
  config,
  onChange,
}: TwitchEventTriggerPanelProps) {
  const eventInfo = events.find((e) => e.name.toLowerCase() === (config.EventName || '').toLowerCase()) ?? null;
  const opts = new Set(eventInfo?.filterOptions ?? []);
  const patch = (partial: Partial<TwitchEventConfigModel>) => onChange({ ...config, ...partial });

  const noticeTypes = config.NoticeTypes ?? [];
  const hasTierNotice = noticeTypes.some((n) =>
    ['sub', 'resub', 'sub_gift', 'community_sub_gift', 'prime_paid_upgrade'].includes(n),
  );

  return (
    <Stack gap="sm">
      <Select
        label="Select Twitch Event"
        description="Choose which Twitch event should trigger this action"
        inputWrapperOrder={['label', 'input', 'description', 'error']}
        required
        searchable
        data={events.map((e) => ({ value: e.name, label: `${e.displayName} (${e.name})` }))}
        value={config.EventName || null}
        onChange={(v) => {
          if (v) onChange({ EventName: v });
        }}
      />

      {eventInfo && (
        <>
          <Text size="xs" c="dimmed">{eventInfo.description}</Text>

          {eventInfo.supportsFiltering && (
            <Paper withBorder p="sm" radius="sm">
              <Stack gap="sm">
                <div>
                  <Text size="sm" fw={700}>Filter Options (Optional)</Text>
                  <Text size="xs" c="dimmed">Leave empty to trigger on ALL {eventInfo.displayName} events</Text>
                </div>

                {(opts.has('MinAmount') || opts.has('MaxAmount')) && (
                  <SimpleGrid cols={2} spacing="xs">
                    <NumberInput
                      label="Min Bits"
                      min={1}
                      allowDecimal={false}
                      value={config.MinAmount ?? ''}
                      onChange={(v) => patch({ MinAmount: typeof v === 'number' ? v : null })}
                    />
                    <NumberInput
                      label="Max Bits"
                      min={1}
                      allowDecimal={false}
                      value={config.MaxAmount ?? ''}
                      onChange={(v) => patch({ MaxAmount: typeof v === 'number' ? v : null })}
                    />
                  </SimpleGrid>
                )}

                {(opts.has('MinViewers') || opts.has('MaxViewers')) && (
                  <SimpleGrid cols={2} spacing="xs">
                    <NumberInput
                      label="Min Viewers"
                      min={1}
                      allowDecimal={false}
                      value={config.MinViewers ?? ''}
                      onChange={(v) => patch({ MinViewers: typeof v === 'number' ? v : null })}
                    />
                    <NumberInput
                      label="Max Viewers"
                      min={1}
                      allowDecimal={false}
                      value={config.MaxViewers ?? ''}
                      onChange={(v) => patch({ MaxViewers: typeof v === 'number' ? v : null })}
                    />
                  </SimpleGrid>
                )}

                {(opts.has('MinGiftAmount') || opts.has('MaxGiftAmount')) && (
                  <SimpleGrid cols={2} spacing="xs">
                    <NumberInput
                      label="Min Gifts"
                      min={1}
                      allowDecimal={false}
                      value={config.MinGiftAmount ?? ''}
                      onChange={(v) => patch({ MinGiftAmount: typeof v === 'number' ? v : null })}
                    />
                    <NumberInput
                      label="Max Gifts"
                      min={1}
                      allowDecimal={false}
                      value={config.MaxGiftAmount ?? ''}
                      onChange={(v) => patch({ MaxGiftAmount: typeof v === 'number' ? v : null })}
                    />
                  </SimpleGrid>
                )}

                {opts.has('RewardTitles') && (
                  <Stack gap="xs">
                    <Text size="xs" fw={600}>Specific Reward Titles</Text>
                    {channelPointRewards.length > 0 && (
                      <Select
                        size="xs"
                        label="Add from existing rewards"
                        placeholder="Pick a Channel Point reward..."
                        searchable
                        clearable
                        data={channelPointRewards}
                        value={null}
                        onChange={(v) => {
                          if (!v) return;
                          const cur = config.RewardTitles ?? [];
                          if (!cur.some((t) => t.toLowerCase() === v.toLowerCase())) {
                            patch({ RewardTitles: [...cur, v] });
                          }
                        }}
                      />
                    )}
                    {(config.RewardTitles ?? []).map((title, idx) => (
                      <Group key={idx} gap="xs" wrap="nowrap">
                        <TextInput
                          size="xs"
                          style={{ flex: 1 }}
                          placeholder={`Reward ${idx + 1}`}
                          value={title}
                          onChange={(e) => {
                            const next = [...(config.RewardTitles ?? [])];
                            next[idx] = e.currentTarget.value;
                            patch({ RewardTitles: next });
                          }}
                        />
                        <ActionIcon
                          size="sm"
                          variant="subtle"
                          color="ptbError"
                          aria-label="Remove reward title"
                          onClick={() => patch({ RewardTitles: (config.RewardTitles ?? []).filter((_, i) => i !== idx) })}
                        >
                          <Trash2 size={14} />
                        </ActionIcon>
                      </Group>
                    ))}
                    <Button
                      size="xs"
                      variant="outline"
                      leftSection={<Plus size={13} />}
                      onClick={() => patch({ RewardTitles: [...(config.RewardTitles ?? []), ''] })}
                    >
                      Add Reward Title Manually
                    </Button>
                  </Stack>
                )}

                {opts.has('SubscriptionTiers') && (
                  <Stack gap={4}>
                    <Text size="xs" fw={600}>Subscription Tiers (leave empty for any)</Text>
                    <Group gap="md">
                      {[
                        { value: '1000', label: 'Tier 1' },
                        { value: '2000', label: 'Tier 2' },
                        { value: '3000', label: 'Tier 3' },
                      ].map((t) => (
                        <Checkbox
                          key={t.value}
                          size="xs"
                          label={t.label}
                          checked={(config.SubscriptionTiers ?? []).includes(t.value)}
                          onChange={(e) =>
                            patch({ SubscriptionTiers: toggleArrayItem(config.SubscriptionTiers, t.value, e.currentTarget.checked) })
                          }
                        />
                      ))}
                    </Group>
                  </Stack>
                )}

                {opts.has('ExcludeGiftedSubs') && (
                  <Checkbox
                    size="xs"
                    label="Exclude gifted subscriptions (do not trigger for gift sub recipients)"
                    checked={Boolean(config.ExcludeGiftedSubs)}
                    onChange={(e) => patch({ ExcludeGiftedSubs: e.currentTarget.checked })}
                  />
                )}

                {opts.has('IsAutomatic') && (
                  <Select
                    size="xs"
                    label="Ad Type"
                    data={[
                      { value: 'any', label: 'Any' },
                      { value: 'true', label: 'Automatic' },
                      { value: 'false', label: 'Manual' },
                    ]}
                    value={config.IsAutomatic === true ? 'true' : config.IsAutomatic === false ? 'false' : 'any'}
                    onChange={(v) => patch({ IsAutomatic: v === 'true' ? true : v === 'false' ? false : null })}
                  />
                )}

                {(opts.has('MinAdDuration') || opts.has('MaxAdDuration')) && (
                  <SimpleGrid cols={2} spacing="xs">
                    <NumberInput
                      label="Min Duration (sec)"
                      min={1}
                      allowDecimal={false}
                      value={config.MinAdDuration ?? ''}
                      onChange={(v) => patch({ MinAdDuration: typeof v === 'number' ? v : null })}
                    />
                    <NumberInput
                      label="Max Duration (sec)"
                      min={1}
                      allowDecimal={false}
                      value={config.MaxAdDuration ?? ''}
                      onChange={(v) => patch({ MaxAdDuration: typeof v === 'number' ? v : null })}
                    />
                  </SimpleGrid>
                )}

                {opts.has('SecondsRemaining') && (
                  <NumberInput
                    size="xs"
                    label="Seconds left"
                    description="Skipped when the whole event is shorter than this."
                    min={1}
                    max={1800}
                    allowDecimal={false}
                    placeholder="30"
                    value={config.SecondsRemaining ?? ''}
                    onChange={(v) => patch({ SecondsRemaining: typeof v === 'number' ? v : null })}
                  />
                )}

                {opts.has('EndStatuses') && (
                  <Stack gap={4}>
                    <Text size="xs" fw={600}>How it ended</Text>
                    <Text size="xs" c="dimmed">None selected means any.</Text>
                    <Group gap="md">
                      {(config.EventName === 'ChannelPollEnd'
                        ? [{ value: 'completed', label: 'Ran to the end' }, { value: 'terminated', label: 'Ended early' }]
                        : [{ value: 'resolved', label: 'Winner chosen' }, { value: 'canceled', label: 'Cancelled' }]
                      ).map((o) => (
                        <Checkbox
                          key={o.value}
                          size="xs"
                          label={o.label}
                          checked={(config.EndStatuses ?? []).includes(o.value)}
                          onChange={(e) => patch({ EndStatuses: toggleArrayItem(config.EndStatuses, o.value, e.currentTarget.checked) })}
                        />
                      ))}
                    </Group>
                  </Stack>
                )}

                {opts.has('BitsTypes') && (
                  <Stack gap={4}>
                    <Text size="xs" fw={600}>Bits Use Type</Text>
                    <Group gap="md">
                      {[
                        { value: 'cheer', label: 'Cheer' },
                        { value: 'power_up', label: 'Power Up' },
                        { value: 'custom_power_up', label: 'Custom Power Up' },
                      ].map((b) => (
                        <Checkbox
                          key={b.value}
                          size="xs"
                          label={b.label}
                          checked={(config.BitsTypes ?? []).includes(b.value)}
                          onChange={(e) => patch({ BitsTypes: toggleArrayItem(config.BitsTypes, b.value, e.currentTarget.checked) })}
                        />
                      ))}
                    </Group>
                  </Stack>
                )}

                {opts.has('PowerUpTypes') && (
                  <Stack gap={4}>
                    <Text size="xs" fw={600}>Power Up Type</Text>
                    <Group gap="md">
                      {[
                        { value: 'message_effect', label: 'Message Effect' },
                        { value: 'celebration', label: 'Celebration' },
                        { value: 'gigantify_an_emote', label: 'Gigantify Emote' },
                      ].map((p) => (
                        <Checkbox
                          key={p.value}
                          size="xs"
                          label={p.label}
                          checked={(config.PowerUpTypes ?? []).includes(p.value)}
                          onChange={(e) => patch({ PowerUpTypes: toggleArrayItem(config.PowerUpTypes, p.value, e.currentTarget.checked) })}
                        />
                      ))}
                    </Group>
                  </Stack>
                )}

                {opts.has('CustomPowerUpRewardIds') && (
                  <CustomPowerUpFilter powerUps={customPowerUps} config={config} onPatch={patch} />
                )}

                {opts.has('NoticeTypes') && (
                  <Stack gap="xs">
                    <div>
                      <Text size="xs" fw={600}>Notice Type</Text>
                      <Text size="xs" c="dimmed">Select at least one notice type, otherwise this trigger will never fire.</Text>
                    </div>
                    <Group gap="sm" wrap="wrap">
                      {NOTICE_TYPE_OPTIONS.map((n) => (
                        <Checkbox
                          key={n.value}
                          size="xs"
                          label={n.label}
                          checked={noticeTypes.includes(n.value)}
                          onChange={(e) => patch({ NoticeTypes: toggleArrayItem(config.NoticeTypes, n.value, e.currentTarget.checked) })}
                        />
                      ))}
                    </Group>
                    {noticeTypes.length === 0 && (
                      <Alert color="ptbWarning" variant="light" py="xs">
                        At least one notice type must be selected.
                      </Alert>
                    )}

                    {opts.has('SubTiers') && hasTierNotice && (
                      <Group gap="md">
                        {[
                          { value: '1000', label: 'Tier 1' },
                          { value: '2000', label: 'Tier 2' },
                          { value: '3000', label: 'Tier 3' },
                        ].map((t) => (
                          <Checkbox
                            key={t.value}
                            size="xs"
                            label={t.label}
                            checked={(config.SubTiers ?? []).includes(t.value)}
                            onChange={(e) => patch({ SubTiers: toggleArrayItem(config.SubTiers, t.value, e.currentTarget.checked) })}
                          />
                        ))}
                      </Group>
                    )}

                    {noticeTypes.includes('resub') && (
                      <SimpleGrid cols={2} spacing="xs">
                        <NumberInput label="Min Total Months" min={1} allowDecimal={false} value={config.MinCumulativeMonths ?? ''} onChange={(v) => patch({ MinCumulativeMonths: typeof v === 'number' ? v : null })} />
                        <NumberInput label="Max Total Months" min={1} allowDecimal={false} value={config.MaxCumulativeMonths ?? ''} onChange={(v) => patch({ MaxCumulativeMonths: typeof v === 'number' ? v : null })} />
                      </SimpleGrid>
                    )}

                    {noticeTypes.includes('community_sub_gift') && (
                      <SimpleGrid cols={2} spacing="xs">
                        <NumberInput label="Min Subs Gifted" min={1} allowDecimal={false} value={config.MinCommunityGiftCount ?? ''} onChange={(v) => patch({ MinCommunityGiftCount: typeof v === 'number' ? v : null })} />
                        <NumberInput label="Max Subs Gifted" min={1} allowDecimal={false} value={config.MaxCommunityGiftCount ?? ''} onChange={(v) => patch({ MaxCommunityGiftCount: typeof v === 'number' ? v : null })} />
                      </SimpleGrid>
                    )}

                    {noticeTypes.includes('raid') && (
                      <SimpleGrid cols={2} spacing="xs">
                        <NumberInput label="Min Raid Viewers" min={1} allowDecimal={false} value={config.MinRaidViewers ?? ''} onChange={(v) => patch({ MinRaidViewers: typeof v === 'number' ? v : null })} />
                        <NumberInput label="Max Raid Viewers" min={1} allowDecimal={false} value={config.MaxRaidViewers ?? ''} onChange={(v) => patch({ MaxRaidViewers: typeof v === 'number' ? v : null })} />
                      </SimpleGrid>
                    )}

                    {noticeTypes.includes('charity_donation') && (
                      <SimpleGrid cols={2} spacing="xs">
                        <NumberInput label="Min Charity (minor units)" min={0} allowDecimal={false} value={config.MinCharityAmount ?? ''} onChange={(v) => patch({ MinCharityAmount: typeof v === 'number' ? v : null })} />
                        <NumberInput label="Max Charity (minor units)" min={0} allowDecimal={false} value={config.MaxCharityAmount ?? ''} onChange={(v) => patch({ MaxCharityAmount: typeof v === 'number' ? v : null })} />
                      </SimpleGrid>
                    )}

                    {noticeTypes.includes('bits_badge_tier') && (
                      <SimpleGrid cols={2} spacing="xs">
                        <NumberInput label="Min Bits Badge Tier" min={1} allowDecimal={false} value={config.MinBitsBadgeTier ?? ''} onChange={(v) => patch({ MinBitsBadgeTier: typeof v === 'number' ? v : null })} />
                        <NumberInput label="Max Bits Badge Tier" min={1} allowDecimal={false} value={config.MaxBitsBadgeTier ?? ''} onChange={(v) => patch({ MaxBitsBadgeTier: typeof v === 'number' ? v : null })} />
                      </SimpleGrid>
                    )}

                    {noticeTypes.includes('watch_streak') && (
                      <SimpleGrid cols={2} spacing="xs">
                        <NumberInput label="Min Watch Streak" min={1} allowDecimal={false} value={config.MinWatchStreak ?? ''} onChange={(v) => patch({ MinWatchStreak: typeof v === 'number' ? v : null })} />
                        <NumberInput label="Max Watch Streak" min={1} allowDecimal={false} value={config.MaxWatchStreak ?? ''} onChange={(v) => patch({ MaxWatchStreak: typeof v === 'number' ? v : null })} />
                      </SimpleGrid>
                    )}

                    {noticeTypes.includes('announcement') && (
                      <Group gap="sm" wrap="wrap">
                        {ANNOUNCEMENT_COLORS.map((c) => (
                          <Checkbox
                            key={c.value}
                            size="xs"
                            label={c.label}
                            checked={(config.AnnouncementColors ?? []).includes(c.value)}
                            onChange={(e) => patch({ AnnouncementColors: toggleArrayItem(config.AnnouncementColors, c.value, e.currentTarget.checked) })}
                          />
                        ))}
                      </Group>
                    )}
                  </Stack>
                )}
              </Stack>
            </Paper>
          )}

          {eventInfo.availableVariables.length > 0 && (
            <Paper withBorder p="xs" radius="sm">
              <Stack gap={6}>
                <Text size="xs" fw={600}>Available Variables</Text>
                <Group gap={4} wrap="wrap">
                  {eventInfo.availableVariables.map((v) => (
                    <Badge key={v} size="xs" color="ptbInfo" variant="light">%{v}%</Badge>
                  ))}
                </Group>
              </Stack>
            </Paper>
          )}
        </>
      )}
    </Stack>
  );
}
