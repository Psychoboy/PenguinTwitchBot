import { Box, Text } from '@mantine/core';
import type { CSSProperties } from 'react';
import { VoteWidgetPreview } from './VoteWidgetPreview';
import { isVoteWidget, type VoteSample } from './voteWidgetSettings';

export interface ChatWidgetSettings {
  direction: 'vertical' | 'horizontal';
  valign: 'bottom' | 'top';
  msgColor: string;
  bgColor: string;
  rowBg: string;
  fontSize: number;
  fontFamily: string;
  fontWeight: number;
  maxMessages: number;
  badgeSize: number;
  timeout: number;
  hideCommands: boolean;
  ignoredUsers: string;
}

export interface TimerWidgetSettings {
  timerName: string;
  fontFamily: string;
  fontSize: number;
  fontWeight: number;
  color: string;
  bgColor: string;
  textShadow: string;
  letterSpacing: number;
  padding: number;
  borderRadius: number;
  format: string;
  prefix: string;
  suffix: string;
  showTenths: boolean;
  hideWhenStopped: boolean;
  hideWhenZero: boolean;
  zeroText: string;
}

export interface CounterItemConfig {
  counterType: 'generic' | 'death';
  counterName: string;
  customLabel?: string;
  prefix?: string;
  suffix?: string;
  customColor?: string;
  customLabelColor?: string;
}

export interface CounterWidgetSettings {
  fontFamily: string;
  fontSize: number;
  fontWeight: number;
  letterSpacing: number;
  color: string;
  labelColor: string;
  itemBgColor: string;
  bgColor: string;
  textShadow: string;
  padding: number;
  borderRadius: number;
  gap: number;
  layout: 'vertical' | 'horizontal';
  align: 'start' | 'center' | 'end';
  counters: CounterItemConfig[];
}

export interface FireworksWidgetSettings {
  muteSounds: boolean;
  maxQueuedBursts: number | null;
  qualityMode: string;
  shell: string;
  size: number;
  scaleFactor: number;
  longExposure: boolean;
  autoLaunch: boolean;
  minLaunchGapMs: number;
  highParticleCount: number;
  criticalParticleCount: number;
  forceLowEnd: boolean;
  clearCanvasDelayMs: number;
}

export interface CreditsWidgetSettings {
  profile: string;
  autoStart: string;
}

export const DEFAULT_CHAT_SETTINGS: ChatWidgetSettings = {
  direction: 'vertical',
  valign: 'bottom',
  msgColor: '#ffffff',
  bgColor: 'transparent',
  rowBg: 'rgba(0,0,0,0.45)',
  fontSize: 18,
  fontFamily: 'Inter, system-ui, sans-serif',
  fontWeight: 500,
  maxMessages: 25,
  badgeSize: 18,
  timeout: 0,
  hideCommands: false,
  ignoredUsers: '',
};

export const DEFAULT_TIMER_SETTINGS: TimerWidgetSettings = {
  timerName: 'Default',
  fontFamily: 'Inter, system-ui, sans-serif',
  fontSize: 48,
  fontWeight: 700,
  color: '#ffffff',
  bgColor: 'rgba(0,0,0,0.5)',
  textShadow: '2px 2px 6px #000000',
  letterSpacing: 1,
  padding: 12,
  borderRadius: 8,
  format: 'auto',
  prefix: '',
  suffix: '',
  showTenths: false,
  hideWhenStopped: false,
  hideWhenZero: false,
  zeroText: '',
};

export const DEFAULT_COUNTER_SETTINGS: CounterWidgetSettings = {
  fontFamily: 'Inter, system-ui, sans-serif',
  fontSize: 28,
  fontWeight: 700,
  letterSpacing: 0,
  color: '#ffffff',
  labelColor: '#ffb74d',
  itemBgColor: 'rgba(0,0,0,0.6)',
  bgColor: 'transparent',
  textShadow: '2px 2px 4px #000000',
  padding: 8,
  borderRadius: 8,
  gap: 8,
  layout: 'vertical',
  align: 'start',
  counters: [],
};

export interface EmoteWidgetSettings {
  scale: number;
  maxSprites: number;
  showPassive: boolean;
  showCommands: boolean;
  showSubActions: boolean;
  showCombos: boolean;
  showComboCounter: boolean;
  counterPosition: string;
}

export const DEFAULT_EMOTE_WIDGET_SETTINGS: EmoteWidgetSettings = {
  scale: 1,
  maxSprites: 150,
  showPassive: true,
  showCommands: true,
  showSubActions: true,
  showCombos: true,
  showComboCounter: true,
  counterPosition: '',
};

export const DEFAULT_FIREWORKS_SETTINGS: FireworksWidgetSettings = {
  muteSounds: false,
  maxQueuedBursts: null,
  qualityMode: 'auto',
  shell: 'Random',
  size: 3,
  scaleFactor: 1,
  longExposure: false,
  autoLaunch: false,
  minLaunchGapMs: 300,
  highParticleCount: 2500,
  criticalParticleCount: 5000,
  forceLowEnd: false,
  clearCanvasDelayMs: 15000,
};

