import {
  ActionIcon,
  Alert,
  Badge,
  Box,
  Button,
  Card,
  Container,
  Divider,
  Grid,
  Group,
  Modal,
  NumberInput,
  Paper,
  Select,
  Skeleton,
  Stack,
  Switch,
  Text,
  Textarea,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertCircle,
  AlignCenterHorizontal,
  AlignCenterVertical,
  ArrowDown,
  ArrowUp,
  Copy,
  ExternalLink,
  GripVertical,
  KeyRound,
  Layers,
  Maximize2,
  Plus,
  Save,
  Sparkles,
  Star,
  Trash2,
  ZoomIn,
  ZoomOut,
} from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import {
  createOverlayLayout,
  deleteOverlayLayout,
  duplicateOverlayLayout,
  fetchOverlayEditorBootstrap,
  fetchOverlayLayout,
  regenerateOverlayKey,
  saveOverlayLayout,
  setDefaultOverlayLayout,
  testOverlayFireworks,
  type OverlayWidgetEditorDto,
  type OverlayWidgetTypeDto,
} from '../../../api/overlayApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { reorderList, useDragReorder } from '../../../hooks/useDragReorder';

interface DraftWidget extends OverlayWidgetEditorDto {
  localKey: string;
}

export function OverlayEditorPage() {
  return (
    <AdminAccessGuard>
      <OverlayEditorContent />
    </AdminAccessGuard>
  );
}

