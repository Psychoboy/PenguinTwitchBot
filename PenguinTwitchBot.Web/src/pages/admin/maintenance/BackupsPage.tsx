import {
  Alert,
  Badge,
  Button,
  Card,
  Container,
  FileButton,
  Group,
  NumberInput,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Text,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { DatabaseBackup, Download, FolderOpen, Info, RotateCcw, Save, Upload } from 'lucide-react';
import { useState } from 'react';
import { ApiError } from '../../../api/client';
import {
  BACKUP_MAX_UPLOAD_BYTES,
  BACKUP_RETENTION_LIMITS,
  backupDownloadUrl,
  createBackup,
  fetchBackupRetention,
  fetchBackups,
  formatBytes,
  restoreBackup,
  saveBackupRetention,
  uploadBackup,
  type BackupFileDto,
  type BackupRetentionDto,
} from '../../../api/maintenanceAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { RelativeTime } from '../../../components/RelativeTime';
import { HelpButton } from '../../../components/help/HelpButton';

const LIST_KEY = ['admin-backups'];
const RETENTION_KEY = ['admin-backups', 'retention'];
const BUSY_POLL_MS = 3000;
const numberFormat = new Intl.NumberFormat();

type RetentionField = keyof BackupRetentionDto;

interface RetentionDraft extends BackupRetentionDto {
  rev: number;
}

function errorMessage(err: unknown) {
  return err instanceof Error ? err.message : 'Error';
}

function clampField(field: RetentionField, value: number) {
  const { min, max } = BACKUP_RETENTION_LIMITS[field];
  const n = Number.isFinite(value) ? Math.round(value) : min;
  return Math.min(max, Math.max(min, n));
}

function shortMigration(id: string) {
  return id.length > 20 ? `${id.slice(0, 20)}...` : id;
}

export function BackupsPage() {
  return (
    <AdminAccessGuard role="streamer">
      <BackupsContent />
    </AdminAccessGuard>
  );
}

function BackupsContent() {
  const queryClient = useQueryClient();
  const [restoreTarget, setRestoreTarget] = useState<BackupFileDto | null>(null);

  const listQuery = useQuery({
    queryKey: LIST_KEY,
    queryFn: ({ signal }) => fetchBackups(signal),
    refetchInterval: (query) => (query.state.data?.isBusy ? BUSY_POLL_MS : false),
  });
  const list = listQuery.data;

  const notifyBusy = () =>
    notifications.show({ title: 'Backup busy', message: 'Another backup or restore is already running.', color: 'ptbInfo' });

  const createMutation = useMutation({
    mutationFn: createBackup,
    onSuccess: () => {
      notifications.show({ title: 'Backup Created', message: 'Database backup completed.', color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: LIST_KEY, exact: true });
    },
    onError: (err) => {
      if (err instanceof ApiError && err.status === 409) {
        notifyBusy();
      } else {
        notifications.show({ title: 'Backup failed', message: errorMessage(err), color: 'ptbError' });
      }
      void queryClient.invalidateQueries({ queryKey: LIST_KEY, exact: true });
    },
  });

  const uploadMutation = useMutation({
    mutationFn: uploadBackup,
    onSuccess: (uploaded) => {
      const rows = uploaded.totalRows == null ? 'N/A' : numberFormat.format(uploaded.totalRows);
      notifications.show({
        title: 'Backup Uploaded',
        message: `${uploaded.name} validated: format v${uploaded.formatVersion ?? '?'}, migration ${uploaded.latestMigrationId ?? 'N/A'}, ${uploaded.tableCount ?? 0} tables, ${rows} rows.`,
        color: 'ptbSuccess',
      });
      void queryClient.invalidateQueries({ queryKey: LIST_KEY, exact: true });
    },
    onError: (err) => notifications.show({ title: 'Upload failed', message: errorMessage(err), color: 'ptbError' }),
  });

  const restoreMutation = useMutation({
    mutationFn: (backup: BackupFileDto) => restoreBackup(backup.name),
    onSuccess: () => {
      setRestoreTarget(null);
      notifications.show({ title: 'Database Restored', message: 'Database restored successfully.', color: 'ptbSuccess' });
      void queryClient.invalidateQueries();
    },
    onError: (err) => {
      setRestoreTarget(null);
      if (err instanceof ApiError && err.status === 409) {
        notifyBusy();
      } else {
        notifications.show({ title: 'Restore failed', message: errorMessage(err), color: 'ptbError' });
      }
      void queryClient.invalidateQueries({ queryKey: LIST_KEY, exact: true });
    },
  });

  const onFileChosen = (file: File | null) => {
    if (!file) return;
    if (!file.name.toLowerCase().endsWith('.zip')) {
      notifications.show({ title: 'Upload failed', message: 'Only .zip backup archives can be uploaded.', color: 'ptbError' });
      return;
    }
    if (file.size > BACKUP_MAX_UPLOAD_BYTES) {
      notifications.show({
        title: 'Upload failed',
        message: `Backup archives can be at most ${formatBytes(BACKUP_MAX_UPLOAD_BYTES)}.`,
        color: 'ptbError',
      });
      return;
    }
    uploadMutation.mutate(file);
  };

  const serverBusy = list?.isBusy ?? false;
  const busy = createMutation.isPending || restoreMutation.isPending || serverBusy;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <Stack gap={2}>
            <Group gap="xs">
              <DatabaseBackup size={26} color="var(--ptb-primary)" />
              <Title order={2}>Backup Management</Title>
              <HelpButton topic="backups" />
            </Group>
            <Text size="xs" c="dimmed">
              Create, download, and restore compressed database backups with automated retention.
            </Text>
          </Stack>
          <Group gap="sm">
            <FileButton onChange={onFileChosen} accept=".zip,application/zip" disabled={uploadMutation.isPending}>
              {(props) => (
                <Button {...props} variant="light" color="ptbSecondary" leftSection={<Upload size={15} />} loading={uploadMutation.isPending}>
                  Upload Backup (.zip)
                </Button>
              )}
            </FileButton>
            <Button leftSection={<DatabaseBackup size={15} />} loading={createMutation.isPending} disabled={busy} onClick={() => createMutation.mutate()}>
              Create Backup
            </Button>
          </Group>
        </Group>

        <RetentionCard />

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Text fw={700}>Existing Backups{list ? ` (${list.backups.length})` : ''}</Text>
            {serverBusy && !createMutation.isPending && !restoreMutation.isPending && (
              <Alert color="ptbInfo" variant="light" icon={<Info size={16} />}>
                A backup or restore is currently running.
              </Alert>
            )}
            {listQuery.isLoading ? (
              <Skeleton height={200} />
            ) : listQuery.isError || !list ? (
              <QueryErrorAlert title="Could not load backups" error={listQuery.error} onRetry={() => void listQuery.refetch()} />
            ) : list.backups.length === 0 ? (
              <Stack align="center" gap={4} py="lg">
                <FolderOpen size={32} color="var(--mantine-color-dimmed)" />
                <Text c="dimmed">No backups found</Text>
                <Text size="sm" c="dimmed">
                  Create your first backup to get started.
                </Text>
              </Stack>
            ) : (
              <Table.ScrollContainer minWidth={900}>
                <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>File name</Table.Th>
                      <Table.Th>Created</Table.Th>
                      <Table.Th>Size</Table.Th>
                      <Table.Th>Format</Table.Th>
                      <Table.Th>Migration ID</Table.Th>
                      <Table.Th>Rows</Table.Th>
                      <Table.Th ta="right">Actions</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {list.backups.map((b) => (
                      <Table.Tr key={b.name}>
                        <Table.Td>
                          <Text size="sm" fw={600} style={{ wordBreak: 'break-all' }}>
                            {b.name}
                          </Text>
                        </Table.Td>
                        <Table.Td>
                          <RelativeTime value={b.createdAtUtc} size="sm" />
                        </Table.Td>
                        <Table.Td>{formatBytes(b.sizeBytes)}</Table.Td>
                        <Table.Td>
                          {b.formatVersion != null ? (
                            <Badge size="sm" variant="outline" color="ptbInfo">
                              v{b.formatVersion}
                            </Badge>
                          ) : (
                            <Text size="xs" c="ptbWarning">
                              Legacy / Unsupported
                            </Text>
                          )}
                        </Table.Td>
                        <Table.Td>
                          {b.latestMigrationId ? (
                            <Tooltip label={b.latestMigrationId}>
                              <Text size="sm" ff="monospace">
                                {shortMigration(b.latestMigrationId)}
                              </Text>
                            </Tooltip>
                          ) : (
                            <Text size="xs" c="dimmed">
                              -
                            </Text>
                          )}
                        </Table.Td>
                        <Table.Td>{b.totalRows != null ? numberFormat.format(b.totalRows) : '-'}</Table.Td>
                        <Table.Td>
                          <Group gap="xs" justify="flex-end" wrap="nowrap">
                            <Button
                              size="xs"
                              color="ptbWarning"
                              leftSection={<RotateCcw size={13} />}
                              disabled={!b.canRestore || busy}
                              onClick={() => setRestoreTarget(b)}
                              aria-label={`Restore ${b.name}`}
                            >
                              Restore
                            </Button>
                            <Button
                              size="xs"
                              variant="outline"
                              component="a"
                              href={backupDownloadUrl(b.name)}
                              download={b.name}
                              leftSection={<Download size={13} />}
                              aria-label={`Download ${b.name}`}
                            >
                              Download
                            </Button>
                          </Group>
                        </Table.Td>
                      </Table.Tr>
                    ))}
                  </Table.Tbody>
                </Table>
              </Table.ScrollContainer>
            )}
          </Stack>
        </Card>
      </Stack>

      <ConfirmDialog
        opened={restoreTarget !== null}
        title="Restore Database"
        message={
          <Stack gap="xs">
            <Text size="sm">Are you sure you want to restore this database? Doing so will wipe current data!</Text>
            <Text size="sm" fw={600} style={{ wordBreak: 'break-all' }}>
              {restoreTarget?.name}
            </Text>
            <Text size="xs" c="dimmed">
              A safety backup of the current data is attempted first, but the restore continues even if it fails. Download a backup first if you need a guaranteed copy.
            </Text>
          </Stack>
        }
        confirmLabel="Restore"
        confirmColor="ptbError"
        pending={restoreMutation.isPending}
        onConfirm={() => restoreTarget && restoreMutation.mutate(restoreTarget)}
        onClose={() => setRestoreTarget(null)}
      />
    </Container>
  );
}

