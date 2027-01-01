import {
  ActionIcon,
  Badge,
  Button,
  Divider,
  Group,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Tabs,
  Text,
  Textarea,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { ArrowDown, ArrowUp, Copy, GripVertical, Pencil, Plus, Trash2 } from 'lucide-react';
import { useState } from 'react';
import type { CreditSessionDto } from '../../../../api/overlayApi';
import { reorderList, useDragReorder } from '../../../../hooks/useDragReorder';
import { MediaUrlPicker } from '../../../../components/MediaUrlPicker';
import { CreditsSectionEditorModal } from './CreditsSectionEditorModal';
import type { CreditsProfileConfig, CreditsSectionConfig } from './creditsTypes';

interface CreditsProfileEditorProps {
  profileId: string;
  config: CreditsProfileConfig;
  sessions: CreditSessionDto[];
  onChange: (next: CreditsProfileConfig) => void;
  onMarkCheckpoint?: () => void;
  markingCheckpoint?: boolean;
}

export function CreditsProfileEditor({
  profileId,
  config,
  sessions,
  onChange,
  onMarkCheckpoint,
  markingCheckpoint,
}: CreditsProfileEditorProps) {
  const [sectionModal, setSectionModal] = useState<{ open: boolean; index: number | null; initial: CreditsSectionConfig } | null>(null);

  const sectionDrag = useDragReorder(config.sections, (next) => {
    onChange({ ...config, sections: next });
  });

  const openNewSection = () => {
    const id = `sec-${Date.now().toString(36)}`;
    setSectionModal({
      open: true,
      index: null,
      initial: {
        id,
        enabled: true,
        title: '',
        subtitle: null,
        headerImageUrl: null,
        sourceTypes: [],
        hideWhenEmpty: true,
        emptyFallbackText: null,
        layoutOverride: 'InheritTheme',
        avatarMode: 'InheritTheme',
        avatarSizePxOverride: null,
        showAmount: true,
        entryFormatTemplate: '{name}',
        aggregationMode: 'CombineByUserSum',
        sortMode: 'HighestAmount',
        minAmount: null,
        maxEntries: 0,
        detailFilter: null,
        includeAllChannelRoleMembers: false,
        fishingRankBy: 'Gold',
        games: [],
        showTopPlayers: false,
        seasonBoard: 'Gold',
        customCssClass: null,
        staticEntries: [],
      },
    });
  };

  const handleSaveSection = (saved: CreditsSectionConfig) => {
    if (!sectionModal) return;
    const next = [...config.sections];
    if (sectionModal.index !== null) {
      next[sectionModal.index] = saved;
    } else {
      next.push(saved);
    }
    onChange({ ...config, sections: next });
    setSectionModal(null);
  };

  return (
    <>
      <Tabs defaultValue="sections">
        <Tabs.List mb="sm">
          <Tabs.Tab value="sections">Sections ({config.sections.length})</Tabs.Tab>
          <Tabs.Tab value="header-footer">Header &amp; Footer</Tabs.Tab>
          <Tabs.Tab value="window">Time Window</Tabs.Tab>
          <Tabs.Tab value="playback">Playback</Tabs.Tab>
          <Tabs.Tab value="exclusions-media">Exclusions &amp; Media</Tabs.Tab>
        </Tabs.List>

        <Tabs.Panel value="sections">
          <Stack gap="xs">
            <Group justify="space-between">
              <Text size="xs" c="dimmed">Drag sections to reorder how they appear in the credits roll.</Text>
              <Button size="xs" leftSection={<Plus size={14} />} onClick={openNewSection}>
                Add Section
              </Button>
            </Group>
            {config.sections.length === 0 ? (
              <Text size="xs" c="dimmed" py="sm">No sections configured yet. Click &quot;Add Section&quot; to create one.</Text>
            ) : (
              config.sections.map((sec, idx) => (
                <Paper key={sec.id || `sec-${idx}`} withBorder p="xs" className="ptb-drag-item" {...sectionDrag.getItemProps(idx)}>
                  <Group justify="space-between" wrap="nowrap" gap="xs">
                    <Group gap="xs" wrap="nowrap" style={{ minWidth: 0 }}>
                      <span {...sectionDrag.getHandleProps(idx)} style={{ display: 'inline-flex', alignItems: 'center' }}>
                        <GripVertical size={14} className="ptb-drag-handle" />
                      </span>
                      <Switch
                        size="xs"
                        checked={sec.enabled}
                        aria-label={`Enable ${sec.title}`}
                        onChange={(e) => {
                          const enabled = e.currentTarget.checked;
                          onChange({
                            ...config,
                            sections: config.sections.map((s, i) => (i === idx ? { ...s, enabled } : s)),
                          });
                        }}
                      />
                      <div style={{ minWidth: 0 }}>
                        <Text size="xs" fw={600} truncate>{sec.title || '(Untitled Section)'}</Text>
                        <Group gap={4} wrap="wrap" mt={2}>
                          {sec.sourceTypes.slice(0, 3).map((st) => (
                            <Badge key={st} size="xs" variant="outline" color="ptbInfo">{st}</Badge>
                          ))}
                          {sec.sourceTypes.length > 3 && (
                            <Badge size="xs" variant="light">+{sec.sourceTypes.length - 3}</Badge>
                          )}
                          {sec.hideWhenEmpty && (
                            <Badge size="xs" variant="light" color="ptbSuccess">Hides when empty</Badge>
                          )}
                          <Text size="10px" c="dimmed">Format: {sec.entryFormatTemplate}</Text>
                        </Group>
                      </div>
                    </Group>
                    <Group gap={2} wrap="nowrap">
                      <ActionIcon
                        size="xs"
                        variant="subtle"
                        disabled={idx === 0}
                        onClick={() => onChange({ ...config, sections: reorderList(config.sections, idx, idx - 1) })}
                        aria-label="Move section up"
                      >
                        <ArrowUp size={12} />
                      </ActionIcon>
                      <ActionIcon
                        size="xs"
                        variant="subtle"
                        disabled={idx === config.sections.length - 1}
                        onClick={() => onChange({ ...config, sections: reorderList(config.sections, idx, idx + 1) })}
                        aria-label="Move section down"
                      >
                        <ArrowDown size={12} />
                      </ActionIcon>
                      <Tooltip label="Edit section">
                        <ActionIcon
                          size="xs"
                          variant="subtle"
                          onClick={() => setSectionModal({ open: true, index: idx, initial: sec })}
                          aria-label={`Edit ${sec.title}`}
                        >
                          <Pencil size={12} />
                        </ActionIcon>
                      </Tooltip>
                      <Tooltip label="Duplicate section">
                        <ActionIcon
                          size="xs"
                          variant="subtle"
                          onClick={() => {
                            const copy: CreditsSectionConfig = {
                              ...sec,
                              id: `sec-${Date.now().toString(36)}`,
                              title: `${sec.title} (Copy)`,
                              sourceTypes: [...sec.sourceTypes],
                              staticEntries: [...sec.staticEntries],
                            };
                            const next = [...config.sections];
                            next.splice(idx + 1, 0, copy);
                            onChange({ ...config, sections: next });
                          }}
                          aria-label={`Duplicate ${sec.title}`}
                        >
                          <Copy size={12} />
                        </ActionIcon>
                      </Tooltip>
                      <Tooltip label="Delete section">
                        <ActionIcon
                          size="xs"
                          variant="subtle"
                          color="ptbError"
                          onClick={() => onChange({ ...config, sections: config.sections.filter((_, i) => i !== idx) })}
                          aria-label={`Delete ${sec.title}`}
                        >
                          <Trash2 size={12} />
                        </ActionIcon>
                      </Tooltip>
                    </Group>
                  </Group>
                </Paper>
              ))
            )}
          </Stack>
        </Tabs.Panel>

        <Tabs.Panel value="header-footer">
          <Stack gap="md">
            <Stack gap="xs">
              <Group justify="space-between">
                <Text fw={700} size="xs">Header</Text>
                <Switch
                  size="xs"
                  label="Enabled"
                  checked={config.header.enabled}
                  onChange={(e) => onChange({ ...config, header: { ...config.header, enabled: e.currentTarget.checked } })}
                />
              </Group>
              <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
                <TextInput size="xs" label="Title" value={config.header.title} onChange={(e) => onChange({ ...config, header: { ...config.header, title: e.currentTarget.value } })} />
                <TextInput size="xs" label="Subtitle" value={config.header.subtitle} onChange={(e) => onChange({ ...config, header: { ...config.header, subtitle: e.currentTarget.value } })} />
                <MediaUrlPicker
                  label="Header Image URL"
                  kind="image"
                  entityKey={profileId}
                  value={config.header.imageUrl ?? ''}
                  onChange={(v) => onChange({ ...config, header: { ...config.header, imageUrl: v || null } })}
                />
                <NumberInput size="xs" label="Image Max Height (px)" min={24} max={600} allowDecimal={false} value={config.header.imageMaxHeightPx} onChange={(v) => onChange({ ...config, header: { ...config.header, imageMaxHeightPx: typeof v === 'number' ? v : 160 } })} />
                <NumberInput size="xs" label="Intro Delay (sec)" min={0} max={30} step={0.5} value={config.header.introDelaySeconds} onChange={(v) => onChange({ ...config, header: { ...config.header, introDelaySeconds: typeof v === 'number' ? v : 0.5 } })} />
              </SimpleGrid>
              <Switch
                size="xs"
                label="Show Broadcaster Avatar"
                checked={config.header.showBroadcasterAvatar}
                onChange={(e) => onChange({ ...config, header: { ...config.header, showBroadcasterAvatar: e.currentTarget.checked } })}
              />
            </Stack>

            <Divider />

            <Stack gap="xs">
              <Group justify="space-between">
                <Text fw={700} size="xs">Footer</Text>
                <Switch
                  size="xs"
                  label="Enabled"
                  checked={config.footer.enabled}
                  onChange={(e) => onChange({ ...config, footer: { ...config.footer, enabled: e.currentTarget.checked } })}
                />
              </Group>
              <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
                <TextInput size="xs" label="Footer Title" value={config.footer.title} onChange={(e) => onChange({ ...config, footer: { ...config.footer, title: e.currentTarget.value } })} />
                <NumberInput size="xs" label="Hold Duration (sec)" min={0} max={60} step={0.5} value={config.footer.holdSeconds} onChange={(v) => onChange({ ...config, footer: { ...config.footer, holdSeconds: typeof v === 'number' ? v : 4 } })} />
                <MediaUrlPicker
                  label="Footer Image URL"
                  kind="image"
                  entityKey={profileId}
                  value={config.footer.imageUrl ?? ''}
                  onChange={(v) => onChange({ ...config, footer: { ...config.footer, imageUrl: v || null } })}
                />
                <NumberInput size="xs" label="Image Max Height (px)" min={24} max={600} allowDecimal={false} value={config.footer.imageMaxHeightPx} onChange={(v) => onChange({ ...config, footer: { ...config.footer, imageMaxHeightPx: typeof v === 'number' ? v : 140 } })} />
              </SimpleGrid>
              <Textarea
                size="xs"
                label="Footer Lines (one per line)"
                minRows={2}
                autosize
                value={(config.footer.lines ?? []).join('\n')}
                onChange={(e) => onChange({ ...config, footer: { ...config.footer, lines: e.currentTarget.value.split('\n') } })}
              />
            </Stack>
          </Stack>
        </Tabs.Panel>

        <Tabs.Panel value="window">
          <Stack gap="sm">
            <Select
              size="xs"
              label="Time Window Mode"
              data={[
                { value: 'SinceStreamStart', label: 'Since Stream Start' },
                { value: 'LastCompletedStream', label: 'Last Completed Stream' },
                { value: 'RollingLookback', label: 'Rolling Lookback' },
                { value: 'SinceManualCheckpoint', label: 'Since Manual Checkpoint' },
                { value: 'SpecificSession', label: 'Specific Stream Session' },
                { value: 'CustomDateRange', label: 'Custom Date Range' },
              ]}
              value={config.timeWindow.mode}
              onChange={(v) => v && onChange({ ...config, timeWindow: { ...config.timeWindow, mode: v } })}
            />
            <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="xs">
              <NumberInput size="xs" label="Pre-Stream Grace (min)" min={0} max={180} allowDecimal={false} value={config.timeWindow.preStreamGraceMinutes} onChange={(v) => onChange({ ...config, timeWindow: { ...config.timeWindow, preStreamGraceMinutes: typeof v === 'number' ? v : 15 } })} />
              <NumberInput size="xs" label="Lookback Value" min={1} max={365} allowDecimal={false} value={config.timeWindow.lookbackValue} onChange={(v) => onChange({ ...config, timeWindow: { ...config.timeWindow, lookbackValue: typeof v === 'number' ? v : 6 } })} />
              <Select
                size="xs"
                label="Lookback Unit"
                data={['Minutes', 'Hours', 'Days']}
                value={config.timeWindow.lookbackUnit}
                onChange={(v) => v && onChange({ ...config, timeWindow: { ...config.timeWindow, lookbackUnit: v } })}
              />
            </SimpleGrid>
            {config.timeWindow.mode === 'SinceManualCheckpoint' && (
              <Group justify="space-between" align="center" wrap="wrap">
                <Text size="xs" c="dimmed">
                  Current checkpoint:{' '}
                  {config.timeWindow.manualCheckpointUtc
                    ? new Date(config.timeWindow.manualCheckpointUtc).toLocaleString()
                    : 'Not set yet'}
                </Text>
                {onMarkCheckpoint && (
                  <Button size="xs" variant="light" loading={markingCheckpoint} onClick={onMarkCheckpoint}>
                    Mark Checkpoint Now
                  </Button>
                )}
              </Group>
            )}
            {config.timeWindow.mode === 'CustomDateRange' && (
              <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
                <TextInput
                  size="xs"
                  type="datetime-local"
                  label="Custom Start (UTC)"
                  value={config.timeWindow.customStartUtc ? config.timeWindow.customStartUtc.slice(0, 16) : ''}
                  onChange={(e) =>
                    onChange({
                      ...config,
                      timeWindow: {
                        ...config.timeWindow,
                        customStartUtc: e.currentTarget.value ? `${e.currentTarget.value}:00Z` : null,
                      },
                    })
                  }
                />
                <TextInput
                  size="xs"
                  type="datetime-local"
                  label="Custom End (UTC)"
                  value={config.timeWindow.customEndUtc ? config.timeWindow.customEndUtc.slice(0, 16) : ''}
                  onChange={(e) =>
                    onChange({
                      ...config,
                      timeWindow: {
                        ...config.timeWindow,
                        customEndUtc: e.currentTarget.value ? `${e.currentTarget.value}:00Z` : null,
                      },
                    })
                  }
                />
              </SimpleGrid>
            )}
            {config.timeWindow.mode === 'SpecificSession' && (
              <Select
                size="xs"
                label="Select Stream Session"
                clearable
                data={sessions.map((s) => ({
                  value: s.id,
                  label: `${new Date(s.startedAtUtc).toLocaleString()}${s.label ? ` - ${s.label}` : ''}`,
                }))}
                value={config.timeWindow.specificSessionId ?? null}
                onChange={(v) => onChange({ ...config, timeWindow: { ...config.timeWindow, specificSessionId: v } })}
              />
            )}
          </Stack>
        </Tabs.Panel>

        <Tabs.Panel value="playback">
          <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
            <Select
              size="xs"
              label="Animation Mode"
              data={[
                { value: 'InheritTheme', label: 'Inherit Theme' },
                { value: 'SmoothScroll', label: 'Smooth Scroll' },
                { value: 'Crawl3D', label: '3D Crawl' },
                { value: 'PagedSlideshow', label: 'Paged Slideshow' },
              ]}
              value={config.playback.animationMode}
              onChange={(v) => v && onChange({ ...config, playback: { ...config.playback, animationMode: v } })}
            />
            <Select
              size="xs"
              label="Speed Mode"
              data={[
                { value: 'FixedSpeed', label: 'Fixed Scroll Speed (px/sec)' },
                { value: 'TargetDuration', label: 'Target Total Duration (sec)' },
              ]}
              value={config.playback.speedMode}
              onChange={(v) => v && onChange({ ...config, playback: { ...config.playback, speedMode: v } })}
            />
            <NumberInput size="xs" label="Scroll Speed (px/sec)" min={10} max={500} value={config.playback.scrollSpeedPxPerSec} onChange={(v) => onChange({ ...config, playback: { ...config.playback, scrollSpeedPxPerSec: typeof v === 'number' ? v : 75 } })} />
            <NumberInput size="xs" label="Target Duration (sec)" min={5} max={600} value={config.playback.targetDurationSeconds} onChange={(v) => onChange({ ...config, playback: { ...config.playback, targetDurationSeconds: typeof v === 'number' ? v : 60 } })} />
            <NumberInput size="xs" label="Slide Duration (sec)" min={1} max={60} value={config.playback.pageDurationSeconds} onChange={(v) => onChange({ ...config, playback: { ...config.playback, pageDurationSeconds: typeof v === 'number' ? v : 6 } })} />
            <Select
              size="xs"
              label="Start Behavior"
              data={[
                { value: 'WaitForTrigger', label: 'Wait for Trigger / Action' },
                { value: 'AutoStartOnLoad', label: 'Auto-Start on Load' },
              ]}
              value={config.playback.startBehavior}
              onChange={(v) => v && onChange({ ...config, playback: { ...config.playback, startBehavior: v } })}
            />
            <Select
              size="xs"
              label="End Behavior"
              data={[
                { value: 'FadeOutAndHide', label: 'Fade Out and Hide' },
                { value: 'HoldFooter', label: 'Hold Footer' },
                { value: 'Loop', label: 'Loop Continuously' },
                { value: 'FreezeOnEnd', label: 'Freeze on End' },
              ]}
              value={config.playback.endBehavior}
              onChange={(v) => v && onChange({ ...config, playback: { ...config.playback, endBehavior: v } })}
            />
          </SimpleGrid>
        </Tabs.Panel>

        <Tabs.Panel value="exclusions-media">
          <Stack gap="md">
            <Stack gap="xs">
              <Text fw={700} size="xs">User Exclusions</Text>
              <Group gap="lg" wrap="wrap">
                <Switch size="xs" label="Exclude Known Bots" checked={config.exclusions.excludeKnownBots} onChange={(e) => onChange({ ...config, exclusions: { ...config.exclusions, excludeKnownBots: e.currentTarget.checked } })} />
                <Switch size="xs" label="Exclude Broadcaster" checked={config.exclusions.excludeBroadcaster} onChange={(e) => onChange({ ...config, exclusions: { ...config.exclusions, excludeBroadcaster: e.currentTarget.checked } })} />
                <Switch size="xs" label="Exclude Bot Account" checked={config.exclusions.excludeBotAccount} onChange={(e) => onChange({ ...config, exclusions: { ...config.exclusions, excludeBotAccount: e.currentTarget.checked } })} />
                <Switch size="xs" label="Include Anonymous" checked={config.exclusions.includeAnonymous} onChange={(e) => onChange({ ...config, exclusions: { ...config.exclusions, includeAnonymous: e.currentTarget.checked } })} />
              </Group>
              <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
                <TextInput
                  size="xs"
                  label="Excluded Usernames (comma-separated)"
                  value={(config.exclusions.excludedUsernames ?? []).join(', ')}
                  onChange={(e) =>
                    onChange({
                      ...config,
                      exclusions: {
                        ...config.exclusions,
                        excludedUsernames: e.currentTarget.value.split(',').map((s) => s.trim()).filter(Boolean),
                      },
                    })
                  }
                />
                <TextInput size="xs" label="Anonymous Label" value={config.exclusions.anonymousLabel} onChange={(e) => onChange({ ...config, exclusions: { ...config.exclusions, anonymousLabel: e.currentTarget.value } })} />
              </SimpleGrid>
            </Stack>

            <Divider />

            <Stack gap="xs">
              <Text fw={700} size="xs">Background &amp; Audio Overrides</Text>
              <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
                <Select
                  size="xs"
                  label="Background Override"
                  data={['InheritTheme', 'Transparent', 'Solid', 'Gradient', 'Image', 'Starfield']}
                  value={config.media.backgroundTypeOverride}
                  onChange={(v) => v && onChange({ ...config, media: { ...config.media, backgroundTypeOverride: v } })}
                />
                {config.media.backgroundTypeOverride === 'Image' && (
                  <MediaUrlPicker
                    label="Background Image Override"
                    kind="image"
                    entityKey={profileId}
                    value={config.media.backgroundImageUrlOverride ?? ''}
                    onChange={(v) => onChange({ ...config, media: { ...config.media, backgroundImageUrlOverride: v || null } })}
                  />
                )}
                <MediaUrlPicker
                  label="Background Audio URL"
                  kind="audio"
                  showPreview={false}
                  entityKey={profileId}
                  value={config.media.backgroundAudioUrl ?? ''}
                  onChange={(v) => onChange({ ...config, media: { ...config.media, backgroundAudioUrl: v || null } })}
                />
                <NumberInput size="xs" label="Audio Volume (0-1)" min={0} max={1} step={0.05} value={config.media.audioVolume} onChange={(v) => onChange({ ...config, media: { ...config.media, audioVolume: typeof v === 'number' ? v : 0.5 } })} />
                <Switch size="xs" label="Loop Audio" mt="md" checked={config.media.audioLoop} onChange={(e) => onChange({ ...config, media: { ...config.media, audioLoop: e.currentTarget.checked } })} />
              </SimpleGrid>
              <Textarea
                size="xs"
                label="Profile Custom CSS Override"
                minRows={3}
                autosize
                styles={{ input: { fontFamily: 'monospace', fontSize: 12 } }}
                value={config.customCssOverride}
                onChange={(e) => onChange({ ...config, customCssOverride: e.currentTarget.value })}
              />
            </Stack>
          </Stack>
        </Tabs.Panel>
      </Tabs>

      {sectionModal && (
        <CreditsSectionEditorModal
          key={sectionModal.initial.id}
          opened={sectionModal.open}
          initial={sectionModal.initial}
          isNew={sectionModal.index === null}
          onClose={() => setSectionModal(null)}
          onSave={handleSaveSection}
        />
      )}
    </>
  );
}
