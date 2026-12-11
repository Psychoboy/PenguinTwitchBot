import {
  ActionIcon,
  Badge,
  Box,
  Button,
  Card,
  Container,
  Group,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Megaphone, Pencil, Plus, Trash2 } from 'lucide-react';
import { useRef, useState } from 'react';
import { ApiError } from '../../../api/client';
import {
  ANNOUNCEMENT_MESSAGE_MAX,
  createAnnouncement,
  deleteAnnouncement,
  fetchAnnouncements,
  updateAnnouncement,
  type AnnouncementAdminDto,
  type AnnouncementSeverity,
  type AnnouncementStatus,
} from '../../../api/settingsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { EditorModal } from '../../../components/EditorModal';
import { MarkdownContent } from '../../../components/MarkdownContent';
import { MarkdownEditor } from '../../../components/MarkdownEditor';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';

const QUERY_KEY = ['admin-announcements'];

const SEVERITIES: AnnouncementSeverity[] = ['Info', 'Success', 'Warning', 'Error'];

const SEVERITY_COLORS: Record<AnnouncementSeverity, string> = {
  Info: 'ptbInfo',
  Success: 'ptbSuccess',
  Warning: 'ptbWarning',
  Error: 'ptbError',
};

const STATUS_COLORS: Record<AnnouncementStatus, string> = {
  Active: 'ptbSuccess',
  Scheduled: 'ptbInfo',
  Expired: 'gray',
};

interface Draft {
  message: string;
  severity: AnnouncementSeverity;
  startDate: string;
  endDate: string;
}

interface EditorState {
  session: number;
  rev: number;
  id: string | null;
  revision: string | null;
  draft: Draft;
}

interface SaveVars {
  session: number;
  rev: number;
  id: string | null;
  revision: string | null;
  draft: Draft;
}

const EMPTY_DRAFT: Draft = { message: '', severity: 'Info', startDate: '', endDate: '' };

function draftError(d: Draft): string | null {
  const message = d.message.trim();
  if (!message) return 'Message is required.';
  if (message.length > ANNOUNCEMENT_MESSAGE_MAX) return `Messages are limited to ${ANNOUNCEMENT_MESSAGE_MAX} characters.`;
  if (d.startDate && d.endDate && d.startDate > d.endDate) return 'End date must be on or after the start date.';
  return null;
}

function errorMessage(err: unknown): string {
  return err instanceof Error ? err.message : 'Error';
}

export function AnnouncementsPage() {
  return (
    <AdminAccessGuard role="streamer">
      <AnnouncementsContent />
    </AdminAccessGuard>
  );
}

