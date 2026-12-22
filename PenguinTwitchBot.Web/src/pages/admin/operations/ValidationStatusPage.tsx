import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Group,
  Paper,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
  UnstyledButton,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, Bug, CheckCircle2, Eye, EyeOff, Info, Lightbulb, OctagonAlert, Play, Search } from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import { ApiError } from '../../../api/client';
import {
  fetchValidationState,
  runValidation,
  setValidationIssueIgnored,
  type ValidationSeverity,
  type ValidationStatusIssueDto,
  type ValidationStatusResultDto,
} from '../../../api/operationsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { RelativeTime } from '../../../components/RelativeTime';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';
import { HelpButton } from '../../../components/help/HelpButton';

const QUERY_KEY = ['admin-validation'];
const RUNNING_POLL_MS = 2000;

const CATEGORY_LABELS: Record<string, string> = {
  Action: 'Actions',
  Trigger: 'Triggers',
  SubAction: 'Sub-actions',
  Command: 'Commands',
  Keyword: 'Keywords',
  Timer: 'Timers',
  Settings: 'Settings',
  Integration: 'Integrations',
  Overlay: 'Overlays',
  Fish: 'Fishing',
};

const SEVERITY_ORDER: Record<ValidationSeverity, number> = { Error: 0, Warning: 1, Info: 2 };
const SEVERITY_COLORS: Record<ValidationSeverity, string> = { Error: 'ptbError', Warning: 'ptbWarning', Info: 'ptbInfo' };

function categoryLabel(category: string) {
  return CATEGORY_LABELS[category] ?? category;
}

function severityLabel(severity: ValidationSeverity) {
  return severity === 'Info' ? 'Note' : severity;
}

function errorMessage(err: unknown) {
  return err instanceof Error ? err.message : 'Error';
}

export function filterIssues(
  issues: ValidationStatusIssueDto[],
  opts: { showIgnored: boolean; severity: ValidationSeverity | null; category: string; search: string }
): ValidationStatusIssueDto[] {
  const term = opts.search.trim().toLowerCase();
  return issues
    .filter((i) => opts.showIgnored || !i.ignored)
    .filter((i) => !opts.severity || i.severity === opts.severity)
    .filter((i) => !opts.category || i.entityType === opts.category)
    .filter(
      (i) =>
        !term ||
        i.message.toLowerCase().includes(term) ||
        i.entityName.toLowerCase().includes(term) ||
        (i.relatedActionName ?? '').toLowerCase().includes(term)
    )
    .sort(
      (a, b) =>
        Number(a.ignored) - Number(b.ignored) ||
        SEVERITY_ORDER[a.severity] - SEVERITY_ORDER[b.severity] ||
        categoryLabel(a.entityType).localeCompare(categoryLabel(b.entityType)) ||
        a.entityName.localeCompare(b.entityName, undefined, { sensitivity: 'base' })
    );
}

export function ValidationStatusPage() {
  return (
    <AdminAccessGuard>
      <ValidationStatusContent />
    </AdminAccessGuard>
  );
}

