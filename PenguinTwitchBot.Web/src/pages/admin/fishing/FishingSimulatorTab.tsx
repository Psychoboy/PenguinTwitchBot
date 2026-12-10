import {
  Accordion,
  Alert,
  Badge,
  Button,
  Group,
  MultiSelect,
  NumberInput,
  Paper,
  Progress,
  SimpleGrid,
  Stack,
  Table,
  Text,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import { FlaskConical, Star } from 'lucide-react';
import { useMemo, useRef, useState } from 'react';
import {
  formatBoostAmount,
  getBoostTypeLabel,
  runFishingSimulation,
  type FishingShopItemAdminDto,
  type FishingSimulationResultDto,
} from '../../../api/fishingAdminApi';

interface FishingSimulatorTabProps {
  shopItems: FishingShopItemAdminDto[];
}

export function FishingSimulatorTab({ shopItems }: FishingSimulatorTabProps) {
  const [iterations, setIterations] = useState<number | string>(100);
  const [selectedItemIds, setSelectedItemIds] = useState<string[]>([]);
  const [result, setResult] = useState<FishingSimulationResultDto | null>(null);
  const simSeqRef = useRef(0);

  const enabledItems = useMemo(
    () => shopItems.filter((i) => i.enabled).sort((a, b) => a.name.localeCompare(b.name)),
    [shopItems],
  );

  const simMutation = useMutation({
    mutationFn: (vars: { count: number; items: string[]; seq: number }) =>
      runFishingSimulation(vars.count, vars.items),
    onSuccess: (res, vars) => {
      if (vars.seq !== simSeqRef.current) return;
      setResult(res);
    },
    onError: (err, vars) => {
      if (vars.seq !== simSeqRef.current) return;
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Simulation failed.',
      });
    },
  });

  const handleRun = () => {
    const count =
      typeof iterations === 'number'
        ? Math.min(10000, Math.max(1, Math.round(iterations)))
        : Math.min(10000, Math.max(1, Number.parseInt(String(iterations), 10) || 100));
    simSeqRef.current += 1;
    setResult(null);
    // MultiSelect keeps values whose option was removed (item disabled after selection).
    const enabledIds = new Set(enabledItems.map((i) => i.id));
    const items = selectedItemIds.filter((id) => enabledIds.has(id));
    simMutation.mutate({ count, items, seq: simSeqRef.current });
  };

  return (
    <Stack gap="md">
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Text fw={700} size="sm">Fishing Cast Simulator</Text>
          <Group align="flex-end" gap="sm" wrap="wrap">
            <NumberInput
              size="xs"
              label="Iterations (1 - 10,000)"
              min={1}
              max={10000}
              allowDecimal={false}
              value={iterations}
              onChange={setIterations}
              w={170}
            />
            <MultiSelect
              size="xs"
              label="Equipped / Active Shop Items (optional)"
              searchable
              clearable
              placeholder="Select shop items to simulate..."
              data={enabledItems.map((i) => ({
                value: i.id,
                label: `${i.name} (${getBoostTypeLabel(i.boostType)} ${formatBoostAmount(i.boostAmount)})`,
              }))}
              value={selectedItemIds}
              onChange={setSelectedItemIds}
              style={{ flex: 1, minWidth: 260 }}
            />
            <Button
              size="xs"
              leftSection={<FlaskConical size={14} />}
              loading={simMutation.isPending}
              disabled={simMutation.isPending}
              onClick={handleRun}
            >
              Run Simulation
            </Button>
          </Group>
        </Stack>
      </Paper>

      {result && (
        <Stack gap="md">
          <SimpleGrid cols={{ base: 1, md: 2 }} spacing="sm">
            <Alert color="ptbSuccess" py="xs">
              Completed <b>{result.totalIterations.toLocaleString()}</b> casts: <b>{result.successfulCatches.toLocaleString()}</b> successful catches, <b>{result.failedAttempts.toLocaleString()}</b> failed attempts.
            </Alert>
            <Alert color="ptbInfo" py="xs">
              Line snaps: <b>{result.lineSnapCount}</b> ({(result.appliedLineSnapChance * 100).toFixed(2)}%) · Rod snaps: <b>{result.rodSnapCount}</b> ({(result.appliedRodSnapChance * 100).toFixed(2)}%) · Cast failure rate (all accidents): <b>{result.snapFailureRatePercent.toFixed(2)}%</b>
            </Alert>
          </SimpleGrid>

          <Accordion multiple variant="separated" defaultValue={['rarity', 'stats']}>
            <Accordion.Item value="rarity">
              <Accordion.Control>Rarity Distribution</Accordion.Control>
              <Accordion.Panel>
                <Table striped verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Rarity</Table.Th>
                      <Table.Th>Count</Table.Th>
                      <Table.Th>Share</Table.Th>
                      <Table.Th w={220}>Distribution</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {result.rarityCounts.map((row) => {
                      const pct =
                        result.successfulCatches > 0
                          ? (row.count * 100) / result.successfulCatches
                          : 0;
                      return (
                        <Table.Tr key={row.key}>
                          <Table.Td><Badge size="xs" variant="light">{row.key}</Badge></Table.Td>
                          <Table.Td><Text size="xs">{row.count.toLocaleString()}</Text></Table.Td>
                          <Table.Td><Text size="xs">{pct.toFixed(1)}%</Text></Table.Td>
                          <Table.Td><Progress value={pct} size="sm" /></Table.Td>
                        </Table.Tr>
                      );
                    })}
                  </Table.Tbody>
                </Table>
              </Accordion.Panel>
            </Accordion.Item>

            <Accordion.Item value="stars">
              <Accordion.Control>Star Quality Distribution</Accordion.Control>
              <Accordion.Panel>
                <Table striped verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Stars</Table.Th>
                      <Table.Th>Count</Table.Th>
                      <Table.Th>Share</Table.Th>
                      <Table.Th w={220}>Distribution</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {result.starCounts.map((row) => {
                      const pct =
                        result.successfulCatches > 0
                          ? (row.count * 100) / result.successfulCatches
                          : 0;
                      return (
                        <Table.Tr key={row.key}>
                          <Table.Td>
                            <Group gap={2}>
                              {Array.from({ length: Number(row.key) || 1 }).map((_, idx) => (
                                <Star key={idx} size={12} fill="currentColor" color="var(--mantine-color-yellow-5)" />
                              ))}
                            </Group>
                          </Table.Td>
                          <Table.Td><Text size="xs">{row.count.toLocaleString()}</Text></Table.Td>
                          <Table.Td><Text size="xs">{pct.toFixed(1)}%</Text></Table.Td>
                          <Table.Td><Progress value={pct} size="sm" color="yellow" /></Table.Td>
                        </Table.Tr>
                      );
                    })}
                  </Table.Tbody>
                </Table>
              </Accordion.Panel>
            </Accordion.Item>

            <Accordion.Item value="fish">
              <Accordion.Control>Most Common Fish (Top 10)</Accordion.Control>
              <Accordion.Panel>
                <Table striped verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Fish</Table.Th>
                      <Table.Th>Count</Table.Th>
                      <Table.Th>Share</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {result.topFishCounts.map((row) => {
                      const pct =
                        result.successfulCatches > 0
                          ? (row.count * 100) / result.successfulCatches
                          : 0;
                      return (
                        <Table.Tr key={row.key}>
                          <Table.Td><Text size="xs" fw={600}>{row.key}</Text></Table.Td>
                          <Table.Td><Text size="xs">{row.count.toLocaleString()}</Text></Table.Td>
                          <Table.Td><Text size="xs">{pct.toFixed(1)}%</Text></Table.Td>
                        </Table.Tr>
                      );
                    })}
                  </Table.Tbody>
                </Table>
              </Accordion.Panel>
            </Accordion.Item>

            <Accordion.Item value="stats">
              <Accordion.Control>Statistics Summary</Accordion.Control>
              <Accordion.Panel>
                <Stack gap="sm">
                  <SimpleGrid cols={{ base: 2, sm: 3, md: 5 }} spacing="sm">
                    <Paper withBorder p="xs" radius="sm" ta="center">
                      <Text size="xs" c="dimmed">Total Gold</Text>
                      <Text fw={700} size="sm">{result.totalGold.toLocaleString()}g</Text>
                    </Paper>
                    <Paper withBorder p="xs" radius="sm" ta="center">
                      <Text size="xs" c="dimmed">Snap Replacement Cost</Text>
                      <Text fw={700} size="sm" c="ptbError">-{Math.round(result.snapReplacementCostTotal).toLocaleString()}g</Text>
                    </Paper>
                    <Paper withBorder p="xs" radius="sm" ta="center">
                      <Text size="xs" c="dimmed">Net Gold</Text>
                      <Text fw={700} size="sm" c="ptbSuccess">{Math.round(result.netGoldAfterSnapCosts).toLocaleString()}g</Text>
                    </Paper>
                    <Paper withBorder p="xs" radius="sm" ta="center">
                      <Text size="xs" c="dimmed">Gross Gold / Cast</Text>
                      <Text fw={700} size="sm">{result.averageGold.toFixed(1)}g</Text>
                    </Paper>
                    <Paper withBorder p="xs" radius="sm" ta="center">
                      <Text size="xs" c="dimmed">Net Gold / Cast</Text>
                      <Text fw={700} size="sm">{result.netAverageGoldPerAttempt.toFixed(2)}g</Text>
                    </Paper>
                    <Paper withBorder p="xs" radius="sm" ta="center">
                      <Text size="xs" c="dimmed">Avg Weight</Text>
                      <Text fw={700} size="sm">{result.averageWeight.toFixed(2)} kg</Text>
                    </Paper>
                    <Paper withBorder p="xs" radius="sm" ta="center">
                      <Text size="xs" c="dimmed">Min Weight</Text>
                      <Text fw={700} size="sm">{result.minWeight.toFixed(2)} kg</Text>
                    </Paper>
                    <Paper withBorder p="xs" radius="sm" ta="center">
                      <Text size="xs" c="dimmed">Max Weight</Text>
                      <Text fw={700} size="sm">{result.maxWeight.toFixed(2)} kg</Text>
                    </Paper>
                    <Paper withBorder p="xs" radius="sm" ta="center">
                      <Text size="xs" c="dimmed">Heaviest Fish</Text>
                      <Text fw={700} size="sm">{result.heaviestFish || '-'}</Text>
                    </Paper>
                  </SimpleGrid>

                  {result.itemsUsed.length > 0 && (
                    <Group gap={6} wrap="wrap">
                      <Text size="xs" fw={600}>Items Used:</Text>
                      {result.itemsUsed.map((name) => (
                        <Badge key={name} size="xs" variant="light">{name}</Badge>
                      ))}
                    </Group>
                  )}

                  {result.boostModeUsed && (
                    <Alert color="ptbWarning" py="xs">
                      Boost Mode was active during simulation ({result.boostModeMultiplier}x rarity multiplier).
                    </Alert>
                  )}
                </Stack>
              </Accordion.Panel>
            </Accordion.Item>
          </Accordion>
        </Stack>
      )}
    </Stack>
  );
}
