import {
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Divider,
  Grid,
  Group,
  NativeSelect,
  NavLink,
  Progress,
  ScrollArea,
  Skeleton,
  Stack,
  Switch,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowUpCircle, CheckCircle2, Download, ExternalLink, Info, RefreshCw, RotateCcw, Search } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { ApiError } from '../../../api/client';
import {
  LATEST_LOG_DOWNLOAD_URL,
  checkForUpdates,
  fetchUpdateProgress,
  fetchUpdateStatus,
  fetchUpdaterLog,
  formatBytes,
  restoreLatestRecovery,
  saveUpdateChannel,
  startUpdate,
  type ReleaseDto,
  type UpdateProgressDto,
  type UpdateStatusDto,
  type UpdaterRunDto,
} from '../../../api/maintenanceAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { MarkdownContent } from '../../../components/MarkdownContent';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { RelativeTime } from '../../../components/RelativeTime';
import { HelpButton } from '../../../components/help/HelpButton';

const STATUS_KEY = ['admin-updates'];
const PROGRESS_KEY = ['admin-updates', 'progress'];
const UPDATER_LOG_KEY = ['admin-updates', 'updater-log'];
const PROGRESS_POLL_MS = 1000;

type Confirm = 'update' | 'recovery';

function errorMessage(err: unknown) {
  return err instanceof Error ? err.message : 'Error';
}

function formatDate(value: string | null) {
  return value ? new Date(value).toLocaleDateString(undefined, { year: 'numeric', month: 'short', day: 'numeric' }) : null;
}

export function UpdatesLogsPage() {
  return (
    <AdminAccessGuard role="editor">
      <UpdatesLogsContent />
    </AdminAccessGuard>
  );
}

