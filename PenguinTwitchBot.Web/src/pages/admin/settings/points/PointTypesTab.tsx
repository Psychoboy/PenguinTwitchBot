import {
  ActionIcon,
  Button,
  Code,
  Divider,
  Group,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Text,
  Textarea,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ChevronDown, ChevronRight, Pencil, Plus, Sparkles, Trash2 } from 'lucide-react';
import { Fragment, useRef, useState } from 'react';
import { ApiError } from '../../../../api/client';
import {
  POINT_COMMAND_MAX,
  POINT_TYPE_DESCRIPTION_MAX,
  POINT_TYPE_NAME_MAX,
  createPointType,
  deletePointType,
  fetchPointTypes,
  updatePointType,
  type PointTypeAdminDto,
  type PointTypeCommandsDto,
  type SavePointTypeRequest,
} from '../../../../api/settingsAdminApi';
import { ConfirmDialog } from '../../../../components/ConfirmDialog';
import { EditorModal } from '../../../../components/EditorModal';
import { QueryErrorAlert } from '../../../../components/QueryErrorAlert';
import { POINT_SETTINGS_ROOT, apiErrorMessage, pointSettingsKeys } from './pointSettingsKeys';

const COMMAND_FIELDS: { key: keyof PointTypeCommandsDto; label: string; type: string; hint: string }[] = [
  { key: 'add', label: 'Add', type: 'Add', hint: 'e.g. addpoints' },
  { key: 'remove', label: 'Remove', type: 'Remove', hint: 'e.g. removepoints' },
  { key: 'get', label: 'Get (viewers check balance)', type: 'Get', hint: 'e.g. points' },
  { key: 'set', label: 'Set (mod override)', type: 'Set', hint: 'e.g. setpoints' },
  { key: 'addActive', label: 'Add Active', type: 'AddActive', hint: 'e.g. addactivepoints' },
];

const EMPTY_COMMANDS: PointTypeCommandsDto = { add: '', remove: '', get: '', set: '', addActive: '' };

interface EditorState {
  session: number;
  rev: number;
  id: string | null;
  draft: SavePointTypeRequest;
}

interface SaveVars {
  session: number;
  rev: number;
  id: string | null;
  draft: SavePointTypeRequest;
}

function normalizeCommand(value: string): string {
  return value.trim().replace(/^!+/, '').toLowerCase();
}

export function generateCommands(name: string): PointTypeCommandsDto {
  const base = name.trim().toLowerCase().replace(/\s+/g, '');
  return {
    add: `add${base}`,
    remove: `remove${base}`,
    get: `get${base}`,
    set: `set${base}`,
    addActive: `addactive${base}`,
  };
}

function draftError(draft: SavePointTypeRequest, others: PointTypeAdminDto[]): string | null {
  const name = draft.name.trim();
  if (!name) return 'A name is required.';
  if (name.length > POINT_TYPE_NAME_MAX) return `Names are limited to ${POINT_TYPE_NAME_MAX} characters.`;
  if (draft.description.trim().length > POINT_TYPE_DESCRIPTION_MAX) {
    return `Descriptions are limited to ${POINT_TYPE_DESCRIPTION_MAX} characters.`;
  }
  if (others.some((p) => p.name.toLowerCase() === name.toLowerCase())) return `A point type named "${name}" already exists.`;

  const commands = COMMAND_FIELDS.map((f) => ({ label: f.label, value: normalizeCommand(draft.commands[f.key]) }));
  for (const c of commands) {
    if (!c.value) return `The ${c.label} command name is required.`;
    if (c.value.length > POINT_COMMAND_MAX) return `Command names are limited to ${POINT_COMMAND_MAX} characters.`;
    if (/\s/.test(c.value)) return `The ${c.label} command name cannot contain spaces.`;
  }
  const seen = new Set<string>();
  for (const c of commands) {
    if (seen.has(c.value)) return `!${c.value} is used more than once.`;
    seen.add(c.value);
  }
  const taken = new Set(others.flatMap((p) => Object.values(p.commands).map((v) => v.toLowerCase())));
  const clash = commands.find((c) => taken.has(c.value));
  return clash ? `!${clash.value} is already used by another point type.` : null;
}

function toPayload(draft: SavePointTypeRequest): SavePointTypeRequest {
  return {
    name: draft.name.trim(),
    description: draft.description.trim(),
    commands: {
      add: normalizeCommand(draft.commands.add),
      remove: normalizeCommand(draft.commands.remove),
      get: normalizeCommand(draft.commands.get),
      set: normalizeCommand(draft.commands.set),
      addActive: normalizeCommand(draft.commands.addActive),
    },
  };
}

