import {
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
  Stack,
  Table,
  Text,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import { Eye, FlaskConical, RefreshCw } from 'lucide-react';
import { useRef, useState } from 'react';
import {
  buildStarshipRoutePreview,
  runStarshipBalanceTest,
  VOTER_POLICY_OPTIONS,
  type StarshipBalanceTestSummaryDto,
  type StarshipExpeditionEventSnapshotDto,
  type StarshipExpeditionSettingsDto,
  type StarshipMetadataDto,
} from '../../../../api/starshipApi';

interface StarshipTestBalanceTabProps {
  settings: StarshipExpeditionSettingsDto;
  metadata: StarshipMetadataDto;
}

export function StarshipTestBalanceTab({ settings, metadata }: StarshipTestBalanceTabProps) {
  const [balanceSettings, setBalanceSettings] = useState<StarshipExpeditionSettingsDto>(() =>
    JSON.parse(JSON.stringify(settings)),
  );
  const [runCount, setRunCount] = useState(500);
  const [firstSeed, setFirstSeed] = useState(0);
  const [balancePolicy, setBalancePolicy] = useState('0');
  const [balanceSummary, setBalanceSummary] = useState<StarshipBalanceTestSummaryDto | null>(null);

  const [previewSeed, setPreviewSeed] = useState(12345);
  const [previewPolicy, setPreviewPolicy] = useState('0');
  const [previewEvents, setPreviewEvents] = useState<StarshipExpeditionEventSnapshotDto[]>([]);

  const balanceSeqRef = useRef(0);
  const previewSeqRef = useRef(0);

  const balanceMutation = useMutation({
    mutationFn: (vars: {
      snapshot: StarshipExpeditionSettingsDto;
      runs: number;
      seed: number;
      policy: number;
      seq: number;
    }) => runStarshipBalanceTest(vars.snapshot, vars.runs, vars.seed, vars.policy),
    onSuccess: (res, vars) => {
      if (vars.seq !== balanceSeqRef.current) return;
      setBalanceSummary(res);
    },
    onError: (err, vars) => {
      if (vars.seq !== balanceSeqRef.current) return;
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Balance test failed.',
      });
    },
  });

  const previewMutation = useMutation({
    mutationFn: (vars: {
      snapshot: StarshipExpeditionSettingsDto;
      seed: number;
      policy: number;
      seq: number;
    }) => buildStarshipRoutePreview(vars.snapshot, vars.seed, vars.policy),
    onSuccess: (res, vars) => {
      if (vars.seq !== previewSeqRef.current) return;
      setPreviewEvents(res);
    },
    onError: (err, vars) => {
      if (vars.seq !== previewSeqRef.current) return;
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Preview generation failed.',
      });
    },
  });

  const patchBalanceShip = (patch: Partial<StarshipExpeditionSettingsDto['shipSystems']>) => {
    setBalanceSettings((prev) => ({
      ...prev,
      shipSystems: { ...prev.shipSystems, ...patch },
    }));
  };

  return (
    <Stack gap="md">
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Group justify="space-between" align="center" wrap="wrap">
            <div>
              <Text fw={700} size="sm">
                Deterministic Balance Simulator
              </Text>
              <Text size="xs" c="dimmed">
                Runs deterministic seeds using a temporary sandbox copy. Tweaks here never modify your saved settings.
              </Text>
            </div>
            <Group gap="xs">
              <Button
                size="xs"
                variant="outline"
                leftSection={<RefreshCw size={13} />}
                disabled={balanceMutation.isPending}
                onClick={() => {
                  setBalanceSettings(JSON.parse(JSON.stringify(settings)));
                  setBalanceSummary(null);
                }}
              >
                Reload Current Settings
              </Button>
              <Button
                size="xs"
                leftSection={<FlaskConical size={13} />}
                loading={balanceMutation.isPending}
                disabled={balanceMutation.isPending}
                onClick={() => {
                  balanceSeqRef.current += 1;
                  balanceMutation.mutate({
                    snapshot: JSON.parse(JSON.stringify(balanceSettings)),
                    runs: runCount,
                    seed: firstSeed,
                    policy: Number.parseInt(balancePolicy, 10),
                    seq: balanceSeqRef.current,
                  });
                }}
              >
                Run Balance Test
              </Button>
            </Group>
          </Group>

          <SimpleGrid cols={{ base: 1, sm: 2, md: 4 }} spacing="xs">
            <NumberInput
              size="xs"
              label="Voyage Legs"
              min={1}
              max={metadata.maximumLegCount}
              allowDecimal={false}
              value={balanceSettings.legCount}
              onChange={(v) =>
                typeof v === 'number' && setBalanceSettings((p) => ({ ...p, legCount: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Base Stop Interval"
              min={1}
              max={metadata.maximumLegCount}
              allowDecimal={false}
              value={balanceSettings.stationIntervalLegs}
              onChange={(v) =>
                typeof v === 'number' &&
                setBalanceSettings((p) => ({ ...p, stationIntervalLegs: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Maximum Hull"
              min={1}
              max={100}
              allowDecimal={false}
              value={balanceSettings.shipSystems.maximumHull}
              onChange={(v) => typeof v === 'number' && patchBalanceShip({ maximumHull: v })}
              onBlur={() => {
                if (balanceSettings.shipSystems.startingHull > balanceSettings.shipSystems.maximumHull) {
                  patchBalanceShip({ startingHull: balanceSettings.shipSystems.maximumHull });
                }
              }}
            />
            <NumberInput
              size="xs"
              label="Starting Hull"
              min={1}
              max={balanceSettings.shipSystems.maximumHull}
              allowDecimal={false}
              value={balanceSettings.shipSystems.startingHull}
              onChange={(v) => typeof v === 'number' && patchBalanceShip({ startingHull: v })}
            />
            <NumberInput
              size="xs"
              label="Starting Supplies"
              min={0}
              max={100}
              allowDecimal={false}
              value={balanceSettings.shipSystems.startingSupplies}
              onChange={(v) => typeof v === 'number' && patchBalanceShip({ startingSupplies: v })}
            />
            <NumberInput
              size="xs"
              label="Travel Supplies / Leg"
              min={0}
              max={100}
              allowDecimal={false}
              value={balanceSettings.shipSystems.travelSuppliesCost}
              onChange={(v) => typeof v === 'number' && patchBalanceShip({ travelSuppliesCost: v })}
            />
            <NumberInput
              size="xs"
              label="Default Success Chance (%)"
              min={0}
              max={100}
              allowDecimal={false}
              value={balanceSettings.shipSystems.defaultEventSuccessChancePercent}
              onChange={(v) =>
                typeof v === 'number' &&
                patchBalanceShip({ defaultEventSuccessChancePercent: v })
              }
            />
            <NumberInput
              size="xs"
              label="Empty Supplies Penalty (pp)"
              min={0}
              max={100}
              allowDecimal={false}
              value={balanceSettings.shipSystems.emptySuppliesSuccessPenaltyPercent}
              onChange={(v) =>
                typeof v === 'number' &&
                patchBalanceShip({ emptySuppliesSuccessPenaltyPercent: v })
              }
            />
            <NumberInput
              size="xs"
              label="Station Hull Repair"
              min={0}
              max={100}
              allowDecimal={false}
              value={balanceSettings.shipSystems.stationRepairAmount}
              onChange={(v) =>
                typeof v === 'number' && patchBalanceShip({ stationRepairAmount: v })
              }
            />
            <NumberInput
              size="xs"
              label="Repair Supplies Cost"
              min={0}
              max={100}
              allowDecimal={false}
              value={balanceSettings.shipSystems.stationRepairSuppliesCost}
              onChange={(v) =>
                typeof v === 'number' && patchBalanceShip({ stationRepairSuppliesCost: v })
              }
            />
            <NumberInput
              size="xs"
              label="Station Supplies Restored"
              min={0}
              max={100}
              allowDecimal={false}
              value={balanceSettings.shipSystems.stationResupplyAmount}
              onChange={(v) =>
                typeof v === 'number' && patchBalanceShip({ stationResupplyAmount: v })
              }
            />
            <NumberInput
              size="xs"
              label="Simulation Runs (20-2000)"
              min={20}
              max={2000}
              allowDecimal={false}
              value={runCount}
              onChange={(v) => typeof v === 'number' && setRunCount(v)}
            />
            <NumberInput
              size="xs"
              label="First Seed"
              allowDecimal={false}
              value={firstSeed}
              onChange={(v) => typeof v === 'number' && setFirstSeed(v)}
            />
            <Select
              size="xs"
              label="Voter Policy"
              allowDeselect={false}
              data={VOTER_POLICY_OPTIONS}
              value={balancePolicy}
              onChange={(v) => v !== null && setBalancePolicy(v)}
            />
          </SimpleGrid>

          {balanceSummary && (
            <>
              <Divider />
              <SimpleGrid cols={{ base: 2, sm: 3, md: 6 }} spacing="sm">
                <Paper withBorder p="xs" radius="sm" ta="center">
                  <Text size="xs" c="dimmed">Failure Rate</Text>
                  <Text fw={700} size="lg">{balanceSummary.failureRatePercent.toFixed(1)}%</Text>
                </Paper>
                <Paper withBorder p="xs" radius="sm" ta="center">
                  <Text size="xs" c="dimmed">Early Returns</Text>
                  <Text fw={700} size="lg">{balanceSummary.earlyReturns} / {balanceSummary.runs}</Text>
                </Paper>
                <Paper withBorder p="xs" radius="sm" ta="center">
                  <Text size="xs" c="dimmed">Repair Windows</Text>
                  <Text fw={700} size="lg">
                    {balanceSummary.stationVisits === 0
                      ? 'None'
                      : `${balanceSummary.repairWindows} / ${balanceSummary.stationVisits}`}
                  </Text>
                </Paper>
                <Paper withBorder p="xs" radius="sm" ta="center">
                  <Text size="xs" c="dimmed">Avg Hull Lost</Text>
                  <Text fw={700} size="lg">{balanceSummary.averageHullLost.toFixed(1)}</Text>
                </Paper>
                <Paper withBorder p="xs" radius="sm" ta="center">
                  <Text size="xs" c="dimmed">Avg End Hull</Text>
                  <Text fw={700} size="lg">{balanceSummary.averageEndingHull.toFixed(1)}</Text>
                </Paper>
                <Paper withBorder p="xs" radius="sm" ta="center">
                  <Text size="xs" c="dimmed">Avg End Supplies</Text>
                  <Text fw={700} size="lg">{balanceSummary.averageEndingSupplies.toFixed(1)}</Text>
                </Paper>
              </SimpleGrid>
            </>
          )}
        </Stack>
      </Paper>

      <Grid gap="md" align="flex-start">
        <Grid.Col span={{ base: 12, md: 4 }}>
          <Paper withBorder p="md" radius="sm" className="ptb-surface">
            <Stack gap="sm">
              <Text fw={700} size="sm">
                Seeded Route Preview
              </Text>
              <Text size="xs" c="dimmed">
                Uses your current unsaved settings without starting a live voyage, awarding points, or sending chat.
              </Text>
              <NumberInput
                size="xs"
                label="Preview Seed"
                allowDecimal={false}
                value={previewSeed}
                onChange={(v) => typeof v === 'number' && setPreviewSeed(v)}
              />
              <Select
                size="xs"
                label="Voter Policy"
                allowDeselect={false}
                data={VOTER_POLICY_OPTIONS}
                value={previewPolicy}
                onChange={(v) => v !== null && setPreviewPolicy(v)}
              />
              <Button
                size="xs"
                leftSection={<Eye size={14} />}
                loading={previewMutation.isPending}
                disabled={previewMutation.isPending}
                onClick={() => {
                  previewSeqRef.current += 1;
                  previewMutation.mutate({
                    snapshot: JSON.parse(JSON.stringify(settings)),
                    seed: previewSeed,
                    policy: Number.parseInt(previewPolicy, 10),
                    seq: previewSeqRef.current,
                  });
                }}
              >
                Generate Preview
              </Button>
            </Stack>
          </Paper>
        </Grid.Col>

        <Grid.Col span={{ base: 12, md: 8 }}>
          {previewEvents.length === 0 ? (
            <Paper withBorder p="md" radius="sm" className="ptb-surface">
              <Text size="sm" c="dimmed">
                Generate a preview to inspect a full seeded voyage leg-by-leg.
              </Text>
            </Paper>
          ) : (
            <Stack gap="sm">
              {previewEvents.map((ev) => (
                <Paper key={`leg-${ev.sequence}`} withBorder p="sm" radius="sm" className="ptb-surface">
                  <Stack gap="xs">
                    <Group justify="space-between" wrap="wrap">
                      <Text fw={700} size="sm">
                        Leg {ev.sequence}: {ev.title}
                      </Text>
                      <Group gap="xs">
                        <Badge size="xs" variant="outline">{ev.sector}</Badge>
                        {ev.outcomeResult && (
                          <Badge
                            size="xs"
                            color={ev.outcomeResult.includes('Success') ? 'ptbSuccess' : 'ptbWarning'}
                            variant="light"
                          >
                            {ev.outcomeResult}
                            {ev.outcomeRarity ? ` (${ev.outcomeRarity})` : ''}
                          </Badge>
                        )}
                      </Group>
                    </Group>
                    <Text size="xs">{ev.description}</Text>
                    {ev.shipContext && (
                      <Text size="xs" c="dimmed">
                        Hull {ev.shipContext.hullBefore} -&gt; {ev.shipContext.hullAfter} / {ev.shipContext.hullMaximum} · Supplies {ev.shipContext.suppliesBefore} -&gt; {ev.shipContext.suppliesAfter} · Modifier {ev.shipContext.resourceSuccessModifierPercent} pp
                      </Text>
                    )}
                    {ev.path && ev.path.length > 0 && (
                      <Group gap={4} wrap="wrap">
                        {ev.path.map((step, i) => (
                          <Badge key={`p-${i}`} size="xs" variant="light">
                            {step.label}
                          </Badge>
                        ))}
                      </Group>
                    )}
                    {ev.choices.length > 0 && (
                      <Table striped verticalSpacing={4} className="ptb-table">
                        <Table.Thead>
                          <Table.Tr>
                            <Table.Th>#</Table.Th>
                            <Table.Th>Option</Table.Th>
                            <Table.Th>Story</Table.Th>
                          </Table.Tr>
                        </Table.Thead>
                        <Table.Tbody>
                          {ev.choices.map((c, idx) => (
                            <Table.Tr key={c.choiceId || idx}>
                              <Table.Td>{idx + 1}</Table.Td>
                              <Table.Td>
                                <Text size="xs" fw={c.choiceId === ev.defaultChoiceId ? 700 : 400}>
                                  {c.label}
                                  {c.choiceId === ev.defaultChoiceId ? ' (default)' : ''}
                                </Text>
                              </Table.Td>
                              <Table.Td>
                                <Text size="xs" c="dimmed">{c.story || '-'}</Text>
                              </Table.Td>
                            </Table.Tr>
                          ))}
                        </Table.Tbody>
                      </Table>
                    )}
                    {ev.outcomeStory && (
                      <Alert color="ptbInfo" variant="light" py="xs">
                        {ev.outcomeStory}
                      </Alert>
                    )}
                  </Stack>
                </Paper>
              ))}
            </Stack>
          )}
        </Grid.Col>
      </Grid>
    </Stack>
  );
}
