import { Alert, Badge, Button, Card, Code, Grid, Group, NumberInput, Select, Skeleton, Stack, Switch, Table, Text, TextInput } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Info, RefreshCw, Save, Wand } from 'lucide-react';
import { useState } from 'react';
import {
  fetchScheduledJobs,
  refreshEmoteCache,
  saveScheduledJobs,
  type SaveScheduledJobRequest,
  type ScheduledJobDto,
} from '../../../api/appSettingsAdminApi';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { errorMessage } from './appSettingsShared';
import {
  buildCron,
  clampCronField,
  CRON_BUILDER_LIMITS,
  CRON_PATTERNS,
  cronShapeError,
  DAYS_OF_WEEK,
  DEFAULT_CRON_BUILDER,
  parseCron,
  type CronBuilderState,
  type CronPattern,
} from './cronBuilder';

const JOBS_KEY = ['admin-app-settings', 'jobs'];
const CRON_MAX_LENGTH = 120;

interface JobsDraft {
  jobs: SaveScheduledJobRequest[];
  rev: number;
}

function toRequests(jobs: ScheduledJobDto[]): SaveScheduledJobRequest[] {
  return jobs.map(({ name, enabled, cron, runOnStartup }) => ({ name, enabled, cron, runOnStartup }));
}

export function ScheduledJobsTab() {
  const queryClient = useQueryClient();
  const query = useQuery({ queryKey: JOBS_KEY, queryFn: ({ signal }) => fetchScheduledJobs(signal) });
  const catalog = query.data;
  const [draft, setDraft] = useState<JobsDraft | null>(null);
  const rows = draft?.jobs ?? (catalog ? toRequests(catalog) : null);

  const editJob = (name: string, patch: Partial<SaveScheduledJobRequest>) =>
    setDraft((current) => {
      const base = current ?? { jobs: rows!, rev: 0 };
      return { jobs: base.jobs.map((j) => (j.name === name ? { ...j, ...patch } : j)), rev: base.rev + 1 };
    });

  const saveMutation = useMutation({
    mutationFn: (vars: JobsDraft) => saveScheduledJobs(vars.jobs.map((j) => ({ ...j, cron: j.cron.trim() }))),
    onSuccess: (next, vars) => {
      queryClient.setQueryData<ScheduledJobDto[]>(JOBS_KEY, next);
      setDraft((current) => (current && current.rev === vars.rev ? null : current));
      notifications.show({
        title: 'Settings Saved',
        message: 'Scheduled job settings saved. Restart the bot to apply changes.',
        color: 'ptbSuccess',
      });
    },
    onError: (err) => notifications.show({ title: 'Save failed', message: errorMessage(err), color: 'ptbError' }),
  });

  const emoteMutation = useMutation({
    mutationFn: refreshEmoteCache,
    onSuccess: (result) =>
      notifications.show({ title: 'Emotes Refreshed', message: `Emote cache refreshed with ${result.count} emotes.`, color: 'ptbSuccess' }),
    onError: (err) => notifications.show({ title: 'Emote refresh failed', message: errorMessage(err), color: 'ptbError' }),
  });

  if (query.isLoading) return <Skeleton height={420} />;
  if (!catalog || !rows) {
    return <QueryErrorAlert title="Could not load scheduled jobs" error={query.error} onRetry={() => void query.refetch()} />;
  }

  const byName = new Map(catalog.map((j) => [j.name, j]));
  const hasErrors = rows.some((j) => cronShapeError(j.cron) !== null);

  return (
    <Stack gap="md">
      <Card withBorder className="ptb-surface" padding="md">
        <Stack gap="md">
          <Stack gap={2}>
            <Text fw={700}>Quartz Scheduled Tasks</Text>
            <Text size="xs" c="dimmed">
              Configure cron schedules, toggle jobs, and choose whether cleanups also run when the bot starts.
            </Text>
          </Stack>
          <Alert color="ptbInfo" variant="light" icon={<Info size={16} />}>
            Schedule changes take effect after the bot restarts.
          </Alert>
          <Table.ScrollContainer minWidth={760}>
            <Table striped verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Job</Table.Th>
                  <Table.Th>Enabled</Table.Th>
                  <Table.Th>Cron Schedule</Table.Th>
                  <Table.Th>Run On Startup</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {rows.map((job) => {
                  const meta = byName.get(job.name);
                  const label = meta?.label ?? job.name;
                  return (
                    <Table.Tr key={job.name}>
                      <Table.Td>
                        <Text size="sm" fw={600}>
                          {label}
                        </Text>
                        {meta?.note && (
                          <Text size="xs" c="dimmed">
                            {meta.note}
                          </Text>
                        )}
                      </Table.Td>
                      <Table.Td>
                        {meta?.isCore ? (
                          <Badge size="sm" variant="outline" color="ptbSuccess">
                            Always On
                          </Badge>
                        ) : (
                          <Switch
                            aria-label={`Enable ${label}`}
                            checked={job.enabled}
                            disabled={saveMutation.isPending}
                            onChange={(e) => editJob(job.name, { enabled: e.currentTarget.checked })}
                          />
                        )}
                      </Table.Td>
                      <Table.Td>
                        <TextInput
                          aria-label={`${label} cron`}
                          size="xs"
                          ff="monospace"
                          maxLength={CRON_MAX_LENGTH}
                          value={job.cron}
                          error={cronShapeError(job.cron)}
                          description={meta && job.cron.trim() !== meta.defaultCron ? `Default: ${meta.defaultCron}` : undefined}
                          disabled={saveMutation.isPending}
                          onChange={(e) => editJob(job.name, { cron: e.currentTarget.value })}
                        />
                      </Table.Td>
                      <Table.Td>
                        {meta?.supportsRunOnStartup ? (
                          <Switch
                            aria-label={`Run ${label} on startup`}
                            checked={job.runOnStartup}
                            disabled={saveMutation.isPending}
                            onChange={(e) => editJob(job.name, { runOnStartup: e.currentTarget.checked })}
                          />
                        ) : (
                          <Text size="sm" c="dimmed">
                            -
                          </Text>
                        )}
                      </Table.Td>
                    </Table.Tr>
                  );
                })}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
          <Group gap="sm">
            <Button
              leftSection={<Save size={15} />}
              disabled={!draft || hasErrors}
              loading={saveMutation.isPending}
              onClick={() => draft && saveMutation.mutate(draft)}
            >
              Save Scheduled Job Settings
            </Button>
            {draft && (
              <Button variant="subtle" color="gray" disabled={saveMutation.isPending} onClick={() => setDraft(null)}>
                Discard Changes
              </Button>
            )}
            <Button
              variant="outline"
              color="ptbSecondary"
              leftSection={<RefreshCw size={15} />}
              loading={emoteMutation.isPending}
              onClick={() => emoteMutation.mutate()}
            >
              Refresh Emote Cache Now
            </Button>
          </Group>
        </Stack>
      </Card>

      <CronBuilderCard
        jobs={rows}
        labels={byName}
        disabled={saveMutation.isPending}
        onApply={(name, cron) => {
          editJob(name, { cron });
          notifications.show({ title: 'Cron Applied', message: `Applied to ${byName.get(name)?.label ?? name}. Save to keep it.`, color: 'ptbInfo' });
        }}
      />
    </Stack>
  );
}

