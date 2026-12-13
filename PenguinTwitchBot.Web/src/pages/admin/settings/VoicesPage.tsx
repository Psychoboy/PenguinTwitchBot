import {
  Affix,
  Alert,
  Button,
  CloseButton,
  Container,
  Group,
  Paper,
  Skeleton,
  Stack,
  Tabs,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { HardDrive, Mic, SpellCheck, UserPlus, Users, Volume2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  deleteRegisteredVoice,
  deleteUserVoice,
  fetchVoicesState,
  registerVoice,
  VOICE_PREVIEW_TEXT_MAX,
  type VoiceDto,
} from '../../../api/settingsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { HelpButton } from '../../../components/help/HelpButton';
import { STATE_KEY, voiceKey, EngineBadge, buildUsage, useVoicePreview, type PreviewState, type VoiceActions, type RemoveTarget } from './voices/voiceShared';
import { InUseTab } from './voices/VoicesInUseTab';
import { EnginesTab } from './voices/VoiceEnginesTab';
import { AssignVoiceDialog } from './voices/AssignVoiceDialog';
import { PronunciationsTab } from './voices/PronunciationsTab';

const FALLBACK_TEST_VOICE: VoiceDto = { type: 'Kokoro', name: 'af_heart', languageCode: 'en-US', sex: 'Female' };

export function VoicesPage() {
  return (
    <AdminAccessGuard>
      <VoicesContent />
    </AdminAccessGuard>
  );
}

function VoicesContent() {
  const queryClient = useQueryClient();
  const preview = useVoicePreview();
  const [previewText, setPreviewText] = useState('');
  const [assignTarget, setAssignTarget] = useState<{ voice: VoiceDto | null } | null>(null);
  const [removeTarget, setRemoveTarget] = useState<RemoveTarget | null>(null);

  const stateQuery = useQuery({ queryKey: STATE_KEY, queryFn: ({ signal }) => fetchVoicesState(signal) });
  const state = stateQuery.data;
  const usage = useMemo(() => buildUsage(state), [state]);
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: STATE_KEY });

  const registerMutation = useMutation({
    mutationFn: (voice: VoiceDto) => registerVoice(voice),
    onSuccess: (_, voice) => {
      notifications.show({ title: 'Voice Added', message: `${voice.name} added to the voice pool.`, color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) =>
      notifications.show({ title: 'Add Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const removeMutation = useMutation({
    mutationFn: (target: RemoveTarget) =>
      target.kind === 'registered' ? deleteRegisteredVoice(target.voice.id) : deleteUserVoice(target.voice.id),
    onSuccess: () => {
      setRemoveTarget(null);
      notifications.show({ title: 'Voice Removed', message: 'Voice removed.', color: 'ptbInfo' });
      invalidate();
    },
    onError: (err) =>
      notifications.show({ title: 'Remove Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const actions: VoiceActions = {
    usage,
    googleConfigured: state?.google.configured ?? false,
    previewLoadingKey: preview.loadingKey,
    preview: (voice) => void preview.start(voice, previewText),
    addToPool: (voice) => registerMutation.mutate(voice),
    addingKey: registerMutation.isPending && registerMutation.variables ? voiceKey(registerMutation.variables) : null,
    assign: (voice) => setAssignTarget({ voice }),
  };

  return (
    <Container fluid py="sm" pb={140}>
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <Stack gap={2}>
            <Group gap="xs">
              <Mic size={26} color="var(--ptb-primary)" />
              <Title order={2}>Text-to-Speech Voices</Title>
              <HelpButton topic="voices" />
            </Group>
            <Text size="xs" c="dimmed">
              Choose the voices used for TTS, give viewers their own voice, and manage the engines that produce them.
            </Text>
          </Stack>
          <Button leftSection={<UserPlus size={14} />} disabled={!state} onClick={() => setAssignTarget({ voice: null })}>
            Assign Viewer Voice
          </Button>
        </Group>

        {state && !state.ttsEnabled && (
          <Alert color="ptbWarning" title="Text-to-Speech is disabled">
            Voices can still be managed, but nothing will be spoken until the Text-to-Speech feature is enabled.
          </Alert>
        )}

        {stateQuery.isLoading ? (
          <Skeleton height={320} />
        ) : !state ? (
          <QueryErrorAlert title="Could not load voices" error={stateQuery.error} onRetry={() => void stateQuery.refetch()} />
        ) : (
          <Tabs defaultValue="in-use" keepMounted={false}>
            <Tabs.List mb="md">
              <Tabs.Tab value="in-use" leftSection={<Users size={14} />}>In Use</Tabs.Tab>
              <Tabs.Tab value="engines" leftSection={<HardDrive size={14} />}>Engines</Tabs.Tab>
              <Tabs.Tab value="pronunciations" leftSection={<SpellCheck size={14} />}>Pronunciations</Tabs.Tab>
            </Tabs.List>
            <Tabs.Panel value="in-use">
              <InUseTab state={state} actions={actions} onRemove={setRemoveTarget} onAssign={() => setAssignTarget({ voice: null })} />
            </Tabs.Panel>
            <Tabs.Panel value="engines">
              <EnginesTab state={state} actions={actions} onChanged={invalidate} />
            </Tabs.Panel>
            <Tabs.Panel value="pronunciations">
              <PronunciationsTab
                state={state}
                onChanged={invalidate}
                testing={preview.loadingKey !== null}
                onTest={(text) => void preview.start(state.registeredVoices[0] ?? FALLBACK_TEST_VOICE, text)}
              />
            </Tabs.Panel>
          </Tabs>
        )}
      </Stack>

      <PreviewBar
        text={previewText}
        onTextChange={setPreviewText}
        preview={preview.preview}
        onClose={preview.close}
        onEnded={preview.ended}
      />

      {assignTarget && state && (
        <AssignVoiceDialog
          initialVoice={assignTarget.voice}
          googleConfigured={state.google.configured}
          userVoices={state.userVoices}
          onClose={() => setAssignTarget(null)}
          onAssigned={() => {
            setAssignTarget(null);
            invalidate();
          }}
        />
      )}

      <ConfirmDialog
        opened={Boolean(removeTarget)}
        title="Remove Voice"
        message={
          removeTarget?.kind === 'user' ? (
            <>Remove the <strong>{removeTarget.voice.name}</strong> voice assigned to <strong>{removeTarget.voice.username}</strong>? If they have no other voices, they will use the pool.</>
          ) : (
            <>Remove <strong>{removeTarget?.voice.name}</strong> from the voice pool?</>
          )
        }
        confirmLabel="Remove"
        pending={removeMutation.isPending}
        onConfirm={() => removeTarget && removeMutation.mutate(removeTarget)}
        onClose={() => setRemoveTarget(null)}
      />
    </Container>
  );
}

function PreviewBar({
  text,
  onTextChange,
  preview,
  onClose,
  onEnded,
}: {
  text: string;
  onTextChange: (v: string) => void;
  preview: PreviewState | null;
  onClose: () => void;
  onEnded: () => void;
}) {
  return (
    <Affix position={{ bottom: 16, right: 16 }} zIndex={150}>
      <Paper withBorder shadow="md" p="sm" radius="md" className="ptb-surface" w="min(520px, calc(100vw - 32px))">
        <Stack gap={6}>
          <Group justify="space-between" wrap="nowrap" gap="xs">
            <Group gap={6} wrap="nowrap" style={{ minWidth: 0 }}>
              <Volume2 size={16} color="var(--ptb-primary)" />
              {preview ? (
                <Text size="sm" truncate="end">
                  Preview: <strong>{preview.voice.name}</strong>
                </Text>
              ) : (
                <Text size="sm" c="dimmed">Press a speaker icon to preview a voice</Text>
              )}
              {preview && <EngineBadge type={preview.voice.type} />}
            </Group>
            {preview && <CloseButton size="sm" onClick={onClose} aria-label="Close preview" />}
          </Group>
          {preview && (
            <audio key={preview.url} controls autoPlay src={preview.url} onEnded={onEnded} style={{ width: '100%', height: 36 }} />
          )}
          <TextInput
            size="xs"
            placeholder="Custom preview sentence (optional)"
            maxLength={VOICE_PREVIEW_TEXT_MAX}
            value={text}
            onChange={(e) => onTextChange(e.currentTarget.value)}
            aria-label="Custom preview sentence"
            rightSection={text ? <CloseButton size="xs" onClick={() => onTextChange('')} aria-label="Clear preview sentence" /> : null}
          />
        </Stack>
      </Paper>
    </Affix>
  );
}