function ValidationStatusContent() {
  const queryClient = useQueryClient();
  const query = useQuery({
    queryKey: QUERY_KEY,
    queryFn: ({ signal }) => fetchValidationState(signal),
    refetchInterval: (q) => (q.state.data?.isRunning ? RUNNING_POLL_MS : false),
  });
  const result = query.data?.result ?? null;

  const runMutation = useMutation({
    mutationFn: async (quiet: boolean) => ({ quiet, next: await runValidation() }),
    onSuccess: ({ quiet, next }) => {
      queryClient.setQueryData(QUERY_KEY, { isRunning: false, result: next });
      if (quiet) return;
      const hasIssues = next.errorCount > 0 || next.warningCount > 0;
      notifications.show({
        title: 'Validation Finished',
        message: hasIssues
          ? `Validation finished: ${next.errorCount} error(s), ${next.warningCount} warning(s)`
          : 'Validation finished with no problems.',
        color: hasIssues ? 'ptbWarning' : 'ptbSuccess',
      });
    },
    onError: (err) => {
      if (err instanceof ApiError && err.status === 409) {
        notifications.show({ title: 'Validation Running', message: 'A validation run is already in progress.', color: 'ptbInfo' });
        void queryClient.invalidateQueries({ queryKey: QUERY_KEY });
        return;
      }
      notifications.show({ title: 'Validation Failed', message: `Error running validation: ${errorMessage(err)}`, color: 'ptbError' });
    },
  });

  const autoRan = useRef(false);
  const shouldAutoRun = query.isSuccess && !query.data.result && !query.data.isRunning;
  useEffect(() => {
    if (shouldAutoRun && !autoRan.current) {
      autoRan.current = true;
      runMutation.mutate(true);
    }
  }, [shouldAutoRun, runMutation]);

  const running = runMutation.isPending || Boolean(query.data?.isRunning);

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <Stack gap={2}>
            <Group gap="xs">
              <Bug size={26} color="var(--ptb-primary)" />
              <Title order={2}>Validation Status</Title>
              <HelpButton topic="validation-status" />
            </Group>
            <Text size="xs" c="dimmed">
              Checks your actions, triggers, commands, timers, OBS connections and point settings for things that will not work as
              intended.
            </Text>
          </Stack>
          <Group gap="sm">
            {result && (
              <Text size="xs" c="dimmed">
                Last run <RelativeTime span size="xs" value={result.validationDateUtc} />
              </Text>
            )}
            <Button leftSection={<Play size={14} />} loading={running} onClick={() => runMutation.mutate(false)}>
              {result ? 'Run Again' : 'Run Validation'}
            </Button>
          </Group>
        </Group>

        {query.isLoading ? (
          <Skeleton height={240} />
        ) : query.isError && !query.data ? (
          <QueryErrorAlert title="Could not load validation results" error={query.error} onRetry={() => void query.refetch()} />
        ) : !result ? (
          <Paper withBorder p="xl" ta="center" className="ptb-surface">
            <Text c="dimmed">{running ? 'Checking your configuration...' : 'Run a validation to see results.'}</Text>
          </Paper>
        ) : (
          <ValidationResults result={result} />
        )}
      </Stack>
    </Container>
  );
}