function UpdatesLogsContent() {
  const queryClient = useQueryClient();
  const [confirm, setConfirm] = useState<Confirm | null>(null);

  const statusQuery = useQuery({ queryKey: STATUS_KEY, queryFn: ({ signal }) => fetchUpdateStatus(signal) });
  const status = statusQuery.data;

  const progressQuery = useQuery({
    queryKey: PROGRESS_KEY,
    queryFn: ({ signal }) => fetchUpdateProgress(signal),
    refetchInterval: (q) => (q.state.data?.isRunning ? PROGRESS_POLL_MS : false),
  });
  const progress = progressQuery.data;
  const updating = progress?.isRunning ?? false;

  const wasRunning = useRef(false);
  useEffect(() => {
    if (!progress) return;
    if (wasRunning.current && !progress.isRunning && progress.lastOutcome) {
      const outcome = progress.lastOutcome;
      notifications.show({
        title: outcome.started ? 'Update Started' : 'Update did not start',
        message: outcome.message,
        color: outcome.started ? 'ptbInfo' : 'ptbError',
        autoClose: outcome.started ? false : undefined,
      });
      void queryClient.invalidateQueries({ queryKey: STATUS_KEY, exact: true });
    }
    wasRunning.current = progress.isRunning;
  }, [progress, queryClient]);

  const checkMutation = useMutation({
    mutationFn: checkForUpdates,
    onSuccess: (next) => {
      queryClient.setQueryData<UpdateStatusDto>(STATUS_KEY, next);
      notifications.show({ title: 'Update Status Refreshed', message: 'Release information is up to date.', color: 'ptbSuccess' });
    },
    onError: (err) => notifications.show({ title: 'Update check failed', message: errorMessage(err), color: 'ptbWarning' }),
  });

  const channelMutation = useMutation({
    mutationFn: saveUpdateChannel,
    onSuccess: (next) => {
      queryClient.setQueryData<UpdateStatusDto>(STATUS_KEY, next);
      notifications.show({ title: 'Preference Saved', message: 'Update channel preference saved.', color: 'ptbSuccess' });
    },
    onError: (err) =>
      notifications.show({ title: 'Save failed', message: `Failed to save update channel preference: ${errorMessage(err)}`, color: 'ptbError' }),
  });

  const startMutation = useMutation({
    mutationFn: startUpdate,
    onSuccess: (next) => {
      setConfirm(null);
      wasRunning.current = true;
      queryClient.setQueryData<UpdateProgressDto>(PROGRESS_KEY, next);
    },
    onError: (err) => {
      setConfirm(null);
      notifications.show({ title: 'Update did not start', message: errorMessage(err), color: 'ptbError' });
      void queryClient.invalidateQueries({ queryKey: ['admin-updates'] });
    },
  });

  const recoveryMutation = useMutation({
    mutationFn: restoreLatestRecovery,
    onSuccess: (result) => {
      setConfirm(null);
      notifications.show({ title: 'Recovery Started', message: result.message, color: 'ptbWarning', autoClose: false });
    },
    onError: (err) => {
      setConfirm(null);
      notifications.show({ title: 'Recovery did not start', message: errorMessage(err), color: 'ptbError' });
      if (err instanceof ApiError && err.status === 409) {
        void queryClient.invalidateQueries({ queryKey: ['admin-updates'] });
      }
    },
  });

  const actionBusy = updating || startMutation.isPending || recoveryMutation.isPending;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Stack gap={2}>
          <Group gap="xs">
            <ArrowUpCircle size={26} color="var(--ptb-primary)" />
            <Title order={2}>Updates &amp; Logs</Title>
            <HelpButton topic="updates-logs" />
          </Group>
          <Text size="xs" c="dimmed">
            Check for application releases, manage the release channel, and download diagnostic logs.
          </Text>
        </Stack>

        {statusQuery.isLoading ? (
          <Skeleton height={360} />
        ) : !status ? (
          <QueryErrorAlert title="Could not load update status" error={statusQuery.error} onRetry={() => void statusQuery.refetch()} />
        ) : (
          <>
            {progressQuery.isError && (
              <QueryErrorAlert title="Could not load update progress" error={progressQuery.error} onRetry={() => void progressQuery.refetch()} />
            )}
            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="md">
                <Group justify="space-between" align="flex-start" wrap="wrap">
                  <Stack gap={2}>
                    <Text fw={700}>Application Updates</Text>
                    <Text size="sm" c="dimmed">
                      Current version: <strong>v{status.currentVersion}</strong> ({status.currentRid ?? 'unknown platform'})
                    </Text>
                  </Stack>
                  {status.isUpToDate ? (
                    <Badge color="ptbSuccess" variant="light" leftSection={<CheckCircle2 size={12} />}>
                      Up to Date
                    </Badge>
                  ) : (
                    <Badge color="ptbWarning" variant="light" leftSection={<ArrowUpCircle size={12} />}>
                      Update Available
                    </Badge>
                  )}
                </Group>

                <Group gap="sm">
                  <Button variant="outline" leftSection={<RefreshCw size={15} />} loading={checkMutation.isPending} disabled={actionBusy} onClick={() => checkMutation.mutate()}>
                    Check For Updates
                  </Button>
                  <Button
                    color="ptbSecondary"
                    leftSection={<ArrowUpCircle size={15} />}
                    disabled={!status.canUserInitiateUpdate || actionBusy}
                    onClick={() => setConfirm('update')}
                  >
                    Update Now
                  </Button>
                  <Button
                    variant="outline"
                    color="ptbWarning"
                    leftSection={<RotateCcw size={15} />}
                    disabled={!status.hasRecoveryBundle || actionBusy}
                    onClick={() => setConfirm('recovery')}
                  >
                    Restore Last Recovery
                  </Button>
                </Group>

                {updating && (
                  <Stack gap={4}>
                    <Progress value={progress?.percent ?? 0} color="ptbSecondary" animated aria-label="Update progress" />
                    <Text size="xs" c="dimmed">
                      {progress?.message ?? 'Starting update...'}
                    </Text>
                  </Stack>
                )}

                <Divider />

                <Stack gap={4}>
                  <Text fw={600} size="sm">
                    Release Channel
                  </Text>
                  <Switch
                    label="Include pre-releases (Beta / Preview builds)"
                    checked={channelMutation.isPending ? (channelMutation.variables ?? status.includePreviewReleases) : status.includePreviewReleases}
                    disabled={channelMutation.isPending || actionBusy}
                    onChange={(e) => channelMutation.mutate(e.currentTarget.checked)}
                  />
                  <Text size="xs" c="dimmed">
                    When disabled (default), only official releases are checked and installed. When enabled, pre-releases are also checked.
                  </Text>
                </Stack>

                <Text size="xs" c="dimmed">
                  Target release: {status.latestVersion ? `v${status.latestVersion} (${status.currentRid ?? 'unsupported'})` : 'Unknown'} | Recovery
                  bundle: {status.latestRecoveryBundleName ?? 'None'}
                </Text>

                {status.updateBlockedReason && (
                  <Alert color="ptbInfo" variant="light" icon={<Info size={16} />}>
                    {status.updateBlockedReason}
                  </Alert>
                )}
              </Stack>
            </Card>

            <ReleaseNotesCard status={status} actionBusy={actionBusy} onUpdate={() => setConfirm('update')} />

            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Stack gap={2}>
                  <Text fw={700}>Diagnostics</Text>
                  <Text size="xs" c="dimmed">
                    Download the newest all_*.log file to share for support.
                  </Text>
                </Stack>
                {status.latestLog ? (
                  <Group gap="sm">
                    <Button
                      variant="outline"
                      component="a"
                      href={LATEST_LOG_DOWNLOAD_URL}
                      download={status.latestLog.name}
                      leftSection={<Download size={15} />}
                    >
                      Download Latest Log
                    </Button>
                    <Text size="xs" c="dimmed">
                      {status.latestLog.name} ({formatBytes(status.latestLog.sizeBytes)}), updated{' '}
                      <RelativeTime value={status.latestLog.lastWriteUtc} span size="xs" />
                    </Text>
                  </Group>
                ) : (
                  <Text size="sm" c="dimmed">
                    No all_*.log files were found.
                  </Text>
                )}
              </Stack>
            </Card>

            <UpdaterLogCard />
          </>
        )}
      </Stack>

      <ConfirmDialog
        opened={confirm === 'update'}
        title="Start Update"
        message="This will download the update package, run a backup, create recovery data, and restart the app process. Continue?"
        confirmLabel="Start Update"
        confirmColor="ptbSecondary"
        pending={startMutation.isPending}
        onConfirm={() => startMutation.mutate()}
        onClose={() => setConfirm(null)}
      />
      <ConfirmDialog
        opened={confirm === 'recovery'}
        title="Restore Last Recovery"
        message="This will stop the app and restore files from the most recent recovery bundle. Continue?"
        confirmLabel="Restore"
        confirmColor="ptbWarning"
        pending={recoveryMutation.isPending}
        onConfirm={() => recoveryMutation.mutate()}
        onClose={() => setConfirm(null)}
      />
    </Container>
  );
}

