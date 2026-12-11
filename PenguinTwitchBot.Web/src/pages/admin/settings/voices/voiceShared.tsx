import {
  ActionIcon,
  Badge,
  Group,
  Loader,
  Text,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { Bolt, Cloud, Cpu, Users, Volume2 } from 'lucide-react';
import { useCallback, useEffect, useRef, useState, type ReactNode } from 'react';
import {
  deleteVoicePreview,
  previewVoice,
  type PiperVoiceDto,
  type RegisteredVoiceDto,
  type UserVoiceDto,
  type VoiceDto,
  type VoicesStateDto,
} from '../../../../api/settingsAdminApi';

export const STATE_KEY = ['admin-voices'];
export const KOKORO_KEY = ['admin-voices-kokoro'];
export const PIPER_KEY = ['admin-voices-piper'];
export const GOOGLE_KEY = ['admin-voices-google'];
export const PREVIEW_CLEANUP_DELAY_MS = 15000;
export const ALL = 'all';
export const GOOGLE_NOT_CONFIGURED = 'Google Cloud credentials are not configured';

export type EngineId = 'Piper' | 'Kokoro' | 'Google';

export interface EngineMeta {
  label: string;
  resource: string;
  color: string;
  icon: ReactNode;
  summary: string;
  facts: [string, string][];
}

export const ENGINES: Record<EngineId, EngineMeta> = {
  Piper: {
    label: 'Piper',
    resource: 'Light',
    color: 'ptbSuccess',
    icon: <Bolt size={18} />,
    summary: 'Fast local voices with a low CPU footprint. Models download automatically the first time they are used.',
    facts: [
      ['Speed', 'About 0.2s to 0.5s'],
      ['CPU', 'Low'],
      ['Storage', 'About 20MB per model'],
      ['Offline', 'Yes, after first download'],
    ],
  },
  Kokoro: {
    label: 'Kokoro',
    resource: 'Heavy',
    color: 'ptbSecondary',
    icon: <Cpu size={18} />,
    summary: 'The most natural sounding local voices. Synthesis is CPU intensive, so it is capped to a set number of threads.',
    facts: [
      ['Speed', 'About 3s to 6s on CPU'],
      ['CPU', 'High, thread capped'],
      ['Storage', 'Bundled with the bot'],
      ['Offline', 'Yes'],
    ],
  },
  Google: {
    label: 'Google Cloud',
    resource: 'Cloud',
    color: 'ptbPrimary',
    icon: <Cloud size={18} />,
    summary: 'Cloud synthesis that uses no local CPU. Requires Google Cloud credentials and an internet connection.',
    facts: [
      ['Speed', 'About 0.5s to 1s'],
      ['CPU', 'None'],
      ['Storage', 'None'],
      ['Offline', 'No'],
    ],
  },
};

export const ENGINE_ORDER: EngineId[] = ['Piper', 'Kokoro', 'Google'];

export function engineMeta(type: string): EngineMeta | undefined {
  return ENGINES[type as EngineId];
}

export function voiceKey(v: VoiceDto): string {
  return `${v.type}|${v.name}`;
}

export function googleTier(name: string): string {
  return name.split('-')[2] ?? 'Other';
}

export function EngineBadge({ type, withResource = false }: { type: string; withResource?: boolean }) {
  const meta = engineMeta(type);
  return (
    <Group gap={4} wrap="nowrap">
      <Badge size="sm" variant="light" color={meta?.color ?? 'gray'}>{meta?.label ?? type}</Badge>
      {withResource && meta && <Badge size="xs" variant="outline" color="gray">{meta.resource}</Badge>}
    </Group>
  );
}

export interface VoiceUsage {
  inPool: boolean;
  viewers: number;
}

export function buildUsage(state: VoicesStateDto | undefined): Map<string, VoiceUsage> {
  const map = new Map<string, VoiceUsage>();
  const get = (v: VoiceDto) => {
    const key = voiceKey(v);
    let u = map.get(key);
    if (!u) {
      u = { inPool: false, viewers: 0 };
      map.set(key, u);
    }
    return u;
  };
  state?.registeredVoices.forEach((v) => (get(v).inPool = true));
  state?.userVoices.forEach((v) => (get(v).viewers += 1));
  return map;
}

export function UsageBadges({ usage }: { usage: VoiceUsage | undefined }) {
  if (!usage || (!usage.inPool && usage.viewers === 0)) return <Text size="xs" c="dimmed">Unused</Text>;
  return (
    <Group gap={4} wrap="nowrap">
      {usage.inPool && <Badge size="xs" variant="light" color="ptbPrimary">In pool</Badge>}
      {usage.viewers > 0 && (
        <Badge size="xs" variant="light" color="gray" leftSection={<Users size={10} />}>
          {usage.viewers} {usage.viewers === 1 ? 'viewer' : 'viewers'}
        </Badge>
      )}
    </Group>
  );
}

export interface PreviewState {
  url: string;
  voice: VoiceDto;
}

export function useVoicePreview() {
  const [preview, setPreview] = useState<PreviewState | null>(null);
  const [loadingKey, setLoadingKey] = useState<string | null>(null);
  const currentUrl = useRef<string | null>(null);
  const mounted = useRef(true);

  const discard = useCallback((url: string | null) => {
    if (url) void deleteVoicePreview(url).catch(() => undefined);
  }, []);

  useEffect(() => {
    mounted.current = true;
    return () => {
      mounted.current = false;
      discard(currentUrl.current);
      currentUrl.current = null;
    };
  }, [discard]);

  const start = async (voice: VoiceDto, text: string) => {
    discard(currentUrl.current);
    currentUrl.current = null;
    setPreview(null);
    setLoadingKey(voiceKey(voice));
    try {
      const { url } = await previewVoice(voice, text);
      if (!mounted.current) {
        discard(url);
        return;
      }
      currentUrl.current = url;
      setPreview({ url, voice });
    } catch (err) {
      if (mounted.current) {
        notifications.show({
          title: 'Preview Failed',
          message: err instanceof Error ? err.message : 'Error generating preview.',
          color: 'ptbError',
        });
      }
    } finally {
      if (mounted.current) setLoadingKey(null);
    }
  };

  const close = () => {
    discard(currentUrl.current);
    currentUrl.current = null;
    setPreview(null);
  };

  const ended = () => {
    const url = currentUrl.current;
    if (!url) return;
    window.setTimeout(() => {
      if (mounted.current && currentUrl.current === url) close();
    }, PREVIEW_CLEANUP_DELAY_MS);
  };

  return { preview, loadingKey, start, close, ended };
}

export interface VoiceActions {
  usage: Map<string, VoiceUsage>;
  googleConfigured: boolean;
  previewLoadingKey: string | null;
  preview: (voice: VoiceDto) => void;
  addToPool: (voice: VoiceDto) => void;
  addingKey: string | null;
  assign: (voice: VoiceDto) => void;
}

export function blockedReason(voice: VoiceDto, actions: VoiceActions): string | null {
  if (voice.type === 'Google' && !actions.googleConfigured) return GOOGLE_NOT_CONFIGURED;
  if ('isCompatible' in voice && !(voice as PiperVoiceDto).isCompatible) return 'This model is not compatible with the Piper engine';
  return null;
}

export function PreviewButton({ voice, actions }: { voice: VoiceDto; actions: VoiceActions }) {
  const blocked = blockedReason(voice, actions);
  const loading = actions.previewLoadingKey === voiceKey(voice);
  return (
    <Tooltip label={blocked ?? 'Preview voice'}>
      <ActionIcon
        size="sm"
        variant="subtle"
        color="ptbInfo"
        disabled={Boolean(blocked) || actions.previewLoadingKey !== null}
        onClick={() => actions.preview(voice)}
        aria-label={`Preview ${voice.name}`}
      >
        {loading ? <Loader size={14} /> : <Volume2 size={15} />}
      </ActionIcon>
    </Tooltip>
  );
}

export type RemoveTarget = { kind: 'registered'; voice: RegisteredVoiceDto } | { kind: 'user'; voice: UserVoiceDto };