export const DEFAULT_CREDITS_SETTINGS: CreditsWidgetSettings = {
  profile: '',
  autoStart: '',
};

export function parseJsonSettings<T extends object>(raw: string | null | undefined, defaults: T): T {
  if (!raw) return { ...defaults };
  try {
    const parsed = JSON.parse(raw) as Record<string, unknown>;
    if (!parsed || typeof parsed !== 'object') return { ...defaults };
    const result: Record<string, unknown> = { ...(defaults as Record<string, unknown>) };
    for (const key of Object.keys(defaults)) {
      const pascal = key.charAt(0).toUpperCase() + key.slice(1);
      if (parsed[key] !== undefined) result[key] = parsed[key];
      else if (parsed[pascal] !== undefined) result[key] = parsed[pascal];
    }
    return result as T;
  } catch {
    return { ...defaults };
  }
}

export function getWidgetTileColor(widgetType: string): string {
  switch (widgetType) {
    case 'alerts':
      return 'rgba(233, 30, 99, 0.35)';
    case 'chat':
      return 'rgba(33, 150, 243, 0.22)';
    case 'timer':
      return 'rgba(0, 188, 212, 0.25)';
    case 'poll':
    case 'prediction':
      return 'rgba(145, 71, 255, 0.18)';
    case 'counter':
      return 'rgba(255, 152, 0, 0.25)';
    case 'fireworks':
      return 'rgba(156, 39, 176, 0.35)';
    case 'emotes':
      return 'rgba(255, 87, 34, 0.3)';
    case 'credits':
      return 'rgba(63, 81, 181, 0.35)';
    case 'ufoclaw':
      return 'rgba(76, 175, 80, 0.32)';
    case 'wheel':
      return 'rgba(255, 193, 7, 0.32)';
    case 'parachute':
    case 'plinko':
    case 'balloon':
    case 'golf':
    case 'racing':
    case 'platform':
      return 'rgba(0, 150, 136, 0.32)';
    default:
      return 'rgba(96, 125, 139, 0.35)';
  }
}

interface OverlayWidgetTilePreviewProps {
  widgetType: string;
  displayName: string;
  customSettings?: string | null;
  scale: number;
  isLocked: boolean;
  voteSample: VoteSample;
}