interface ReleaseNotesCardProps {
  status: UpdateStatusDto;
  actionBusy: boolean;
  onUpdate: () => void;
}

const LEVEL_COLORS: Record<string, string | undefined> = { WRN: 'ptbWarning', ERR: 'ptbError' };

function runLabel(run: UpdaterRunDto) {
  const started = run.startedUtc ? new Date(run.startedUtc).toLocaleString() : 'Unknown start';
  const issues = run.errorCount + run.warningCount;
  return issues === 0 ? started : `${started} (${run.errorCount} errors, ${run.warningCount} warnings)`;
}

function UpdaterLogCard() {
  const logQuery = useQuery({ queryKey: UPDATER_LOG_KEY, queryFn: ({ signal }) => fetchUpdaterLog(signal) });
  const [selectedRun, setSelectedRun] = useState(0);
  const [issuesOnly, setIssuesOnly] = useState(false);

  const runs = logQuery.data?.runs ?? [];
  const run = runs[Math.min(selectedRun, runs.length - 1)];
  const entries = run ? (issuesOnly ? run.entries.filter((e) => e.level !== 'INF') : run.entries) : [];

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group justify="space-between" align="flex-start">
          <Stack gap={2}>
            <Text fw={700}>Updater Log</Text>
            <Text size="xs" c="dimmed">
              What the updater did during recent updates, including files it could not remove.
            </Text>
          </Stack>
          <Button
            variant="subtle"
            size="xs"
            leftSection={<RefreshCw size={14} />}
            loading={logQuery.isFetching}
            onClick={() => void logQuery.refetch()}
          >
            Refresh
          </Button>
        </Group>

        {logQuery.isPending ? (
          <Skeleton height={120} />
        ) : logQuery.isError ? (
          <QueryErrorAlert title="Could not load the updater log" error={logQuery.error} onRetry={() => void logQuery.refetch()} />
        ) : !run ? (
          <Text size="sm" c="dimmed">
            No update has run yet.
          </Text>
        ) : (
          <>
            <Group gap="sm" align="flex-end">
              <NativeSelect
                label="Update run"
                value={String(runs.indexOf(run))}
                onChange={(e) => setSelectedRun(Number(e.currentTarget.value))}
                data={runs.map((r, i) => ({ value: String(i), label: runLabel(r) }))}
              />
              <Switch label="Only warnings and errors" checked={issuesOnly} onChange={(e) => setIssuesOnly(e.currentTarget.checked)} mb={6} />
            </Group>
            <Group gap="xs">
              <Badge color={run.errorCount > 0 ? 'ptbError' : 'ptbSuccess'} variant="light">
                {run.errorCount} errors
              </Badge>
              <Badge color={run.warningCount > 0 ? 'ptbWarning' : 'ptbSuccess'} variant="light">
                {run.warningCount} warnings
              </Badge>
            </Group>
            <ScrollArea.Autosize mah={320} type="auto">
              {entries.length === 0 ? (
                <Text size="sm" c="dimmed">
                  No warnings or errors in this run.
                </Text>
              ) : (
                <Stack gap={2} ff="monospace">
                  {entries.map((entry, i) => (
                    <Text key={i} size="xs" c={LEVEL_COLORS[entry.level]} style={{ whiteSpace: 'pre-wrap', wordBreak: 'break-word' }}>
                      {entry.timestampUtc ? new Date(entry.timestampUtc).toLocaleTimeString() : ''} {entry.level} {entry.message}
                    </Text>
                  ))}
                </Stack>
              )}
            </ScrollArea.Autosize>
          </>
        )}
      </Stack>
    </Card>
  );
}