function ValidationResults({ result }: { result: ValidationStatusResultDto }) {
  const queryClient = useQueryClient();
  const [severity, setSeverity] = useState<ValidationSeverity | null>(null);
  const [category, setCategory] = useState('');
  const [search, setSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(search, 200);
  const [showIgnored, setShowIgnored] = useState(false);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);

  const ignoreMutation = useMutation({
    mutationFn: (vars: { issue: ValidationStatusIssueDto; ignored: boolean }) => setValidationIssueIgnored(vars.issue.key, vars.ignored),
    onSuccess: (_, vars) => {
      queryClient.setQueryData<{ isRunning: boolean; result: ValidationStatusResultDto | null }>(QUERY_KEY, (prev) => {
        if (!prev?.result) return prev;
        const issues = prev.result.issues.map((i) => (i.key === vars.issue.key ? { ...i, ignored: vars.ignored } : i));
        const active = issues.filter((i) => !i.ignored);
        return {
          ...prev,
          result: {
            ...prev.result,
            issues,
            errorCount: active.filter((i) => i.severity === 'Error').length,
            warningCount: active.filter((i) => i.severity === 'Warning').length,
            infoCount: active.filter((i) => i.severity === 'Info').length,
            ignoredCount: issues.length - active.length,
          },
        };
      });
      notifications.show({
        title: vars.ignored ? 'Issue Hidden' : 'Issue Restored',
        message: vars.ignored ? 'Issue hidden. It no longer counts as a problem.' : 'Issue restored.',
        color: 'ptbInfo',
      });
    },
    onError: (err) => {
      notifications.show({ title: 'Update Failed', message: `Could not update the issue: ${errorMessage(err)}`, color: 'ptbError' });
      if (err instanceof ApiError && err.status === 404) void queryClient.invalidateQueries({ queryKey: QUERY_KEY });
    },
  });

  const categories = useMemo(
    () => [...new Set(result.issues.map((i) => i.entityType))].sort((a, b) => categoryLabel(a).localeCompare(categoryLabel(b))),
    [result.issues]
  );
  const filtered = useMemo(
    () => filterIssues(result.issues, { showIgnored, severity, category, search: debouncedSearch }),
    [result.issues, showIgnored, severity, category, debouncedSearch]
  );
  const lastPage = Math.max(1, Math.ceil(filtered.length / pageSize));
  const currentPage = Math.min(page, lastPage);
  const pageItems = filtered.slice((currentPage - 1) * pageSize, currentPage * pageSize);
  const filtersActive = severity !== null || category !== '' || search.trim() !== '';

  const status =
    result.errorCount > 0
      ? {
          color: 'ptbError',
          icon: <OctagonAlert size={18} />,
          title: 'Some things need fixing',
          detail: `${result.errorCount} error(s) will stop something from working. Start with the red rows below.`,
        }
      : result.warningCount > 0
        ? {
            color: 'ptbWarning',
            icon: <AlertTriangle size={18} />,
            title: 'Mostly good, a few things to look at',
            detail: `${result.warningCount} warning(s) found. Nothing is broken, but they may not behave as you expect.`,
          }
        : {
            color: 'ptbSuccess',
            icon: <CheckCircle2 size={18} />,
            title: 'Everything looks good',
            detail: 'No problems found. Notes below are only for your information.',
          };

  const tiles: { severity: ValidationSeverity | null; count: number; label: string; hint: string; color: string; icon: React.ReactNode }[] = [
    { severity: 'Error', count: result.errorCount, label: 'Errors', hint: 'Will break something', color: 'ptbError', icon: <OctagonAlert size={22} /> },
    { severity: 'Warning', count: result.warningCount, label: 'Warnings', hint: 'Probably not what you want', color: 'ptbWarning', icon: <AlertTriangle size={22} /> },
    { severity: 'Info', count: result.infoCount, label: 'Notes', hint: 'Good to know', color: 'ptbInfo', icon: <Info size={22} /> },
    { severity: null, count: result.ignoredCount, label: 'Ignored', hint: 'Hidden by you', color: 'gray', icon: <EyeOff size={22} /> },
  ];

  const resetPage = () => setPage(1);

  return (
    <Stack gap="md">
      <Alert color={status.color} variant="filled" icon={status.icon} title={status.title}>
        {status.detail}
      </Alert>

      <SimpleGrid cols={{ base: 2, md: 4 }} spacing="md">
        {tiles.map((t) => {
          const active = t.severity !== null && severity === t.severity;
          const content = (
            <Paper
              p="sm"
              radius="md"
              withBorder
              style={{
                borderColor: active ? `var(--mantine-color-${t.color}-6)` : undefined,
                borderWidth: active ? 2 : undefined,
              }}
            >
              <Group justify="space-between" wrap="nowrap">
                <div>
                  <Text fz={28} fw={700} c={t.color}>{t.count}</Text>
                  <Text size="sm" fw={600}>{t.label}</Text>
                  <Text size="xs" c="dimmed">{t.hint}</Text>
                </div>
                <Text c={t.color}>{t.icon}</Text>
              </Group>
            </Paper>
          );
          return t.severity ? (
            <UnstyledButton
              key={t.label}
              aria-pressed={active}
              aria-label={`Filter ${t.label}`}
              onClick={() => {
                setSeverity(active ? null : t.severity);
                resetPage();
              }}
            >
              {content}
            </UnstyledButton>
          ) : (
            <div key={t.label}>{content}</div>
          );
        })}
      </SimpleGrid>

      {Object.keys(result.stats).length > 0 && (
        <Group gap={6} wrap="wrap">
          <Text size="xs" c="dimmed">Checked:</Text>
          {Object.entries(result.stats)
            .sort(([a], [b]) => a.localeCompare(b))
            .map(([key, value]) => (
              <Badge key={key} size="sm" variant="outline" color="gray">
                {value.toLocaleString()} {key.toLowerCase()}
              </Badge>
            ))}
        </Group>
      )}

      {result.issues.length > 0 && (
        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="md">
            <Group gap="sm" wrap="wrap" align="flex-end">
              <TextInput
                size="xs"
                w={260}
                placeholder="Search issues"
                aria-label="Search issues"
                leftSection={<Search size={14} />}
                value={search}
                onChange={(e) => {
                  setSearch(e.currentTarget.value);
                  resetPage();
                }}
              />
              <Select
                size="xs"
                w={220}
                aria-label="Category"
                data={[
                  { value: '', label: 'All categories' },
                  ...categories.map((c) => ({
                    value: c,
                    label: `${categoryLabel(c)} (${result.issues.filter((i) => i.entityType === c && (showIgnored || !i.ignored)).length})`,
                  })),
                ]}
                value={category}
                allowDeselect={false}
                onChange={(v) => {
                  setCategory(v ?? '');
                  resetPage();
                }}
              />
              <Switch
                label="Show ignored"
                checked={showIgnored}
                onChange={(e) => {
                  setShowIgnored(e.currentTarget.checked);
                  resetPage();
                }}
              />
              {filtersActive && (
                <Button
                  size="xs"
                  variant="subtle"
                  onClick={() => {
                    setSeverity(null);
                    setCategory('');
                    setSearch('');
                    resetPage();
                  }}
                >
                  Clear filters
                </Button>
              )}
            </Group>

            {filtered.length === 0 ? (
              <Text size="sm" c="dimmed" ta="center" py="md">No issues match the current filters.</Text>
            ) : (
              <>
                <Table.ScrollContainer minWidth={860}>
                  <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <Table.Th w={110}>Severity</Table.Th>
                        <Table.Th w={140}>Category</Table.Th>
                        <Table.Th>Item</Table.Th>
                        <Table.Th>Problem</Table.Th>
                        <Table.Th w={140} ta="right">Actions</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {pageItems.map((issue) => {
                        const pending = ignoreMutation.isPending && ignoreMutation.variables?.issue.key === issue.key;
                        return (
                          <Table.Tr key={issue.key} style={{ opacity: issue.ignored ? 0.6 : 1 }}>
                            <Table.Td>
                              <Badge size="sm" color={SEVERITY_COLORS[issue.severity] ?? 'gray'}>{severityLabel(issue.severity)}</Badge>
                            </Table.Td>
                            <Table.Td><Text size="sm">{categoryLabel(issue.entityType)}</Text></Table.Td>
                            <Table.Td>
                              <Text size="sm">{issue.entityName}</Text>
                              {issue.relatedActionName && <Text size="xs" c="dimmed">in {issue.relatedActionName}</Text>}
                            </Table.Td>
                            <Table.Td>
                              <Text size="sm">{issue.message}</Text>
                              {issue.suggestion && (
                                <Group gap={4} wrap="nowrap" align="flex-start">
                                  <Lightbulb size={13} color="var(--mantine-color-ptbInfo-6)" style={{ flexShrink: 0, marginTop: 2 }} />
                                  <Text size="xs" c="ptbInfo">{issue.suggestion}</Text>
                                </Group>
                              )}
                            </Table.Td>
                            <Table.Td>
                              <Group gap={4} justify="flex-end" wrap="nowrap">
                                {issue.link && (
                                  <Button size="xs" variant="outline" component="a" href={issue.link}>
                                    Fix
                                  </Button>
                                )}
                                <Tooltip label={issue.ignored ? 'Count this issue again' : 'Hide this issue. It will not count as a problem.'}>
                                  <ActionIcon
                                    size="sm"
                                    variant="subtle"
                                    loading={pending}
                                    disabled={ignoreMutation.isPending && !pending}
                                    onClick={() => ignoreMutation.mutate({ issue, ignored: !issue.ignored })}
                                    aria-label={issue.ignored ? `Restore ${issue.entityName}` : `Ignore ${issue.entityName}`}
                                  >
                                    {issue.ignored ? <Eye size={15} /> : <EyeOff size={15} />}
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
                <TablePaginationFooter
                  page={currentPage}
                  pageSize={pageSize}
                  totalCount={filtered.length}
                  onPageChange={setPage}
                  onPageSizeChange={(size) => {
                    setPageSize(size);
                    resetPage();
                  }}
                />
              </>
            )}
          </Stack>
        </Card>
      )}
    </Stack>
  );
}
