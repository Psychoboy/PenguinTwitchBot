import {
  Accordion,
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Group,
  Modal,
  NumberInput,
  Paper,
  Select,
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
import { AlertCircle, Download, FlaskConical, Gift, RefreshCw, RotateCcw, Save } from 'lucide-react';
import { useState } from 'react';
import {
  fetchGiveawayAdminSettings,
  resetGiveaway,
  runGiveawayFairnessReport,
  saveGiveawayEntrySettings,
  saveGiveawayMarkdownSection,
  saveGiveawayMonteCarlo,
  saveGiveawayPrize,
  type GiveawayFairnessReportDto,
} from '../../../api/liveToolsApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { MarkdownEditor } from '../../../components/MarkdownEditor';
import { MediaUrlPicker } from '../../../components/MediaUrlPicker';
import { HelpButton } from '../../../components/help/HelpButton';

const PASSIVE_VARIABLES = [
  { token: '{PointType}', desc: "Name of the giveaway's point type" },
  { token: '{Interval}', desc: 'Passive payout interval in minutes' },
  { token: '{AllViewers}', desc: 'Base passive points awarded to all viewers in chat' },
  { token: '{ActiveViewers}', desc: 'Extra passive points awarded to active chatters' },
  { token: '{Subscribers}', desc: 'Extra passive points awarded to subscribers' },
  { token: '{ActiveTotal}', desc: 'Total per interval for active chatters' },
  { token: '{SubTotal}', desc: 'Total per interval for subscribers' },
  { token: '{AllViewersPerHour}', desc: 'Hourly points for lurkers' },
  { token: '{ActiveTotalPerHour}', desc: 'Hourly points for active chatters' },
  { token: '{SubTotalPerHour}', desc: 'Hourly points for subscribers' },
  { token: '{PointsPerEntry}', desc: 'Points required per 1 giveaway entry' },
];

function downloadReportCsv(report: GiveawayFairnessReportDto): void {
  const esc = (v: string) => `"${v.replace(/"/g, '""')}"`;
  const lines = [
    'GeneratedAtUtc,Iterations,TotalTickets,MaxAbsoluteDeltaPercent',
    `${esc(report.generatedAtUtc)},${report.iterations},${report.totalTickets},${report.maxAbsoluteDeltaPercent.toFixed(4)}`,
    '',
    'Username,Tickets,ExpectedPercent,ObservedPercent,AbsoluteDeltaPercent',
    ...report.results.map(
      (r) =>
        `${esc(r.username)},${r.tickets},${r.expectedPercent.toFixed(4)},${r.observedPercent.toFixed(4)},${r.absoluteDeltaPercent.toFixed(4)}`
    ),
  ];
  const blob = new Blob([lines.join('\n')], { type: 'text/csv;charset=utf-8;' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = `GiveawayFairness_${report.generatedAtUtc.replace(/[^0-9]/g, '').slice(0, 14)}.csv`;
  a.click();
  URL.revokeObjectURL(url);
}

export function GiveawaySettingsPage() {
  return (
    <AdminAccessGuard>
      <GiveawaySettingsContent />
    </AdminAccessGuard>
  );
}

function GiveawaySettingsContent() {
  const queryClient = useQueryClient();
  const [confirmResetOpen, setConfirmResetOpen] = useState(false);
  const [iterations, setIterations] = useState(100000);
  const [draft, setDraft] = useState<Partial<{
    prize: string;
    imageUrl: string;
    prizeTier: string;
    prizeAdditionalDetails: string;
    pointsPerEntry: number;
    selectedPointTypeId: string | null;
    rules: string;
    cooldowns: string;
    terms: string;
    passiveEarnings: string;
    monteCarloEnabled: boolean;
  }>>({});

  const query = useQuery({
    queryKey: ['giveaway-admin-settings'],
    queryFn: ({ signal }) => fetchGiveawayAdminSettings(signal),
  });

  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['giveaway-admin-settings'] });

  const savePrizeMutation = useMutation({
    mutationFn: () =>
      saveGiveawayPrize({
        prize,
        imageUrl,
        prizeTier,
        prizeAdditionalDetails,
      }),
    onSuccess: () => {
      notifications.show({ title: 'Saved', message: 'Giveaway prize details saved.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const saveEntryMutation = useMutation({
    mutationFn: () =>
      saveGiveawayEntrySettings({
        pointsPerEntry,
        pointTypeId: selectedPointTypeId,
      }),
    onSuccess: () => {
      notifications.show({ title: 'Saved', message: 'Entry settings saved.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const saveSectionMutation = useMutation({
    mutationFn: ({ section, content }: { section: 'rules' | 'cooldowns' | 'terms' | 'passive-earnings'; content: string }) =>
      saveGiveawayMarkdownSection(section, content),
    onSuccess: (_data, vars) => {
      notifications.show({ title: 'Saved', message: `Saved ${vars.section.replace('-', ' ')}.`, color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const saveMcMutation = useMutation({
    mutationFn: () => saveGiveawayMonteCarlo(monteCarloEnabled),
    onSuccess: (res) => {
      notifications.show({
        title: 'Diagnostics Saved',
        message: `Fairness diagnostics auto-generation is ${res.enabled ? 'ON' : 'OFF'}.`,
        color: 'ptbSuccess',
      });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const runMcMutation = useMutation({
    mutationFn: () => runGiveawayFairnessReport(iterations),
    onSuccess: (report) => {
      notifications.show({
        title: 'Report Generated',
        message: `Monte Carlo report generated (max delta ${report.maxAbsoluteDeltaPercent.toFixed(3)}%).`,
        color: 'ptbSuccess',
      });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Report Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbWarning' }),
  });

  const resetMutation = useMutation({
    mutationFn: () => resetGiveaway(true),
    onSuccess: () => {
      setConfirmResetOpen(false);
      setDraft({});
      notifications.show({ title: 'Reset', message: 'Database backed up and giveaway reset.', color: 'ptbInfo' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Reset Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  if (query.isLoading) {
    return (
      <Container fluid py="md">
        <Skeleton height={360} />
      </Container>
    );
  }

  if (query.isError || !query.data) {
    return (
      <Container fluid py="md">
        <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load giveaway settings">
          {query.error instanceof Error ? query.error.message : 'Unexpected error'}
        </Alert>
      </Container>
    );
  }

  const s = query.data;
  const prize = draft.prize ?? s.prize;
  const imageUrl = draft.imageUrl ?? s.imageUrl ?? '';
  const prizeTier = draft.prizeTier ?? s.prizeTier ?? '';
  const prizeAdditionalDetails = draft.prizeAdditionalDetails ?? s.prizeAdditionalDetails ?? '';
  const pointsPerEntry = draft.pointsPerEntry ?? s.pointsPerEntry;
  const selectedPointTypeId = draft.selectedPointTypeId !== undefined ? draft.selectedPointTypeId : (s.selectedPointTypeId ?? null);
  const rules = draft.rules ?? s.rules;
  const cooldowns = draft.cooldowns ?? s.cooldowns;
  const terms = draft.terms ?? s.terms;
  const passiveEarnings = draft.passiveEarnings ?? s.passiveEarnings;
  const monteCarloEnabled = draft.monteCarloEnabled ?? s.monteCarloEnabled;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Stack gap={2}>
          <Group gap="xs">
            <Gift size={26} color="var(--ptb-primary)" />
            <Title order={2}>Giveaway Settings</Title>
            <HelpButton topic="giveaway-settings" />
          </Group>
          <Text size="xs" c="dimmed">
            Configure current prize details, entry ticket costs, point currency, rules, and fairness diagnostics.
          </Text>
        </Stack>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Title order={5}>Current Giveaway</Title>
            <TextInput
              label="Prize"
              required
              value={prize}
              onChange={(e) => {
                const next = e.currentTarget.value;
                setDraft((d) => ({ ...d, prize: next }));
              }}
            />
            <MediaUrlPicker
              label="Prize Image URL"
              value={imageUrl}
              onChange={(val) => setDraft((d) => ({ ...d, imageUrl: val }))}
              helperText="Direct image URL or upload prize artwork/photo."
            />
            <TextInput
              label="Prize Tier"
              value={prizeTier}
              onChange={(e) => {
                const next = e.currentTarget.value;
                setDraft((d) => ({ ...d, prizeTier: next }));
              }}
            />
            <MarkdownEditor
              label="Additional Details"
              value={prizeAdditionalDetails}
              onChange={(val) => setDraft((d) => ({ ...d, prizeAdditionalDetails: val }))}
              minRows={4}
              helperText="Supports GitHub Markdown, SVG icons, and Alert callouts."
            />
            <Group gap="xs">
              <Button leftSection={<Save size={14} />} loading={savePrizeMutation.isPending} onClick={() => savePrizeMutation.mutate()}>
                Save
              </Button>
              <Button color="ptbError" leftSection={<RotateCcw size={14} />} onClick={() => setConfirmResetOpen(true)}>
                Reset Giveaway
              </Button>
            </Group>
          </Stack>
        </Card>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Title order={5}>Entry Settings</Title>
            <Select
              label="Point Type"
              description="Which point currency viewers spend to enter this giveaway."
              data={s.availablePointTypes.map((pt) => ({ value: pt.id, label: pt.name }))}
              value={selectedPointTypeId}
              onChange={(val) => setDraft((d) => ({ ...d, selectedPointTypeId: val }))}
            />
            <NumberInput
              label="Points Per Entry"
              min={1}
              allowDecimal={false}
              description={`With ${pointsPerEntry} point(s) per entry, 500 points = ${Math.floor(500 / Math.max(1, pointsPerEntry))} entry(ies).`}
              value={pointsPerEntry}
              onChange={(v) => setDraft((d) => ({ ...d, pointsPerEntry: typeof v === 'number' && v >= 1 ? Math.trunc(v) : 1 }))}
            />
            <Group>
              <Button leftSection={<Save size={14} />} loading={saveEntryMutation.isPending} onClick={() => saveEntryMutation.mutate()}>
                Save Entry Settings
              </Button>
            </Group>
          </Stack>
        </Card>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Title order={5}>Giveaway Rules</Title>
            <MarkdownEditor label="Rules" value={rules} onChange={(val) => setDraft((d) => ({ ...d, rules: val }))} minRows={5} />
            <Group>
              <Button leftSection={<Save size={14} />} loading={saveSectionMutation.isPending} onClick={() => saveSectionMutation.mutate({ section: 'rules', content: rules })}>
                Save Rules
              </Button>
            </Group>
          </Stack>
        </Card>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Title order={5}>Prize Tiers & Cooldowns</Title>
            <MarkdownEditor label="Cooldowns & Tiers" value={cooldowns} onChange={(val) => setDraft((d) => ({ ...d, cooldowns: val }))} minRows={6} />
            <Group>
              <Button leftSection={<Save size={14} />} loading={saveSectionMutation.isPending} onClick={() => saveSectionMutation.mutate({ section: 'cooldowns', content: cooldowns })}>
                Save Cooldowns
              </Button>
            </Group>
          </Stack>
        </Card>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Title order={5}>Terms & Conditions</Title>
            <MarkdownEditor label="Terms & Conditions" value={terms} onChange={(val) => setDraft((d) => ({ ...d, terms: val }))} minRows={6} />
            <Group>
              <Button leftSection={<Save size={14} />} loading={saveSectionMutation.isPending} onClick={() => saveSectionMutation.mutate({ section: 'terms', content: terms })}>
                Save Terms
              </Button>
            </Group>
          </Stack>
        </Card>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Title order={5}>Passive Earnings</Title>
            <MarkdownEditor
              label="Passive Earnings"
              value={passiveEarnings}
              onChange={(val) => setDraft((d) => ({ ...d, passiveEarnings: val }))}
              minRows={6}
              pointTypeId={selectedPointTypeId}
              pointsPerEntry={pointsPerEntry}
              helperText="Leave empty to hide on viewer page. Click a variable below to append it."
            />
            <Paper withBorder p="xs">
              <Stack gap={6}>
                <Text size="xs" fw={600} c="dimmed">Dynamic Variables (click to insert):</Text>
                <Group gap={6} wrap="wrap">
                  {PASSIVE_VARIABLES.map((v) => (
                    <Tooltip key={v.token} label={v.desc}>
                      <Badge
                        variant="outline"
                        color="ptbInfo"
                        style={{ cursor: 'pointer' }}
                        onClick={() => setDraft((d) => ({ ...d, passiveEarnings: `${passiveEarnings}${v.token}` }))}
                      >
                        {v.token}
                      </Badge>
                    </Tooltip>
                  ))}
                </Group>
              </Stack>
            </Paper>
            <Group>
              <Button leftSection={<Save size={14} />} loading={saveSectionMutation.isPending} onClick={() => saveSectionMutation.mutate({ section: 'passive-earnings', content: passiveEarnings })}>
                Save Passive Earnings
              </Button>
            </Group>
          </Stack>
        </Card>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Title order={5}>Fairness Diagnostics</Title>
            <Switch
              checked={monteCarloEnabled}
              onChange={(e) => {
                const checked = e.currentTarget.checked;
                setDraft((d) => ({ ...d, monteCarloEnabled: checked }));
              }}
              label="Enable Monte Carlo report generation on Close"
            />
            <NumberInput
              label="Iterations"
              min={1000}
              max={2000000}
              allowDecimal={false}
              value={iterations}
              onChange={(v) => setIterations(typeof v === 'number' ? Math.trunc(v) : 100000)}
              w={240}
            />
            <Group gap="xs" wrap="wrap">
              <Button leftSection={<Save size={14} />} loading={saveMcMutation.isPending} onClick={() => saveMcMutation.mutate()}>
                Save Diagnostics Settings
              </Button>
              <Button variant="outline" color="ptbInfo" leftSection={<FlaskConical size={14} />} loading={runMcMutation.isPending} onClick={() => runMcMutation.mutate()}>
                Run Report Now
              </Button>
              <Button variant="subtle" leftSection={<RefreshCw size={14} />} onClick={() => void query.refetch()}>
                Refresh Reports
              </Button>
              {s.monteCarloReports.length > 0 && (
                <Button variant="subtle" color="ptbSecondary" leftSection={<Download size={14} />} onClick={() => downloadReportCsv(s.monteCarloReports[0])}>
                  Export Latest CSV
                </Button>
              )}
            </Group>

            {s.monteCarloReports.length === 0 ? (
              <Alert color="ptbInfo">No Monte Carlo fairness reports yet.</Alert>
            ) : (
              <Accordion variant="contained" multiple>
                {s.monteCarloReports.map((report, idx) => (
                  <Accordion.Item key={`${report.generatedAtUtc}-${idx}`} value={`${idx}`}>
                    <Accordion.Control>
                      <Text size="xs">
                        {new Date(report.generatedAtUtc).toLocaleString()} | {report.iterations.toLocaleString()} iterations | max delta {report.maxAbsoluteDeltaPercent.toFixed(3)}%
                      </Text>
                    </Accordion.Control>
                    <Accordion.Panel>
                      <Stack gap="xs">
                        <Group justify="space-between">
                          <Text size="xs"><strong>Total Tickets:</strong> {report.totalTickets}</Text>
                          <Button size="compact-xs" variant="subtle" leftSection={<Download size={12} />} onClick={() => downloadReportCsv(report)}>
                            Export CSV
                          </Button>
                        </Group>
                        <Table.ScrollContainer minWidth={480}>
                          <Table striped verticalSpacing="xs" className="ptb-table">
                            <Table.Thead>
                              <Table.Tr>
                                <Table.Th>User</Table.Th>
                                <Table.Th>Tickets</Table.Th>
                                <Table.Th>Expected %</Table.Th>
                                <Table.Th>Observed %</Table.Th>
                                <Table.Th>Abs Delta %</Table.Th>
                              </Table.Tr>
                            </Table.Thead>
                            <Table.Tbody>
                              {report.results.map((r) => (
                                <Table.Tr key={r.username}>
                                  <Table.Td><Text size="xs">{r.username}</Text></Table.Td>
                                  <Table.Td><Text size="xs">{r.tickets}</Text></Table.Td>
                                  <Table.Td><Text size="xs">{r.expectedPercent.toFixed(4)}</Text></Table.Td>
                                  <Table.Td><Text size="xs">{r.observedPercent.toFixed(4)}</Text></Table.Td>
                                  <Table.Td><Text size="xs">{r.absoluteDeltaPercent.toFixed(4)}</Text></Table.Td>
                                </Table.Tr>
                              ))}
                            </Table.Tbody>
                          </Table>
                        </Table.ScrollContainer>
                      </Stack>
                    </Accordion.Panel>
                  </Accordion.Item>
                ))}
              </Accordion>
            )}
          </Stack>
        </Card>
      </Stack>

      <Modal opened={confirmResetOpen} onClose={() => setConfirmResetOpen(false)} title="Backup & Reset Giveaway" centered>
        <Stack gap="md">
          <Text size="sm">
            This will create a database backup, reset the current giveaway, clear all giveaway ticket entries, and delete all viewer balances for{' '}
            <strong>
              {s.availablePointTypes.find((pt) => pt.id === selectedPointTypeId)?.name ?? 'the selected giveaway currency'}
            </strong>
            , including balances shared with other games.
          </Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setConfirmResetOpen(false)}>Cancel</Button>
            <Button color="ptbError" loading={resetMutation.isPending} onClick={() => resetMutation.mutate()}>
              Backup & Reset
            </Button>
          </Group>
        </Stack>
      </Modal>
    </Container>
  );
}