export function PointTypesTab() {
  const queryClient = useQueryClient();
  const sessionRef = useRef(0);
  const [editor, setEditor] = useState<EditorState | null>(null);
  const [expanded, setExpanded] = useState<Set<string>>(() => new Set());
  const [confirmDelete, setConfirmDelete] = useState<PointTypeAdminDto | null>(null);

  const query = useQuery({ queryKey: pointSettingsKeys.pointTypes, queryFn: ({ signal }) => fetchPointTypes(signal) });
  const pointTypes = query.data ?? [];
  const invalidateAll = () => {
    void queryClient.invalidateQueries({ queryKey: POINT_SETTINGS_ROOT });
    void queryClient.invalidateQueries({ queryKey: ['admin-settings-provider'] });
  };

  const openEditor = (pointType: PointTypeAdminDto | null) => {
    sessionRef.current += 1;
    setEditor({
      session: sessionRef.current,
      rev: 0,
      id: pointType?.id ?? null,
      draft: pointType
        ? { name: pointType.name, description: pointType.description, commands: { ...pointType.commands } }
        : { name: '', description: '', commands: { ...EMPTY_COMMANDS } },
    });
  };

  const updateDraft = (draft: SavePointTypeRequest) =>
    setEditor((current) => (current ? { ...current, rev: current.rev + 1, draft } : current));

  const closeIfCurrent = (vars: SaveVars) =>
    setEditor((current) => (current && current.session === vars.session && current.rev === vars.rev ? null : current));

  const saveMutation = useMutation({
    mutationFn: async (vars: SaveVars) => {
      const payload = toPayload(vars.draft);
      if (vars.id) {
        await updatePointType(vars.id, payload);
        return vars.id;
      }
      return (await createPointType(payload)).id;
    },
    onSuccess: (id, vars) => {
      closeIfCurrent(vars);
      setEditor((current) => (current && current.session === vars.session ? { ...current, id } : current));
      notifications.show({
        title: vars.id ? 'Point Type Updated' : 'Point Type Created',
        message: `'${vars.draft.name.trim()}' saved.`,
        color: 'ptbSuccess',
      });
      invalidateAll();
    },
    onError: (err, vars) => {
      if (err instanceof ApiError && err.status === 404) {
        closeIfCurrent(vars);
        notifications.show({ title: 'Point Type Removed', message: 'This point type was deleted elsewhere.', color: 'ptbWarning' });
        invalidateAll();
        return;
      }
      notifications.show({ title: 'Save Failed', message: apiErrorMessage(err), color: 'ptbError' });
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (pointType: PointTypeAdminDto) => deletePointType(pointType.id),
    onSuccess: (_, pointType) => {
      setConfirmDelete(null);
      notifications.show({ title: 'Point Type Deleted', message: `Deleted '${pointType.name}'.`, color: 'ptbInfo' });
      invalidateAll();
    },
    onError: (err) => {
      if (err instanceof ApiError && err.status === 404) {
        setConfirmDelete(null);
        notifications.show({ title: 'Already Removed', message: 'This point type was already deleted.', color: 'ptbInfo' });
        invalidateAll();
        return;
      }
      if (err instanceof ApiError && err.status === 409) setConfirmDelete(null);
      notifications.show({ title: 'Delete Failed', message: apiErrorMessage(err), color: 'ptbError' });
    },
  });

  const toggle = (id: string) =>
    setExpanded((prev) => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });

  const others = editor ? pointTypes.filter((p) => p.id !== editor.id) : [];

  return (
    <Stack gap="md">
      <Group justify="space-between" align="flex-end" wrap="wrap">
        <Text size="xs" c="dimmed">
          Each type has its own set of chat commands. Expand a row to view them. At least one point type must exist; rename or
          repurpose the last one instead of deleting it.
        </Text>
        <Button size="xs" leftSection={<Plus size={14} />} onClick={() => openEditor(null)}>
          Create Point Type
        </Button>
      </Group>

      {query.isLoading ? (
        <Stack gap="xs">{[0, 1, 2].map((i) => <Skeleton key={i} height={36} />)}</Stack>
      ) : query.isError && !query.data ? (
        <QueryErrorAlert title="Could not load point types" error={query.error} onRetry={() => void query.refetch()} />
      ) : pointTypes.length === 0 ? (
        <Text size="sm" c="dimmed" ta="center" py="lg">
          No point types found.
        </Text>
      ) : (
        <Table.ScrollContainer minWidth={640}>
          <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
            <Table.Thead>
              <Table.Tr>
                <Table.Th w={36} />
                <Table.Th>Name</Table.Th>
                <Table.Th>Description</Table.Th>
                <Table.Th>Balance Command</Table.Th>
                <Table.Th ta="right">Actions</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {pointTypes.map((p) => {
                const isOpen = expanded.has(p.id);
                return (
                  <Fragment key={p.id}>
                    <Table.Tr>
                      <Table.Td>
                        <ActionIcon
                          size="sm"
                          variant="subtle"
                          onClick={() => toggle(p.id)}
                          aria-label={`${isOpen ? 'Hide' : 'Show'} commands for ${p.name}`}
                          aria-expanded={isOpen}
                        >
                          {isOpen ? <ChevronDown size={15} /> : <ChevronRight size={15} />}
                        </ActionIcon>
                      </Table.Td>
                      <Table.Td><Text size="sm" fw={700}>{p.name}</Text></Table.Td>
                      <Table.Td><Text size="sm" c="dimmed">{p.description}</Text></Table.Td>
                      <Table.Td>{p.commands.get && <Code>!{p.commands.get}</Code>}</Table.Td>
                      <Table.Td>
                        <Group gap={4} justify="flex-end" wrap="nowrap">
                          <Tooltip label="Edit point type">
                            <ActionIcon size="sm" variant="subtle" onClick={() => openEditor(p)} aria-label={`Edit ${p.name}`}>
                              <Pencil size={15} />
                            </ActionIcon>
                          </Tooltip>
                          <Tooltip label={pointTypes.length <= 1 ? 'The last point type cannot be deleted' : 'Delete point type'}>
                            <ActionIcon
                              size="sm"
                              variant="subtle"
                              color="ptbError"
                              disabled={pointTypes.length <= 1}
                              onClick={() => setConfirmDelete(p)}
                              aria-label={`Delete ${p.name}`}
                            >
                              <Trash2 size={15} />
                            </ActionIcon>
                          </Tooltip>
                        </Group>
                      </Table.Td>
                    </Table.Tr>
                    {isOpen && (
                      <Table.Tr>
                        <Table.Td colSpan={5}>
                          <Group gap="lg" wrap="wrap" pl="xl">
                            {COMMAND_FIELDS.map((f) => (
                              <Stack key={f.key} gap={0}>
                                <Text size="xs" c="dimmed">{f.type}</Text>
                                <Code>!{p.commands[f.key] || '(not set)'}</Code>
                              </Stack>
                            ))}
                          </Group>
                        </Table.Td>
                      </Table.Tr>
                    )}
                  </Fragment>
                );
              })}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
      )}

      <EditorModal
        opened={Boolean(editor)}
        title={editor?.id ? `Edit Point Type: ${editor.draft.name}` : 'Create Point Type'}
        size="lg"
        pending={saveMutation.isPending}
        submitLabel={editor?.id ? 'Save Changes' : 'Create Point Type'}
        validationError={editor ? draftError(editor.draft, others) : null}
        onClose={() => setEditor(null)}
        onSubmit={() => editor && saveMutation.mutate({ session: editor.session, rev: editor.rev, id: editor.id, draft: editor.draft })}
      >
        {editor && <PointTypeFields draft={editor.draft} onChange={updateDraft} />}
      </EditorModal>

      <ConfirmDialog
        opened={Boolean(confirmDelete)}
        title="Delete Point Type"
        message={
          <>
            Delete <strong>{confirmDelete?.name}</strong>? Every viewer balance of this type and its chat commands are removed. This
            cannot be undone.
          </>
        }
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => confirmDelete && deleteMutation.mutate(confirmDelete)}
        onClose={() => setConfirmDelete(null)}
      />
    </Stack>
  );
}

