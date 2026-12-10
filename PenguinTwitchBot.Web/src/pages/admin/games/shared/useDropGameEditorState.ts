import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import type {
  DropGameStateDto,
  DropGameTestActionRequest,
  DropGameTestActionResponse,
} from '../../../../api/dropGamesApi';

interface UseDropGameEditorOptions<TSettings, TState extends DropGameStateDto<TSettings> = DropGameStateDto<TSettings>> {
  queryKey: string;
  gameTitle: string;
  fetchState: (signal?: AbortSignal) => Promise<TState>;
  saveSettings: (settings: TSettings) => Promise<TState>;
  resetSettings: () => Promise<TState>;
  runTest: (payload: DropGameTestActionRequest) => Promise<DropGameTestActionResponse>;
  initialEmoteInput?: string;
}

function severityToColor(severity?: string): string {
  switch (severity?.toLowerCase()) {
    case 'success':
      return 'ptbSuccess';
    case 'warning':
      return 'ptbWarning';
    case 'error':
      return 'ptbError';
    default:
      return 'ptbInfo';
  }
}

export function useDropGameEditorState<TSettings, TState extends DropGameStateDto<TSettings> = DropGameStateDto<TSettings>>({
  queryKey,
  gameTitle,
  fetchState,
  saveSettings,
  resetSettings,
  runTest,
  initialEmoteInput = '',
}: UseDropGameEditorOptions<TSettings, TState>) {
  const queryClient = useQueryClient();
  const [draft, setDraft] = useState<{ settings: TSettings; rev: number } | null>(null);
  const [resetConfirmOpen, setResetConfirmOpen] = useState(false);
  const [testUsername, setTestUsername] = useState('PenguinViewer');
  const [testEmoteInput, setTestEmoteInput] = useState(initialEmoteInput);

  const query = useQuery({
    queryKey: [queryKey],
    queryFn: ({ signal }) => fetchState(signal),
  });

  const data = query.data;
  const currentSettings = draft?.settings ?? data?.settings ?? null;

  const patchSettings = (patch: Partial<TSettings>) => {
    setDraft((prev) => {
      const base = prev?.settings ?? query.data?.settings;
      if (!base) return prev;
      return {
        settings: { ...base, ...patch },
        rev: (prev?.rev ?? 0) + 1,
      };
    });
  };

  const saveMutation = useMutation({
    mutationFn: (vars: { settings: TSettings; rev: number | null; silent?: boolean }) =>
      saveSettings(vars.settings),
    onSuccess: (updated, vars) => {
      queryClient.setQueryData([queryKey], updated);
      setDraft((prev) => {
        if (!prev || (vars.rev !== null && prev.rev === vars.rev)) return null;
        return prev;
      });
      if (!vars.silent) {
        notifications.show({ color: 'ptbSuccess', message: `${gameTitle} settings saved!` });
      }
    },
    onError: (err) => {
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : `Failed to save ${gameTitle} settings.`,
      });
    },
  });

  const resetMutation = useMutation({
    mutationFn: resetSettings,
    onSuccess: (updated) => {
      setDraft(null);
      setResetConfirmOpen(false);
      queryClient.setQueryData([queryKey], updated);
      notifications.show({
        color: 'ptbWarning',
        message: `${gameTitle} settings have been reset to default values!`,
      });
    },
    onError: (err) => {
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : `Failed to reset ${gameTitle} settings.`,
      });
    },
  });

  const testMutation = useMutation({
    mutationFn: async (req: DropGameTestActionRequest) => {
      if (draft) {
        await saveMutation.mutateAsync({ settings: draft.settings, rev: draft.rev, silent: true });
      }
      return runTest({
        ...req,
        username: req.username ?? testUsername,
        emoteOrImage: req.emoteOrImage ?? testEmoteInput,
      });
    },
    onSuccess: (res) => {
      notifications.show({
        color: severityToColor(res.severity),
        message: res.message,
      });
    },
    onError: (err) => {
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : `Test action failed for ${gameTitle}.`,
      });
    },
  });

  const saveNow = () => {
    if (!currentSettings) return;
    saveMutation.mutate({ settings: currentSettings, rev: draft?.rev ?? null });
  };

  return {
    query,
    data,
    settings: currentSettings,
    patchSettings,
    saveNow,
    saving: saveMutation.isPending,
    resetConfirmOpen,
    setResetConfirmOpen,
    resetNow: () => resetMutation.mutate(),
    resetting: resetMutation.isPending,
    testUsername,
    setTestUsername,
    testEmoteInput,
    setTestEmoteInput,
    triggerTest: (req: DropGameTestActionRequest) => testMutation.mutate(req),
    testing: testMutation.isPending,
  };
}