export function OverlayWidgetTilePreview({
  widgetType,
  displayName,
  customSettings,
  scale,
  isLocked,
  voteSample,
}: OverlayWidgetTilePreviewProps) {
  const lockBadge = isLocked ? (
    <span
      style={{
        position: 'absolute',
        top: 3,
        right: 4,
        fontSize: 9,
        fontWeight: 800,
        padding: '1px 4px',
        borderRadius: 3,
        background: 'rgba(255, 152, 0, 0.9)',
        color: '#000',
        zIndex: 5,
        pointerEvents: 'none',
      }}
    >
      LOCK
    </span>
  ) : null;

  if (isVoteWidget(widgetType)) {
    return (
      <Box style={{ position: 'relative', width: '100%', height: '100%', overflow: 'hidden', pointerEvents: 'none' }}>
        {lockBadge}
        <VoteWidgetPreview kind={widgetType} customSettings={customSettings} sample={voteSample} scale={scale} />
        <span style={{ position: 'absolute', bottom: 2, left: 4, fontSize: 10, fontWeight: 700, opacity: 0.85 }}>
          {displayName}
        </span>
      </Box>
    );
  }

  if (widgetType === 'chat') {
    const s = parseJsonSettings(customSettings, DEFAULT_CHAT_SETTINGS);
    const scaledFont = Math.max(8, Math.round(s.fontSize * scale));
    const badgePx = Math.max(6, Math.round(s.badgeSize * scale));
    const containerStyle: CSSProperties = {
      width: '100%',
      height: '100%',
      display: 'flex',
      flexDirection: s.direction === 'horizontal' ? 'row' : 'column',
      justifyContent: s.direction === 'vertical' && s.valign === 'bottom' ? 'flex-end' : 'flex-start',
      alignItems: s.direction === 'horizontal' ? 'center' : 'stretch',
      gap: 3,
      padding: 4,
      overflow: 'hidden',
      background: s.bgColor || 'transparent',
      fontFamily: s.fontFamily || 'inherit',
      fontSize: scaledFont,
      fontWeight: s.fontWeight || 500,
      color: s.msgColor || '#ffffff',
      pointerEvents: 'none',
    };
    const rowStyle: CSSProperties = {
      background: s.rowBg || 'rgba(0,0,0,0.4)',
      borderRadius: 4,
      padding: '2px 5px',
      whiteSpace: s.direction === 'horizontal' ? 'nowrap' : 'normal',
      overflow: 'hidden',
      textOverflow: 'ellipsis',
      display: 'flex',
      alignItems: 'center',
      gap: 4,
    };
    return (
      <Box style={{ position: 'relative', width: '100%', height: '100%' }}>
        {lockBadge}
        <div style={containerStyle}>
          <div style={rowStyle}>
            {badgePx > 0 && <span style={{ width: badgePx, height: badgePx, borderRadius: 2, background: '#00d4ff', flexShrink: 0 }} />}
            <span style={{ color: '#73C9FF', fontWeight: 700 }}>PenguinBot:</span>
            <span>Welcome to stream chat!</span>
          </div>
          <div style={rowStyle}>
            <span style={{ color: '#9FF2A1', fontWeight: 700 }}>viewer123:</span>
            <span>GG everyone</span>
          </div>
          {s.direction === 'vertical' && (
            <div style={rowStyle}>
              <span style={{ color: '#F3B562', fontWeight: 700 }}>mod_jane:</span>
              <span>Hydrate check</span>
            </div>
          )}
        </div>
        <span style={{ position: 'absolute', bottom: 2, left: 4, fontSize: 10, fontWeight: 700, opacity: 0.85, pointerEvents: 'none' }}>
          {displayName}
        </span>
      </Box>
    );
  }

  if (widgetType === 'timer') {
    const s = parseJsonSettings(customSettings, DEFAULT_TIMER_SETTINGS);
    const scaledFont = Math.max(10, Math.round(s.fontSize * scale));
    return (
      <Box
        style={{
          position: 'relative',
          width: '100%',
          height: '100%',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
          overflow: 'hidden',
          pointerEvents: 'none',
        }}
      >
        {lockBadge}
        <div
          style={{
            fontFamily: s.fontFamily || 'inherit',
            fontSize: scaledFont,
            fontWeight: s.fontWeight || 700,
            color: s.color || '#ffffff',
            background: s.bgColor || 'transparent',
            textShadow: s.textShadow || 'none',
            letterSpacing: `${Math.round((s.letterSpacing ?? 0) * scale)}px`,
            padding: `${Math.round((s.padding ?? 8) * scale)}px`,
            borderRadius: `${Math.round((s.borderRadius ?? 6) * scale)}px`,
            lineHeight: 1.1,
          }}
        >
          {s.prefix}00:00{s.suffix}
        </div>
        <span style={{ position: 'absolute', bottom: 2, left: 4, fontSize: 10, fontWeight: 700, opacity: 0.85 }}>
          {displayName}
        </span>
      </Box>
    );
  }

  if (widgetType === 'counter') {
    const s = parseJsonSettings(customSettings, DEFAULT_COUNTER_SETTINGS);
    const scaledFont = Math.max(9, Math.round(s.fontSize * scale));
    const items = s.counters.length > 0 ? s.counters : [{ counterType: 'death' as const, counterName: 'Deaths', customLabel: 'Deaths' }];
    return (
      <Box
        style={{
          position: 'relative',
          width: '100%',
          height: '100%',
          display: 'flex',
          flexDirection: s.layout === 'horizontal' ? 'row' : 'column',
          alignItems: s.align === 'center' ? 'center' : s.align === 'end' ? 'flex-end' : 'flex-start',
          justifyContent: 'center',
          gap: Math.max(2, Math.round(s.gap * scale)),
          background: s.bgColor || 'transparent',
          padding: 4,
          overflow: 'hidden',
          pointerEvents: 'none',
        }}
      >
        {lockBadge}
        {items.map((c, idx) => {
          const label = c.customLabel?.trim() || (c.counterType === 'death' ? 'Deaths' : c.counterName || 'Counter');
          return (
            <div
              key={`${label}-${idx}`}
              style={{
                display: 'inline-flex',
                gap: 4,
                fontFamily: s.fontFamily || 'inherit',
                fontSize: scaledFont,
                fontWeight: s.fontWeight || 700,
                background: s.itemBgColor || 'rgba(0,0,0,0.6)',
                textShadow: s.textShadow || 'none',
                padding: `${Math.max(2, Math.round(s.padding * scale))}px`,
                borderRadius: `${Math.round(s.borderRadius * scale)}px`,
              }}
            >
              <span style={{ color: c.customLabelColor || s.labelColor }}>{label}:</span>
              <span style={{ color: c.customColor || s.color }}>{c.prefix ?? ''}0{c.suffix ?? ''}</span>
            </div>
          );
        })}
        <span style={{ position: 'absolute', bottom: 2, left: 4, fontSize: 10, fontWeight: 700, opacity: 0.85 }}>
          {displayName}
        </span>
      </Box>
    );
  }

  return (
    <Box
      style={{
        position: 'relative',
        width: '100%',
        height: '100%',
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
        padding: 4,
        pointerEvents: 'none',
      }}
    >
      {lockBadge}
      <Text size="xs" fw={700} c="white" ta="center" style={{ textShadow: '0 1px 3px rgba(0,0,0,0.85)' }}>
        {displayName}
      </Text>
    </Box>
  );
}
