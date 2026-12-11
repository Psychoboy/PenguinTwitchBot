import {
  ActionIcon,
  Badge,
  Button,
  Card,
  Checkbox,
  Container,
  Group,
  PasswordInput,
  Skeleton,
  Stack,
  Switch,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Cable, MonitorPlay, Pencil, Plus, RefreshCw, Trash2 } from 'lucide-react';
import { useRef, useState } from 'react';
import { ApiError } from '../../../api/client';
import {
  OBS_NAME_MAX,
  OBS_PASSWORD_MAX,
  OBS_URL_MAX,
  createObsConnection,
  deleteObsConnection,
  fetchObsConnections,
  setObsConnectionEnabled,
  testObsConnection,
  updateObsConnection,
  type ObsConnectionDto,
} from '../../../api/operationsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { EditorModal } from '../../../components/EditorModal';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { RelativeTime } from '../../../components/RelativeTime';
import { savedSecretPlaceholder } from '../../../utils/secrets';
import { HelpButton } from '../../../components/help/HelpButton';

const QUERY_KEY = ['admin-obs-connections'];

interface Draft {
  name: string;
  url: string;
  password: string;
  clearPassword: boolean;
  enabled: boolean;
}

interface EditorState {
  session: number;
  rev: number;
  id: string | null;
  hasPassword: boolean;
  draft: Draft;
}

type SaveVars = Omit<EditorState, 'hasPassword'>;

function draftError(d: Draft): string | null {
  const name = d.name.trim();
  const url = d.url.trim();
  if (!name) return 'Connection name is required.';
  if (name.length > OBS_NAME_MAX) return `Connection names are limited to ${OBS_NAME_MAX} characters.`;
  if (!url) return 'WebSocket URL is required.';
  if (url.length > OBS_URL_MAX) return `URLs are limited to ${OBS_URL_MAX} characters.`;
  if (!/^wss?:\/\/\S+$/i.test(url)) return 'WebSocket URL must start with ws:// or wss://.';
  return null;
}

function errorMessage(err: unknown) {
  return err instanceof Error ? err.message : 'Error';
}

export function ObsConnectionsPage() {
  return (
    <AdminAccessGuard>
      <ObsConnectionsContent />
    </AdminAccessGuard>
  );
}

