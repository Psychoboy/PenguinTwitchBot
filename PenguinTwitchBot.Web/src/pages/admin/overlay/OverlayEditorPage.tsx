import {
  ActionIcon,
  Badge,
  Box,
  Button,
  Container,
  Divider,
  Group,
  Menu,
  NumberInput,
  Paper,
  Skeleton,
  Stack,
  Switch,
  Text,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlignHorizontalJustifyCenter,
  AlignVerticalJustifyCenter,
  ArrowDown,
  ArrowLeft,
  ArrowRight,
  ArrowUp,
  Copy,
  ExternalLink,
  Eye,
  EyeOff,
  Grid as GridIcon,
  GripVertical,
  KeyRound,
  Layers,
  Lock,
  Maximize2,
  Plus,
  RotateCcw,
  Save,
  Star,
  Trash2,
  Unlock,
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
} from '../../../api/overlayApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { reorderList, useDragReorder } from '../../../hooks/useDragReorder';
import { OverlayWidgetSettingsPanel } from './OverlayWidgetSettingsPanel';
import { getWidgetTileColor, OverlayWidgetTilePreview } from './OverlayWidgetTilePreview';
import { DEFAULT_VOTE_SAMPLE, type VoteSample } from './voteWidgetSettings';
import { HelpButton } from '../../../components/help/HelpButton';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { EditorModal } from '../../../components/EditorModal';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';

type DragMode =
  | { kind: 'move'; widgetId: string; startX: number; startY: number; origX: number; origY: number }
  | { kind: 'resize'; widgetId: string; startX: number; startY: number; origW: number; origH: number }
  | { kind: 'pan'; startX: number; startY: number; origScrollLeft: number; origScrollTop: number };

const DEFAULT_FIT_WIDTH = 960;
const MIN_ZOOM = 25;
const MAX_ZOOM = 300;

export function OverlayEditorPage() {
  return (
    <AdminAccessGuard>
      <OverlayEditorContent />
    </AdminAccessGuard>
  );
}

