import {
  UnstyledButton,
  Alert,
  Badge,
  Button,
  Divider,
  Grid,
  Group,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Skeleton,
  Slider,
  Stack,
  Table,
  Tabs,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import {
  AlertCircle,
  ArrowRight,
  BarChart3,
  Check,
  Coins,
  Download,
  FlaskConical,
  RefreshCw,
  RotateCcw,
  Scale,
  Search,
  Trophy,
} from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import {
  applyFishingPricing,
  fetchFishingBalanceReport,
  previewFishingPricing,
  simulateFishingBalance,
  type BalanceSimulationResultDto,
  type BalanceSimulationScenarioDto,
  type FishingBalanceReportDto,
  type ItemEconomyAnalysisDto,
  type PricingPreviewResponseDto,
} from '../../../api/fishingToolsApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { HelpButton } from '../../../components/help/HelpButton';

type SortKey =
  | 'itemName'
  | 'equipmentSlot'
  | 'cost'
  | 'totalOperatingCostPerAttempt'
  | 'expectedGrossGoldBoostPerAttempt'
  | 'netValuePerAttempt'
  | 'paybackAttempts';

const RARITY_ORDER = ['Common', 'Uncommon', 'Rare', 'Epic', 'Legendary', 'Mythical'];

function ratingColor(rating: string): string {
  const lower = rating.toLowerCase();
  if (lower.includes('profitable') || lower.includes('great')) return 'ptbSuccess';
  if (lower.includes('good') || lower.includes('fair')) return 'ptbInfo';
  if (lower.includes('trophy') || lower.includes('quality') || lower.includes('specialist')) return 'grape';
  return 'ptbWarning';
}

function diagnosticColor(severity: number): string {
  if (severity === 2) return 'ptbError';
  if (severity === 1) return 'ptbWarning';
  if (severity === 3) return 'ptbSuccess';
  return 'ptbInfo';
}

function SortableTh({
  label,
  column,
  sortKey,
  sortAsc,
  onSort,
}: {
  label: string;
  column: SortKey;
  sortKey: SortKey;
  sortAsc: boolean;
  onSort: (key: SortKey) => void;
}) {
  const active = sortKey === column;
  return (
    <Table.Th aria-sort={active ? (sortAsc ? 'ascending' : 'descending') : 'none'}>
      <UnstyledButton onClick={() => onSort(column)} fz="inherit" fw="inherit">
        {label}
        {active ? (sortAsc ? ' \u25B2' : ' \u25BC') : ''}
      </UnstyledButton>
    </Table.Th>
  );
}

export function FishingBalanceAnalysisPage() {
  return (
    <AdminAccessGuard>
      <FishingBalanceAnalysisContent />
    </AdminAccessGuard>
  );
}

function FishingBalanceAnalysisContent() {
  const [startDate, setStartDate] = useState('');
  const [endDate, setEndDate] = useState('');
  const [report, setReport] = useState<FishingBalanceReportDto | null>(null);
  const [reportError, setReportError] = useState<string | null>(null);
  const [activeTab, setActiveTab] = useState<string | null>('overview');

  // Item Economy filter & sort
  const [itemSearch, setItemSearch] = useState('');
  const [sortKey, setSortKey] = useState<SortKey>('cost');
  const [sortAsc, setSortAsc] = useState(true);

  // Simulator state
  const [scenario, setScenario] = useState<BalanceSimulationScenarioDto>({
    lineSnapChance: 0.02,
    rodSnapChance: 0.0005,
    reelJamChance: 0.01,
    tackleBoxLostChance: 0.005,
    netBreakChance: 0.01,
    repairCostMultiplier: 0.25,
    attemptsPerSession: 30,
    streamsPerWeek: 3,
    selectedLoadoutTier: 'Mid',
  });
  const [simResult, setSimResult] = useState<BalanceSimulationResultDto | null>(null);

  // Dynamic Pricing state
  const [targetWeeks, setTargetWeeks] = useState('26');
  const [pricingPreview, setPricingPreview] = useState<PricingPreviewResponseDto | null>(null);

  const reportSeqRef = useRef(0);
  const simSeqRef = useRef(0);
  const pricingSeqRef = useRef(0);

  const simMutation = useMutation({
    mutationFn: (vars: { next: BalanceSimulationScenarioDto; seq: number }) =>
      simulateFishingBalance(vars.next),
    onSuccess: (res, vars) => {
      if (vars.seq !== simSeqRef.current) return;
      setSimResult(res);
    },
    onError: (err, vars) => {
      if (vars.seq !== simSeqRef.current) return;
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Simulation failed.',
      });
    },
  });

  const runSimulation = (next: BalanceSimulationScenarioDto) => {
    setScenario(next);
    simSeqRef.current += 1;
    simMutation.mutate({ next, seq: simSeqRef.current });
  };

  const reportMutation = useMutation({
    mutationFn: (vars: { start?: string | null; end?: string | null; seq: number }) =>
      fetchFishingBalanceReport({ startDate: vars.start, endDate: vars.end }),
    onSuccess: (res, vars) => {
      if (vars.seq !== reportSeqRef.current) return;
      setReport(res);
      setReportError(null);
      const initialScenario: BalanceSimulationScenarioDto = {
        lineSnapChance: res.settingsSnapshot.lineSnapChance,
        rodSnapChance: res.settingsSnapshot.rodSnapChance,
        reelJamChance: res.settingsSnapshot.reelJamChance,
        tackleBoxLostChance: res.settingsSnapshot.tackleBoxLostChance,
        netBreakChance: res.settingsSnapshot.netBreakChance,
        repairCostMultiplier: res.settingsSnapshot.repairCostMultiplier,
        attemptsPerSession:
          res.realEconomy.activeAttemptsPerSession > 0
            ? res.realEconomy.activeAttemptsPerSession
            : 30,
        streamsPerWeek:
          res.realEconomy.streamsPerWeek > 0 ? res.realEconomy.streamsPerWeek : 3,
        selectedLoadoutTier: 'Mid',
      };
      runSimulation(initialScenario);
    },
    onError: (err, vars) => {
      if (vars.seq !== reportSeqRef.current) return;
      const msg = err instanceof Error ? err.message : 'Failed to run balance analysis.';
      setReportError(msg);
      notifications.show({ color: 'ptbError', message: msg });
    },
  });

  const triggerAnalysis = () => {
    reportSeqRef.current += 1;
    reportMutation.mutate({
      start: startDate ? `${startDate}T00:00:00Z` : null,
      end: endDate ? `${endDate}T23:59:59Z` : null,
      seq: reportSeqRef.current,
    });
  };

  useEffect(() => {
    triggerAnalysis();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const previewPricingMutation = useMutation({
    mutationFn: ({ weeks }: { weeks: number; seq: number }) => previewFishingPricing(weeks),
    onSuccess: (res, vars) => {
      if (vars.seq === pricingSeqRef.current) setPricingPreview(res);
    },
    onError: (err, vars) => {
      if (vars.seq !== pricingSeqRef.current) return;
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to calculate recommended prices.',
      });
    },
  });

  const applyPricingMutation = useMutation({
    mutationFn: (updates: Record<string, number>) => applyFishingPricing(updates),
    onSuccess: (res) => {
      notifications.show({
        color: 'ptbSuccess',
        message: `Updated prices for ${res.updatedCount} item(s). Re-running analysis...`,
      });
      setPricingPreview(null);
      triggerAnalysis();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to apply recommended prices.',
      }),
  });

  const filteredItems = useMemo(() => {
    if (!report) return [];
    const q = itemSearch.trim().toLowerCase();
    const list = report.itemAnalysis.filter(
      (i) =>
        !q ||
        i.itemName.toLowerCase().includes(q) ||
        i.equipmentSlot.toLowerCase().includes(q) ||
        i.economicRating.toLowerCase().includes(q),
    );
    return [...list].sort((a, b) => {
      const av = a[sortKey];
      const bv = b[sortKey];
      if (typeof av === 'string' && typeof bv === 'string') {
        return sortAsc ? av.localeCompare(bv) : bv.localeCompare(av);
      }
      const an = typeof av === 'number' ? av : Number.POSITIVE_INFINITY;
      const bn = typeof bv === 'number' ? bv : Number.POSITIVE_INFINITY;
      return sortAsc ? an - bn : bn - an;
    });
  }, [report, itemSearch, sortKey, sortAsc]);

  const toggleSort = (key: SortKey) => {
    if (sortKey === key) setSortAsc((p) => !p);
    else {
      setSortKey(key);
      setSortAsc(true);
    }
  };

  const exportReportJson = () => {
    if (!report) return;
    const blob = new Blob([JSON.stringify(report, null, 2)], { type: 'application/json' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    const stamp = new Date().toISOString().replace(/[-:T]/g, '').slice(0, 15);
    a.download = `FishingBalanceReport_${stamp}.json`;
    a.click();
    URL.revokeObjectURL(url);
  };

  const bareHands = report?.projectedEconomy.tierEconomics.find(
    (t) => t.tierName.toLowerCase() === 'bare hands',
  );

  return (
    <Stack gap="md">
      <Group justify="space-between" align="center" wrap="wrap" gap="sm">
        <Group gap="sm">
          <BarChart3 size={26} color="var(--ptb-primary)" />
          <div>
            <Title order={3}>Fishing Balance &amp; Economy</Title>
            <Text size="xs" c="dimmed">
              Analyze observed catch telemetry, theoretical loadout ROI, accident sinks, and dynamic pricing.
            </Text>
          </div>
          <HelpButton topic="fishing-balance" />
        </Group>
        {report && (
          <Button
            size="xs"
            variant="outline"
            leftSection={<Download size={13} />}
            onClick={exportReportJson}
          >
            Export Report
          </Button>
        )}
      </Group>

      {/* Date Range & Trigger */}
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Group align="flex-end" gap="sm" wrap="wrap">
          <TextInput
            size="xs"
            type="date"
            label="Start Date (optional)"
            value={startDate}
            onChange={(e) => setStartDate(e.currentTarget.value)}
            w={170}
          />
          <TextInput
            size="xs"
            type="date"
            label="End Date (optional)"
            value={endDate}
            onChange={(e) => setEndDate(e.currentTarget.value)}
            w={170}
          />
          <Button
            size="xs"
            leftSection={<RefreshCw size={13} />}
            loading={reportMutation.isPending}
            disabled={reportMutation.isPending}
            onClick={triggerAnalysis}
          >
            Run Analysis
          </Button>
          {(startDate || endDate) && (
            <Button
              size="xs"
              variant="subtle"
              onClick={() => {
                setStartDate('');
                setEndDate('');
              }}
            >
              Clear Dates
            </Button>
          )}
          {report && (
            <Text size="xs" c="dimmed" ml="auto">
              Analyzed <b>{report.realEconomy.totalAttemptsRecorded.toLocaleString()}</b> attempts across{' '}
              <b>{report.realEconomy.uniqueFishers}</b> fishers. Source: {report.realEconomy.attemptDataSource}
            </Text>
          )}
        </Group>
      </Paper>

      {reportMutation.isPending && !report && <Skeleton height={320} />}

      {reportError && (
        <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Balance Analysis Failed">
          <Stack gap="xs">
            <Text size="sm">{reportError}</Text>
            {report && <Text size="sm">The report below is from the last successful analysis.</Text>}
            <Group>
              <Button size="xs" variant="light" onClick={triggerAnalysis}>
                Retry
              </Button>
            </Group>
          </Stack>
        </Alert>
      )}

      {report && (
        <Tabs value={activeTab} onChange={setActiveTab} keepMounted={false}>
          <Tabs.List mb="md">
            <Tabs.Tab value="overview" leftSection={<BarChart3 size={14} />}>
              Overview &amp; Health
            </Tabs.Tab>
            <Tabs.Tab value="variance" leftSection={<Scale size={14} />}>
              Theoretical vs Real
            </Tabs.Tab>
            <Tabs.Tab value="items" leftSection={<Coins size={14} />}>
              Item Economy &amp; ROI ({report.itemAnalysis.length})
            </Tabs.Tab>
            <Tabs.Tab value="simulator" leftSection={<FlaskConical size={14} />}>
              Simulator (Knobs)
            </Tabs.Tab>
            <Tabs.Tab value="pricing" leftSection={<Trophy size={14} />}>
              Dynamic Pricing
            </Tabs.Tab>
          </Tabs.List>

          {/* TAB 1: OVERVIEW & HEALTH */}
          <Tabs.Panel value="overview">
            <Stack gap="md">
              <SimpleGrid cols={{ base: 2, sm: 3, lg: 6 }} spacing="sm">
                <Paper withBorder p="sm" radius="sm" className="ptb-surface" ta="center">
                  <Text size="xs" c="dimmed">Gross Gold / Catch</Text>
                  <Text fw={700} size="lg">{report.realEconomy.averageGoldPerCatch.toFixed(1)}g</Text>
                  <Text size="10px" c="dimmed">Median: {report.realEconomy.medianGoldPerCatch.toFixed(1)}g</Text>
                </Paper>
                <Paper withBorder p="sm" radius="sm" className="ptb-surface" ta="center">
                  <Text size="xs" c="dimmed">Accident Sink / Cast</Text>
                  <Text fw={700} size="lg" c="ptbError">-{report.realEconomy.averageAccidentLossPerAttempt.toFixed(2)}g</Text>
                  <Text size="10px" c="dimmed">{report.realEconomy.totalAccidentsRecorded} incidents</Text>
                </Paper>
                <Paper withBorder p="sm" radius="sm" className="ptb-surface" ta="center">
                  <Text size="xs" c="dimmed">Durability Upkeep / Cast</Text>
                  <Text fw={700} size="lg" c="ptbWarning">-{report.realEconomy.averageDurabilityUpkeepPerAttempt.toFixed(2)}g</Text>
                  <Text size="10px" c="dimmed">
                    {report.realEconomy.totalRepairsRecorded > 0
                      ? `${report.realEconomy.totalRepairsRecorded} repairs (${report.realEconomy.totalGoldSpentOnRepairs.toLocaleString()}g)`
                      : report.settingsSnapshot.repairCostMultiplier > 0
                        ? `Rate: ${report.settingsSnapshot.repairCostMultiplier.toFixed(2)}x`
                        : 'Permaloss'}
                  </Text>
                </Paper>
                <Paper withBorder p="sm" radius="sm" className="ptb-surface" ta="center">
                  <Text size="xs" c="dimmed">Net Gold / Cast</Text>
                  <Text fw={700} size="lg" c={report.realEconomy.netGoldPerAttempt > 0 ? 'ptbSuccess' : 'ptbError'}>
                    {report.realEconomy.netGoldPerAttempt >= 0 ? '+' : ''}
                    {report.realEconomy.netGoldPerAttempt.toFixed(2)}g
                  </Text>
                  <Text size="10px" c="dimmed">
                    Margin:{' '}
                    {report.realEconomy.averageGoldPerCatch > 0
                      ? `${((report.realEconomy.netGoldPerAttempt / report.realEconomy.averageGoldPerCatch) * 100).toFixed(1)}%`
                      : '0%'}
                  </Text>
                </Paper>
                <Paper withBorder p="sm" radius="sm" className="ptb-surface" ta="center">
                  <Text size="xs" c="dimmed">Success Rate</Text>
                  <Text fw={700} size="lg">{report.realEconomy.observedSuccessRatePercent.toFixed(1)}%</Text>
                  <Text size="10px" c="dimmed">Model: {report.settingsSnapshot.theoreticalSuccessRatePercent.toFixed(1)}%</Text>
                </Paper>
                <Paper withBorder p="sm" radius="sm" className="ptb-surface" ta="center">
                  <Text size="xs" c="dimmed">Total Catches</Text>
                  <Text fw={700} size="lg">{report.realEconomy.totalCatches.toLocaleString()}</Text>
                  <Text size="10px" c="dimmed">{report.realEconomy.uniqueFishers} unique players</Text>
                </Paper>
              </SimpleGrid>

              <Alert
                color={
                  report.realEconomy.netGoldPerAttempt <= 0
                    ? 'ptbError'
                    : report.settingsSnapshot.combinedAccidentRatePercent <= 7.0
                      ? 'ptbSuccess'
                      : 'ptbWarning'
                }
                title={
                  report.realEconomy.netGoldPerAttempt <= 0
                    ? 'Economy Warning: Deflationary Death Spiral'
                    : report.settingsSnapshot.combinedAccidentRatePercent <= 7.0
                      ? 'Economy Status: Balanced & Sustainable'
                      : 'Economy Attention: Tight Margins / High Wear'
                }
              >
                Combined accident rate is {report.settingsSnapshot.combinedAccidentRatePercent.toFixed(2)}% with net {report.realEconomy.netGoldPerAttempt.toFixed(2)}g per cast.
              </Alert>

              {/* Stream Catch Quality & Trophies */}
              <Paper withBorder p="md" radius="sm" className="ptb-surface">
                <Stack gap="sm">
                  <Group justify="space-between" wrap="wrap">
                    <Text fw={700} size="sm">Stream Catch Quality &amp; Trophies</Text>
                    {report.realEconomy.heaviestFishName && (
                      <Badge variant="light" color="yellow">
                        Stream Record: {report.realEconomy.heaviestFishName} ({report.realEconomy.heaviestFishWeight.toFixed(1)} lbs)
                      </Badge>
                    )}
                  </Group>
                  <SimpleGrid cols={{ base: 2, md: 4 }} spacing="sm">
                    <Paper withBorder p="xs" radius="sm">
                      <Text size="xs" c="dimmed">Heaviest Catch</Text>
                      <Text fw={700} size="sm">{report.realEconomy.heaviestFishName || '-'}</Text>
                      <Text size="xs" c="dimmed">
                        {report.realEconomy.heaviestFishWeight.toFixed(2)} lbs · {report.realEconomy.heaviestFishStars}* · {report.realEconomy.heaviestFishCatcher || 'Anonymous'}
                      </Text>
                    </Paper>
                    <Paper withBorder p="xs" radius="sm">
                      <Text size="xs" c="dimmed">Star Breakdown</Text>
                      <Text size="xs">3*: <b>{report.realEconomy.observedThreeStarPercent.toFixed(1)}%</b></Text>
                      <Text size="xs">2*: <b>{report.realEconomy.observedTwoStarPercent.toFixed(1)}%</b> · 1*: <b>{report.realEconomy.observedOneStarPercent.toFixed(1)}%</b></Text>
                    </Paper>
                    <Paper withBorder p="xs" radius="sm">
                      <Text size="xs" c="dimmed">Rare+ Chance</Text>
                      <Text fw={700} size="lg">{report.realEconomy.observedRarePlusPercent.toFixed(1)}%</Text>
                    </Paper>
                    <Paper withBorder p="xs" radius="sm">
                      <Text size="xs" c="dimmed">Avg Catch Weight</Text>
                      <Text fw={700} size="lg">{report.realEconomy.observedAverageWeight.toFixed(1)} lbs</Text>
                    </Paper>
                  </SimpleGrid>
                  {Object.keys(report.realEconomy.observedRarityPercentages ?? {}).length > 0 && (
                    <Group gap="xs" wrap="wrap">
                      {RARITY_ORDER.map((r) => {
                        const pct = report.realEconomy.observedRarityPercentages[r];
                        if (pct === undefined) return null;
                        const cnt = report.realEconomy.observedRarityCounts?.[r] ?? 0;
                        return (
                          <Badge key={r} size="sm" variant="outline">
                            {r}: {pct.toFixed(1)}% ({cnt})
                          </Badge>
                        );
                      })}
                    </Group>
                  )}
                </Stack>
              </Paper>

              {report.diagnostics.length > 0 && (
                <Stack gap="xs">
                  {report.diagnostics.map((d, idx) => (
                    <Alert key={idx} color={diagnosticColor(d.severity)} title={d.title} py="xs">
                      <Text size="xs">{d.message}</Text>
                      {d.remediationAdvice && (
                        <Text size="xs" fw={600} mt={4}>
                          Recommendation: {d.remediationAdvice}
                        </Text>
                      )}
                    </Alert>
                  ))}
                </Stack>
              )}

              <Paper withBorder p="md" radius="sm" className="ptb-surface">
                <Stack gap="sm">
                  <Text fw={700} size="sm">Theoretical Loadout Progression</Text>
                  <Table.ScrollContainer minWidth={780}>
                    <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
                      <Table.Thead>
                        <Table.Tr>
                          <Table.Th>Tier</Table.Th>
                          <Table.Th>Gear Cost</Table.Th>
                          <Table.Th>Rare+ %</Table.Th>
                          <Table.Th>3* %</Table.Th>
                          <Table.Th>Avg Wt</Table.Th>
                          <Table.Th>Gross/Cast</Table.Th>
                          <Table.Th>Upkeep</Table.Th>
                          <Table.Th>Accidents</Table.Th>
                          <Table.Th>Net/Cast</Table.Th>
                          <Table.Th>Margin</Table.Th>
                        </Table.Tr>
                      </Table.Thead>
                      <Table.Tbody>
                        {report.projectedEconomy.tierEconomics.map((t) => (
                          <Table.Tr key={t.tierName}>
                            <Table.Td><Text size="xs" fw={700}>{t.tierName}</Text></Table.Td>
                            <Table.Td><Text size="xs">{t.totalLoadoutCost.toLocaleString()}g</Text></Table.Td>
                            <Table.Td><Text size="xs">{t.expectedRarePlusPercent.toFixed(1)}%</Text></Table.Td>
                            <Table.Td><Text size="xs">{t.expectedThreeStarPercent.toFixed(1)}%</Text></Table.Td>
                            <Table.Td><Text size="xs">{t.expectedAverageWeight.toFixed(1)} lbs</Text></Table.Td>
                            <Table.Td><Text size="xs">{t.grossGoldPerAttempt.toFixed(2)}g</Text></Table.Td>
                            <Table.Td><Text size="xs" c="ptbWarning">-{t.durabilityUpkeepPerAttempt.toFixed(2)}g</Text></Table.Td>
                            <Table.Td><Text size="xs" c="ptbError">-{t.accidentSinkPerAttempt.toFixed(2)}g</Text></Table.Td>
                            <Table.Td><Text size="xs" fw={700}>{t.netGoldPerAttempt.toFixed(2)}g</Text></Table.Td>
                            <Table.Td>
                              <Badge
                                size="xs"
                                variant="light"
                                color={t.profitMarginPercent >= 50 ? 'ptbSuccess' : t.profitMarginPercent > 0 ? 'ptbWarning' : 'ptbError'}
                              >
                                {t.profitMarginPercent.toFixed(1)}%
                              </Badge>
                            </Table.Td>
                          </Table.Tr>
                        ))}
                      </Table.Tbody>
                    </Table>
                  </Table.ScrollContainer>
                </Stack>
              </Paper>
            </Stack>
          </Tabs.Panel>

          {/* TAB 2: THEORETICAL VS REAL */}
          <Tabs.Panel value="variance">
            <Stack gap="md">
              <Paper withBorder p="md" radius="sm" className="ptb-surface">
                <Stack gap="sm">
                  <Text fw={700} size="sm">Theoretical Model vs Observed History</Text>
                  <Table striped verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <Table.Th>Metric</Table.Th>
                        <Table.Th>Theoretical Model</Table.Th>
                        <Table.Th>Observed History</Table.Th>
                        <Table.Th>Delta</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {[
                        {
                          metric: 'Catch Success Rate',
                          model: `${report.settingsSnapshot.theoreticalSuccessRatePercent.toFixed(1)}%`,
                          obs: `${report.realEconomy.observedSuccessRatePercent.toFixed(1)}%`,
                          delta: `${report.variance.successRateVariancePercent >= 0 ? '+' : ''}${report.variance.successRateVariancePercent.toFixed(1)}%`,
                        },
                        {
                          metric: 'Gross Gold / Catch',
                          model: `${report.projectedEconomy.baselineGrossGoldPerCatch.toFixed(1)}g`,
                          obs: `${report.realEconomy.averageGoldPerCatch.toFixed(1)}g`,
                          delta: `${report.variance.grossGoldCatchVariancePercent >= 0 ? '+' : ''}${report.variance.grossGoldCatchVariancePercent.toFixed(1)}%`,
                        },
                        {
                          metric: 'Combined Accident Rate',
                          model: `${report.settingsSnapshot.combinedAccidentRatePercent.toFixed(2)}%`,
                          obs: `${(100 - report.realEconomy.observedSuccessRatePercent).toFixed(2)}%`,
                          delta: `${report.variance.accidentRateVariancePercent >= 0 ? '+' : ''}${report.variance.accidentRateVariancePercent.toFixed(2)}%`,
                        },
                        {
                          metric: 'Net Gold / Cast',
                          model: `${report.projectedEconomy.baselineGrossGoldPerAttempt.toFixed(2)}g`,
                          obs: `${report.realEconomy.netGoldPerAttempt.toFixed(2)}g`,
                          delta: `${report.variance.netGoldAttemptVariancePercent >= 0 ? '+' : ''}${report.variance.netGoldAttemptVariancePercent.toFixed(1)}%`,
                        },
                        {
                          metric: '3-Star Catch Rate',
                          model: '5.0%',
                          obs: `${report.realEconomy.observedThreeStarPercent.toFixed(1)}%`,
                          delta: `${(report.realEconomy.observedThreeStarPercent - 5.0).toFixed(1)}%`,
                        },
                        {
                          metric: 'Rare+ Catch Rate',
                          model: `${(bareHands?.expectedRarePlusPercent ?? 5.4).toFixed(1)}%`,
                          obs: `${report.realEconomy.observedRarePlusPercent.toFixed(1)}%`,
                          delta: `${(report.realEconomy.observedRarePlusPercent - (bareHands?.expectedRarePlusPercent ?? 5.4)).toFixed(1)}%`,
                        },
                        {
                          metric: 'Average Catch Weight',
                          model: `${(bareHands?.expectedAverageWeight ?? 0).toFixed(1)} lbs`,
                          obs: `${report.realEconomy.observedAverageWeight.toFixed(1)} lbs`,
                          delta: `${(report.realEconomy.observedAverageWeight - (bareHands?.expectedAverageWeight ?? 0)).toFixed(1)} lbs`,
                        },
                      ].map((row) => (
                        <Table.Tr key={row.metric}>
                          <Table.Td><Text size="xs" fw={600}>{row.metric}</Text></Table.Td>
                          <Table.Td><Text size="xs">{row.model}</Text></Table.Td>
                          <Table.Td><Text size="xs">{row.obs}</Text></Table.Td>
                          <Table.Td><Badge size="xs" variant="light">{row.delta}</Badge></Table.Td>
                        </Table.Tr>
                      ))}
                    </Table.Tbody>
                  </Table>
                </Stack>
              </Paper>

              <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md">
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="xs">
                    <Text fw={700} size="sm">Recorded Accident Breakdown</Text>
                    <Text size="xs">Rod Snaps: <b>{report.realEconomy.rodSnapsRecorded}</b></Text>
                    <Text size="xs">Line Snaps: <b>{report.realEconomy.lineSnapsRecorded}</b></Text>
                    <Text size="xs">Reel Jams: <b>{report.realEconomy.reelJamsRecorded}</b></Text>
                    <Text size="xs">Tackle Box Losses: <b>{report.realEconomy.tackleBoxLossesRecorded}</b></Text>
                    <Text size="xs">Net Breaks: <b>{report.realEconomy.netBreaksRecorded}</b></Text>
                    <Divider />
                    <Text size="xs" fw={700}>
                      Total Gold Lost to Accidents: {report.realEconomy.totalGoldLostToAccidents.toLocaleString()}g
                    </Text>
                  </Stack>
                </Paper>

                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="xs">
                    <Text fw={700} size="sm">Player Engagement Cadence</Text>
                    <SimpleGrid cols={2} spacing="xs">
                      <Paper withBorder p="xs" radius="sm" ta="center">
                        <Text size="xs" c="dimmed">Casual (P25)</Text>
                        <Text fw={700} size="sm">{report.realEconomy.casualAttemptsPerSession.toFixed(1)} casts/session</Text>
                      </Paper>
                      <Paper withBorder p="xs" radius="sm" ta="center">
                        <Text size="xs" c="dimmed">Active (Median)</Text>
                        <Text fw={700} size="sm">{report.realEconomy.activeAttemptsPerSession.toFixed(1)} casts/session</Text>
                      </Paper>
                      <Paper withBorder p="xs" radius="sm" ta="center">
                        <Text size="xs" c="dimmed">Hardcore (P75)</Text>
                        <Text fw={700} size="sm">{report.realEconomy.hardcoreAttemptsPerSession.toFixed(1)} casts/session</Text>
                      </Paper>
                      <Paper withBorder p="xs" radius="sm" ta="center">
                        <Text size="xs" c="dimmed">Broadcast Cadence</Text>
                        <Text fw={700} size="sm">{report.realEconomy.streamsPerWeek.toFixed(1)} streams/wk</Text>
                      </Paper>
                    </SimpleGrid>
                  </Stack>
                </Paper>
              </SimpleGrid>

              {report.progressionMilestones.length > 0 && (
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="sm">
                    <Text fw={700} size="sm">
                      Multi-Month Progression Forecast (Top Gear Cost: {report.topGearTotalCost.toLocaleString()}g)
                    </Text>
                    <SimpleGrid cols={{ base: 1, lg: 2 }} spacing="sm">
                      {report.progressionMilestones.map((m) => (
                        <Paper key={m.label} withBorder p="sm" radius="sm">
                          <Text fw={700} size="xs" mb="xs">{m.label}</Text>
                          <Table verticalSpacing={4} className="ptb-table">
                            <Table.Thead>
                              <Table.Tr>
                                <Table.Th>Tier</Table.Th>
                                <Table.Th>Casts</Table.Th>
                                <Table.Th>Net Gold</Table.Th>
                                <Table.Th>Progress</Table.Th>
                              </Table.Tr>
                            </Table.Thead>
                            <Table.Tbody>
                              {m.tiers.map((tier) => (
                                <Table.Tr key={tier.tierName}>
                                  <Table.Td><Text size="xs">{tier.tierName}</Text></Table.Td>
                                  <Table.Td><Text size="xs">{Math.round(tier.projectedAttempts).toLocaleString()}</Text></Table.Td>
                                  <Table.Td><Text size="xs">{Math.round(tier.projectedNetGold).toLocaleString()}g</Text></Table.Td>
                                  <Table.Td>
                                    <Badge size="xs" color={tier.maxGearProgressPercent >= 100 ? 'ptbSuccess' : 'ptbInfo'} variant="light">
                                      {tier.maxGearProgressPercent.toFixed(0)}%
                                    </Badge>
                                  </Table.Td>
                                </Table.Tr>
                              ))}
                            </Table.Tbody>
                          </Table>
                        </Paper>
                      ))}
                    </SimpleGrid>
                  </Stack>
                </Paper>
              )}
            </Stack>
          </Tabs.Panel>

          {/* TAB 3: ITEM ECONOMY & ROI */}
          <Tabs.Panel value="items">
            <Paper withBorder p="md" radius="sm" className="ptb-surface">
              <Stack gap="sm">
                <TextInput
                  size="xs"
                  placeholder="Filter by item name, slot, or rating..."
                  leftSection={<Search size={13} />}
                  value={itemSearch}
                  onChange={(e) => setItemSearch(e.currentTarget.value)}
                  style={{ maxWidth: 320 }}
                />

                <Table.ScrollContainer minWidth={940}>
                  <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <SortableTh label="Item" column="itemName" sortKey={sortKey} sortAsc={sortAsc} onSort={toggleSort} />
                        <SortableTh label="Slot" column="equipmentSlot" sortKey={sortKey} sortAsc={sortAsc} onSort={toggleSort} />
                        <SortableTh label="Cost" column="cost" sortKey={sortKey} sortAsc={sortAsc} onSort={toggleSort} />
                        <Table.Th>Life</Table.Th>
                        <SortableTh label="Op Cost/Cast" column="totalOperatingCostPerAttempt" sortKey={sortKey} sortAsc={sortAsc} onSort={toggleSort} />
                        <SortableTh label="Bonus Gold/Cast" column="expectedGrossGoldBoostPerAttempt" sortKey={sortKey} sortAsc={sortAsc} onSort={toggleSort} />
                        <SortableTh label="Net/Cast" column="netValuePerAttempt" sortKey={sortKey} sortAsc={sortAsc} onSort={toggleSort} />
                        <SortableTh label="Payback" column="paybackAttempts" sortKey={sortKey} sortAsc={sortAsc} onSort={toggleSort} />
                        <Table.Th>Rating</Table.Th>
                        <Table.Th>Affordability</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {filteredItems.map((item: ItemEconomyAnalysisDto) => (
                        <Table.Tr key={`${item.itemName}-${item.equipmentSlot}`}>
                          <Table.Td>
                            <Text size="xs" fw={700}>{item.itemName}</Text>
                            {item.boostSummary && (
                              <Badge size="xs" variant="outline" color="gray" mt={2}>
                                {item.boostSummary}
                              </Badge>
                            )}
                          </Table.Td>
                          <Table.Td><Badge size="xs" variant="light">{item.equipmentSlot}</Badge></Table.Td>
                          <Table.Td><Text size="xs" fw={600}>{item.cost.toLocaleString()}g</Text></Table.Td>
                          <Table.Td>
                            <Text size="xs" c="dimmed">
                              {item.isUnbreakable
                                ? 'Unbreakable'
                                : item.isConsumable
                                  ? `${item.maxUses} uses`
                                  : item.maxDurability
                                    ? `${item.maxDurability} HP`
                                    : 'Standard'}
                            </Text>
                          </Table.Td>
                          <Table.Td><Text size="xs">{item.totalOperatingCostPerAttempt.toFixed(2)}g</Text></Table.Td>
                          <Table.Td><Text size="xs" c="ptbSuccess">+{item.expectedGrossGoldBoostPerAttempt.toFixed(2)}g</Text></Table.Td>
                          <Table.Td>
                            <Text size="xs" fw={600} c={item.netValuePerAttempt >= 0 ? 'ptbSuccess' : 'ptbError'}>
                              {item.netValuePerAttempt >= 0 ? '+' : ''}
                              {item.netValuePerAttempt.toFixed(2)}g
                            </Text>
                          </Table.Td>
                          <Table.Td>
                            <Text size="xs">
                              {item.paybackAttempts != null
                                ? `${Math.round(item.paybackAttempts)} casts`
                                : item.economicRating.toLowerCase().includes('trophy')
                                  ? 'Trophy Gear'
                                  : 'Luxury Sink'}
                            </Text>
                          </Table.Td>
                          <Table.Td>
                            <Badge size="xs" variant="light" color={ratingColor(item.economicRating)}>
                              {item.economicRating}
                            </Badge>
                          </Table.Td>
                          <Table.Td>
                            <Text size="xs">{item.percentageWhoCanAfford.toFixed(0)}% (~{item.sessionsToAffordActive.toFixed(1)}s)</Text>
                          </Table.Td>
                        </Table.Tr>
                      ))}
                    </Table.Tbody>
                  </Table>
                </Table.ScrollContainer>
              </Stack>
            </Paper>
          </Tabs.Panel>

          {/* TAB 4: SIMULATOR (KNOBS) */}
          <Tabs.Panel value="simulator">
            <Grid gap="md" align="flex-start">
              <Grid.Col span={{ base: 12, lg: 5 }}>
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="sm">
                    <Group justify="space-between">
                      <Text fw={700} size="sm">Simulation Controls</Text>
                      <Button
                        size="compact-xs"
                        variant="outline"
                        leftSection={<RotateCcw size={12} />}
                        onClick={() =>
                          runSimulation({
                            ...scenario,
                            lineSnapChance: report.settingsSnapshot.lineSnapChance,
                            rodSnapChance: report.settingsSnapshot.rodSnapChance,
                            reelJamChance: report.settingsSnapshot.reelJamChance,
                            tackleBoxLostChance: report.settingsSnapshot.tackleBoxLostChance,
                            netBreakChance: report.settingsSnapshot.netBreakChance,
                            repairCostMultiplier: report.settingsSnapshot.repairCostMultiplier,
                            selectedLoadoutTier: 'Mid',
                          })
                        }
                      >
                        Reset to Live Settings
                      </Button>
                    </Group>

                    <Select
                      size="xs"
                      label="Loadout Tier"
                      allowDeselect={false}
                      data={['Bare Hands', 'Entry', 'Mid', 'High', 'Top']}
                      value={scenario.selectedLoadoutTier}
                      onChange={(v) =>
                        v && runSimulation({ ...scenario, selectedLoadoutTier: v })
                      }
                    />

                    <div>
                      <Text size="xs">Line Snap Chance: <b>{(scenario.lineSnapChance * 100).toFixed(2)}%</b></Text>
                      <Slider
                        min={0}
                        max={0.1}
                        step={0.005}
                        value={scenario.lineSnapChance}
                        onChange={(v) => setScenario((p) => ({ ...p, lineSnapChance: v }))}
                        onChangeEnd={(v) => runSimulation({ ...scenario, lineSnapChance: v })}
                      />
                    </div>
                    <div>
                      <Text size="xs">Rod Snap Chance: <b>{(scenario.rodSnapChance * 100).toFixed(3)}%</b></Text>
                      <Slider
                        min={0}
                        max={0.02}
                        step={0.0005}
                        value={scenario.rodSnapChance}
                        onChange={(v) => setScenario((p) => ({ ...p, rodSnapChance: v }))}
                        onChangeEnd={(v) => runSimulation({ ...scenario, rodSnapChance: v })}
                      />
                    </div>
                    <div>
                      <Text size="xs">Reel Jam Chance: <b>{(scenario.reelJamChance * 100).toFixed(2)}%</b></Text>
                      <Slider
                        min={0}
                        max={0.1}
                        step={0.005}
                        value={scenario.reelJamChance}
                        onChange={(v) => setScenario((p) => ({ ...p, reelJamChance: v }))}
                        onChangeEnd={(v) => runSimulation({ ...scenario, reelJamChance: v })}
                      />
                    </div>
                    <div>
                      <Text size="xs">Tackle Box Loss: <b>{(scenario.tackleBoxLostChance * 100).toFixed(2)}%</b></Text>
                      <Slider
                        min={0}
                        max={0.03}
                        step={0.001}
                        value={scenario.tackleBoxLostChance}
                        onChange={(v) => setScenario((p) => ({ ...p, tackleBoxLostChance: v }))}
                        onChangeEnd={(v) => runSimulation({ ...scenario, tackleBoxLostChance: v })}
                      />
                    </div>
                    <div>
                      <Text size="xs">Net Break Chance: <b>{(scenario.netBreakChance * 100).toFixed(2)}%</b></Text>
                      <Slider
                        min={0}
                        max={0.05}
                        step={0.005}
                        value={scenario.netBreakChance}
                        onChange={(v) => setScenario((p) => ({ ...p, netBreakChance: v }))}
                        onChangeEnd={(v) => runSimulation({ ...scenario, netBreakChance: v })}
                      />
                    </div>
                    <div>
                      <Text size="xs">Repair Cost Multiplier: <b>{scenario.repairCostMultiplier.toFixed(2)}x</b></Text>
                      <Slider
                        min={0}
                        max={1}
                        step={0.05}
                        value={scenario.repairCostMultiplier}
                        onChange={(v) => setScenario((p) => ({ ...p, repairCostMultiplier: v }))}
                        onChangeEnd={(v) => runSimulation({ ...scenario, repairCostMultiplier: v })}
                      />
                    </div>

                    <SimpleGrid cols={2} spacing="xs">
                      <NumberInput
                        size="xs"
                        label="Casts / Session"
                        min={1}
                        max={300}
                        value={scenario.attemptsPerSession}
                        onChange={(v) =>
                          typeof v === 'number' &&
                          runSimulation({ ...scenario, attemptsPerSession: v })
                        }
                      />
                      <NumberInput
                        size="xs"
                        label="Streams / Week"
                        min={0.5}
                        max={14}
                        step={0.5}
                        value={scenario.streamsPerWeek}
                        onChange={(v) =>
                          typeof v === 'number' && runSimulation({ ...scenario, streamsPerWeek: v })
                        }
                      />
                    </SimpleGrid>
                  </Stack>
                </Paper>
              </Grid.Col>

              <Grid.Col span={{ base: 12, lg: 7 }}>
                {simResult && (
                  <Stack gap="md">
                    <Alert
                      color={
                        simResult.netGoldPerAttempt <= 0
                          ? 'ptbError'
                          : simResult.profitMarginPercent >= 40
                            ? 'ptbSuccess'
                            : 'ptbWarning'
                      }
                      title={simResult.financialStatus}
                    >
                      Success Rate: <b>{simResult.successRatePercent.toFixed(1)}%</b> · Combined Accident Rate:{' '}
                      <b>{simResult.combinedAccidentRatePercent.toFixed(2)}%</b>
                    </Alert>

                    <SimpleGrid cols={{ base: 2, sm: 3 }} spacing="sm">
                      <Paper withBorder p="sm" radius="sm" className="ptb-surface" ta="center">
                        <Text size="xs" c="dimmed">Gross / Cast</Text>
                        <Text fw={700} size="md">{simResult.grossGoldPerAttempt.toFixed(2)}g</Text>
                      </Paper>
                      <Paper withBorder p="sm" radius="sm" className="ptb-surface" ta="center">
                        <Text size="xs" c="dimmed">Upkeep / Cast</Text>
                        <Text fw={700} size="md" c="ptbWarning">-{simResult.durabilityUpkeepPerAttempt.toFixed(2)}g</Text>
                      </Paper>
                      <Paper withBorder p="sm" radius="sm" className="ptb-surface" ta="center">
                        <Text size="xs" c="dimmed">Accident Sink</Text>
                        <Text fw={700} size="md" c="ptbError">-{simResult.accidentSinkPerAttempt.toFixed(2)}g</Text>
                      </Paper>
                      <Paper withBorder p="sm" radius="sm" className="ptb-surface" ta="center">
                        <Text size="xs" c="dimmed">Net / Cast</Text>
                        <Text fw={700} size="md">{simResult.netGoldPerAttempt.toFixed(2)}g</Text>
                      </Paper>
                      <Paper withBorder p="sm" radius="sm" className="ptb-surface" ta="center">
                        <Text size="xs" c="dimmed">Net / Session</Text>
                        <Text fw={700} size="md">{simResult.netGoldPerSession.toFixed(0)}g</Text>
                      </Paper>
                      <Paper withBorder p="sm" radius="sm" className="ptb-surface" ta="center">
                        <Text size="xs" c="dimmed">Net / Week</Text>
                        <Text fw={700} size="md" c="ptbSuccess">{simResult.netGoldPerWeek.toFixed(0)}g</Text>
                      </Paper>
                    </SimpleGrid>

                    <Paper withBorder p="md" radius="sm" className="ptb-surface">
                      <Stack gap="xs">
                        <Text fw={700} size="sm">Endgame Pace &amp; Simulated Loadout</Text>
                        <Text size="xs">
                          Sessions to Top Gear: <b>{simResult.sessionsToAffordTopGear > 900 ? 'Infinity' : simResult.sessionsToAffordTopGear.toFixed(1)}</b> ·
                          Weeks to Top Gear: <b>{simResult.weeksToAffordTopGear > 900 ? 'Infinity' : simResult.weeksToAffordTopGear.toFixed(1)}</b> ·
                          Margin: <b>{simResult.profitMarginPercent.toFixed(1)}%</b>
                        </Text>
                        <Group gap={6} wrap="wrap">
                          {simResult.equippedItemNames.length === 0 ? (
                            <Text size="xs" c="dimmed">No equipment (Bare hands)</Text>
                          ) : (
                            simResult.equippedItemNames.map((n) => (
                              <Badge key={n} size="xs" variant="light">{n}</Badge>
                            ))
                          )}
                        </Group>
                      </Stack>
                    </Paper>
                  </Stack>
                )}
              </Grid.Col>
            </Grid>
          </Tabs.Panel>

          {/* TAB 5: DYNAMIC PRICING */}
          <Tabs.Panel value="pricing">
            <Paper withBorder p="md" radius="sm" className="ptb-surface">
              <Stack gap="md">
                <Group align="flex-end" gap="sm" wrap="wrap">
                  <Select
                    size="xs"
                    label="Target Endgame Pace"
                    allowDeselect={false}
                    data={[
                      { value: '12', label: '12 Weeks (3 Months)' },
                      { value: '26', label: '26 Weeks (6 Months)' },
                      { value: '39', label: '39 Weeks (9 Months)' },
                      { value: '52', label: '52 Weeks (1 Year)' },
                    ]}
                    value={targetWeeks}
                    onChange={(v) => {
                      if (v) {
                        pricingSeqRef.current += 1;
                        setTargetWeeks(v);
                        setPricingPreview(null);
                      }
                    }}
                    w={210}
                  />
                  <Button
                    size="xs"
                    variant="light"
                    loading={previewPricingMutation.isPending}
                    disabled={previewPricingMutation.isPending}
                    onClick={() => {
                      pricingSeqRef.current += 1;
                      previewPricingMutation.mutate({
                        weeks: Number.parseInt(targetWeeks, 10),
                        seq: pricingSeqRef.current,
                      });
                    }}
                  >
                    Calculate Prices
                  </Button>
                  {pricingPreview && Object.keys(pricingPreview.recommendedPrices).length > 0 && (
                    <Button
                      size="xs"
                      color="ptbSuccess"
                      leftSection={<Check size={13} />}
                      loading={applyPricingMutation.isPending}
                      disabled={applyPricingMutation.isPending}
                      onClick={() => applyPricingMutation.mutate(pricingPreview.recommendedPrices)}
                    >
                      Apply Recommendations
                    </Button>
                  )}
                </Group>

                {pricingPreview && (
                  <Table.ScrollContainer minWidth={600}>
                    <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
                      <Table.Thead>
                        <Table.Tr>
                          <Table.Th>Item</Table.Th>
                          <Table.Th>Slot</Table.Th>
                          <Table.Th>Current Price</Table.Th>
                          <Table.Th />
                          <Table.Th>Recommended</Table.Th>
                          <Table.Th>Delta</Table.Th>
                        </Table.Tr>
                      </Table.Thead>
                      <Table.Tbody>
                        {pricingPreview.items.map((row) => (
                          <Table.Tr key={row.itemName}>
                            <Table.Td><Text size="xs" fw={600}>{row.itemName}</Text></Table.Td>
                            <Table.Td><Badge size="xs" variant="light">{row.slot}</Badge></Table.Td>
                            <Table.Td><Text size="xs">{row.currentPrice.toLocaleString()}g</Text></Table.Td>
                            <Table.Td><ArrowRight size={13} /></Table.Td>
                            <Table.Td><Text size="xs" fw={700}>{row.recommendedPrice.toLocaleString()}g</Text></Table.Td>
                            <Table.Td>
                              <Badge
                                size="xs"
                                variant="light"
                                color={row.delta > 0 ? 'ptbWarning' : row.delta < 0 ? 'ptbSuccess' : 'gray'}
                              >
                                {row.delta > 0 ? '+' : ''}
                                {row.delta.toLocaleString()}g
                              </Badge>
                            </Table.Td>
                          </Table.Tr>
                        ))}
                      </Table.Tbody>
                    </Table>
                  </Table.ScrollContainer>
                )}
              </Stack>
            </Paper>
          </Tabs.Panel>
        </Tabs>
      )}
    </Stack>
  );
}
