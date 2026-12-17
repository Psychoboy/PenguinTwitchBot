import { Alert, Button, Group, Paper, SimpleGrid, Skeleton, Slider, Stack, Table, Text } from '@mantine/core';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { RotateCcw } from 'lucide-react';
import { useState } from 'react';
import { tryFishingOdds, type FishingOddsDto } from '../../../api/fishingToolsApi';

export const WHAT_IF_KEY = ['fishing-what-if'];

const CHANCES: { key: keyof FishingOddsDto; label: string; max: number; step: number }[] = [
  { key: 'lineSnapChance', label: 'Line Snap', max: 0.1, step: 0.001 },
  { key: 'rodSnapChance', label: 'Rod Snap', max: 0.02, step: 0.0001 },
  { key: 'reelJamChance', label: 'Reel Jam', max: 0.1, step: 0.001 },
  { key: 'tackleBoxLostChance', label: 'Tackle Box Loss', max: 0.05, step: 0.001 },
  { key: 'netBreakChance', label: 'Net Break', max: 0.05, step: 0.001 },
];

const percent = (value: number) => `${(value * 100).toFixed(2)}%`;
const multiplier = (value: number) => `${value.toFixed(2)}x`;
const gold = (value: number) => `${value.toFixed(1)}g`;
const weeks = (value: number | null) => (value == null ? 'Never' : value.toFixed(1));

export function FishingWhatIfTab() {
  const [odds, setOdds] = useState<FishingOddsDto | null>(null);
  const query = useQuery({
    queryKey: [...WHAT_IF_KEY, odds],
    queryFn: ({ signal }) => tryFishingOdds(odds, signal),
    placeholderData: keepPreviousData,
    refetchOnWindowFocus: false,
  });

  if (query.isError) {
    return (
      <Alert color="ptbError" title="Couldn't work out the result">
        {query.error instanceof Error ? query.error.message : 'Try again.'}
      </Alert>
    );
  }
  if (!query.data) return <Skeleton height={320} />;

  const result = query.data;
  const shown = odds ?? result.current;
  const change = (key: keyof FishingOddsDto, value: number) => setOdds({ ...shown, [key]: value });

  return (
    <Stack gap="md">
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="md">
          <Group justify="space-between" wrap="wrap">
            <Text size="sm">
              Try other odds here. Nothing changes for viewers until you enter them in the fishing settings.
            </Text>
            <Button
              size="xs"
              variant="outline"
              leftSection={<RotateCcw size={13} />}
              disabled={!odds}
              onClick={() => setOdds(null)}
            >
              Back to Current Settings
            </Button>
          </Group>
          <SimpleGrid cols={{ base: 1, sm: 2, lg: 3 }} spacing="lg">
            {CHANCES.map(({ key, label, max, step }) => (
              <OddsSlider
                key={key}
                label={label}
                format={percent}
                max={Math.max(max, result.current[key])}
                step={step}
                value={shown[key]}
                onChange={(value) => change(key, value)}
              />
            ))}
            <OddsSlider
              label="Repair Cost Multiplier"
              format={multiplier}
              max={Math.max(1, result.current.repairCostMultiplier)}
              step={0.05}
              value={shown.repairCostMultiplier}
              onChange={(value) => change('repairCostMultiplier', value)}
            />
          </SimpleGrid>
          {shown.repairCostMultiplier === 0 && (
            <Text size="xs" c="dimmed">At 0, gear can't be repaired. Players buy it again when it wears out.</Text>
          )}
        </Stack>
      </Paper>

      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="xs">
          <Text fw={700} size="sm">Gold per Cast</Text>
          <Table.ScrollContainer minWidth={640}>
            <Table striped verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Gear</Table.Th>
                  <Table.Th>Earned</Table.Th>
                  <Table.Th>Repairs</Table.Th>
                  <Table.Th>Accidents</Table.Th>
                  <Table.Th>Kept</Table.Th>
                  <Table.Th>Kept with Current Settings</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {result.sets.map((row) => (
                  <Table.Tr key={row.set}>
                    <Table.Td>
                      <Text size="sm" fw={600}>{row.set === 0 ? 'No gear' : `Set ${row.set}`}</Text>
                      <Text size="xs" c="dimmed">{row.items.join(', ')}</Text>
                    </Table.Td>
                    <Table.Td>{gold(row.changed.earned)}</Table.Td>
                    <Table.Td>{gold(row.changed.repairs)}</Table.Td>
                    <Table.Td>{gold(row.changed.accidents)}</Table.Td>
                    <Table.Td>
                      <Text size="sm" fw={700} c={row.changed.net > 0 ? 'ptbSuccess' : 'ptbError'}>
                        {gold(row.changed.net)}
                      </Text>
                    </Table.Td>
                    <Table.Td>{gold(row.currentNet)}</Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        </Stack>
      </Paper>

      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="xs">
          <Text fw={700} size="sm">Weeks to Earn Every Set from Zero</Text>
          <Table striped verticalSpacing="xs" className="ptb-table">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Players</Table.Th>
                <Table.Th>Current Settings</Table.Th>
                <Table.Th>With These Odds</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {result.weeks.map((row) => (
                <Table.Tr key={row.group}>
                  <Table.Td>{row.group}</Table.Td>
                  <Table.Td>{weeks(row.currentWeeks)}</Table.Td>
                  <Table.Td><b>{weeks(row.changedWeeks)}</b></Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        </Stack>
      </Paper>
    </Stack>
  );
}

function OddsSlider({
  label,
  format,
  max,
  step,
  value,
  onChange,
}: {
  label: string;
  format: (value: number) => string;
  max: number;
  step: number;
  value: number;
  onChange: (value: number) => void;
}) {
  const [dragged, setDragged] = useState<number | null>(null);
  const shown = dragged ?? value;
  return (
    <div>
      <Text size="xs">{label}: <b>{format(shown)}</b></Text>
      <Slider
        thumbLabel={label}
        min={0}
        max={max}
        step={step}
        label={format}
        value={shown}
        onChange={setDragged}
        onChangeEnd={(next) => {
          setDragged(null);
          onChange(next);
        }}
      />
    </div>
  );
}