function OverlayEditorContent() {
  const queryClient = useQueryClient();
  const scrollWrapRef = useRef<HTMLDivElement | null>(null);
  const [selectedLayoutId, setSelectedLayoutId] = useState<string | null>(null);
  const [draftWidgets, setDraftWidgets] = useState<OverlayWidgetEditorDto[] | null>(null);
  const [draftName, setDraftName] = useState<string | null>(null);
  const [draftWidth, setDraftWidth] = useState<number | null>(null);
  const [draftHeight, setDraftHeight] = useState<number | null>(null);
  const [draftRev, setDraftRev] = useState(0);
  const [selectedWidgetId, setSelectedWidgetId] = useState<string | null>(null);
  const [zoomPercent, setZoomPercent] = useState(100);
  const [snapToGrid, setSnapToGrid] = useState(true);
  const [viewportWidth, setViewportWidth] = useState(DEFAULT_FIT_WIDTH);
  const [viewportHeight, setViewportHeight] = useState(560);
  const [newLayoutOpen, setNewLayoutOpen] = useState(false);
  const [newLayoutName, setNewLayoutName] = useState('');
  const [drag, setDrag] = useState<DragMode | null>(null);
  const [confirmDeleteId, setConfirmDeleteId] = useState<string | null>(null);
  const [voteSample, setVoteSample] = useState<VoteSample>(DEFAULT_VOTE_SAMPLE);
  const tempIdCounterRef = useRef(0);

  const bootQuery = useQuery({
    queryKey: ['admin-overlay-bootstrap'],
    queryFn: ({ signal }) => fetchOverlayEditorBootstrap(signal),
  });

  const activeLayoutId = selectedLayoutId ?? bootQuery.data?.layouts.find((l) => l.isDefault)?.id ?? bootQuery.data?.layouts[0]?.id ?? null;

  const layoutQuery = useQuery({
    queryKey: ['admin-overlay-layout', activeLayoutId],
    queryFn: ({ signal }) => fetchOverlayLayout(activeLayoutId!, signal),
    enabled: Boolean(activeLayoutId),
  });

  const activeLayoutIdRef = useRef<string | null>(null);
  const draftRevRef = useRef(0);
  useEffect(() => {
    activeLayoutIdRef.current = activeLayoutId;
    draftRevRef.current = draftRev;
  }, [activeLayoutId, draftRev]);

  useEffect(() => {
    const el = scrollWrapRef.current;
    if (!el) return;
    const onWheel = (e: WheelEvent) => {
      e.preventDefault();
      const step = e.deltaY < 0 ? 10 : -10;
      setZoomPercent((z) => Math.max(MIN_ZOOM, Math.min(MAX_ZOOM, z + step)));
    };
    el.addEventListener('wheel', onWheel, { passive: false });

    let ro: ResizeObserver | null = null;
    if (typeof ResizeObserver !== 'undefined') {
      const updateSize = () => {
        const w = Math.max(320, el.clientWidth - 28);
        const h = Math.max(260, el.clientHeight - 28);
        setViewportWidth(w);
        setViewportHeight(h);
      };
      updateSize();
      ro = new ResizeObserver(updateSize);
      ro.observe(el);
    }

    return () => {
      el.removeEventListener('wheel', onWheel);
      ro?.disconnect();
    };
  }, [activeLayoutId, layoutQuery.isSuccess]);

  const layoutReady = Boolean(layoutQuery.data && layoutQuery.data.id === activeLayoutId && !layoutQuery.isError);
  const widgets = useMemo(() => draftWidgets ?? layoutQuery.data?.widgets ?? [], [draftWidgets, layoutQuery.data?.widgets]);
  const layoutName = draftName ?? layoutQuery.data?.name ?? '';
  const canvasWidth = draftWidth ?? layoutQuery.data?.canvasWidth ?? 1920;
  const canvasHeight = draftHeight ?? layoutQuery.data?.canvasHeight ?? 1080;

  const fitScale = Math.min(
    viewportWidth / Math.max(1, canvasWidth),
    viewportHeight / Math.max(1, canvasHeight),
  );
  const scale = Math.max(0.1, fitScale) * (zoomPercent / 100);
  const displayWidthPx = Math.round(canvasWidth * scale);
  const displayHeightPx = Math.round(canvasHeight * scale);

  const selectedWidget = useMemo(
    () => widgets.find((w) => w.id === selectedWidgetId) ?? null,
    [widgets, selectedWidgetId],
  );

  const sortedLayers = useMemo(() => [...widgets].sort((a, b) => b.zIndex - a.zIndex), [widgets]);

  const invalidateAll = () => {
    void queryClient.invalidateQueries({ queryKey: ['admin-overlay-bootstrap'] });
    void queryClient.invalidateQueries({ queryKey: ['admin-overlay-layout'] });
  };

  const clearDrafts = () => {
    setDraftWidgets(null);
    setDraftName(null);
    setDraftWidth(null);
    setDraftHeight(null);
    setDraftRev(0);
  };

  const setWidgetsWithDraft = (next: OverlayWidgetEditorDto[]) => {
    if (!layoutReady) return;
    setDraftRev((r) => r + 1);
    setDraftWidgets(next);
  };

  const snap = (val: number) => (snapToGrid ? Math.round(val / 10) * 10 : Math.round(val));

  const createMutation = useMutation({
    mutationFn: (name: string) => createOverlayLayout(name),
    onSuccess: (created) => {
      setNewLayoutOpen(false);
      setNewLayoutName('');
      clearDrafts();
      setSelectedLayoutId(created.id);
      notifications.show({ title: 'Layout Created', message: `Created '${created.name}'.`, color: 'ptbSuccess' });
      invalidateAll();
    },
    onError: (err) => notifications.show({ title: 'Create Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const saveMutation = useMutation({
    mutationFn: (vars: { layoutId: string; rev: number; name: string; width: number; height: number; list: OverlayWidgetEditorDto[] }) =>
      saveOverlayLayout(vars.layoutId, {
        name: vars.name,
        canvasWidth: vars.width,
        canvasHeight: vars.height,
        widgets: vars.list.map((w) => ({
          id: w.id.startsWith('new-') ? null : w.id,
          widgetType: w.widgetType,
          isEnabled: w.isEnabled,
          isLocked: Boolean(w.isLocked),
          x: w.x,
          y: w.y,
          width: w.width,
          height: w.height,
          zIndex: w.zIndex,
          customSettings: w.customSettings ?? null,
        })),
      }),
    onSuccess: (_saved, vars) => {
      if (activeLayoutIdRef.current === vars.layoutId && draftRevRef.current === vars.rev) {
        clearDrafts();
      }
      notifications.show({ title: 'Saved', message: 'Overlay layout saved.', color: 'ptbSuccess' });
      invalidateAll();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const dupMutation = useMutation({
    mutationFn: (id: string) => duplicateOverlayLayout(id),
    onSuccess: (copy) => {
      clearDrafts();
      setSelectedLayoutId(copy.id);
      notifications.show({ title: 'Duplicated', message: `Created '${copy.name}'.`, color: 'ptbSuccess' });
      invalidateAll();
    },
  });

  const defaultMutation = useMutation({
    mutationFn: (id: string) => setDefaultOverlayLayout(id),
    onSuccess: () => {
      notifications.show({ title: 'Default Updated', message: 'Default overlay layout updated.', color: 'ptbSuccess' });
      invalidateAll();
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteOverlayLayout(id),
    onSuccess: () => {
      setConfirmDeleteId(null);
      clearDrafts();
      setSelectedLayoutId(null);
      notifications.show({ title: 'Deleted', message: 'Overlay layout deleted.', color: 'ptbInfo' });
      invalidateAll();
    },
  });

  const keyMutation = useMutation({
    mutationFn: () => regenerateOverlayKey(),
    onSuccess: () => {
      notifications.show({ title: 'Key Regenerated', message: 'Overlay security key regenerated. Update your OBS Browser Source URL.', color: 'ptbWarning' });
      invalidateAll();
    },
  });

  const testFireworksMutation = useMutation({
    mutationFn: (widgetId: string) => testOverlayFireworks(widgetId),
    onSuccess: () => notifications.show({ title: 'Test Sent', message: 'Test fireworks burst sent to overlay.', color: 'ptbInfo' }),
  });

  const updateWidget = (id: string, patch: Partial<OverlayWidgetEditorDto>) => {
    setWidgetsWithDraft(widgets.map((w) => (w.id === id ? { ...w, ...patch } : w)));
  };

  const applyLayerOrder = (reorderedTopFirst: OverlayWidgetEditorDto[]) => {
    const total = reorderedTopFirst.length;
    const updated = reorderedTopFirst.map((w, idx) => ({ ...w, zIndex: total - idx }));
    setWidgetsWithDraft(updated);
  };

  const dragReorder = useDragReorder(sortedLayers, applyLayerOrder);

  const addWidget = (type: string) => {
    if (!layoutReady) return;
    const spec = bootQuery.data?.widgetTypes.find((t) => t.type === type);
    const maxZ = widgets.reduce((m, w) => Math.max(m, w.zIndex), 0);
    tempIdCounterRef.current += 1;
    const id = `new-${type}-${tempIdCounterRef.current}`;
    const width = spec?.defaultWidth ?? 400;
    const height = spec?.defaultHeight ?? 300;
    const next: OverlayWidgetEditorDto = {
      id,
      widgetType: type,
      isEnabled: true,
      isLocked: false,
      x: Math.max(0, Math.min(100, canvasWidth - width)),
      y: Math.max(0, Math.min(100, canvasHeight - height)),
      width,
      height,
      zIndex: maxZ + 1,
      customSettings: null,
    };
    setWidgetsWithDraft([...widgets, next]);
    setSelectedWidgetId(id);
  };

  const duplicateSelectedWidget = () => {
    if (!selectedWidget || !layoutReady) return;
    const maxZ = widgets.reduce((m, w) => Math.max(m, w.zIndex), 0);
    tempIdCounterRef.current += 1;
    const id = `new-${selectedWidget.widgetType}-${tempIdCounterRef.current}`;
    const copy: OverlayWidgetEditorDto = {
      ...selectedWidget,
      id,
      x: Math.min(canvasWidth - 40, selectedWidget.x + 20),
      y: Math.min(canvasHeight - 40, selectedWidget.y + 20),
      zIndex: maxZ + 1,
    };
    setWidgetsWithDraft([...widgets, copy]);
    setSelectedWidgetId(id);
  };

  const removeWidget = (id: string) => {
    setWidgetsWithDraft(widgets.filter((w) => w.id !== id));
    if (selectedWidgetId === id) setSelectedWidgetId(null);
  };

  const panBy = (dx: number, dy: number) => {
    const el = scrollWrapRef.current;
    if (!el) return;
    el.scrollBy({ left: dx, top: dy, behavior: 'smooth' });
  };

  const handleCanvasPointerMove = (e: React.PointerEvent<HTMLDivElement>) => {
    if (!drag) return;
    if (drag.kind === 'pan') {
      const el = scrollWrapRef.current;
      if (el) {
        el.scrollLeft = drag.origScrollLeft - (e.clientX - drag.startX);
        el.scrollTop = drag.origScrollTop - (e.clientY - drag.startY);
      }
      return;
    }
    const dx = (e.clientX - drag.startX) / Math.max(0.05, scale);
    const dy = (e.clientY - drag.startY) / Math.max(0.05, scale);
    if (drag.kind === 'move') {
      updateWidget(drag.widgetId, {
        x: Math.max(0, Math.min(canvasWidth - 20, snap(drag.origX + dx))),
        y: Math.max(0, Math.min(canvasHeight - 20, snap(drag.origY + dy))),
      });
    } else {
      updateWidget(drag.widgetId, {
        width: Math.max(40, Math.min(canvasWidth, snap(drag.origW + dx))),
        height: Math.max(30, Math.min(canvasHeight, snap(drag.origH + dy))),
      });
    }
  };

  const persistedLayoutName = layoutQuery.data?.name ?? '';
  const obsUrl = bootQuery.data && layoutReady
    ? `${window.location.origin}/overlay.html?key=${encodeURIComponent(bootQuery.data.overlayKey)}&layout=${encodeURIComponent(persistedLayoutName)}`
    : '';

  if (bootQuery.isLoading) {
    return (
      <Container fluid py="md">
        <Skeleton height={420} />
      </Container>
    );
  }
  if (!bootQuery.data) {
    return (
      <Container fluid py="md">
        <QueryErrorAlert title="Unable to load overlay editor" error={bootQuery.error} onRetry={() => void bootQuery.refetch()} />
      </Container>
    );
  }

  const boot = bootQuery.data;

  return (
    <Box
      style={{
        display: 'grid',
        gridTemplateColumns: '220px minmax(0, 1fr) 310px',
        height: 'calc(100vh - 64px)',
        margin: 'calc(var(--mantine-spacing-md) * -1)',
        overflow: 'hidden',
      }}
    >
      {/* LEFT: Layouts panel (220px) */}
      <Box
        style={{
          borderRight: '1px solid var(--ptb-divider)',
          overflowY: 'auto',
          padding: '8px',
          background: 'var(--ptb-surface)',
        }}
      >
        <Stack gap="xs">
          <Group justify="space-between" px={4} pb={6} style={{ borderBottom: '1px solid var(--ptb-divider)' }}>
            <Group gap={6}>
              <Layers size={15} color="var(--ptb-primary)" />
              <Text fw={700} size="sm">Layouts</Text>
              <HelpButton topic="overlay-editor" />
            </Group>
            <Tooltip label="New layout">
              <ActionIcon size="sm" variant="light" onClick={() => setNewLayoutOpen(true)} aria-label="New layout">
                <Plus size={14} />
              </ActionIcon>
            </Tooltip>
          </Group>
          {boot.layouts.map((l) => (
            <Paper
              key={l.id}
              withBorder
              p="xs"
              style={{
                cursor: 'pointer',
                borderColor: l.id === activeLayoutId ? 'var(--ptb-primary)' : 'transparent',
                backgroundColor: l.id === activeLayoutId ? 'rgba(0, 212, 255, 0.1)' : 'transparent',
              }}
              onClick={() => {
                clearDrafts();
                setSelectedLayoutId(l.id);
                setSelectedWidgetId(null);
              }}
            >
              <Group justify="space-between" wrap="nowrap" gap={4}>
                <div style={{ minWidth: 0 }}>
                  <Group gap={4} wrap="nowrap">
                    <Text size="xs" fw={l.id === activeLayoutId ? 700 : 500} truncate>{l.name}</Text>
                    {l.isDefault && <Badge size="xs" color="ptbPrimary">Default</Badge>}
                  </Group>
                  <Text size="10px" c="dimmed">{l.canvasWidth}x{l.canvasHeight} ({l.widgetCount})</Text>
                </div>
                <Group gap={2} wrap="nowrap" onClick={(e) => e.stopPropagation()}>
                  {!l.isDefault && (
                    <Tooltip label="Set default">
                      <ActionIcon size="xs" variant="subtle" onClick={() => defaultMutation.mutate(l.id)} aria-label={`Set ${l.name} default`}>
                        <Star size={12} />
                      </ActionIcon>
                    </Tooltip>
                  )}
                  <Tooltip label="Duplicate">
                    <ActionIcon size="xs" variant="subtle" onClick={() => dupMutation.mutate(l.id)} aria-label={`Duplicate ${l.name}`}>
                      <Copy size={12} />
                    </ActionIcon>
                  </Tooltip>
                  <Tooltip label="Delete">
                    <ActionIcon size="xs" variant="subtle" color="ptbError" onClick={() => setConfirmDeleteId(l.id)} aria-label={`Delete ${l.name}`}>
                      <Trash2 size={12} />
                    </ActionIcon>
                  </Tooltip>
                </Group>
              </Group>
            </Paper>
          ))}
        </Stack>
      </Box>

      {/* CENTER: Single Toolbar + Edge-to-Edge Canvas (1fr) */}
      <Box
        style={{
          display: 'flex',
          flexDirection: 'column',
          overflow: 'hidden',
          backgroundColor: 'var(--ptb-background-gray, #070b14)',
        }}
      >
        {/* Single Compact Studio Toolbar */}
        <Group
          gap="xs"
          px="sm"
          py={8}
          wrap="wrap"
          style={{
            borderBottom: '1px solid var(--ptb-divider)',
            background: 'var(--ptb-surface)',
            flexShrink: 0,
          }}
        >
          <Menu shadow="md" width={220}>
            <Menu.Target>
              <Button size="xs" variant="filled" color="ptbPrimary" leftSection={<Plus size={14} />} disabled={!layoutReady}>
                Add Widget
              </Button>
            </Menu.Target>
            <Menu.Dropdown>
              {boot.widgetTypes.map((wt) => (
                <Menu.Item key={wt.type} onClick={() => addWidget(wt.type)}>
                  {wt.displayName}
                </Menu.Item>
              ))}
            </Menu.Dropdown>
          </Menu>
          <Button
            size="xs"
            color="ptbSuccess"
            leftSection={<Save size={14} />}
            loading={saveMutation.isPending}
            disabled={!activeLayoutId || !layoutReady}
            onClick={() =>
              activeLayoutId &&
              saveMutation.mutate({
                layoutId: activeLayoutId,
                rev: draftRev,
                name: layoutName,
                width: canvasWidth,
                height: canvasHeight,
                list: widgets,
              })
            }
          >
            Save
          </Button>
          <Button
            size="xs"
            variant="outline"
            component="a"
            href={obsUrl || undefined}
            target="_blank"
            rightSection={<ExternalLink size={13} />}
            disabled={!obsUrl}
          >
            Preview
          </Button>
          <Tooltip label="Copy OBS Browser Source URL">
            <ActionIcon
              size="sm"
              variant="outline"
              disabled={!obsUrl}
              onClick={() => {
                if (!obsUrl) return;
                void navigator.clipboard.writeText(obsUrl);
                notifications.show({ title: 'Copied', message: 'OBS Browser Source URL copied.', color: 'ptbInfo' });
              }}
              aria-label="Copy OBS URL"
            >
              <Copy size={14} />
            </ActionIcon>
          </Tooltip>
          <Tooltip label="Regenerate overlay security key">
            <ActionIcon
              size="sm"
              variant="outline"
              color="ptbWarning"
              loading={keyMutation.isPending}
              onClick={() => keyMutation.mutate()}
              aria-label="Regenerate overlay key"
            >
              <KeyRound size={14} />
            </ActionIcon>
          </Tooltip>

          <Divider orientation="vertical" />

          <Group gap={4}>
            <Tooltip label="Zoom out">
              <ActionIcon size="sm" variant="outline" disabled={zoomPercent <= MIN_ZOOM} onClick={() => setZoomPercent((z) => Math.max(MIN_ZOOM, z - 25))} aria-label="Zoom out">
                <ZoomOut size={14} />
              </ActionIcon>
            </Tooltip>
            <Text size="xs" fw={600} w={40} ta="center">{zoomPercent}%</Text>
            <Tooltip label="Zoom in">
              <ActionIcon size="sm" variant="outline" disabled={zoomPercent >= MAX_ZOOM} onClick={() => setZoomPercent((z) => Math.min(MAX_ZOOM, z + 25))} aria-label="Zoom in">
                <ZoomIn size={14} />
              </ActionIcon>
            </Tooltip>
            <Tooltip label="Reset zoom">
              <ActionIcon size="sm" variant="outline" onClick={() => setZoomPercent(100)} aria-label="Reset zoom">
                <RotateCcw size={14} />
              </ActionIcon>
            </Tooltip>
            <Tooltip label={snapToGrid ? 'Snap to 10px grid: ON' : 'Snap to 10px grid: OFF'}>
              <ActionIcon size="sm" variant={snapToGrid ? 'filled' : 'outline'} color={snapToGrid ? 'cyan' : undefined} onClick={() => setSnapToGrid((s) => !s)} aria-label="Toggle grid snap">
                <GridIcon size={14} />
              </ActionIcon>
            </Tooltip>
          </Group>

          <Divider orientation="vertical" />

          <Group gap={4}>
            <Tooltip label="Pan left">
              <ActionIcon size="sm" variant="outline" onClick={() => panBy(-120, 0)} aria-label="Pan left"><ArrowLeft size={14} /></ActionIcon>
            </Tooltip>
            <Tooltip label="Pan up">
              <ActionIcon size="sm" variant="outline" onClick={() => panBy(0, -120)} aria-label="Pan up"><ArrowUp size={14} /></ActionIcon>
            </Tooltip>
            <Tooltip label="Pan down">
              <ActionIcon size="sm" variant="outline" onClick={() => panBy(0, 120)} aria-label="Pan down"><ArrowDown size={14} /></ActionIcon>
            </Tooltip>
            <Tooltip label="Pan right">
              <ActionIcon size="sm" variant="outline" onClick={() => panBy(120, 0)} aria-label="Pan right"><ArrowRight size={14} /></ActionIcon>
            </Tooltip>
          </Group>

          <Divider orientation="vertical" />

          <Group gap={6} wrap="nowrap">
            <TextInput
              size="xs"
              aria-label="Layout Name"
              placeholder="Layout name"
              disabled={!layoutReady}
              value={layoutName}
              onChange={(e) => { setDraftRev((r) => r + 1); setDraftName(e.currentTarget.value); }}
              w={130}
            />
            <NumberInput
              size="xs"
              aria-label="Canvas Width"
              min={320}
              max={7680}
              allowDecimal={false}
              disabled={!layoutReady}
              value={canvasWidth}
              onChange={(v) => { if (typeof v === 'number') { setDraftRev((r) => r + 1); setDraftWidth(v); } }}
              w={74}
            />
            <Text size="xs" c="dimmed">x</Text>
            <NumberInput
              size="xs"
              aria-label="Canvas Height"
              min={240}
              max={4320}
              allowDecimal={false}
              disabled={!layoutReady}
              value={canvasHeight}
              onChange={(v) => { if (typeof v === 'number') { setDraftRev((r) => r + 1); setDraftHeight(v); } }}
              w={74}
            />
          </Group>
        </Group>

        {/* Scrollable Canvas Viewport */}
        {layoutQuery.isError && !layoutQuery.data ? (
          <Box p="md">
            <QueryErrorAlert title="Unable to load layout" error={layoutQuery.error} onRetry={() => void layoutQuery.refetch()} />
          </Box>
        ) : layoutQuery.isLoading || !layoutReady ? (
          <Box p="md" style={{ flex: 1 }}>
            <Skeleton height="100%" />
          </Box>
        ) : (
          <Box
            ref={scrollWrapRef}
            style={{
              flex: 1,
              overflow: 'auto',
              display: 'flex',
              alignItems: 'flex-start',
              justifyContent: 'flex-start',
              padding: 36,
            }}
            onPointerMove={handleCanvasPointerMove}
            onPointerUp={() => setDrag(null)}
            onPointerLeave={() => setDrag(null)}
          >
            <Box
              style={{
                position: 'relative',
                width: displayWidthPx,
                height: displayHeightPx,
                flexShrink: 0,
                backgroundColor: '#1a1a2e',
                backgroundImage:
                  'linear-gradient(rgba(255,255,255,0.04) 1px, transparent 1px), linear-gradient(90deg, rgba(255,255,255,0.04) 1px, transparent 1px)',
                backgroundSize: '32px 32px',
                border: '2px solid rgba(255,255,255,0.18)',
                borderRadius: 4,
                boxShadow: '0 4px 20px rgba(0,0,0,0.5)',
                overflow: 'visible',
                userSelect: 'none',
                cursor: drag?.kind === 'pan' ? 'grabbing' : 'grab',
              }}
              onPointerDown={(e) => {
                if (e.target !== e.currentTarget) return;
                setSelectedWidgetId(null);
                const el = scrollWrapRef.current;
                if (el) {
                  setDrag({
                    kind: 'pan',
                    startX: e.clientX,
                    startY: e.clientY,
                    origScrollLeft: el.scrollLeft,
                    origScrollTop: el.scrollTop,
                  });
                }
              }}
            >
              {widgets
                .slice()
                .sort((a, b) => a.zIndex - b.zIndex)
                .map((w) => {
                  const isSelected = w.id === selectedWidgetId;
                  const isLocked = Boolean(w.isLocked);
                  const displayName = boot.widgetTypes.find((t) => t.type === w.widgetType)?.displayName ?? w.widgetType;
                  return (
                    <div
                      key={w.id}
                      onPointerDown={(e) => {
                        e.stopPropagation();
                        setSelectedWidgetId(w.id);
                        if (isLocked) return;
                        setDrag({
                          kind: 'move',
                          widgetId: w.id,
                          startX: e.clientX,
                          startY: e.clientY,
                          origX: w.x,
                          origY: w.y,
                        });
                      }}
                      style={{
                        position: 'absolute',
                        left: Math.round(w.x * scale),
                        top: Math.round(w.y * scale),
                        width: Math.max(24, Math.round(w.width * scale)),
                        height: Math.max(20, Math.round(w.height * scale)),
                        zIndex: w.zIndex,
                        borderRadius: 4,
                        border: isSelected
                          ? '2px solid #ffffff'
                          : isLocked
                            ? '2px dashed rgba(255, 200, 50, 0.65)'
                            : '2px solid rgba(255,255,255,0.35)',
                        boxShadow: isSelected ? '0 0 0 2px rgba(255,255,255,0.45)' : undefined,
                        backgroundColor: getWidgetTileColor(w.widgetType),
                        opacity: !w.isEnabled ? 0.3 : isSelected ? 1 : 0.72,
                        cursor: isLocked ? 'default' : 'move',
                        pointerEvents: isLocked ? 'none' : 'auto',
                        overflow: 'hidden',
                      }}
                    >
                      <OverlayWidgetTilePreview
                        widgetType={w.widgetType}
                        displayName={displayName}
                        customSettings={w.customSettings}
                        scale={scale}
                        isLocked={isLocked}
                        voteSample={voteSample}
                      />
                      {!isLocked && (
                        <div
                          onPointerDown={(e) => {
                            e.stopPropagation();
                            setSelectedWidgetId(w.id);
                            setDrag({
                              kind: 'resize',
                              widgetId: w.id,
                              startX: e.clientX,
                              startY: e.clientY,
                              origW: w.width,
                              origH: w.height,
                            });
                          }}
                          style={{
                            position: 'absolute',
                            right: 0,
                            bottom: 0,
                            width: 12,
                            height: 12,
                            background: 'var(--ptb-primary)',
                            cursor: 'nwse-resize',
                            zIndex: 6,
                          }}
                        />
                      )}
                    </div>
                  );
                })}
            </Box>
          </Box>
        )}

        <Text size="11px" c="dimmed" px="sm" py={4} style={{ borderTop: '1px solid var(--ptb-divider)', flexShrink: 0 }}>
          {canvasWidth} x {canvasHeight} (fit: {Math.round(fitScale * 100)}% | zoom: {zoomPercent}% | display: {Math.round(scale * 100)}%)
        </Text>
      </Box>

      {/* RIGHT: Layers & Typed Widget Inspector (310px) */}
      <Box
        style={{
          borderLeft: '1px solid var(--ptb-divider)',
          overflowY: 'auto',
          padding: '10px 12px',
          background: 'var(--ptb-surface)',
        }}
      >
        <Stack gap="sm">
          <Group justify="space-between" pb={6} style={{ borderBottom: '1px solid var(--ptb-divider)' }}>
            <Text fw={700} size="sm">Widgets ({sortedLayers.length})</Text>
            <Text size="10px" c="dimmed">Drag to reorder</Text>
          </Group>
          {sortedLayers.length === 0 ? (
            <Text size="xs" c="dimmed">No widgets in this layout.</Text>
          ) : (
            <Stack gap={4}>
              {sortedLayers.map((w, idx) => {
                const isLocked = Boolean(w.isLocked);
                return (
                  <Paper
                    key={w.id}
                    withBorder
                    p={6}
                    className="ptb-drag-item"
                    style={{
                      borderColor: w.id === selectedWidgetId ? 'var(--ptb-primary)' : undefined,
                      opacity: w.isEnabled ? 1 : 0.55,
                    }}
                    onClick={() => setSelectedWidgetId(w.id)}
                    {...dragReorder.getItemProps(idx)}
                  >
                    <Group justify="space-between" wrap="nowrap" gap={4}>
                      <Group gap={4} wrap="nowrap" style={{ minWidth: 0 }}>
                        <span {...dragReorder.getHandleProps(idx)} style={{ display: 'inline-flex', alignItems: 'center' }}>
                          <GripVertical size={13} className="ptb-drag-handle" />
                        </span>
                        <span style={{ width: 8, height: 8, borderRadius: '50%', background: getWidgetTileColor(w.widgetType), border: '1px solid rgba(255,255,255,0.4)', flexShrink: 0 }} />
                        <Text size="xs" truncate>{boot.widgetTypes.find((t) => t.type === w.widgetType)?.displayName ?? w.widgetType}</Text>
                      </Group>
                      <Group gap={2} wrap="nowrap" onClick={(e) => e.stopPropagation()}>
                        <ActionIcon size="xs" variant="subtle" disabled={idx === 0} onClick={() => applyLayerOrder(reorderList(sortedLayers, idx, idx - 1))} aria-label="Move layer up"><ArrowUp size={11} /></ActionIcon>
                        <ActionIcon size="xs" variant="subtle" disabled={idx === sortedLayers.length - 1} onClick={() => applyLayerOrder(reorderList(sortedLayers, idx, idx + 1))} aria-label="Move layer down"><ArrowDown size={11} /></ActionIcon>
                        <Tooltip label={w.isEnabled ? 'Hide widget' : 'Show widget'}>
                          <ActionIcon size="xs" variant="subtle" onClick={() => updateWidget(w.id, { isEnabled: !w.isEnabled })} aria-label="Toggle visibility">
                            {w.isEnabled ? <Eye size={11} /> : <EyeOff size={11} />}
                          </ActionIcon>
                        </Tooltip>
                        <Tooltip label={isLocked ? 'Unlock widget' : 'Lock widget'}>
                          <ActionIcon size="xs" variant="subtle" color={isLocked ? 'ptbWarning' : undefined} onClick={() => updateWidget(w.id, { isLocked: !isLocked })} aria-label="Toggle lock">
                            {isLocked ? <Lock size={11} /> : <Unlock size={11} />}
                          </ActionIcon>
                        </Tooltip>
                      </Group>
                    </Group>
                  </Paper>
                );
              })}
            </Stack>
          )}

          {selectedWidget && (
            <>
              <Divider />
              <Group justify="space-between">
                <Text fw={700} size="sm">
                  {boot.widgetTypes.find((t) => t.type === selectedWidget.widgetType)?.displayName ?? selectedWidget.widgetType}
                </Text>
                <Switch
                  size="xs"
                  label="Enabled"
                  checked={selectedWidget.isEnabled}
                  onChange={(e) => updateWidget(selectedWidget.id, { isEnabled: e.currentTarget.checked })}
                />
              </Group>

              <Group grow gap="xs">
                <NumberInput size="xs" label="X" allowDecimal={false} value={selectedWidget.x} onChange={(v) => typeof v === 'number' && updateWidget(selectedWidget.id, { x: v })} />
                <NumberInput size="xs" label="Y" allowDecimal={false} value={selectedWidget.y} onChange={(v) => typeof v === 'number' && updateWidget(selectedWidget.id, { y: v })} />
              </Group>
              <Group grow gap="xs">
                <NumberInput size="xs" label="W" min={10} allowDecimal={false} value={selectedWidget.width} onChange={(v) => typeof v === 'number' && updateWidget(selectedWidget.id, { width: v })} />
                <NumberInput size="xs" label="H" min={10} allowDecimal={false} value={selectedWidget.height} onChange={(v) => typeof v === 'number' && updateWidget(selectedWidget.id, { height: v })} />
              </Group>

              <Group gap={6}>
                <Tooltip label="Center horizontally">
                  <ActionIcon size="sm" variant="outline" onClick={() => updateWidget(selectedWidget.id, { x: Math.round((canvasWidth - selectedWidget.width) / 2) })} aria-label="Center horizontally">
                    <AlignHorizontalJustifyCenter size={14} />
                  </ActionIcon>
                </Tooltip>
                <Tooltip label="Center vertically">
                  <ActionIcon size="sm" variant="outline" onClick={() => updateWidget(selectedWidget.id, { y: Math.round((canvasHeight - selectedWidget.height) / 2) })} aria-label="Center vertically">
                    <AlignVerticalJustifyCenter size={14} />
                  </ActionIcon>
                </Tooltip>
                <Tooltip label="Fit to canvas">
                  <ActionIcon size="sm" variant="outline" onClick={() => updateWidget(selectedWidget.id, { x: 0, y: 0, width: canvasWidth, height: canvasHeight })} aria-label="Fit to canvas">
                    <Maximize2 size={14} />
                  </ActionIcon>
                </Tooltip>
                <Tooltip label="Duplicate widget">
                  <ActionIcon size="sm" variant="outline" color="ptbInfo" onClick={duplicateSelectedWidget} aria-label="Duplicate widget">
                    <Copy size={14} />
                  </ActionIcon>
                </Tooltip>
              </Group>

              <OverlayWidgetSettingsPanel
                widget={selectedWidget}
                bootstrap={boot}
                onUpdateSettings={(json) => updateWidget(selectedWidget.id, { customSettings: json })}
                onFitFullScreen={() => updateWidget(selectedWidget.id, { x: 0, y: 0, width: canvasWidth, height: canvasHeight })}
                onTestFireworks={(wid) => testFireworksMutation.mutate(wid)}
                testingFireworks={testFireworksMutation.isPending}
                voteSample={voteSample}
                onVoteSampleChange={setVoteSample}
              />

              <Divider />
              <Button
                size="xs"
                variant="outline"
                color="ptbError"
                leftSection={<Trash2 size={13} />}
                onClick={() => removeWidget(selectedWidget.id)}
                fullWidth
              >
                Remove Widget
              </Button>
            </>
          )}
        </Stack>
      </Box>

      <EditorModal
        opened={newLayoutOpen}
        title="Create Overlay Layout"
        size="md"
        pending={createMutation.isPending}
        submitLabel="Create"
        validationError={!newLayoutName.trim() ? 'A layout name is required.' : null}
        onClose={() => setNewLayoutOpen(false)}
        onSubmit={() => createMutation.mutate(newLayoutName.trim())}
      >
        <Stack gap="md">
          <TextInput label="Layout Name" required value={newLayoutName} onChange={(e) => setNewLayoutName(e.currentTarget.value)} />
        </Stack>
      </EditorModal>

      <ConfirmDialog
        opened={Boolean(confirmDeleteId)}
        title="Delete Overlay Layout"
        message="Delete this overlay layout and all of its widgets?"
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => confirmDeleteId && deleteMutation.mutate(confirmDeleteId)}
        onClose={() => setConfirmDeleteId(null)}
      />
    </Box>
  );
}