function AnnouncementsContent() {
  const queryClient = useQueryClient();
  const sessionRef = useRef(0);
  const [editor, setEditor] = useState<EditorState | null>(null);
  const [confirmDelete, setConfirmDelete] = useState<AnnouncementAdminDto | null>(null);

  const query = useQuery({ queryKey: QUERY_KEY, queryFn: ({ signal }) => fetchAnnouncements(signal) });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: QUERY_KEY });

  const openEditor = (item: AnnouncementAdminDto | null) => {
    sessionRef.current += 1;
    setEditor({
      session: sessionRef.current,
      rev: 0,
      id: item?.id ?? null,
      revision: item?.revision ?? null,
      draft: item
        ? { message: item.message, severity: item.severity, startDate: item.startDate ?? '', endDate: item.endDate ?? '' }
        : { ...EMPTY_DRAFT },
    });
  };

  const updateDraft = (draft: Draft) =>
    setEditor((current) => (current ? { ...current, rev: current.rev + 1, draft } : current));

  const closeIfCurrent = (vars: SaveVars) =>
    setEditor((current) => (current && current.session === vars.session && current.rev === vars.rev ? null : current));

  const saveMutation = useMutation({
    mutationFn: (vars: SaveVars) => {
      const request = {
        message: vars.draft.message.trim(),
        severity: vars.draft.severity,
        startDate: vars.draft.startDate || null,
        endDate: vars.draft.endDate || null,
        expectedRevision: vars.revision,
      };
      return vars.id ? updateAnnouncement(vars.id, request) : createAnnouncement(request);
    },
    onSuccess: (saved, vars) => {
      closeIfCurrent(vars);
      setEditor((current) => (current && current.session === vars.session ? { ...current, id: saved.id, revision: saved.revision } : current));
      notifications.show({ title: vars.id ? 'Announcement Updated' : 'Announcement Added', message: 'Saved.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err, vars) => {
      if (err instanceof ApiError && err.status === 404) {
        closeIfCurrent(vars);
        notifications.show({ title: 'Announcement Removed', message: 'This announcement was deleted elsewhere.', color: 'ptbWarning' });
        invalidate();
        return;
      }
      if (err instanceof ApiError && err.status === 409) {
        notifications.show({
          title: 'Announcement Changed',
          message: 'This announcement was changed elsewhere. Close the editor and reopen it to load the latest version.',
          color: 'ptbWarning',
        });
        invalidate();
        return;
      }
      notifications.show({ title: 'Save Failed', message: errorMessage(err), color: 'ptbError' });
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (item: AnnouncementAdminDto) => deleteAnnouncement(item.id),
    onSuccess: () => {
      setConfirmDelete(null);
      notifications.show({ title: 'Announcement Deleted', message: 'The announcement was removed.', color: 'ptbInfo' });
      invalidate();
    },
    onError: (err) => {
      if (err instanceof ApiError && err.status === 404) {
        setConfirmDelete(null);
        notifications.show({ title: 'Already Removed', message: 'This announcement was already deleted.', color: 'ptbInfo' });
        invalidate();
        return;
      }
      notifications.show({ title: 'Delete Failed', message: errorMessage(err), color: 'ptbError' });
    },
  });

  const items = query.data ?? [];

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <Stack gap={2}>
            <Group gap="xs">
              <Megaphone size={26} color="var(--ptb-primary)" />
              <Title order={2}>Announcements</Title>
            </Group>
            <Text size="xs" c="dimmed">
              Show a banner to signed-in users of this site. Dates use the bot's local time; leave them blank to show the announcement indefinitely.
            </Text>
          </Stack>
          <Button leftSection={<Plus size={14} />} onClick={() => openEditor(null)}>
            Add Announcement
          </Button>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          {query.isLoading ? (
            <Stack gap="xs">
              {[0, 1, 2].map((i) => <Skeleton key={i} height={40} />)}
            </Stack>
          ) : query.isError && !query.data ? (
            <QueryErrorAlert title="Could not load announcements" error={query.error} onRetry={() => void query.refetch()} />
          ) : items.length === 0 ? (
            <Text size="sm" c="dimmed" ta="center" py="lg">
              No announcements yet.
            </Text>
          ) : (
            <Table.ScrollContainer minWidth={760}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Message</Table.Th>
                    <Table.Th>Severity</Table.Th>
                    <Table.Th>Start</Table.Th>
                    <Table.Th>End</Table.Th>
                    <Table.Th>Status</Table.Th>
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {items.map((item) => (
                    <Table.Tr key={item.id}>
                      <Table.Td maw={480}>
                        <Box mah={96} style={{ overflow: 'hidden' }}>
                          <MarkdownContent html={item.messageHtml} />
                        </Box>
                      </Table.Td>
                      <Table.Td>
                        <Badge size="sm" variant="light" color={SEVERITY_COLORS[item.severity] ?? 'gray'}>
                          {item.severity}
                        </Badge>
                      </Table.Td>
                      <Table.Td><Text size="sm">{item.startDate ?? 'Always'}</Text></Table.Td>
                      <Table.Td><Text size="sm">{item.endDate ?? 'No end'}</Text></Table.Td>
                      <Table.Td>
                        <Badge size="sm" variant="dot" color={STATUS_COLORS[item.status] ?? 'gray'}>
                          {item.status}
                        </Badge>
                      </Table.Td>
                      <Table.Td>
                        <Group gap={4} justify="flex-end" wrap="nowrap">
                          <Tooltip label="Edit announcement">
                            <ActionIcon size="sm" variant="subtle" onClick={() => openEditor(item)} aria-label="Edit announcement">
                              <Pencil size={15} />
                            </ActionIcon>
                          </Tooltip>
                          <Tooltip label="Delete announcement">
                            <ActionIcon
                              size="sm"
                              variant="subtle"
                              color="ptbError"
                              onClick={() => setConfirmDelete(item)}
                              aria-label="Delete announcement"
                            >
                              <Trash2 size={15} />
                            </ActionIcon>
                          </Tooltip>
                        </Group>
                      </Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
          )}
        </Card>
      </Stack>

      <EditorModal
        opened={Boolean(editor)}
        title={editor?.id ? 'Edit Announcement' : 'Add Announcement'}
        size="xl"
        pending={saveMutation.isPending}
        submitLabel={editor?.id ? 'Save Changes' : 'Add Announcement'}
        validationError={editor ? draftError(editor.draft) : null}
        onClose={() => setEditor(null)}
        onSubmit={() =>
          editor &&
          saveMutation.mutate({
            session: editor.session,
            rev: editor.rev,
            id: editor.id,
            revision: editor.revision,
            draft: editor.draft,
          })
        }
      >
        {editor && <AnnouncementFields draft={editor.draft} onChange={updateDraft} />}
      </EditorModal>

      <ConfirmDialog
        opened={Boolean(confirmDelete)}
        title="Delete Announcement"
        message="Delete this announcement? This cannot be undone."
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => confirmDelete && deleteMutation.mutate(confirmDelete)}
        onClose={() => setConfirmDelete(null)}
      />
    </Container>
  );
}

function AnnouncementFields({ draft, onChange }: { draft: Draft; onChange: (draft: Draft) => void }) {
  const set = (patch: Partial<Draft>) => onChange({ ...draft, ...patch });
  return (
    <>
      <MarkdownEditor
        label="Message"
        value={draft.message}
        onChange={(message) => set({ message })}
        safe
        helperText={`${draft.message.trim().length}/${ANNOUNCEMENT_MESSAGE_MAX} characters. Markdown is supported.`}
      />
      <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="md">
        <Select
          label="Severity"
          data={SEVERITIES}
          value={draft.severity}
          allowDeselect={false}
          onChange={(v) => v && set({ severity: v as AnnouncementSeverity })}
        />
        <TextInput
          type="date"
          label="Start date (optional, bot local time)"
          value={draft.startDate}
          onChange={(e) => set({ startDate: e.currentTarget.value })}
        />
        <TextInput
          type="date"
          label="End date (optional, bot local time)"
          value={draft.endDate}
          min={draft.startDate || undefined}
          onChange={(e) => set({ endDate: e.currentTarget.value })}
        />
      </SimpleGrid>
    </>
  );
}