function OverlayEditorContent() {
  const queryClient = useQueryClient();
  const [selectedLayoutId, setSelectedLayoutId] = useState<string | null>(null);
  const [draftName, setDraftName] = useState<string | null>(null);
  const [draftWidth, setDraftWidth] = useState<number | null>(null);
  const [draftHeight, setDraftHeight] = useState<number | null>(null);
  const [draftWidgets, setDraftWidgets] = useState<DraftWidget[] | null>(null);
  const [draftRev, setDraftRev] = useState(0);
  const [selectedWidgetKey, setSelectedWidgetKey] = useState<string | null>(null);
  const [snapToGrid, setSnapToGrid] = useState(true);
  const [zoom, setZoom] = useState(0.5);
  const [newLayoutOpen, setNewLayoutOpen] = useState(false);
  const [newLayoutName, setNewLayoutName] = useState('');
  const [confirmDeleteOpen, setConfirmDeleteOpen] = useState(false);
  const [confirmRegenOpen, setConfirmRegenOpen] = useState(false);
  const nextLocalIdRef = useRef(0);

  const dragRef = useRef<{
    mode: 'move' | 'resize';
    widgetKey: string;
    startClientX: number;
    startClientY: number;
    origX: number;
    origY: number;
    origW: number;
    origH: number;
  } | null>(null);

  const bootstrapQuery = useQuery({
    queryKey: ['overlay-editor-bootstrap'],
    queryFn: ({ signal }) => fetchOverlayEditorBootstrap(signal),
  });

  const activeLayoutId =
    selectedLayoutId ??
    bootstrapQuery.data?.layouts.find((l) => l.isDefault)?.id ??
    bootstrapQuery.data?.layouts[0]?.id ??
    null;

  const layoutQuery = useQuery({
    queryKey: ['overlay-editor-layout', activeLayoutId],
    queryFn: ({ signal }) => fetchOverlayLayout(activeLayoutId!, signal),
    enabled: Boolean(activeLayoutId),
  });

  const widgets: DraftWidget[] = useMemo(() => {
    if (draftWidgets) return draftWidgets;
    return (layoutQuery.data?.widgets ?? []).map((w) => ({ ...w, localKey: w.id }));
  }, [draftWidgets, layoutQuery.data?.widgets]);

  const layoutName = draftName ?? layoutQuery.data?.name ?? '';
  const canvasWidth = draftWidth ?? layoutQuery.data?.canvasWidth ?? 1920;
  const canvasHeight = draftHeight ?? layoutQuery.data?.canvasHeight ?? 1080;

  const selectedWidget = widgets.find((w) => w.localKey === selectedWidgetKey) ?? null;

  const draftRevRef = useRef(0);
  const activeLayoutIdRef = useRef<string | null>(null);
  useEffect(() => {
    activeLayoutIdRef.current = activeLayoutId;
    draftRevRef.current = draftRev;
  }, [activeLayoutId, draftRev]);

  const bumpDraftRev = () => setDraftRev((r) => r + 1);

  const clearDrafts = () => {
    setDraftName(null);
    setDraftWidth(null);
    setDraftHeight(null);
    setDraftWidgets(null);
    setSelectedWidgetKey(null);
    setDraftRev(0);
  };

  const commitWidgets = (updater: (prev: DraftWidget[]) => DraftWidget[]) => {
    if (!layoutQuery.data) return;
    bumpDraftRev();
    setDraftWidgets((prev) => {
      const base = prev ?? layoutQuery.data.widgets.map((w) => ({ ...w, localKey: w.id }));
      return updater(base).map((w, idx) => ({ ...w, zIndex: idx + 1 }));
    });
  };

  const dragReorder = useDragReorder(widgets, (next) => {
    if (!layoutQuery.data) return;
    bumpDraftRev();
    setDraftWidgets(next.map((w, idx) => ({ ...w, zIndex: idx + 1 })));
  });

  const saveMutation = useMutation({
    mutationFn: (vars: { layoutId: string; rev: number }) =>
      saveOverlayLayout(vars.layoutId, {
        name: layoutName.trim(),
        canvasWidth,
        canvasHeight,
        widgets: widgets.map((w, idx) => ({
          id: w.id || null,
          widgetType: w.widgetType,
          isEnabled: w.isEnabled,
          x: Math.round(w.x),
          y: Math.round(w.y),
          width: Math.max(20, Math.round(w.width)),
          height: Math.max(20, Math.round(w.height)),
          zIndex: idx + 1,
          customSettings: w.customSettings ?? null,
        })),
      }),
    onSuccess: (saved, vars) => {
      if (activeLayoutIdRef.current === vars.layoutId && draftRevRef.current === vars.rev) {
        clearDrafts();
      }
      notifications.show({ title: 'Layout Saved', message: `Saved '${saved.name}' and reloaded overlays.`, color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['overlay-editor-bootstrap'] });
      void queryClient.invalidateQueries({ queryKey: ['overlay-editor-layout', saved.id] });
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const createMutation = useMutation({
    mutationFn: (name: string) => createOverlayLayout(name),
    onSuccess: (created) => {
      setNewLayoutOpen(false);
      setNewLayoutName('');
      clearDrafts();
      setSelectedLayoutId(created.id);
      notifications.show({ title: 'Layout Created', message: `Created '${created.name}'.`, color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['overlay-editor-bootstrap'] });
    },
    onError: (err) => notifications.show({ title: 'Create Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const duplicateMutation = useMutation({
    mutationFn: () => duplicateOverlayLayout(activeLayoutId!),
    onSuccess: (copy) => {
      clearDrafts();
      setSelectedLayoutId(copy.id);
      notifications.show({ title: 'Duplicated', message: `Created '${copy.name}'.`, color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['overlay-editor-bootstrap'] });
    },
    onError: (err) => notifications.show({ title: 'Duplicate Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const setDefaultMutation = useMutation({
    mutationFn: () => setDefaultOverlayLayout(activeLayoutId!),
    onSuccess: () => {
      notifications.show({ title: 'Default Updated', message: 'Set as default overlay layout.', color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['overlay-editor-bootstrap'] });
      void queryClient.invalidateQueries({ queryKey: ['overlay-editor-layout', activeLayoutId] });
    },
  });

  const deleteMutation = useMutation({
    mutationFn: () => deleteOverlayLayout(activeLayoutId!),
    onSuccess: () => {
      setConfirmDeleteOpen(false);
      clearDrafts();
      setSelectedLayoutId(null);
      notifications.show({ title: 'Deleted', message: 'Overlay layout deleted.', color: 'ptbInfo' });
      void queryClient.invalidateQueries({ queryKey: ['overlay-editor-bootstrap'] });
    },
    onError: (err) => notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const regenKeyMutation = useMutation({
    mutationFn: regenerateOverlayKey,
    onSuccess: () => {
      setConfirmRegenOpen(false);
      notifications.show({ title: 'Key Regenerated', message: 'Update your OBS browser source URLs with the new key.', color: 'ptbWarning' });
      void queryClient.invalidateQueries({ queryKey: ['overlay-editor-bootstrap'] });
    },
  });

  const testFireworksMutation = useMutation({
    mutationFn: (widgetId: string) => testOverlayFireworks(widgetId),
    onSuccess: () => notifications.show({ title: 'Test Sent', message: 'Triggered test Fireworks burst.', color: 'ptbInfo' }),
  });

  if (bootstrapQuery.isLoading) {
    return (
      <Container size="xl" py="md">
        <Skeleton height={400} />
      </Container>
    );
  }

  if (bootstrapQuery.isError || !bootstrapQuery.data) {
    return (
      <Container size="xl" py="md">
        <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load Overlay Editor">
          {bootstrapQuery.error instanceof Error ? bootstrapQuery.error.message : 'Unexpected error'}
        </Alert>
      </Container>
    );
  }

  const boot = bootstrapQuery.data;
  const layoutReady = Boolean(layoutQuery.data && !layoutQuery.isLoading && !layoutQuery.isError);
  const persistedLayoutName = layoutQuery.data?.name ?? '';
  const obsUrl = layoutReady
    ? `${window.location.origin}/overlay.html?layout=${encodeURIComponent(persistedLayoutName)}&key=${encodeURIComponent(boot.overlayKey)}`
    : '';

  const snap = (v: number) => (snapToGrid ? Math.round(v / 10) * 10 : Math.round(v));

  const addWidget = (def: OverlayWidgetTypeDto) => {
    nextLocalIdRef.current += 1;
    const localKey = `new-${nextLocalIdRef.current}`;
    commitWidgets((prev) => [
      ...prev,
      {
        id: '',
        localKey,
        widgetType: def.type,
        isEnabled: true,
        x: Math.max(0, Math.round((canvasWidth - def.defaultWidth) / 2)),
        y: Math.max(0, Math.round((canvasHeight - def.defaultHeight) / 2)),
        width: def.defaultWidth,
        height: def.defaultHeight,
        zIndex: prev.length + 1,
        customSettings: null,
      },
    ]);
    setSelectedWidgetKey(localKey);
  };

  const updateSelected = (patch: Partial<DraftWidget>) => {
    if (!selectedWidgetKey) return;
    commitWidgets((prev) => prev.map((w) => (w.localKey === selectedWidgetKey ? { ...w, ...patch } : w)));
  };

  const handleCanvasPointerMove = (e: React.PointerEvent<HTMLDivElement>) => {
    const d = dragRef.current;
    if (!d) return;
    const dx = (e.clientX - d.startClientX) / zoom;
    const dy = (e.clientY - d.startClientY) / zoom;
    commitWidgets((prev) =>
      prev.map((w) => {
        if (w.localKey !== d.widgetKey) return w;
        if (d.mode === 'move') {
          return { ...w, x: snap(d.origX + dx), y: snap(d.origY + dy) };
        }
        return {
          ...w,
          width: Math.max(40, snap(d.origW + dx)),
          height: Math.max(40, snap(d.origH + dy)),
        };
      })
    );
  };

  const handleCanvasPointerUp = () => {
    dragRef.current = null;
  };

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="center" wrap="wrap" gap="sm">
          <Group gap="xs">
            <Layers size={26} color="var(--ptb-primary)" />
            <Title order={2}>Overlay Editor</Title>
          </Group>
          <Group gap="xs" wrap="wrap">
            <Button size="xs" leftSection={<Plus size={14} />} onClick={() => setNewLayoutOpen(true)}>
              New Layout
            </Button>
            {activeLayoutId && (
              <>
                <Button size="xs" variant="outline" leftSection={<Copy size={14} />} onClick={() => duplicateMutation.mutate()} loading={duplicateMutation.isPending}>
                  Duplicate
                </Button>
                <Button
                  size="xs"
                  variant="outline"
                  color="ptbWarning"
                  leftSection={<Star size={14} />}
                  disabled={layoutQuery.data?.isDefault}
                  onClick={() => setDefaultMutation.mutate()}
                >
                  {layoutQuery.data?.isDefault ? 'Default Layout' : 'Set Default'}
                </Button>
                <Button
                  size="xs"
                  variant="outline"
                  leftSection={<ExternalLink size={14} />}
                  component="a"
                  href={obsUrl || undefined}
                  target="_blank"
                  rel="noreferrer"
                  disabled={!layoutReady}
                >
                  Preview
                </Button>
                <Button
                  size="xs"
                  variant="outline"
                  leftSection={<Copy size={14} />}
                  disabled={!layoutReady}
                  onClick={async () => {
                    await navigator.clipboard.writeText(obsUrl);
                    notifications.show({ title: 'Copied', message: 'OBS Overlay URL copied to clipboard.', color: 'ptbInfo' });
                  }}
                >
                  Copy OBS URL
                </Button>
                <Tooltip label="Regenerate overlay security key">
                  <ActionIcon variant="subtle" color="ptbWarning" onClick={() => setConfirmRegenOpen(true)} aria-label="Regenerate overlay key">
                    <KeyRound size={16} />
                  </ActionIcon>
                </Tooltip>
                <Button
                  size="xs"
                  color="ptbSuccess"
                  leftSection={<Save size={14} />}
                  disabled={!layoutReady}
                  loading={saveMutation.isPending}
                  onClick={() => activeLayoutId && saveMutation.mutate({ layoutId: activeLayoutId, rev: draftRev })}
                >
                  Save Layout
                </Button>
                <ActionIcon variant="subtle" color="ptbError" onClick={() => setConfirmDeleteOpen(true)} aria-label="Delete layout">
                  <Trash2 size={16} />
                </ActionIcon>
              </>
            )}
          </Group>
        </Group>

        <Card withBorder className="ptb-surface" padding="sm">
          <Group align="flex-end" wrap="wrap" gap="sm">
            <Select
              size="xs"
              label="Active Layout"
              data={boot.layouts.map((l) => ({ value: l.id, label: `${l.name}${l.isDefault ? ' (Default)' : ''}` }))}
              value={activeLayoutId}
              onChange={(v) => {
                if (v) {
                  clearDrafts();
                  setSelectedLayoutId(v);
                }
              }}
              w={220}
            />
            {activeLayoutId && (
              <>
                <TextInput size="xs" label="Layout Name" disabled={!layoutReady} value={layoutName} onChange={(e) => { bumpDraftRev(); setDraftName(e.currentTarget.value); }} w={180} />
                <NumberInput size="xs" label="Width" disabled={!layoutReady} min={320} max={7680} value={canvasWidth} onChange={(v) => { bumpDraftRev(); setDraftWidth(typeof v === 'number' ? v : 1920); }} w={95} />
                <NumberInput size="xs" label="Height" disabled={!layoutReady} min={240} max={4320} value={canvasHeight} onChange={(v) => { bumpDraftRev(); setDraftHeight(typeof v === 'number' ? v : 1080); }} w={95} />
                <Switch size="xs" label="Snap 10px" checked={snapToGrid} onChange={(e) => setSnapToGrid(e.currentTarget.checked)} mb={6} />
                <Group gap={4} mb={2}>
                  <ActionIcon size="sm" variant="subtle" onClick={() => setZoom((z) => Math.max(0.25, +(z - 0.1).toFixed(2)))} aria-label="Zoom out">
                    <ZoomOut size={14} />
                  </ActionIcon>
                  <Badge size="xs" variant="light">{Math.round(zoom * 100)}%</Badge>
                  <ActionIcon size="sm" variant="subtle" onClick={() => setZoom((z) => Math.min(1.2, +(z + 0.1).toFixed(2)))} aria-label="Zoom in">
                    <ZoomIn size={14} />
                  </ActionIcon>
                </Group>
              </>
            )}
          </Group>
        </Card>

        {activeLayoutId && layoutQuery.isLoading && <Skeleton height={360} />}
        {activeLayoutId && layoutQuery.isError && (
          <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load overlay layout">
            {layoutQuery.error instanceof Error ? layoutQuery.error.message : 'Unexpected error'}
          </Alert>
        )}
        {activeLayoutId && layoutReady && (
          <Grid gap="md">
            <Grid.Col span={{ base: 12, lg: 3 }}>
              <Stack gap="sm">
                <Card withBorder className="ptb-surface" padding="sm">
                  <Stack gap="xs">
                    <Title order={6}>Add Widget</Title>
                    <Group gap={4} wrap="wrap">
                      {boot.widgetTypes.map((wt) => (
                        <Button key={wt.type} size="compact-xs" variant="light" leftSection={<Plus size={12} />} onClick={() => addWidget(wt)}>
                          {wt.displayName}
                        </Button>
                      ))}
                    </Group>
                  </Stack>
                </Card>

                <Card withBorder className="ptb-surface" padding="sm">
                  <Stack gap="xs">
                    <Title order={6}>Layers ({widgets.length})</Title>
                    {widgets.length === 0 ? (
                      <Text size="xs" c="dimmed">No widgets on canvas yet.</Text>
                    ) : (
                      widgets.map((w, idx) => (
                        <Paper
                          key={w.localKey}
                          withBorder
                          p={6}
                          className="ptb-drag-item"
                          style={{
                            borderColor: w.localKey === selectedWidgetKey ? 'var(--ptb-primary)' : undefined,
                            cursor: 'pointer',
                          }}
                          onClick={() => setSelectedWidgetKey(w.localKey)}
                          {...dragReorder.getItemProps(idx)}
                        >
                          <Group justify="space-between" wrap="nowrap" gap={4}>
                            <Group gap={4} wrap="nowrap" style={{ minWidth: 0 }}>
                              <span {...dragReorder.getHandleProps(idx)} style={{ display: 'inline-flex', alignItems: 'center' }}>
                                <GripVertical size={13} className="ptb-drag-handle" />
                              </span>
                              <Text size="xs" fw={w.localKey === selectedWidgetKey ? 700 : 500} truncate>
                                {w.widgetType}
                              </Text>
                              {!w.isEnabled && <Badge size="xs" color="gray">Off</Badge>}
                            </Group>
                            <Group gap={2} wrap="nowrap">
                              <ActionIcon size="xs" variant="subtle" disabled={idx === 0} onClick={(e) => { e.stopPropagation(); setDraftWidgets(reorderList(widgets, idx, idx - 1).map((item, i) => ({ ...item, zIndex: i + 1 }))); }} aria-label="Move layer up">
                                <ArrowUp size={11} />
                              </ActionIcon>
                              <ActionIcon size="xs" variant="subtle" disabled={idx === widgets.length - 1} onClick={(e) => { e.stopPropagation(); setDraftWidgets(reorderList(widgets, idx, idx + 1).map((item, i) => ({ ...item, zIndex: i + 1 }))); }} aria-label="Move layer down">
                                <ArrowDown size={11} />
                              </ActionIcon>
                            </Group>
                          </Group>
                        </Paper>
                      ))
                    )}
                  </Stack>
                </Card>
              </Stack>
            </Grid.Col>

            <Grid.Col span={{ base: 12, lg: 6 }}>
              <Card withBorder className="ptb-surface" padding="sm" style={{ overflow: 'auto' }}>
                <Box
                  onPointerMove={handleCanvasPointerMove}
                  onPointerUp={handleCanvasPointerUp}
                  onPointerLeave={handleCanvasPointerUp}
                  style={{
                    position: 'relative',
                    width: Math.round(canvasWidth * zoom),
                    height: Math.round(canvasHeight * zoom),
                    backgroundColor: '#0e1117',
                    backgroundImage: snapToGrid
                      ? `linear-gradient(to right, rgba(255,255,255,0.05) 1px, transparent 1px), linear-gradient(to bottom, rgba(255,255,255,0.05) 1px, transparent 1px)`
                      : undefined,
                    backgroundSize: `${Math.max(4, Math.round(20 * zoom))}px ${Math.max(4, Math.round(20 * zoom))}px`,
                    border: '1px solid var(--ptb-lines-default)',
                    userSelect: 'none',
                  }}
                >
                  {widgets.map((w) => {
                    const isSel = w.localKey === selectedWidgetKey;
                    return (
                      <div
                        key={w.localKey}
                        onPointerDown={(e) => {
                          e.stopPropagation();
                          setSelectedWidgetKey(w.localKey);
                          dragRef.current = {
                            mode: 'move',
                            widgetKey: w.localKey,
                            startClientX: e.clientX,
                            startClientY: e.clientY,
                            origX: w.x,
                            origY: w.y,
                            origW: w.width,
                            origH: w.height,
                          };
                        }}
                        style={{
                          position: 'absolute',
                          left: w.x * zoom,
                          top: w.y * zoom,
                          width: w.width * zoom,
                          height: w.height * zoom,
                          zIndex: w.zIndex,
                          border: `2px solid ${isSel ? 'var(--ptb-primary)' : 'rgba(255,255,255,0.35)'}`,
                          background: w.isEnabled ? 'rgba(56, 189, 248, 0.16)' : 'rgba(148, 163, 184, 0.1)',
                          cursor: 'move',
                          display: 'flex',
                          alignItems: 'center',
                          justifyContent: 'center',
                          overflow: 'hidden',
                        }}
                      >
                        <Text size="xs" fw={600} c="white" style={{ pointerEvents: 'none', textShadow: '0 1px 2px #000' }}>
                          {w.widgetType}
                        </Text>
                        <div
                          onPointerDown={(e) => {
                            e.stopPropagation();
                            setSelectedWidgetKey(w.localKey);
                            dragRef.current = {
                              mode: 'resize',
                              widgetKey: w.localKey,
                              startClientX: e.clientX,
                              startClientY: e.clientY,
                              origX: w.x,
                              origY: w.y,
                              origW: w.width,
                              origH: w.height,
                            };
                          }}
                          style={{
                            position: 'absolute',
                            right: 0,
                            bottom: 0,
                            width: 12,
                            height: 12,
                            background: 'var(--ptb-primary)',
                            cursor: 'nwse-resize',
                          }}
                        />
                      </div>
                    );
                  })}
                </Box>
              </Card>
            </Grid.Col>

            <Grid.Col span={{ base: 12, lg: 3 }}>
              <Card withBorder className="ptb-surface" padding="sm">
                <Stack gap="xs">
                  <Title order={6}>Widget Inspector</Title>
                  {!selectedWidget ? (
                    <Text size="xs" c="dimmed">Click a widget on the canvas or in Layers to edit its properties.</Text>
                  ) : (
                    <>
                      <Group justify="space-between">
                        <Badge color="ptbPrimary">{selectedWidget.widgetType}</Badge>
                        <Switch
                          size="xs"
                          label="Enabled"
                          checked={selectedWidget.isEnabled}
                          onChange={(e) => updateSelected({ isEnabled: e.currentTarget.checked })}
                        />
                      </Group>
                      <Group grow gap="xs">
                        <NumberInput size="xs" label="X" value={selectedWidget.x} onChange={(v) => updateSelected({ x: typeof v === 'number' ? v : 0 })} />
                        <NumberInput size="xs" label="Y" value={selectedWidget.y} onChange={(v) => updateSelected({ y: typeof v === 'number' ? v : 0 })} />
                      </Group>
                      <Group grow gap="xs">
                        <NumberInput size="xs" label="Width" min={20} value={selectedWidget.width} onChange={(v) => updateSelected({ width: typeof v === 'number' ? v : 100 })} />
                        <NumberInput size="xs" label="Height" min={20} value={selectedWidget.height} onChange={(v) => updateSelected({ height: typeof v === 'number' ? v : 100 })} />
                      </Group>
                      <Group gap={4}>
                        <Tooltip label="Center Horizontally">
                          <ActionIcon size="sm" variant="light" onClick={() => updateSelected({ x: Math.round((canvasWidth - selectedWidget.width) / 2) })} aria-label="Center horizontally">
                            <AlignCenterHorizontal size={14} />
                          </ActionIcon>
                        </Tooltip>
                        <Tooltip label="Center Vertically">
                          <ActionIcon size="sm" variant="light" onClick={() => updateSelected({ y: Math.round((canvasHeight - selectedWidget.height) / 2) })} aria-label="Center vertically">
                            <AlignCenterVertical size={14} />
                          </ActionIcon>
                        </Tooltip>
                        <Tooltip label="Fit to Canvas">
                          <ActionIcon size="sm" variant="light" onClick={() => updateSelected({ x: 0, y: 0, width: canvasWidth, height: canvasHeight })} aria-label="Fit to canvas">
                            <Maximize2 size={14} />
                          </ActionIcon>
                        </Tooltip>
                        {selectedWidget.widgetType.toLowerCase() === 'fireworks' && selectedWidget.id && (
                          <Button size="compact-xs" variant="light" leftSection={<Sparkles size={12} />} onClick={() => testFireworksMutation.mutate(selectedWidget.id)}>
                            Test
                          </Button>
                        )}
                      </Group>
                      <Divider color="var(--ptb-divider)" />
                      <Textarea
                        size="xs"
                        label="Custom Settings (JSON)"
                        minRows={4}
                        autosize
                        value={selectedWidget.customSettings ?? ''}
                        onChange={(e) => updateSelected({ customSettings: e.currentTarget.value || null })}
                      />
                      <Button
                        size="xs"
                        color="ptbError"
                        variant="outline"
                        leftSection={<Trash2 size={13} />}
                        onClick={() => {
                          commitWidgets((prev) => prev.filter((w) => w.localKey !== selectedWidget.localKey));
                          setSelectedWidgetKey(null);
                        }}
                      >
                        Remove Widget
                      </Button>
                    </>
                  )}
                </Stack>
              </Card>
            </Grid.Col>
          </Grid>
        )}
      </Stack>

      <Modal opened={newLayoutOpen} onClose={() => setNewLayoutOpen(false)} title="New Overlay Layout" centered>
        <Stack gap="md">
          <TextInput label="Layout Name" value={newLayoutName} onChange={(e) => setNewLayoutName(e.currentTarget.value)} />
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setNewLayoutOpen(false)}>Cancel</Button>
            <Button loading={createMutation.isPending} disabled={!newLayoutName.trim()} onClick={() => createMutation.mutate(newLayoutName.trim())}>
              Create
            </Button>
          </Group>
        </Stack>
      </Modal>

      <Modal opened={confirmDeleteOpen} onClose={() => setConfirmDeleteOpen(false)} title="Delete Overlay Layout" centered>
        <Stack gap="md">
          <Text size="sm">Delete <strong>{layoutName}</strong> and all of its widgets? This cannot be undone.</Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setConfirmDeleteOpen(false)}>Cancel</Button>
            <Button color="ptbError" loading={deleteMutation.isPending} onClick={() => deleteMutation.mutate()}>Delete</Button>
          </Group>
        </Stack>
      </Modal>

      <Modal opened={confirmRegenOpen} onClose={() => setConfirmRegenOpen(false)} title="Regenerate Overlay Key" centered>
        <Stack gap="md">
          <Text size="sm">Existing OBS browser sources using the old key will stop authenticating until updated with the new URL.</Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setConfirmRegenOpen(false)}>Cancel</Button>
            <Button color="ptbWarning" loading={regenKeyMutation.isPending} onClick={() => regenKeyMutation.mutate()}>Regenerate Key</Button>
          </Group>
        </Stack>
      </Modal>
    </Container>
  );
}