function ObsConnectionsContent() {
  const queryClient = useQueryClient();
  const sessionRef = useRef(0);
  const [editor, setEditor] = useState<EditorState | null>(null);
  const [confirmDelete, setConfirmDelete] = useState<ObsConnectionDto | null>(null);
  const [testingId, setTestingId] = useState<string | null>(null);

  const query = useQuery({ queryKey: QUERY_KEY, queryFn: ({ signal }) => fetchObsConnections(signal) });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: QUERY_KEY });
  const connections = query.data ?? [];

  const openEditor = (c: ObsConnectionDto | null) => {
    sessionRef.current += 1;
    setEditor({
      session: sessionRef.current,
      rev: 0,
      id: c?.id ?? null,
      hasPassword: c?.hasPassword ?? false,
      draft: c
        ? { name: c.name, url: c.url, password: '', clearPassword: false, enabled: c.enabled }
        : { name: '', url: 'ws://localhost:4455', password: '', clearPassword: false, enabled: true },
    });
  };

  const updateDraft = (draft: Draft) => setEditor((cur) => (cur ? { ...cur, rev: cur.rev + 1, draft } : cur));
  const closeIfCurrent = (vars: SaveVars) =>
    setEditor((cur) => (cur && cur.session === vars.session && cur.rev === vars.rev ? null : cur));

  const saveMutation = useMutation({
    mutationFn: (vars: SaveVars) => {
      const d = vars.draft;
      const password = vars.id ? (d.clearPassword ? '' : d.password ? d.password : null) : d.password;
      const request = { name: d.name.trim(), url: d.url.trim(), password, enabled: d.enabled };
      return vars.id ? updateObsConnection(vars.id, request) : createObsConnection(request);
    },
    onSuccess: (saved, vars) => {
      closeIfCurrent(vars);
      setEditor((cur) => (cur && cur.session === vars.session ? { ...cur, id: saved.id, hasPassword: saved.hasPassword } : cur));
      notifications.show({
        title: vars.id ? 'Connection Updated' : 'Connection Added',
        message: `Connection '${saved.name}' ${vars.id ? 'updated' : 'added'} successfully.`,
        color: 'ptbSuccess',
      });
      invalidate();
    },
    onError: (err, vars) => {
      if (err instanceof ApiError && err.status === 404) {
        closeIfCurrent(vars);
        notifications.show({ title: 'Connection Removed', message: 'This connection was deleted elsewhere.', color: 'ptbWarning' });
        invalidate();
        return;
      }
      notifications.show({ title: 'Save Failed', message: errorMessage(err), color: 'ptbError' });
    },
  });

  const toggleMutation = useMutation({
    mutationFn: (vars: { connection: ObsConnectionDto; enabled: boolean }) => setObsConnectionEnabled(vars.connection.id, vars.enabled),
    onSuccess: (saved) =>
      notifications.show({
        title: 'Connection Updated',
        message: `Connection '${saved.name}' ${saved.enabled ? 'enabled' : 'disabled'}.`,
        color: 'ptbSuccess',
      }),
    onError: (err) => notifications.show({ title: 'Update Failed', message: errorMessage(err), color: 'ptbError' }),
    onSettled: invalidate,
  });

  const deleteMutation = useMutation({
    mutationFn: (c: ObsConnectionDto) => deleteObsConnection(c.id),
    onSuccess: (_, c) => {
      setConfirmDelete(null);
      notifications.show({ title: 'Connection Deleted', message: `Connection '${c.name}' deleted.`, color: 'ptbInfo' });
      invalidate();
    },
    onError: (err) => {
      if (err instanceof ApiError && err.status === 404) {
        setConfirmDelete(null);
        notifications.show({ title: 'Already Removed', message: 'This connection was already deleted.', color: 'ptbInfo' });
        invalidate();
        return;
      }
      notifications.show({ title: 'Delete Failed', message: errorMessage(err), color: 'ptbError' });
    },
  });

  const testMutation = useMutation({
    mutationFn: (c: ObsConnectionDto) => testObsConnection(c.id),
    onMutate: (c) => setTestingId(c.id),
    onSuccess: (result, c) =>
      notifications.show(
        result.success
          ? { title: 'Connection Test', message: `Connection to '${c.name}' successful!`, color: 'ptbSuccess' }
          : { title: 'Connection Test', message: `Failed to connect to '${c.name}'.`, color: 'ptbError' }
      ),
    onError: (err) => notifications.show({ title: 'Test Failed', message: errorMessage(err), color: 'ptbError' }),
    onSettled: () => {
      setTestingId(null);
      invalidate();
    },
  });

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <Stack gap={2}>
            <Group gap="xs">
              <MonitorPlay size={26} color="var(--ptb-primary)" />
              <Title order={2}>OBS WebSocket Connections</Title>
              <HelpButton topic="obs-connections" />
            </Group>
            <Text size="xs" c="dimmed">
              Manage multiple OBS WebSocket connections. These connections are used by SubActions to control OBS.
            </Text>
          </Stack>
          <Group gap="xs">
            <Tooltip label="Refresh">
              <ActionIcon variant="default" size="lg" onClick={() => void query.refetch()} loading={query.isFetching} aria-label="Refresh connections">
                <RefreshCw size={15} />
              </ActionIcon>
            </Tooltip>
            <Button leftSection={<Plus size={14} />} onClick={() => openEditor(null)}>
              Add Connection
            </Button>
          </Group>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          {query.isLoading ? (
            <Stack gap="xs">{[0, 1, 2].map((i) => <Skeleton key={i} height={40} />)}</Stack>
          ) : query.isError && !query.data ? (
            <QueryErrorAlert title="Could not load OBS connections" error={query.error} onRetry={() => void query.refetch()} />
          ) : connections.length === 0 ? (
            <Text size="sm" c="dimmed" ta="center" py="lg">
              No OBS connections configured. Click "Add Connection" to create one.
            </Text>
          ) : (
            <Table.ScrollContainer minWidth={820}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Name</Table.Th>
                    <Table.Th>URL</Table.Th>
                    <Table.Th>Status</Table.Th>
                    <Table.Th>Last Connected</Table.Th>
                    <Table.Th>Enabled</Table.Th>
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {connections.map((c) => {
                    const toggling = toggleMutation.isPending && toggleMutation.variables?.connection.id === c.id;
                    const enabled = toggling ? Boolean(toggleMutation.variables?.enabled) : c.enabled;
                    return (
                      <Table.Tr key={c.id}>
                        <Table.Td>
                          <Text size="sm" fw={600}>{c.name}</Text>
                          {c.lastError && <Text size="xs" c="ptbError">Error: {c.lastError}</Text>}
                        </Table.Td>
                        <Table.Td><Text size="sm" ff="monospace">{c.url}</Text></Table.Td>
                        <Table.Td>
                          {c.isConnected ? (
                            <Badge size="sm" color="ptbSuccess">Connected</Badge>
                          ) : !c.enabled ? (
                            <Badge size="sm" color="gray">Disabled</Badge>
                          ) : (
                            <Badge size="sm" color="ptbWarning">Disconnected</Badge>
                          )}
                        </Table.Td>
                        <Table.Td><RelativeTime size="sm" value={c.lastConnectedUtc} emptyLabel="Never" /></Table.Td>
                        <Table.Td>
                          <Switch
                            aria-label={`Enable ${c.name}`}
                            checked={enabled}
                            disabled={toggling}
                            onChange={(e) => toggleMutation.mutate({ connection: c, enabled: e.currentTarget.checked })}
                          />
                        </Table.Td>
                        <Table.Td>
                          <Group gap={4} justify="flex-end" wrap="nowrap">
                            <Tooltip label="Test connection">
                              <ActionIcon
                                size="sm"
                                variant="subtle"
                                color="ptbInfo"
                                loading={testingId === c.id}
                                disabled={testMutation.isPending && testingId !== c.id}
                                onClick={() => testMutation.mutate(c)}
                                aria-label={`Test ${c.name}`}
                              >
                                <Cable size={15} />
                              </ActionIcon>
                            </Tooltip>
                            <Tooltip label="Edit connection">
                              <ActionIcon size="sm" variant="subtle" onClick={() => openEditor(c)} aria-label={`Edit ${c.name}`}>
                                <Pencil size={15} />
                              </ActionIcon>
                            </Tooltip>
                            <Tooltip label="Delete connection">
                              <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => setConfirmDelete(c)} aria-label={`Delete ${c.name}`}>
                                <Trash2 size={15} />
                              </ActionIcon>
                            </Tooltip>
                          </Group>
                        </Table.Td>
                      </Table.Tr>
                    );
                  })}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
          )}
        </Card>
      </Stack>

      <EditorModal
        opened={Boolean(editor)}
        title={editor?.id ? 'Edit OBS Connection' : 'Add OBS Connection'}
        pending={saveMutation.isPending}
        submitLabel={editor?.id ? 'Save' : 'Add'}
        validationError={editor ? draftError(editor.draft) : null}
        onClose={() => setEditor(null)}
        onSubmit={() => editor && saveMutation.mutate({ session: editor.session, rev: editor.rev, id: editor.id, draft: editor.draft })}
      >
        {editor && <ConnectionFields editing={Boolean(editor.id)} hasPassword={editor.hasPassword} draft={editor.draft} onChange={updateDraft} />}
      </EditorModal>

      <ConfirmDialog
        opened={Boolean(confirmDelete)}
        title="Delete Connection"
        message={<>Are you sure you want to delete the connection <strong>{confirmDelete?.name}</strong>? Sub-actions that use it will stop working.</>}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => confirmDelete && deleteMutation.mutate(confirmDelete)}
        onClose={() => setConfirmDelete(null)}
      />
    </Container>
  );
}

