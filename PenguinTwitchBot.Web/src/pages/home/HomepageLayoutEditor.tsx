import {
  ActionIcon,
  Alert,
  Button,
  Card,
  Divider,
  Group,
  NumberInput,
  Paper,
  Select,
  Stack,
  Text,
  TextInput,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowDown, ArrowUp, GripVertical, Plus, Trash2 } from 'lucide-react';
import { useState } from 'react';
import { ApiError } from '../../api/client';
import { fetchCountersAdmin } from '../../api/commandsAdminApi';
import {
  fetchHomepageLayout,
  HOMEPAGE_LAYOUT_KEY,
  resetHomepageLayout,
  saveHomepageLayout,
  WIDGET_TYPES,
  type HomepageCounterItemDto,
  type HomepageLayoutDto,
  type HomepageWidgetDto,
} from '../../api/homepageApi';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { useDragReorder } from '../../hooks/useDragReorder';

const MAX_TITLE_LENGTH = 100;
const MAX_SONG_LIMIT = 100;
const MAX_MONTHS = 120;

const RANKING_MODES = [
  { value: 'toggle', label: 'Viewer Toggle (Total / Consecutive)' },
  { value: 'total', label: 'Total Months Only' },
  { value: 'consecutive', label: 'Consecutive Months Only' },
];

const COUNTER_TYPES = [
  { value: 'generic', label: 'Generic' },
  { value: 'death', label: 'Death' },
];

function createDefaultWidget(type: string): HomepageWidgetDto {
  const base: HomepageWidgetDto = {
    id: crypto.randomUUID(),
    type,
    title: null,
    songLimit: null,
    months: null,
    subscriberMetricMode: null,
    counters: [],
  };
  switch (type) {
    case WIDGET_TYPES.songRequests:
      return { ...base, title: 'Next 5 Song Requests', songLimit: 5 };
    case WIDGET_TYPES.topRequestedSongs:
      return { ...base, title: 'Top 5 Requested Songs', months: 3 };
    case WIDGET_TYPES.counters:
      return { ...base, title: 'Counters' };
    case WIDGET_TYPES.topSubscribers:
      return { ...base, title: 'Top Subscribers', subscriberMetricMode: 'toggle' };
    case WIDGET_TYPES.liveGames:
      return { ...base, title: 'Live Stream Games' };
    default:
      return base;
  }
}

function toOptionalNumber(value: string | number): number | null {
  return typeof value === 'number' && Number.isFinite(value) ? value : null;
}

