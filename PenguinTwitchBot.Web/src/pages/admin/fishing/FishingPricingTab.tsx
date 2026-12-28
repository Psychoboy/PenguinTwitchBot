import {
  Alert,
  Badge,
  Button,
  Group,
  NumberInput,
  Paper,
  Select,
  Skeleton,
  Stack,
  Table,
  Text,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowRight, Check, Save } from 'lucide-react';
import { useRef, useState } from 'react';
import {
  applyFishingPricing,
  fetchFishingPricingSettings,
  previewFishingPricing,
  saveFishingHabits,
  type FishingHabitsDto,
  type FishingPricingSettingsDto,
  type PricingPreviewResponseDto,
} from '../../../api/fishingToolsApi';

const SETTINGS_KEY = ['fishing-pricing-settings'];

const GROUP_LABELS: Record<string, string> = {
  Casual: 'Casual (least active third)',
  Regular: 'Regular (middle third)',
  Heavy: 'Heavy (most active third)',
};

const formatDate = (value: string) => new Date(value).toLocaleDateString();
const formatWeeks = (weeks: number | null) => (weeks == null ? 'Never' : weeks.toFixed(1));
const errorMessage = (err: unknown, fallback: string) => (err instanceof Error ? err.message : fallback);

export function FishingPricingTab({ onChanged }: { onChanged: () => void }) {
  const query = useQuery({
    queryKey: SETTINGS_KEY,
    queryFn: ({ signal }) => fetchFishingPricingSettings(signal),
    refetchOnWindowFocus: false,
  });

  if (query.isError) {
    return (
      <Alert color="ptbError" title="Couldn't load the pricing settings">
        {errorMessage(query.error, 'Try again.')}
      </Alert>
    );
  }
  if (!query.data) return <Skeleton height={180} />;
  return (
    <PricingForm
      initial={query.data.settings}
      savedHabits={query.data.savedHabits ?? null}
      onChanged={onChanged}
    />
  );
}

function PricingForm({
  initial,
  savedHabits,
  onChanged,
}: {
  initial: FishingPricingSettingsDto;
  savedHabits: FishingHabitsDto | null;
  onChanged: () => void;
}) {
  const queryClient = useQueryClient();
  const [weeks, setWeeks] = useState<number | string>(initial.targetWeeks);
  const [group, setGroup] = useState(initial.playerGroup);
  const [days, setDays] = useState<number | string>(initial.historyDays);
  const [bonusTime, setBonusTime] = useState<number | string>(initial.bonusTimePercent ?? '');
  const [bonusLuck, setBonusLuck] = useState<number | string>(initial.bonusLuckMultiplier);
  const [preview, setPreview] = useState<PricingPreviewResponseDto | null>(null);
  const seqRef = useRef(0);

  const clearPreview = () => {
    seqRef.current += 1;
    setPreview(null);
  };

  const previewMutation = useMutation({
    mutationFn: ({ settings }: { settings: FishingPricingSettingsDto; seq: number }) =>
      previewFishingPricing(settings),
    onSuccess: (res, vars) => {
      if (vars.seq === seqRef.current) setPreview(res);
      onChanged();
    },
    onError: (err, vars) => {
      if (vars.seq !== seqRef.current) return;
      notifications.show({ color: 'ptbError', message: errorMessage(err, 'Failed to calculate recommended prices.') });
    },
  });

  const calculate = () => {
    seqRef.current += 1;
    previewMutation.mutate({
      settings: {
        targetWeeks: Number(weeks) || 26,
        playerGroup: group,
        historyDays: Number(days) || 90,
        bonusTimePercent: bonusTime === '' ? null : Number(bonusTime),
        bonusLuckMultiplier: Number(bonusLuck) || 2,
      },
      seq: seqRef.current,
    });
  };

  const applyMutation = useMutation({
    mutationFn: applyFishingPricing,
    onSuccess: (res) => {
      notifications.show({
        color: 'ptbSuccess',
        message: `Updated prices for ${res.updatedCount} item(s).`,
      });
      clearPreview();
      onChanged();
    },
    onError: (err) =>
      notifications.show({ color: 'ptbError', message: errorMessage(err, 'Failed to apply recommended prices.') }),
  });

  const saveHabitsMutation = useMutation({
    mutationFn: saveFishingHabits,
    onSuccess: () => {
      notifications.show({ color: 'ptbSuccess', message: 'Saved how your viewers fish now.' });
      void queryClient.invalidateQueries({ queryKey: SETTINGS_KEY });
    },
    onError: (err) =>
      notifications.show({ color: 'ptbError', message: errorMessage(err, 'Failed to save habits.') }),
  });

  return (
    <Stack gap="md">
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="md">
          <Group align="flex-end" gap="sm" wrap="wrap">
            <NumberInput
              size="xs"
              label="Weeks to Earn Every Set"
              description="Starting from zero"
              inputWrapperOrder={['label', 'description', 'input', 'error']}
              min={1}
              max={260}
              allowDecimal={false}
              value={weeks}
              onChange={(v) => {
                setWeeks(v);
                clearPreview();
              }}
              w={180}
            />
            <Select
              size="xs"
              label="Price For"
              description="Whose weeks to aim for"
              inputWrapperOrder={['label', 'description', 'input', 'error']}
              allowDeselect={false}
              data={Object.entries(GROUP_LABELS).map(([value, label]) => ({ value, label }))}
              value={group}
              onChange={(v) => {
                if (!v) return;
                setGroup(v);
                clearPreview();
              }}
              w={220}
            />
            <NumberInput
              size="xs"
              label="Days of History"
              description="How far back to look"
              inputWrapperOrder={['label', 'description', 'input', 'error']}
              min={14}
              max={730}
              allowDecimal={false}
              value={days}
              onChange={(v) => {
                setDays(v);
                clearPreview();
              }}
              w={150}
            />
            <NumberInput
              size="xs"
              label="Bonus Time"
              description="Casts in a frenzy or Boost Mode"
              inputWrapperOrder={['label', 'description', 'input', 'error']}
              placeholder="Automatic"
              min={0}
              max={100}
              suffix="%"
              value={bonusTime}
              onChange={(v) => {
                setBonusTime(v);
                clearPreview();
              }}
              w={200}
            />
            <NumberInput
              size="xs"
              label="Bonus Luck"
              description="Usual multiplier"
              inputWrapperOrder={['label', 'description', 'input', 'error']}
              min={1}
              max={10}
              step={0.5}
              suffix="x"
              value={bonusLuck}
              onChange={(v) => {
                setBonusLuck(v);
                clearPreview();
              }}
              w={130}
            />
            <Button
              size="xs"
              variant="light"
              loading={previewMutation.isPending}
              onClick={calculate}
            >
              Calculate Prices
            </Button>
            {preview && preview.items.length > 0 && (
              <Button
                size="xs"
                color="ptbSuccess"
                leftSection={<Check size={13} />}
                loading={applyMutation.isPending}
                onClick={() => applyMutation.mutate(preview.recommendedPrices)}
              >
                Apply Recommendations
              </Button>
            )}
          </Group>

          <Group gap="sm">
            <Button
              size="xs"
              variant="outline"
              leftSection={<Save size={13} />}
              loading={saveHabitsMutation.isPending}
              onClick={() => saveHabitsMutation.mutate()}
            >
              Save Viewer Habits
            </Button>
            <Text size="xs" c="dimmed">
              {savedHabits
                ? `Last saved ${formatDate(savedHabits.to)}, from ${savedHabits.streams} streams.`
                : 'Nothing saved yet.'}{' '}
              Used after a reset, until there are 8 new streams. A reset saves them for you.
            </Text>
          </Group>
        </Stack>
      </Paper>

      {preview && (
        <>
          <HabitsPanel preview={preview} />
          <SetsPanel preview={preview} />
          <PricesPanel preview={preview} />
        </>
      )}
    </Stack>
  );
}