interface ConnectionFieldsProps {
  editing: boolean;
  hasPassword: boolean;
  draft: Draft;
  onChange: (draft: Draft) => void;
}

function ConnectionFields({ editing, hasPassword, draft, onChange }: ConnectionFieldsProps) {
  const set = (patch: Partial<Draft>) => onChange({ ...draft, ...patch });
  return (
    <>
      <TextInput
        label="Connection Name"
        description="A friendly name for this connection"
        placeholder="Main OBS"
        required
        data-autofocus
        maxLength={OBS_NAME_MAX}
        value={draft.name}
        onChange={(e) => set({ name: e.currentTarget.value })}
      />
      <TextInput
        label="WebSocket URL"
        description="e.g., ws://localhost:4455"
        placeholder="ws://localhost:4455"
        required
        maxLength={OBS_URL_MAX}
        value={draft.url}
        onChange={(e) => set({ url: e.currentTarget.value })}
      />
      <PasswordInput
        label="Password"
        description={
          editing && hasPassword
            ? 'A password is saved. Leave blank to keep it, or enter a new one to replace it.'
            : 'OBS WebSocket password (optional)'
        }
        maxLength={OBS_PASSWORD_MAX}
        autoComplete="new-password"
        placeholder={draft.clearPassword ? undefined : savedSecretPlaceholder(editing && hasPassword)}
        disabled={draft.clearPassword}
        value={draft.password}
        onChange={(e) => set({ password: e.currentTarget.value })}
      />
      {editing && hasPassword && (
        <Checkbox
          label="Remove the saved password"
          checked={draft.clearPassword}
          onChange={(e) => set({ clearPassword: e.currentTarget.checked, password: '' })}
        />
      )}
      <Switch
        label="Enabled"
        description="Start connection automatically"
        checked={draft.enabled}
        onChange={(e) => set({ enabled: e.currentTarget.checked })}
      />
    </>
  );
}