export function HomepageLayoutEditor({ layout, onDone }: { layout: HomepageLayoutDto; onDone: () => void }) {
  const queryClient = useQueryClient();
  const [draft, setDraft] = useState<HomepageWidgetDto[]>(() => layout.widgets.map((w) => ({ ...w, counters: [...w.counters] })));
  const [baseRevision, setBaseRevision] = useState(layout.revision);
  const [selectedType, setSelectedType] = useState<string>(WIDGET_TYPES.songRequests);
  const [conflict, setConflict] = useState(false);
  const [confirmReset, setConfirmReset] = useState(false);

  const countersQuery = useQuery({
    queryKey: ['admin-counters'],
    queryFn: ({ signal }) => fetchCountersAdmin(signal),
  });
  const counterOptions = (countersQuery.data ?? []).map((c) => ({ value: c.counterName, label: c.counterName }));

  const applyLayout = (next: HomepageLayoutDto) => {
    queryClient.setQueryData(HOMEPAGE_LAYOUT_KEY, next);
    setDraft(next.widgets.map((w) => ({ ...w, counters: [...w.counters] })));
    setBaseRevision(next.revision);
    setConflict(false);
  };

  const handleError = (prefix: string) => (err: unknown) => {
    if (err instanceof ApiError && err.status === 409) {
      setConflict(true);
      return;
    }
    notifications.show({
      title: prefix,
      message: err instanceof Error ? err.message : 'Unexpected error',
      color: 'ptbError',
    });
  };

  const saveMutation = useMutation({
    mutationFn: () => saveHomepageLayout(draft, baseRevision),
    onSuccess: (updated) => {
      applyLayout(updated);
      void queryClient.invalidateQueries({ queryKey: ['homepage-counters'] });
      notifications.show({ title: 'Saved', message: 'Homepage layout saved.', color: 'ptbSuccess' });
    },
    onError: handleError('Failed to save homepage layout'),
  });

  const resetMutation = useMutation({
    mutationFn: () => resetHomepageLayout(baseRevision),
    onSuccess: (updated) => {
      setConfirmReset(false);
      applyLayout(updated);
      void queryClient.invalidateQueries({ queryKey: ['homepage-counters'] });
      notifications.show({ title: 'Reset', message: 'Homepage layout reset to the default.', color: 'ptbSuccess' });
    },
    onError: (err) => {
      setConfirmReset(false);
      handleError('Failed to reset homepage layout')(err);
    },
  });

  const reloadMutation = useMutation({
    mutationFn: () => queryClient.fetchQuery({ queryKey: HOMEPAGE_LAYOUT_KEY, queryFn: ({ signal }) => fetchHomepageLayout(signal), staleTime: 0 }),
    onSuccess: applyLayout,
    onError: handleError('Failed to reload homepage layout'),
  });

  const busy = saveMutation.isPending || resetMutation.isPending || reloadMutation.isPending;
  const dragReorder = useDragReorder(draft, setDraft, busy);

  const updateWidget = (index: number, patch: Partial<HomepageWidgetDto>) =>
    setDraft((prev) => prev.map((w, i) => (i === index ? { ...w, ...patch } : w)));

  const updateCounter = (widgetIndex: number, counterIndex: number, patch: Partial<HomepageCounterItemDto>) =>
    setDraft((prev) =>
      prev.map((w, i) =>
        i === widgetIndex ? { ...w, counters: w.counters.map((c, ci) => (ci === counterIndex ? { ...c, ...patch } : c)) } : w
      )
    );

  const moveWidget = (index: number, offset: number) => {
    const target = index + offset;
    if (busy || target < 0 || target >= draft.length) return;
    setDraft((prev) => {
      const next = [...prev];
      [next[index], next[target]] = [next[target], next[index]];
      return next;
    });
  };

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="md">
        <Group justify="space-between" wrap="wrap" gap="sm">
          <div>
            <Text fw={600} size="lg">
              Homepage Layout
            </Text>
            <Text size="sm" c="dimmed">
              Configure which widgets appear on the public homepage.
            </Text>
          </div>
          <Group gap="xs">
            <Button variant="default" disabled={busy} onClick={onDone}>
              Done
            </Button>
            <Button variant="default" disabled={busy} onClick={() => setConfirmReset(true)}>
              Reset to Default
            </Button>
            <Button loading={saveMutation.isPending} disabled={busy || conflict} onClick={() => saveMutation.mutate()}>
              Save Layout
            </Button>
          </Group>
        </Group>

        {conflict && (
          <Alert color="ptbWarning" title="Layout changed elsewhere">
            <Stack gap="xs" align="flex-start">
              <Text size="sm">
                The homepage layout was changed somewhere else. Reload it to continue; your unsaved changes here will be lost.
              </Text>
              <Button size="xs" variant="light" loading={reloadMutation.isPending} onClick={() => reloadMutation.mutate()}>
                Reload Layout
              </Button>
            </Stack>
          </Alert>
        )}

        <Alert color="ptbInfo" variant="light">
          Widgets are saved in order. Drag the handle or use the arrows to reorder them, or add and remove tiles as needed.
        </Alert>

        <Group align="flex-end" gap="sm" wrap="wrap">
          <Select
            label="Add widget"
            data={layout.catalog.map((d) => ({ value: d.type, label: d.displayName }))}
            value={selectedType}
            allowDeselect={false}
            onChange={(v) => v && setSelectedType(v)}
            disabled={busy}
            w={260}
          />
          <Button
            variant="light"
            color="ptbSecondary"
            leftSection={<Plus size={16} />}
            disabled={busy}
            onClick={() => setDraft((prev) => [...prev, createDefaultWidget(selectedType)])}
          >
            Add Widget
          </Button>
          <Button variant="subtle" ml="auto" disabled={busy} onClick={() => reloadMutation.mutate()}>
            Discard Changes
          </Button>
        </Group>

        {draft.length === 0 ? (
          <Alert color="ptbWarning">This layout is empty. Add a widget to restore the homepage.</Alert>
        ) : (
          <Stack gap="xs">
            {draft.map((widget, index) => {
              const definition = layout.catalog.find((d) => d.type.toLowerCase() === widget.type.toLowerCase());
              return (
                <Paper key={widget.id} withBorder p="sm" className="ptb-drag-item" {...dragReorder.getItemProps(index)}>
                  <Stack gap="xs">
                    <Group justify="space-between" wrap="nowrap">
                      <Group gap="xs" wrap="nowrap">
                        <span className="ptb-drag-handle" {...dragReorder.getHandleProps(index)}>
                          <GripVertical size={16} />
                        </span>
                        <div>
                          <Text fw={600} size="sm">
                            {definition?.displayName ?? widget.type}
                          </Text>
                          <Text size="xs" c="dimmed">
                            {definition?.description ?? 'This widget type is not available in the current build.'}
                          </Text>
                        </div>
                      </Group>
                      <Group gap={4} wrap="nowrap">
                        <ActionIcon variant="subtle" aria-label="Move up" disabled={index === 0 || busy} onClick={() => moveWidget(index, -1)}>
                          <ArrowUp size={16} />
                        </ActionIcon>
                        <ActionIcon
                          variant="subtle"
                          aria-label="Move down"
                          disabled={index === draft.length - 1 || busy}
                          onClick={() => moveWidget(index, 1)}
                        >
                          <ArrowDown size={16} />
                        </ActionIcon>
                        <ActionIcon
                          variant="subtle"
                          color="ptbError"
                          aria-label={`Remove ${definition?.displayName ?? widget.type}`}
                          disabled={busy}
                          onClick={() => setDraft((prev) => prev.filter((_, i) => i !== index))}
                        >
                          <Trash2 size={16} />
                        </ActionIcon>
                      </Group>
                    </Group>

                    {definition?.supportsTitle && (
                      <TextInput
                        label="Title"
                        maxLength={MAX_TITLE_LENGTH}
                        value={widget.title ?? ''}
                        disabled={busy}
                        onChange={(e) => updateWidget(index, { title: e.currentTarget.value })}
                      />
                    )}
                    {definition?.supportsSongLimit && (
                      <NumberInput
                        label="Songs to Show"
                        min={1}
                        max={MAX_SONG_LIMIT}
                        allowDecimal={false}
                        clampBehavior="blur"
                        value={widget.songLimit ?? ''}
                        disabled={busy}
                        onChange={(v) => updateWidget(index, { songLimit: toOptionalNumber(v) })}
                      />
                    )}
                    {definition?.supportsMonths && (
                      <NumberInput
                        label="Months to Include"
                        description="0 includes all time."
                        min={0}
                        max={MAX_MONTHS}
                        allowDecimal={false}
                        allowNegative={false}
                        clampBehavior="blur"
                        value={widget.months ?? ''}
                        disabled={busy}
                        onChange={(v) => updateWidget(index, { months: toOptionalNumber(v) })}
                      />
                    )}
                    {widget.type === WIDGET_TYPES.topSubscribers && (
                      <Select
                        label="Ranking Mode"
                        data={RANKING_MODES}
                        value={widget.subscriberMetricMode ?? 'toggle'}
                        allowDeselect={false}
                        disabled={busy}
                        onChange={(v) => updateWidget(index, { subscriberMetricMode: v ?? 'toggle' })}
                      />
                    )}

                    {widget.type === WIDGET_TYPES.counters && (
                      <>
                        <Divider color="var(--ptb-divider)" />
                        <Group justify="space-between">
                          <Text fw={600} size="sm">
                            Counters Displayed
                          </Text>
                          <Button
                            size="xs"
                            variant="outline"
                            leftSection={<Plus size={14} />}
                            disabled={busy}
                            onClick={() =>
                              updateWidget(index, {
                                counters: [...widget.counters, { counterType: 'generic', counterName: '', customLabel: null }],
                              })
                            }
                          >
                            Add Counter
                          </Button>
                        </Group>
                        {widget.counters.map((counter, counterIndex) => (
                          <Paper key={counterIndex} withBorder p="xs">
                            <Group align="flex-end" gap="xs" wrap="wrap">
                              <Select
                                label="Type"
                                data={COUNTER_TYPES}
                                value={counter.counterType}
                                allowDeselect={false}
                                disabled={busy}
                                w={120}
                                onChange={(v) =>
                                  updateCounter(index, counterIndex, { counterType: v === 'death' ? 'death' : 'generic' })
                                }
                              />
                              {counter.counterType === 'generic' && (
                                <Select
                                  label="Counter"
                                  data={counterOptions}
                                  value={counter.counterName || null}
                                  searchable
                                  disabled={busy}
                                  w={180}
                                  error={countersQuery.isError ? 'Could not load counters' : undefined}
                                  onChange={(v) => updateCounter(index, counterIndex, { counterName: v ?? '' })}
                                />
                              )}
                              <TextInput
                                label="Custom Label (optional)"
                                maxLength={MAX_TITLE_LENGTH}
                                value={counter.customLabel ?? ''}
                                disabled={busy}
                                style={{ flex: 1, minWidth: 160 }}
                                onChange={(e) => updateCounter(index, counterIndex, { customLabel: e.currentTarget.value })}
                              />
                              <ActionIcon
                                variant="subtle"
                                color="ptbError"
                                aria-label="Remove counter"
                                disabled={busy}
                                mb={4}
                                onClick={() =>
                                  updateWidget(index, { counters: widget.counters.filter((_, ci) => ci !== counterIndex) })
                                }
                              >
                                <Trash2 size={16} />
                              </ActionIcon>
                            </Group>
                          </Paper>
                        ))}
                      </>
                    )}
                  </Stack>
                </Paper>
              );
            })}
          </Stack>
        )}
      </Stack>

      <ConfirmDialog
        opened={confirmReset}
        title="Reset Homepage Layout"
        message="Replace the current homepage layout with the default widgets? This removes your custom layout."
        confirmLabel="Reset to Default"
        pending={resetMutation.isPending}
        onConfirm={() => resetMutation.mutate()}
        onClose={() => setConfirmReset(false)}
      />
    </Card>
  );
}