function HabitsPanel({ preview }: { preview: PricingPreviewResponseDto }) {
  const { habits, habitsSource, bonusTimePercent } = preview;
  const summary =
    habitsSource === 'Default'
      ? 'Nobody has fished in this period and nothing is saved, so these are estimates.'
      : `${habitsSource === 'Saved' ? 'Saved habits' : 'Recent habits'}, ${formatDate(habits.from)} to ${formatDate(habits.to)}: ${habits.streams} streams (${habits.streamsPerWeek.toFixed(1)} a week), ${habits.players} players.`;

  return (
    <Paper withBorder p="md" radius="sm" className="ptb-surface">
      <Stack gap="xs">
        <Text fw={700} size="sm">How Your Viewers Fish</Text>
        <Text size="xs" c="dimmed">
          {summary} Bonus time used: {bonusTimePercent.toFixed(0)}%.
        </Text>
        <Table.ScrollContainer minWidth={480}>
          <Table striped verticalSpacing="xs" className="ptb-table">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Players</Table.Th>
                <Table.Th>Streams Attended</Table.Th>
                <Table.Th>Casts per Stream</Table.Th>
                <Table.Th>Casts per Week</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {habits.groups.map((row) => (
                <Table.Tr key={row.group}>
                  <Table.Td>{GROUP_LABELS[row.group] ?? row.group}</Table.Td>
                  <Table.Td>{row.attendancePercent.toFixed(0)}%</Table.Td>
                  <Table.Td>{row.castsPerStream.toFixed(1)}</Table.Td>
                  <Table.Td>{row.castsPerWeek.toFixed(1)}</Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
      </Stack>
    </Paper>
  );
}

function SetsPanel({ preview }: { preview: PricingPreviewResponseDto }) {
  if (preview.sets.length === 0) return null;
  return (
    <Paper withBorder p="md" radius="sm" className="ptb-surface">
      <Stack gap="xs">
        <Text fw={700} size="sm">Weeks to Earn Each Set from Zero</Text>
        <Text size="xs" c="dimmed">Current prices, then recommended prices.</Text>
        <Table.ScrollContainer minWidth={600}>
          <Table striped verticalSpacing="xs" className="ptb-table">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Set</Table.Th>
                <Table.Th>Items</Table.Th>
                {preview.habits.groups.map((x) => <Table.Th key={x.group}>{x.group}</Table.Th>)}
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {preview.sets.map((set) => (
                <Table.Tr key={set.set}>
                  <Table.Td>{set.set}</Table.Td>
                  <Table.Td><Text size="xs">{set.items.join(', ')}</Text></Table.Td>
                  {set.weeks.map((x) => (
                    <Table.Td key={x.group} style={{ whiteSpace: 'nowrap' }}>
                      {formatWeeks(x.currentWeeks)} → <b>{formatWeeks(x.recommendedWeeks)}</b>
                    </Table.Td>
                  ))}
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
      </Stack>
    </Paper>
  );
}

function PricesPanel({ preview }: { preview: PricingPreviewResponseDto }) {
  return (
    <Paper withBorder p="md" radius="sm" className="ptb-surface">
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
            {preview.items.map((row) => (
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
    </Paper>
  );
}