interface CronBuilderCardProps {
  jobs: SaveScheduledJobRequest[];
  labels: Map<string, ScheduledJobDto>;
  disabled: boolean;
  onApply: (name: string, cron: string) => void;
}

function CronBuilderCard({ jobs, labels, disabled, onApply }: CronBuilderCardProps) {
  const [target, setTarget] = useState<string | null>(null);
  const [state, setState] = useState<CronBuilderState>(DEFAULT_CRON_BUILDER);
  const output = buildCron(state);

  const chooseTarget = (name: string | null) => {
    setTarget(name);
    const job = jobs.find((j) => j.name === name);
    if (job) setState((prev) => parseCron(job.cron, prev));
  };

  const numberField = (field: keyof typeof CRON_BUILDER_LIMITS, label: string) => (
    <NumberInput
      label={label}
      min={CRON_BUILDER_LIMITS[field].min}
      max={CRON_BUILDER_LIMITS[field].max}
      allowDecimal={false}
      allowNegative={false}
      value={state[field]}
      onChange={(v) => typeof v === 'number' && setState((prev) => ({ ...prev, [field]: v }))}
      onBlur={() => setState((prev) => ({ ...prev, [field]: clampCronField(field, prev[field]) }))}
    />
  );

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="md">
        <Stack gap={2}>
          <Group gap="xs">
            <Wand size={18} color="var(--ptb-primary)" />
            <Text fw={700}>Cron Builder</Text>
          </Group>
          <Text size="xs" c="dimmed">
            Build a valid Quartz cron expression and apply it to a job above.
          </Text>
        </Stack>
        <Grid gap="md">
          <Grid.Col span={{ base: 12, md: 6 }}>
            <Select
              label="Target Job"
              placeholder="Choose a job"
              data={jobs.map((j) => ({ value: j.name, label: labels.get(j.name)?.label ?? j.name }))}
              value={target}
              allowDeselect={false}
              onChange={chooseTarget}
            />
          </Grid.Col>
          <Grid.Col span={{ base: 12, md: 6 }}>
            <Select
              label="Pattern"
              data={CRON_PATTERNS}
              value={state.pattern}
              allowDeselect={false}
              onChange={(v) => v && setState((prev) => ({ ...prev, pattern: v as CronPattern }))}
            />
          </Grid.Col>
          {state.pattern === 'every-n-minutes' && <Grid.Col span={12}>{numberField('intervalMinutes', 'Every (minutes)')}</Grid.Col>}
          {state.pattern === 'hourly' && <Grid.Col span={12}>{numberField('minute', 'Minute (0-59)')}</Grid.Col>}
          {state.pattern === 'weekly' && (
            <Grid.Col span={{ base: 12, sm: 4 }}>
              <Select
                label="Day of Week"
                data={DAYS_OF_WEEK}
                value={state.dayOfWeek}
                allowDeselect={false}
                onChange={(v) => v && setState((prev) => ({ ...prev, dayOfWeek: v }))}
              />
            </Grid.Col>
          )}
          {state.pattern === 'monthly' && <Grid.Col span={{ base: 12, sm: 4 }}>{numberField('dayOfMonth', 'Day of Month (1-31)')}</Grid.Col>}
          {(state.pattern === 'daily' || state.pattern === 'weekly' || state.pattern === 'monthly') && (
            <>
              <Grid.Col span={{ base: 12, sm: state.pattern === 'daily' ? 6 : 4 }}>{numberField('hour', 'Hour (0-23)')}</Grid.Col>
              <Grid.Col span={{ base: 12, sm: state.pattern === 'daily' ? 6 : 4 }}>{numberField('minute', 'Minute (0-59)')}</Grid.Col>
            </>
          )}
        </Grid>
        <Group justify="space-between" wrap="wrap">
          <Group gap="xs">
            <Text size="sm" c="dimmed">
              Generated cron:
            </Text>
            <Code data-testid="generated-cron">{output}</Code>
          </Group>
          <Button color="ptbSecondary" disabled={!target || disabled} onClick={() => target && onApply(target, output)}>
            Apply to Job
          </Button>
        </Group>
      </Stack>
    </Card>
  );
}