function RetentionCard() {
  const queryClient = useQueryClient();
  const [draft, setDraft] = useState<RetentionDraft | null>(null);
  const query = useQuery({ queryKey: RETENTION_KEY, queryFn: ({ signal }) => fetchBackupRetention(signal) });
  const saved = query.data;
  const values: RetentionDraft | null = draft ?? (saved ? { ...saved, rev: 0 } : null);

  const edit = (patch: Partial<BackupRetentionDto>) =>
    setDraft((current) => {
      const base = current ?? values!;
      return { ...base, ...patch, rev: base.rev + 1 };
    });

  const saveMutation = useMutation({
    mutationFn: (vars: RetentionDraft) =>
      saveBackupRetention({ countToKeep: vars.countToKeep, daysToKeep: vars.daysToKeep, chatHistoryMonths: vars.chatHistoryMonths }),
    onSuccess: (next, vars) => {
      queryClient.setQueryData<BackupRetentionDto>(RETENTION_KEY, next);
      setDraft((current) => (current && current.rev === vars.rev ? null : current));
      notifications.show({ title: 'Settings Saved', message: 'Backup retention settings saved.', color: 'ptbSuccess' });
    },
    onError: (err) => notifications.show({ title: 'Save failed', message: errorMessage(err), color: 'ptbError' }),
  });

  const isDefault =
    values !== null &&
    values.countToKeep === BACKUP_RETENTION_LIMITS.countToKeep.defaultValue &&
    values.daysToKeep === BACKUP_RETENTION_LIMITS.daysToKeep.defaultValue &&
    values.chatHistoryMonths === BACKUP_RETENTION_LIMITS.chatHistoryMonths.defaultValue;

  const field = (key: RetentionField, label: string) => {
    const { min, max } = BACKUP_RETENTION_LIMITS[key];
    return (
      <NumberInput
        label={label}
        min={min}
        max={max}
        allowDecimal={false}
        allowNegative={false}
        value={values![key]}
        disabled={saveMutation.isPending}
        onChange={(v) => typeof v === 'number' && edit({ [key]: v })}
        onBlur={() => {
          const c = clampField(key, values![key]);
          if (c !== values![key]) edit({ [key]: c });
        }}
      />
    );
  };

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="md">
        <Stack gap={2}>
          <Text fw={700}>Backup Retention</Text>
          <Text size="xs" c="dimmed">
            Both limits are applied together when old backups are cleaned up after each backup.
          </Text>
        </Stack>
        {query.isLoading ? (
          <Skeleton height={80} />
        ) : query.isError || !values ? (
          <QueryErrorAlert title="Could not load retention settings" error={query.error} onRetry={() => void query.refetch()} />
        ) : (
          <>
            <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="md">
              {field('countToKeep', 'Max backups to keep')}
              {field('daysToKeep', 'Max days to keep')}
              {field('chatHistoryMonths', 'Chat history months in backup')}
            </SimpleGrid>
            <Group gap="sm">
              <Button leftSection={<Save size={15} />} disabled={!draft} loading={saveMutation.isPending} onClick={() => values && saveMutation.mutate(values)}>
                Save Settings
              </Button>
              <Button
                variant="outline"
                disabled={isDefault || saveMutation.isPending}
                onClick={() =>
                  edit({
                    countToKeep: BACKUP_RETENTION_LIMITS.countToKeep.defaultValue,
                    daysToKeep: BACKUP_RETENTION_LIMITS.daysToKeep.defaultValue,
                    chatHistoryMonths: BACKUP_RETENTION_LIMITS.chatHistoryMonths.defaultValue,
                  })
                }
              >
                Reset to Defaults
              </Button>
              {draft && (
                <Button variant="subtle" color="gray" disabled={saveMutation.isPending} onClick={() => setDraft(null)}>
                  Discard Changes
                </Button>
              )}
            </Group>
          </>
        )}
      </Stack>
    </Card>
  );
}