function ReleaseNotesCard({ status, actionBusy, onUpdate }: ReleaseNotesCardProps) {
  const [search, setSearch] = useState('');
  const [selectedTag, setSelectedTag] = useState<string | null>(null);

  const term = search.trim().toLowerCase();
  const filtered = status.releases.filter(
    (r) =>
      (status.includePreviewReleases || !r.isPreRelease) &&
      (!term || r.tagName.toLowerCase().includes(term) || r.title.toLowerCase().includes(term) || r.bodyHtml.replace(/<[^>]*>/g, ' ').toLowerCase().includes(term))
  );
  const selected: ReleaseDto | undefined =
    filtered.find((r) => r.tagName === selectedTag) ?? filtered.find((r) => r.isLatest) ?? filtered[0];

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="md">
        <Group justify="space-between" align="flex-start" wrap="wrap">
          <Stack gap={2}>
            <Text fw={700}>Release Notes &amp; History</Text>
            <Text size="xs" c="dimmed">
              Browse release notes and changelogs for the latest and previous bot versions.
            </Text>
          </Stack>
          {status.releases.length > 0 && (
            <Text size="xs" c="dimmed">
              Showing {filtered.length} of {status.releases.length} releases
            </Text>
          )}
        </Group>

        {status.releases.length > 0 ? (
          <Grid gap="md">
            <Grid.Col span={{ base: 12, md: 4, lg: 3 }}>
              <Stack gap="xs">
                <TextInput
                  placeholder="Filter releases..."
                  aria-label="Filter releases"
                  leftSection={<Search size={14} />}
                  value={search}
                  onChange={(e) => setSearch(e.currentTarget.value)}
                />
                <ScrollArea.Autosize mah={520} type="auto">
                  {filtered.length === 0 ? (
                    <Text size="xs" c="dimmed" ta="center" py="md">
                      No releases match your filter.
                    </Text>
                  ) : (
                    filtered.map((r) => (
                      <NavLink
                        key={r.tagName}
                        component="button"
                        type="button"
                        active={selected?.tagName === r.tagName}
                        onClick={() => setSelectedTag(r.tagName)}
                        className="ptb-nav-link"
                        label={
                          <Group justify="space-between" gap="xs" wrap="nowrap">
                            <Text size="sm" fw={600}>
                              {r.tagName}
                            </Text>
                            <Text size="xs" c="dimmed">
                              {formatDate(r.publishedAt)}
                            </Text>
                          </Group>
                        }
                        description={<ReleaseBadges release={r} compact />}
                      />
                    ))
                  )}
                </ScrollArea.Autosize>
              </Stack>
            </Grid.Col>
            <Grid.Col span={{ base: 12, md: 8, lg: 9 }}>
              {selected ? (
                <Card withBorder padding="md">
                  <Stack gap="sm">
                    <Group justify="space-between" align="flex-start" wrap="wrap">
                      <Stack gap={2}>
                        <Group gap="xs">
                          <Title order={4}>{selected.title}</Title>
                          <ReleaseBadges release={selected} />
                        </Group>
                        {selected.publishedAt && (
                          <Text size="xs" c="dimmed">
                            Published {new Date(selected.publishedAt).toLocaleString()}
                          </Text>
                        )}
                      </Stack>
                      <Group gap="xs">
                        {selected.htmlUrl && (
                          <Button
                            size="xs"
                            variant="outline"
                            color="gray"
                            component="a"
                            href={selected.htmlUrl}
                            target="_blank"
                            rel="noreferrer"
                            leftSection={<ExternalLink size={13} />}
                          >
                            View on GitHub
                          </Button>
                        )}
                        {selected.isLatest && status.canUserInitiateUpdate && (
                          <Button size="xs" color="ptbSecondary" disabled={actionBusy} leftSection={<ArrowUpCircle size={13} />} onClick={onUpdate}>
                            Update to this version
                          </Button>
                        )}
                      </Group>
                    </Group>
                    <Divider />
                    {selected.bodyHtml ? (
                      <ScrollArea.Autosize mah={520} type="auto">
                        <MarkdownContent html={selected.bodyHtml} />
                      </ScrollArea.Autosize>
                    ) : (
                      <Text size="sm" c="dimmed" ta="center" py="lg">
                        No release notes were provided for this release.
                      </Text>
                    )}
                  </Stack>
                </Card>
              ) : (
                <Text size="sm" c="dimmed" ta="center" py="lg">
                  Select a release from the list to view its notes.
                </Text>
              )}
            </Grid.Col>
          </Grid>
        ) : status.latestReleaseNotesHtml ? (
          <Card withBorder padding="md">
            <Stack gap="xs">
              <Text fw={600} size="sm">
                Latest Release Notes (v{status.latestVersion})
              </Text>
              <MarkdownContent html={status.latestReleaseNotesHtml} />
            </Stack>
          </Card>
        ) : (
          <Alert color="gray" variant="light" icon={<Info size={16} />}>
            No release information has been downloaded yet. Click <strong>Check For Updates</strong> to fetch the latest release notes.
          </Alert>
        )}
      </Stack>
    </Card>
  );
}

function ReleaseBadges({ release, compact = false }: { release: ReleaseDto; compact?: boolean }) {
  if (!release.isCurrent && !release.isLatest && !release.isPreRelease) return null;
  return (
    <Group gap={4} mt={compact ? 4 : 0}>
      {release.isCurrent && (
        <Badge size="xs" color="ptbPrimary">
          {compact ? 'Current' : 'Installed Version'}
        </Badge>
      )}
      {release.isLatest && (
        <Badge size="xs" color="ptbSuccess">
          {compact ? 'Latest' : 'Target Latest'}
        </Badge>
      )}
      {release.isPreRelease && (
        <Badge size="xs" color="ptbWarning" variant="outline">
          Pre-release
        </Badge>
      )}
    </Group>
  );
}
