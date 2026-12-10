import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useRef, useState } from 'react';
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
  const nextRevRef = useRef(0);
  const mutationSeqRef = useRef(0);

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
      nextRevRef.current += 1;
      return {
        settings: { ...base, ...patch },
        rev: nextRevRef.current,
      };
    });
  };

  const saveMutation = useMutation({
    mutationFn: (vars: { settings: TSettings; rev: number | null; seq: number; silent?: boolean }) =>
      saveSettings(vars.settings),
    onSuccess: (updated, vars) => {
      if (vars.seq !== mutationSeqRef.current) {
        return;
      }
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
    mutationFn: (vars: { seq: number }) => {
      void vars.seq;
      return resetSettings();
    },
    onSuccess: (updated, vars) => {
      if (vars.seq !== mutationSeqRef.current) {
        return;
      }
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
        mutationSeqRef.current += 1;
        await saveMutation.mutateAsync({
          settings: draft.settings,
          rev: draft.rev,
          seq: mutationSeqRef.current,
          silent: true,
        });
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

  const busy = saveMutation.isPending || resetMutation.isPending || testMutation.isPending;

  const saveNow = () => {
    if (!currentSettings || busy) return;
    mutationSeqRef.current += 1;
    saveMutation.mutate({
      settings: currentSettings,
      rev: draft?.rev ?? null,
      seq: mutationSeqRef.current,
    });
  };

  const resetNow = () => {
    if (busy) return;
    mutationSeqRef.current += 1;
    resetMutation.mutate({ seq: mutationSeqRef.current });
  };

  const triggerTest = (req: DropGameTestActionRequest) => {
    if (busy) return;
    testMutation.mutate(req);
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
    resetNow,
    resetting: resetMutation.isPending,
    testUsername,
    setTestUsername,
    testEmoteInput,
    setTestEmoteInput,
    triggerTest,
    testing: testMutation.isPending,
    busy,
  };
}
