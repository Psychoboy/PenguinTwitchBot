import {
  ActionIcon,
  Alert,
  Autocomplete,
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
import { Bot, Copy, ExternalLink, Play, Plus, Sliders, Sparkles, Trash2 } from 'lucide-react';
import { Link } from 'react-router-dom';
import { clearWidgetFireworksPending } from '../../../api/liveToolsApi';
import type { OverlayEditorBootstrapDto, OverlayWidgetEditorDto } from '../../../api/overlayApi';
import { COUNTER_POSITIONS } from '../../../api/emoteEffectsApi';
import { UfoClawWidgetSettingsPanel } from './UfoClawWidgetSettingsPanel';
import {
  DEFAULT_CHAT_SETTINGS,
  DEFAULT_COUNTER_SETTINGS,
  DEFAULT_CREDITS_SETTINGS,
  DEFAULT_EMOTE_WIDGET_SETTINGS,
  DEFAULT_FIREWORKS_SETTINGS,
  DEFAULT_TIMER_SETTINGS,
  parseJsonSettings,
  type ChatWidgetSettings,
  type CounterItemConfig,
  type CounterWidgetSettings,
  type CreditsWidgetSettings,
  type EmoteWidgetSettings,
  type FireworksWidgetSettings,
  type TimerWidgetSettings,
} from './OverlayWidgetTilePreview';

const FONT_FAMILIES = [
  'Inter, system-ui, sans-serif',
  'Roboto, sans-serif',
  'Montserrat, sans-serif',
  'Oswald, sans-serif',
  'Poppins, sans-serif',
  'JetBrains Mono, monospace',
  'Consolas, monospace',
  'Georgia, serif',
  'Impact, sans-serif',
];

const FIREWORKS_SHELLS = [
  'Random',
  'Crackle',
  'Crossette',
  'Crysanthemum',
  'Falling Leaves',
  'Floral',
  'Ghost',
  'Horse Tail',
  'Palm',
  'Ring',
  'Strobe',
  'Willow',
];

const COMMON_BOTS = ['streamelements', 'nightbot', 'moobot', 'fossabot', 'wizebot', 'streamlabs', 'soundalerts'];

const GAME_ROUTES: Record<string, { label: string; route: string }> = {
  parachute: { label: 'Parachute Drop', route: '/games/parachute' },
  plinko: { label: 'Plinko Bounce', route: '/games/plinko' },
  balloon: { label: 'Balloon Ascent', route: '/games/balloon' },
  golf: { label: 'Golf (Chip & Putt)', route: '/games/golf' },
  racing: { label: 'Racing Minigame', route: '/games/racing' },
  platform: { label: 'Platforms Roulette', route: '/games/platform' },
};

interface OverlayWidgetSettingsPanelProps {
  widget: OverlayWidgetEditorDto;
  bootstrap: OverlayEditorBootstrapDto;
  onUpdateSettings: (json: string) => void;
  onFitFullScreen: () => void;
  onTestFireworks: (widgetId: string) => void;
  testingFireworks: boolean;
}

export function OverlayWidgetSettingsPanel({
  widget,
  bootstrap,
  onUpdateSettings,
  onFitFullScreen,
  onTestFireworks,
  testingFireworks,
}: OverlayWidgetSettingsPanelProps) {
  const saveObj = (obj: object) => onUpdateSettings(JSON.stringify(obj));

  if (widget.widgetType === 'alerts') {
    const current = parseJsonSettings(widget.customSettings, { channel: '' });
    return (
      <Stack gap="xs">
        <Divider />
        <Text fw={700} size="xs">Alert Settings</Text>
        <TextInput
          size="xs"
          label="Alert channel"
          description="Optional channel name to route this alert to a specific overlay; leave blank for default"
          value={current.channel}
          onChange={(e) => saveObj({ channel: e.currentTarget.value })}
        />
      </Stack>
    );
  }

  if (widget.widgetType === 'fireworks') {
    const fw: FireworksWidgetSettings = parseJsonSettings(widget.customSettings, DEFAULT_FIREWORKS_SETTINGS);
    const patch = (p: Partial<FireworksWidgetSettings>) => {
      const merged: Record<string, unknown> = { ...fw, ...p };
      if (merged.maxQueuedBursts == null) {
        delete merged.maxQueuedBursts;
      }
      saveObj(merged);
    };
    const standaloneUrl = `${window.location.origin}/fireworks.html?key=${encodeURIComponent(bootstrap.overlayKey)}&widgetId=${encodeURIComponent(widget.id)}`;
    return (
      <Stack gap="xs">
        <Divider />
        <Text fw={700} size="xs">Fireworks Settings</Text>
        <Group gap="xs" wrap="wrap">
          <Button size="xs" variant="light" leftSection={<Play size={13} />} loading={testingFireworks} onClick={() => onTestFireworks(widget.id)}>
            Test Fire
          </Button>
          <Button
            size="xs"
            variant="outline"
            color="ptbError"
            leftSection={<Trash2 size={13} />}
            onClick={() => {
              void clearWidgetFireworksPending(widget.id)
                .then(() => notifications.show({ title: 'Cleared', message: 'Pending bursts cleared for this widget.', color: 'ptbInfo' }))
                .catch((err: unknown) => notifications.show({ title: 'Clear Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }));
            }}
          >
            Clear Pending
          </Button>
          <Button size="xs" variant="subtle" component={Link} to="/actions/manage" leftSection={<Sparkles size={13} />}>
            Fireworks Actions
          </Button>
          <Button size="xs" variant="subtle" component={Link} to="/overlay/fireworks-queue">
            Queue Manager
          </Button>
          <Button size="xs" variant="outline" component="a" href={standaloneUrl} target="_blank" rightSection={<ExternalLink size={12} />}>
            Standalone
          </Button>
          <Tooltip label="Copy standalone Fireworks URL">
            <ActionIcon
              size="sm"
              variant="outline"
              aria-label="Copy standalone Fireworks URL"
              onClick={() => {
                void navigator.clipboard.writeText(standaloneUrl);
                notifications.show({ title: 'Copied', message: 'Standalone Fireworks URL copied.', color: 'ptbInfo' });
              }}
            >
              <Copy size={13} />
            </ActionIcon>
          </Tooltip>
        </Group>

        <Switch size="xs" label="Mute fireworks sounds" checked={fw.muteSounds} onChange={(e) => patch({ muteSounds: e.currentTarget.checked })} />
        <Switch
          size="xs"
          label="Override global queue cap"
          checked={fw.maxQueuedBursts !== null}
          onChange={(e) => patch({ maxQueuedBursts: e.currentTarget.checked ? bootstrap.globalFireworksCap : null })}
        />
        {fw.maxQueuedBursts !== null ? (
          <NumberInput size="xs" label="Maximum pending bursts" min={1} max={2000} allowDecimal={false} value={fw.maxQueuedBursts} onChange={(v) => patch({ maxQueuedBursts: typeof v === 'number' ? v : 1 })} />
        ) : (
          <Text size="11px" c="dimmed">Inheriting global cap of {bootstrap.globalFireworksCap} pending bursts.</Text>
        )}

        <Select
          size="xs"
          label="Quality mode"
          data={[
            { value: 'auto', label: 'Auto (device-based default)' },
            { value: 'low', label: 'Low' },
            { value: 'normal', label: 'Normal' },
            { value: 'high', label: 'High' },
          ]}
          value={fw.qualityMode}
          onChange={(v) => v && patch({ qualityMode: v })}
        />
        <Select size="xs" label="Shell type" data={FIREWORKS_SHELLS} value={fw.shell} onChange={(v) => v && patch({ shell: v })} />
        <SimpleGrid cols={2} spacing="xs">
          <NumberInput size="xs" label="Shell size (0-5)" min={0} max={5} allowDecimal={false} value={fw.size} onChange={(v) => patch({ size: typeof v === 'number' ? v : 3 })} />
          <NumberInput size="xs" label="Scale factor" min={0.5} max={2} step={0.05} value={fw.scaleFactor} onChange={(v) => typeof v === 'number' && patch({ scaleFactor: v })} />
        </SimpleGrid>
        <Switch size="xs" label="Long exposure" checked={fw.longExposure} onChange={(e) => patch({ longExposure: e.currentTarget.checked })} />
        <Switch size="xs" label="Auto launch" checked={fw.autoLaunch} onChange={(e) => patch({ autoLaunch: e.currentTarget.checked })} />
        <SimpleGrid cols={2} spacing="xs">
          <NumberInput size="xs" label="Min launch gap (ms)" min={50} max={3000} allowDecimal={false} value={fw.minLaunchGapMs} onChange={(v) => patch({ minLaunchGapMs: typeof v === 'number' ? v : 300 })} />
          <NumberInput size="xs" label="Auto-clear delay (ms)" min={1000} max={120000} allowDecimal={false} value={fw.clearCanvasDelayMs} onChange={(v) => patch({ clearCanvasDelayMs: typeof v === 'number' ? v : 15000 })} />
          <NumberInput size="xs" label="High particle limit" min={100} max={10000} allowDecimal={false} value={fw.highParticleCount} onChange={(v) => patch({ highParticleCount: typeof v === 'number' ? v : 2500 })} />
          <NumberInput size="xs" label="Critical particle limit" min={200} max={15000} allowDecimal={false} value={fw.criticalParticleCount} onChange={(v) => patch({ criticalParticleCount: typeof v === 'number' ? v : 5000 })} />
        </SimpleGrid>
        <Switch size="xs" color="ptbWarning" label="Force low-end runtime mode" checked={fw.forceLowEnd} onChange={(e) => patch({ forceLowEnd: e.currentTarget.checked })} />
      </Stack>
    );
  }

  if (widget.widgetType === 'chat') {
    const chat: ChatWidgetSettings = parseJsonSettings(widget.customSettings, DEFAULT_CHAT_SETTINGS);
    const patch = (p: Partial<ChatWidgetSettings>) => saveObj({ ...chat, ...p });
    const addCommonBots = () => {
      const existing = chat.ignoredUsers.split(',').map((s) => s.trim().toLowerCase()).filter(Boolean);
      const merged = Array.from(new Set([...existing, ...COMMON_BOTS]));
      patch({ ignoredUsers: merged.join(', ') });
    };
    return (
      <Stack gap="xs">
        <Divider />
        <Text fw={700} size="xs">Chat Settings</Text>
        <Select
          size="xs"
          label="Direction"
          data={[
            { value: 'vertical', label: 'Vertical (stack)' },
            { value: 'horizontal', label: 'Horizontal (push-left)' },
          ]}
          value={chat.direction}
          onChange={(v) => v && patch({ direction: v as 'vertical' | 'horizontal' })}
        />
        {chat.direction === 'vertical' && (
          <Select
            size="xs"
            label="Align"
            data={[
              { value: 'bottom', label: 'New messages at bottom' },
              { value: 'top', label: 'New messages at top' },
            ]}
            value={chat.valign}
            onChange={(v) => v && patch({ valign: v as 'bottom' | 'top' })}
          />
        )}
        <Group gap="xs" align="flex-end">
          <input
            type="color"
            value={chat.msgColor.startsWith('#') ? chat.msgColor : '#ffffff'}
            onChange={(e) => patch({ msgColor: e.target.value })}
            style={{ width: 32, height: 32, border: '1px solid var(--mantine-color-default-border)', borderRadius: 4, background: 'none', cursor: 'pointer' }}
          />
          <TextInput size="xs" label="Message color" style={{ flex: 1 }} value={chat.msgColor} onChange={(e) => patch({ msgColor: e.currentTarget.value })} />
        </Group>
        <TextInput size="xs" label="Background color" description="Use 'transparent' or rgba(...)" value={chat.bgColor} onChange={(e) => patch({ bgColor: e.currentTarget.value })} />
        <TextInput size="xs" label="Row background" description="Per-message row bg" value={chat.rowBg} onChange={(e) => patch({ rowBg: e.currentTarget.value })} />
        <Autocomplete size="xs" label="Font family" data={FONT_FAMILIES} value={chat.fontFamily} onChange={(v) => patch({ fontFamily: v })} />
        <SimpleGrid cols={2} spacing="xs">
          <NumberInput size="xs" label="Font size (px)" min={8} max={72} allowDecimal={false} value={chat.fontSize} onChange={(v) => patch({ fontSize: typeof v === 'number' ? v : 18 })} />
          <NumberInput size="xs" label="Font weight" min={100} max={900} step={100} allowDecimal={false} value={chat.fontWeight} onChange={(v) => patch({ fontWeight: typeof v === 'number' ? v : 500 })} />
          <NumberInput size="xs" label="Max messages" min={1} max={200} allowDecimal={false} value={chat.maxMessages} onChange={(v) => patch({ maxMessages: typeof v === 'number' ? v : 25 })} />
          <NumberInput size="xs" label="Badge size (px)" min={0} max={48} allowDecimal={false} value={chat.badgeSize} onChange={(v) => patch({ badgeSize: typeof v === 'number' ? v : 18 })} />
        </SimpleGrid>
        <NumberInput size="xs" label="Message timeout (s)" description="0 = stay forever" min={0} allowDecimal={false} value={chat.timeout} onChange={(v) => patch({ timeout: typeof v === 'number' ? v : 0 })} />
        <Checkbox size="xs" label="Hide commands (messages starting with !)" checked={chat.hideCommands} onChange={(e) => patch({ hideCommands: e.currentTarget.checked })} />
        <TextInput size="xs" label="Ignored users" description="Comma-separated login names" value={chat.ignoredUsers} onChange={(e) => patch({ ignoredUsers: e.currentTarget.value })} />
        <Button size="xs" variant="subtle" leftSection={<Bot size={13} />} onClick={addCommonBots}>
          Add common bots
        </Button>
      </Stack>
    );
  }

  if (widget.widgetType === 'timer') {
    const t: TimerWidgetSettings = parseJsonSettings(widget.customSettings, DEFAULT_TIMER_SETTINGS);
    const patch = (p: Partial<TimerWidgetSettings>) => saveObj({ ...t, ...p });
    const timerOptions = Array.from(new Set(['Default', ...bootstrap.timerNames, ...(t.timerName ? [t.timerName] : [])]));
    return (
      <Stack gap="xs">
        <Divider />
        <Text fw={700} size="xs">Timer Settings</Text>
        <Alert color="ptbInfo" variant="light" p="xs">
          <Text size="11px">Control this timer from the Stream Timer page or Overlay Timer sub-actions.</Text>
        </Alert>
        <Select size="xs" label="Timer" data={timerOptions} value={t.timerName} onChange={(v) => v && patch({ timerName: v })} />
        <Autocomplete size="xs" label="Font family" data={FONT_FAMILIES} value={t.fontFamily} onChange={(v) => patch({ fontFamily: v })} />
        <SimpleGrid cols={2} spacing="xs">
          <NumberInput size="xs" label="Font size (px)" min={8} max={400} allowDecimal={false} value={t.fontSize} onChange={(v) => patch({ fontSize: typeof v === 'number' ? v : 48 })} />
          <NumberInput size="xs" label="Font weight" min={100} max={900} step={100} allowDecimal={false} value={t.fontWeight} onChange={(v) => patch({ fontWeight: typeof v === 'number' ? v : 700 })} />
        </SimpleGrid>
        <Group gap="xs" align="flex-end">
          <input type="color" value={t.color.startsWith('#') ? t.color : '#ffffff'} onChange={(e) => patch({ color: e.target.value })} style={{ width: 32, height: 32, border: '1px solid var(--mantine-color-default-border)', borderRadius: 4, background: 'none', cursor: 'pointer' }} />
          <TextInput size="xs" label="Font color" style={{ flex: 1 }} value={t.color} onChange={(e) => patch({ color: e.currentTarget.value })} />
        </Group>
        <TextInput size="xs" label="Background color" value={t.bgColor} onChange={(e) => patch({ bgColor: e.currentTarget.value })} />
        <TextInput size="xs" label="Text shadow" value={t.textShadow} onChange={(e) => patch({ textShadow: e.currentTarget.value })} />
        <SimpleGrid cols={3} spacing="xs">
          <NumberInput size="xs" label="Spacing" min={-10} max={40} allowDecimal={false} value={t.letterSpacing} onChange={(v) => patch({ letterSpacing: typeof v === 'number' ? v : 0 })} />
          <NumberInput size="xs" label="Padding" min={0} max={200} allowDecimal={false} value={t.padding} onChange={(v) => patch({ padding: typeof v === 'number' ? v : 0 })} />
          <NumberInput size="xs" label="Radius" min={0} max={200} allowDecimal={false} value={t.borderRadius} onChange={(v) => patch({ borderRadius: typeof v === 'number' ? v : 0 })} />
        </SimpleGrid>
        <Select
          size="xs"
          label="Format"
          data={[
            { value: 'auto', label: 'Auto (adds hours when needed)' },
            { value: 'mm:ss', label: 'mm:ss' },
            { value: 'hh:mm:ss', label: 'hh:mm:ss' },
            { value: 'ss', label: 'Seconds only' },
          ]}
          value={t.format}
          onChange={(v) => v && patch({ format: v })}
        />
        <SimpleGrid cols={2} spacing="xs">
          <TextInput size="xs" label="Prefix" value={t.prefix} onChange={(e) => patch({ prefix: e.currentTarget.value })} />
          <TextInput size="xs" label="Suffix" value={t.suffix} onChange={(e) => patch({ suffix: e.currentTarget.value })} />
        </SimpleGrid>
        <Switch size="xs" label="Show tenths of a second" checked={t.showTenths} onChange={(e) => patch({ showTenths: e.currentTarget.checked })} />
        <Switch size="xs" label="Hide when stopped" checked={t.hideWhenStopped} onChange={(e) => patch({ hideWhenStopped: e.currentTarget.checked })} />
        <Switch size="xs" label="Hide when stopped at zero" checked={t.hideWhenZero} onChange={(e) => patch({ hideWhenZero: e.currentTarget.checked })} />
      </Stack>
    );
  }

  if (widget.widgetType === 'credits') {
    const cr: CreditsWidgetSettings = parseJsonSettings(widget.customSettings, DEFAULT_CREDITS_SETTINGS);
    const patch = (p: Partial<CreditsWidgetSettings>) => saveObj({ ...cr, ...p });
    return (
      <Stack gap="xs">
        <Divider />
        <Text fw={700} size="xs">Credits Settings</Text>
        <Select
          size="xs"
          label="Credits Profile"
          data={[
            { value: '', label: 'Use Current Default Profile' },
            ...bootstrap.creditsProfileNames.map((n) => ({ value: n, label: n })),
          ]}
          value={cr.profile}
          onChange={(v) => patch({ profile: v ?? '' })}
        />
        <Select
          size="xs"
          label="Start Behavior Override"
          data={[
            { value: '', label: 'Use Profile Setting' },
            { value: 'false', label: 'Wait for Trigger / Sub-Action' },
            { value: 'true', label: 'Auto-Start on Load' },
          ]}
          value={cr.autoStart}
          onChange={(v) => patch({ autoStart: v ?? '' })}
        />
        <Button size="xs" variant="outline" component={Link} to="/overlay/credits" fullWidth>
          Open Stream Credits Designer
        </Button>
      </Stack>
    );
  }

  if (widget.widgetType === 'counter') {
    const ct: CounterWidgetSettings = parseJsonSettings(widget.customSettings, DEFAULT_COUNTER_SETTINGS);
    const patch = (p: Partial<CounterWidgetSettings>) => saveObj({ ...ct, ...p });
    const updateItem = (idx: number, itemPatch: Partial<CounterItemConfig>) => {
      const next = ct.counters.map((c, i) => (i === idx ? { ...c, ...itemPatch } : c));
      patch({ counters: next });
    };
    const addItem = () => {
      patch({
        counters: [
          ...ct.counters,
          { counterType: 'generic', counterName: bootstrap.counterNames[0] ?? '', customLabel: '', prefix: '', suffix: '' },
        ],
      });
    };
    const removeItem = (idx: number) => patch({ counters: ct.counters.filter((_, i) => i !== idx) });

    return (
      <Stack gap="xs">
        <Divider />
        <Text fw={700} size="xs">Counter Styling</Text>
        <Autocomplete size="xs" label="Font family" data={FONT_FAMILIES} value={ct.fontFamily} onChange={(v) => patch({ fontFamily: v })} />
        <SimpleGrid cols={2} spacing="xs">
          <NumberInput size="xs" label="Font size (px)" min={8} max={400} allowDecimal={false} value={ct.fontSize} onChange={(v) => patch({ fontSize: typeof v === 'number' ? v : 28 })} />
          <NumberInput size="xs" label="Font weight" min={100} max={900} step={100} allowDecimal={false} value={ct.fontWeight} onChange={(v) => patch({ fontWeight: typeof v === 'number' ? v : 700 })} />
        </SimpleGrid>
        <Group gap="xs" align="flex-end">
          <input type="color" value={ct.color.startsWith('#') ? ct.color : '#ffffff'} onChange={(e) => patch({ color: e.target.value })} style={{ width: 32, height: 32, border: '1px solid var(--mantine-color-default-border)', borderRadius: 4, background: 'none', cursor: 'pointer' }} />
          <TextInput size="xs" label="Value color" style={{ flex: 1 }} value={ct.color} onChange={(e) => patch({ color: e.currentTarget.value })} />
        </Group>
        <Group gap="xs" align="flex-end">
          <input type="color" value={ct.labelColor.startsWith('#') ? ct.labelColor : '#ffb74d'} onChange={(e) => patch({ labelColor: e.target.value })} style={{ width: 32, height: 32, border: '1px solid var(--mantine-color-default-border)', borderRadius: 4, background: 'none', cursor: 'pointer' }} />
          <TextInput size="xs" label="Label color" style={{ flex: 1 }} value={ct.labelColor} onChange={(e) => patch({ labelColor: e.currentTarget.value })} />
        </Group>
        <TextInput size="xs" label="Badge background" value={ct.itemBgColor} onChange={(e) => patch({ itemBgColor: e.currentTarget.value })} />
        <TextInput size="xs" label="Container background" value={ct.bgColor} onChange={(e) => patch({ bgColor: e.currentTarget.value })} />
        <TextInput size="xs" label="Text shadow" value={ct.textShadow} onChange={(e) => patch({ textShadow: e.currentTarget.value })} />
        <SimpleGrid cols={3} spacing="xs">
          <NumberInput size="xs" label="Padding" min={0} max={100} allowDecimal={false} value={ct.padding} onChange={(v) => patch({ padding: typeof v === 'number' ? v : 8 })} />
          <NumberInput size="xs" label="Radius" min={0} max={100} allowDecimal={false} value={ct.borderRadius} onChange={(v) => patch({ borderRadius: typeof v === 'number' ? v : 8 })} />
          <NumberInput size="xs" label="Gap" min={0} max={100} allowDecimal={false} value={ct.gap} onChange={(v) => patch({ gap: typeof v === 'number' ? v : 8 })} />
        </SimpleGrid>
        <SimpleGrid cols={2} spacing="xs">
          <Select size="xs" label="Layout" data={[{ value: 'vertical', label: 'Vertical' }, { value: 'horizontal', label: 'Horizontal' }]} value={ct.layout} onChange={(v) => v && patch({ layout: v as 'vertical' | 'horizontal' })} />
          <Select size="xs" label="Alignment" data={[{ value: 'start', label: 'Start' }, { value: 'center', label: 'Center' }, { value: 'end', label: 'End' }]} value={ct.align} onChange={(v) => v && patch({ align: v as 'start' | 'center' | 'end' })} />
        </SimpleGrid>

        <Divider />
        <Group justify="space-between">
          <Text fw={700} size="xs">Counters ({ct.counters.length})</Text>
          <Button size="xs" variant="light" leftSection={<Plus size={12} />} onClick={addItem}>Add Counter</Button>
        </Group>
        {ct.counters.map((item, idx) => (
          <Paper key={`ct-${idx}`} withBorder p="xs">
            <Stack gap="xs">
              <Group justify="space-between">
                <Select
                  size="xs"
                  data={[{ value: 'generic', label: 'Generic Counter' }, { value: 'death', label: 'Death Counter' }]}
                  value={item.counterType}
                  onChange={(v) => v && updateItem(idx, { counterType: v as 'generic' | 'death' })}
                  style={{ flex: 1 }}
                />
                <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => removeItem(idx)} aria-label="Remove counter">
                  <Trash2 size={13} />
                </ActionIcon>
              </Group>
              {item.counterType === 'generic' && (
                <Select
                  size="xs"
                  label="Counter"
                  searchable
                  data={bootstrap.counterNames}
                  value={item.counterName || null}
                  onChange={(v) => updateItem(idx, { counterName: v ?? '' })}
                />
              )}
              <TextInput size="xs" label="Custom Label" value={item.customLabel ?? ''} onChange={(e) => updateItem(idx, { customLabel: e.currentTarget.value })} />
              <SimpleGrid cols={2} spacing="xs">
                <TextInput size="xs" label="Prefix" value={item.prefix ?? ''} onChange={(e) => updateItem(idx, { prefix: e.currentTarget.value })} />
                <TextInput size="xs" label="Suffix" value={item.suffix ?? ''} onChange={(e) => updateItem(idx, { suffix: e.currentTarget.value })} />
              </SimpleGrid>
            </Stack>
          </Paper>
        ))}
      </Stack>
    );
  }

  if (widget.widgetType === 'emotes') {
    const em = parseJsonSettings<EmoteWidgetSettings>(widget.customSettings, DEFAULT_EMOTE_WIDGET_SETTINGS);
    const patch = (p: Partial<EmoteWidgetSettings>) => saveObj({ ...em, ...p });
    return (
      <Stack gap="xs">
        <Divider />
        <Text fw={700} size="xs">Emote Effects Widget</Text>
        <Text size="11px" c="dimmed">
          Effects, limits, combos and seasonal hats are set on the Emote Effects page. These only change this widget.
        </Text>
        <SimpleGrid cols={2} spacing="xs">
          <NumberInput size="xs" label="Scale" min={0.2} max={5} step={0.1} decimalScale={1} value={em.scale} onChange={(v) => typeof v === 'number' && patch({ scale: v })} />
          <NumberInput size="xs" label="Max on screen" min={10} max={1000} value={em.maxSprites} onChange={(v) => patch({ maxSprites: typeof v === 'number' ? v : 150 })} />
        </SimpleGrid>
        <Switch size="xs" label="Emotes from chat" checked={em.showPassive} onChange={(e) => patch({ showPassive: e.currentTarget.checked })} />
        <Switch size="xs" label="Commands" checked={em.showCommands} onChange={(e) => patch({ showCommands: e.currentTarget.checked })} />
        <Switch size="xs" label="Sub-actions" checked={em.showSubActions} onChange={(e) => patch({ showSubActions: e.currentTarget.checked })} />
        <Switch size="xs" label="Combo effects" checked={em.showCombos} onChange={(e) => patch({ showCombos: e.currentTarget.checked })} />
        <Switch size="xs" label="Combo counter" checked={em.showComboCounter} onChange={(e) => patch({ showComboCounter: e.currentTarget.checked })} />
        <Select
          size="xs"
          label="Counter position"
          data={[{ value: '', label: 'Use Emote Effects setting' }, ...COUNTER_POSITIONS]}
          value={em.counterPosition}
          onChange={(v) => patch({ counterPosition: v ?? '' })}
        />
        <Button size="xs" variant="outline" component={Link} to="/overlay/emote-effects" leftSection={<Sliders size={13} />} fullWidth>
          Open Emote Effects
        </Button>
      </Stack>
    );
  }

  if (widget.widgetType === 'ufoclaw') {
    return <UfoClawWidgetSettingsPanel onFitFullScreen={onFitFullScreen} />;
  }

  const game = GAME_ROUTES[widget.widgetType];
  if (game) {
    return (
      <Stack gap="xs">
        <Divider />
        <Text fw={700} size="xs">{game.label} Settings</Text>
        <Text size="11px" c="dimmed">
          Configure seasonal themes, interactive physics, hazards, and win actions in the game settings page.
        </Text>
        <Button size="xs" variant="outline" component="a" href={game.route} leftSection={<Sliders size={13} />} fullWidth>
          Open Game Settings
        </Button>
      </Stack>
    );
  }

  return null;
}