function PointTypeFields({ draft, onChange }: { draft: SavePointTypeRequest; onChange: (draft: SavePointTypeRequest) => void }) {
  const setCommand = (key: keyof PointTypeCommandsDto, value: string) =>
    onChange({ ...draft, commands: { ...draft.commands, [key]: value } });
  return (
    <>
      <TextInput
        label="Name"
        required
        data-autofocus
        maxLength={POINT_TYPE_NAME_MAX}
        value={draft.name}
        onChange={(e) => onChange({ ...draft, name: e.currentTarget.value })}
      />
      <Textarea
        label="Description"
        autosize
        minRows={2}
        maxLength={POINT_TYPE_DESCRIPTION_MAX}
        value={draft.description}
        onChange={(e) => onChange({ ...draft, description: e.currentTarget.value })}
      />
      <Button
        variant="outline"
        color="ptbSecondary"
        leftSection={<Sparkles size={14} />}
        disabled={!draft.name.trim()}
        onClick={() => onChange({ ...draft, commands: generateCommands(draft.name) })}
      >
        Auto-Generate Commands
      </Button>
      <Divider label="Chat Commands (stored without ! prefix)" labelPosition="left" />
      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
        {COMMAND_FIELDS.map((f) => (
          <TextInput
            key={f.key}
            label={f.label}
            description={f.hint}
            required
            maxLength={POINT_COMMAND_MAX + 1}
            value={draft.commands[f.key]}
            onChange={(e) => setCommand(f.key, e.currentTarget.value)}
            onBlur={() => {
              const normalized = normalizeCommand(draft.commands[f.key]);
              if (normalized !== draft.commands[f.key]) setCommand(f.key, normalized);
            }}
          />
        ))}
      </SimpleGrid>
    </>
  );
}
