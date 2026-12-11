import {
  Badge,
  Button,
  Card,
  Divider,
  Group,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Text,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Save } from 'lucide-react';
import { useState } from 'react';
import {
  PASSIVE_INTERVAL_MAX,
  PASSIVE_INTERVAL_MIN,
  TAX_INACTIVE_DAYS_MAX,
  fetchMaxBets,
  fetchMiscAssignments,
  fetchPointTypes,
  fetchTaxPolicies,
  fetchTopPointType,
  saveMaxBet,
  saveMiscAssignment,
  savePassivePoints,
  saveTaxPolicy,
  saveTopPointType,
  type MaxBetEntryDto,
  type MiscPointAssignmentDto,
  type PassivePointsDto,
  type PointTypeAdminDto,
  type SaveTaxPolicyRequest,
  type TaxPolicyDto,
} from '../../../../api/settingsAdminApi';
import { QueryErrorAlert } from '../../../../components/QueryErrorAlert';
import { apiErrorMessage, pointSettingsKeys } from './pointSettingsKeys';

const numberFormat = new Intl.NumberFormat();

interface RowDraft<T> {
  rev: number;
  value: T;
}

function useRowDraft<T>(server: T) {
  const [draft, setDraft] = useState<RowDraft<T> | null>(null);
  const value = draft?.value ?? server;
  const set = (patch: Partial<T>) =>
    setDraft((current) => ({ rev: (current?.rev ?? 0) + 1, value: { ...(current?.value ?? server), ...patch } }));
  const clearIf = (rev: number) => setDraft((current) => (current && current.rev === rev ? null : current));
  return { draft, value, set, clearIf, reset: () => setDraft(null) };
}

function clampInt(value: number, min: number, max: number): number {
  return Math.min(max, Math.max(min, Math.round(Number.isFinite(value) ? value : min)));
}

function usePointTypeOptions() {
  const query = useQuery({ queryKey: pointSettingsKeys.pointTypes, queryFn: ({ signal }) => fetchPointTypes(signal) });
  return { query, options: (query.data ?? []).map((p) => ({ value: p.id, label: p.name })) };
}

export function MiscAssignmentsTab() {
  const query = useQuery({ queryKey: pointSettingsKeys.misc, queryFn: ({ signal }) => fetchMiscAssignments(signal) });
  const { query: typesQuery, options } = usePointTypeOptions();

  return (
    <Stack gap="md">
      <Text size="xs" c="dimmed">
        Edit miscellaneous point mappings here. Dedicated games, activities, giveaways, and raffle point types are managed in their
        own settings or actions.
      </Text>
      {query.isLoading || typesQuery.isLoading ? (
        <Stack gap="xs">{[0, 1, 2].map((i) => <Skeleton key={i} height={36} />)}</Stack>
      ) : query.isError && !query.data ? (
        <QueryErrorAlert title="Could not load point assignments" error={query.error} onRetry={() => void query.refetch()} />
      ) : typesQuery.isError && !typesQuery.data ? (
        <QueryErrorAlert title="Could not load point types" error={typesQuery.error} onRetry={() => void typesQuery.refetch()} />
      ) : (query.data ?? []).length === 0 ? (
        <Text size="sm" c="dimmed" ta="center" py="lg">
          No miscellaneous point assignments.
        </Text>
      ) : (
        <Table.ScrollContainer minWidth={480}>
          <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Name</Table.Th>
                <Table.Th>Point Type</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {(query.data ?? []).map((a) => (
                <MiscAssignmentRow key={a.gameName} assignment={a} options={options} />
              ))}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
      )}
    </Stack>
  );
}

function MiscAssignmentRow({ assignment, options }: { assignment: MiscPointAssignmentDto; options: { value: string; label: string }[] }) {
  const queryClient = useQueryClient();
  const mutation = useMutation({
    mutationFn: (pointTypeId: string) => saveMiscAssignment(assignment.gameName, pointTypeId),
    onSuccess: (_, pointTypeId) => {
      queryClient.setQueryData<MiscPointAssignmentDto[]>(pointSettingsKeys.misc, (prev) =>
        prev?.map((a) => (a.gameName === assignment.gameName ? { ...a, pointTypeId } : a))
      );
      notifications.show({ title: 'Assignment Saved', message: `${assignment.gameName} updated.`, color: 'ptbSuccess' });
    },
    onError: (err) =>
      notifications.show({
        title: 'Save Failed',
        message: `${apiErrorMessage(err)} Reverted to the stored value.`,
        color: 'ptbError',
      }),
    onSettled: () => void queryClient.invalidateQueries({ queryKey: pointSettingsKeys.misc }),
  });
  const value = mutation.isPending ? mutation.variables ?? null : assignment.pointTypeId;

  return (
    <Table.Tr>
      <Table.Td><Text size="sm" fw={600}>{assignment.gameName}</Text></Table.Td>
      <Table.Td>
        <Select
          size="xs"
          maw={260}
          aria-label={`Point type for ${assignment.gameName}`}
          data={options}
          value={value}
          allowDeselect={false}
          disabled={mutation.isPending}
          onChange={(v) => v && v !== assignment.pointTypeId && mutation.mutate(v)}
        />
      </Table.Td>
    </Table.Tr>
  );
}

export function MaxBetTab() {
  const query = useQuery({ queryKey: pointSettingsKeys.maxBets, queryFn: ({ signal }) => fetchMaxBets(signal) });

  return (
    <Stack gap="md">
      <Text size="xs" c="dimmed">
        Set the default wager cap for each point type when a game uses 0 for its max limit. Individual games can override this
        default with a higher or lower value. Dice Roll awards payouts without a wager. Existing setups inherit the previous global
        default until a point-type value is saved.
      </Text>
      {query.isLoading ? (
        <Stack gap="xs">{[0, 1].map((i) => <Skeleton key={i} height={40} />)}</Stack>
      ) : !query.data ? (
        <QueryErrorAlert title="Could not load max bet settings" error={query.error} onRetry={() => void query.refetch()} />
      ) : query.data.entries.length === 0 ? (
        <Text size="sm" c="dimmed" ta="center" py="lg">No point types found.</Text>
      ) : (
        <Table.ScrollContainer minWidth={480}>
          <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Point Type</Table.Th>
                <Table.Th>Default Max Bet</Table.Th>
                <Table.Th ta="right">Actions</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {query.data.entries.map((e) => (
                <MaxBetRow key={e.pointTypeId} entry={e} maximum={query.data.maximumAllowed} />
              ))}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
      )}
    </Stack>
  );
}

function MaxBetRow({ entry, maximum }: { entry: MaxBetEntryDto; maximum: number }) {
  const queryClient = useQueryClient();
  const row = useRowDraft({ maxBet: entry.maxBet });
  const mutation = useMutation({
    mutationFn: (vars: { rev: number; maxBet: number }) => saveMaxBet(entry.pointTypeId, vars.maxBet),
    onSuccess: async (_, vars) => {
      await queryClient.invalidateQueries({ queryKey: pointSettingsKeys.maxBets });
      row.clearIf(vars.rev);
      notifications.show({ title: 'Max Bet Saved', message: `Max Bet for ${entry.pointTypeName} saved.`, color: 'ptbSuccess' });
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: apiErrorMessage(err), color: 'ptbError' }),
  });

  return (
    <Table.Tr>
      <Table.Td><Text size="sm" fw={700}>{entry.pointTypeName}</Text></Table.Td>
      <Table.Td>
        <NumberInput
          size="xs"
          maw={220}
          aria-label={`Max bet for ${entry.pointTypeName}`}
          min={1}
          max={maximum}
          allowDecimal={false}
          allowNegative={false}
          thousandSeparator=","
          value={row.value.maxBet}
          onChange={(v) => typeof v === 'number' && row.set({ maxBet: v })}
          onBlur={() => {
            const clamped = clampInt(row.value.maxBet, 1, maximum);
            if (clamped !== row.value.maxBet) row.set({ maxBet: clamped });
          }}
        />
      </Table.Td>
      <Table.Td>
        <Group justify="flex-end">
          <Button
            size="xs"
            variant="outline"
            leftSection={<Save size={14} />}
            disabled={!row.draft}
            loading={mutation.isPending}
            onClick={() => row.draft && mutation.mutate({ rev: row.draft.rev, maxBet: clampInt(row.value.maxBet, 1, maximum) })}
            aria-label={`Save max bet for ${entry.pointTypeName}`}
          >
            Save
          </Button>
        </Group>
      </Table.Td>
    </Table.Tr>
  );
}

export function TaxTab() {
  const query = useQuery({ queryKey: pointSettingsKeys.tax, queryFn: ({ signal }) => fetchTaxPolicies(signal) });

  return (
    <Stack gap="md">
      <Text size="xs" c="dimmed">
        When a stream ends, enabled currencies are taxed once after 30 minutes if the bot is still offline. Other point types are
        unaffected unless enabled here.
      </Text>
      {query.isLoading ? (
        <Stack gap="xs">{[0, 1].map((i) => <Skeleton key={i} height={40} />)}</Stack>
      ) : query.isError && !query.data ? (
        <QueryErrorAlert title="Could not load tax settings" error={query.error} onRetry={() => void query.refetch()} />
      ) : (query.data ?? []).length === 0 ? (
        <Text size="sm" c="dimmed" ta="center" py="lg">No point types found.</Text>
      ) : (
        <Table.ScrollContainer minWidth={900}>
          <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Point Type</Table.Th>
                <Table.Th>Enabled</Table.Th>
                <Table.Th>Inactive Days</Table.Th>
                <Table.Th>Minimum Balance</Table.Th>
                <Table.Th>Tax %</Table.Th>
                <Table.Th>Maximum Deduction</Table.Th>
                <Table.Th ta="right">Actions</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {(query.data ?? []).map((p) => <TaxRow key={p.pointTypeId} policy={p} />)}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
      )}
    </Stack>
  );
}

function TaxRow({ policy }: { policy: TaxPolicyDto }) {
  const queryClient = useQueryClient();
  const row = useRowDraft<SaveTaxPolicyRequest>({
    enabled: policy.enabled,
    inactiveDays: policy.inactiveDays,
    minimumBalance: policy.minimumBalance,
    percentage: policy.percentage,
    maximumDeduction: policy.maximumDeduction,
  });
  const v = row.value;
  const mutation = useMutation({
    mutationFn: (vars: { rev: number; policy: SaveTaxPolicyRequest }) => saveTaxPolicy(policy.pointTypeId, vars.policy),
    onSuccess: async (_, vars) => {
      await queryClient.invalidateQueries({ queryKey: pointSettingsKeys.tax });
      row.clearIf(vars.rev);
      notifications.show({ title: 'Tax Saved', message: `Tax settings for ${policy.pointTypeName} saved.`, color: 'ptbSuccess' });
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: apiErrorMessage(err), color: 'ptbError' }),
  });
  const name = policy.pointTypeName;

  return (
    <Table.Tr>
      <Table.Td><Text size="sm" fw={700}>{name}</Text></Table.Td>
      <Table.Td>
        <Switch aria-label={`Enable tax for ${name}`} checked={v.enabled} onChange={(e) => row.set({ enabled: e.currentTarget.checked })} />
      </Table.Td>
      <Table.Td>
        <NumberInput
          size="xs"
          w={110}
          aria-label={`Inactive days for ${name}`}
          min={1}
          max={TAX_INACTIVE_DAYS_MAX}
          allowDecimal={false}
          allowNegative={false}
          value={v.inactiveDays}
          onChange={(n) => typeof n === 'number' && row.set({ inactiveDays: n })}
          onBlur={() => {
            const clamped = clampInt(v.inactiveDays, 1, TAX_INACTIVE_DAYS_MAX);
            if (clamped !== v.inactiveDays) row.set({ inactiveDays: clamped });
          }}
        />
      </Table.Td>
      <Table.Td>
        <NumberInput
          size="xs"
          w={150}
          aria-label={`Minimum balance for ${name}`}
          min={0}
          allowDecimal={false}
          allowNegative={false}
          thousandSeparator=","
          value={v.minimumBalance}
          onChange={(n) => typeof n === 'number' && row.set({ minimumBalance: n })}
          onBlur={() => {
            const clamped = clampInt(v.minimumBalance, 0, Number.MAX_SAFE_INTEGER);
            if (clamped !== v.minimumBalance) row.set({ minimumBalance: clamped });
          }}
        />
      </Table.Td>
      <Table.Td>
        <NumberInput
          size="xs"
          w={100}
          aria-label={`Tax percentage for ${name}`}
          min={0}
          max={100}
          step={0.1}
          decimalScale={4}
          allowNegative={false}
          value={v.percentage}
          onChange={(n) => typeof n === 'number' && row.set({ percentage: n })}
          onBlur={() => {
            const clamped = Math.min(100, Math.max(0, Number.isFinite(v.percentage) ? v.percentage : 0));
            if (clamped !== v.percentage) row.set({ percentage: clamped });
          }}
        />
      </Table.Td>
      <Table.Td>
        <NumberInput
          size="xs"
          w={170}
          aria-label={`Maximum deduction for ${name}`}
          min={0}
          allowDecimal={false}
          allowNegative={false}
          thousandSeparator=","
          value={v.maximumDeduction}
          onChange={(n) => typeof n === 'number' && row.set({ maximumDeduction: n })}
          onBlur={() => {
            const clamped = clampInt(v.maximumDeduction, 0, Number.MAX_SAFE_INTEGER);
            if (clamped !== v.maximumDeduction) row.set({ maximumDeduction: clamped });
          }}
        />
      </Table.Td>
      <Table.Td>
        <Group justify="flex-end">
          <Button
            size="xs"
            variant="outline"
            leftSection={<Save size={14} />}
            disabled={!row.draft}
            loading={mutation.isPending}
            onClick={() => row.draft && mutation.mutate({ rev: row.draft.rev, policy: v })}
            aria-label={`Save tax settings for ${name}`}
          >
            Save
          </Button>
        </Group>
      </Table.Td>
    </Table.Tr>
  );
}

export function TopTab() {
  const queryClient = useQueryClient();
  const query = useQuery({ queryKey: pointSettingsKeys.top, queryFn: ({ signal }) => fetchTopPointType(signal) });
  const { query: typesQuery, options } = usePointTypeOptions();
  const [draft, setDraft] = useState<RowDraft<string> | null>(null);
  const selected = draft?.value ?? query.data?.pointTypeId ?? null;

  const mutation = useMutation({
    mutationFn: (vars: { rev: number; pointTypeId: string }) => saveTopPointType(vars.pointTypeId),
    onSuccess: async (_, vars) => {
      await queryClient.invalidateQueries({ queryKey: pointSettingsKeys.top });
      setDraft((current) => (current && current.rev === vars.rev ? null : current));
      notifications.show({ title: 'Top Saved', message: 'Default Top leaderboard point type saved.', color: 'ptbSuccess' });
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: apiErrorMessage(err), color: 'ptbError' }),
  });

  return (
    <Stack gap="md">
      <Text size="xs" c="dimmed">
        The selected point type is used by !top5 and !top10 when no type is specified. To show another currency, include its exact
        point type name, for example !top10 Tickets. Time, tournament, and loudest leaderboards are independent.
      </Text>
      {query.isLoading || typesQuery.isLoading ? (
        <Skeleton height={60} maw={420} />
      ) : query.isError && !query.data ? (
        <QueryErrorAlert title="Could not load Top settings" error={query.error} onRetry={() => void query.refetch()} />
      ) : typesQuery.isError && !typesQuery.data ? (
        <QueryErrorAlert title="Could not load point types" error={typesQuery.error} onRetry={() => void typesQuery.refetch()} />
      ) : (
        <Group align="flex-end" gap="sm" wrap="wrap">
          <Select
            label="Default point type"
            w={280}
            data={options}
            value={selected}
            allowDeselect={false}
            onChange={(v) => v && setDraft((current) => ({ rev: (current?.rev ?? 0) + 1, value: v }))}
          />
          <Button
            leftSection={<Save size={15} />}
            disabled={!draft}
            loading={mutation.isPending}
            onClick={() => draft && mutation.mutate({ rev: draft.rev, pointTypeId: draft.value })}
          >
            Save
          </Button>
        </Group>
      )}
    </Stack>
  );
}

export function PassivePointsTab() {
  const query = useQuery({ queryKey: pointSettingsKeys.pointTypes, queryFn: ({ signal }) => fetchPointTypes(signal) });

  return (
    <Stack gap="md">
      <Text size="xs" c="dimmed">
        Configure periodic passive point payouts independently for each Point Type while the stream is live. Categories are
        additive (stacking): Lurkers receive All Viewers, Active Chatters receive All Viewers + Active Viewers, and Subscribers in
        chat are always considered active and receive All Viewers + Active Viewers + Subscribers.
      </Text>
      {query.isLoading ? (
        <SimpleGrid cols={{ base: 1, md: 2 }}>{[0, 1].map((i) => <Skeleton key={i} height={300} />)}</SimpleGrid>
      ) : query.isError && !query.data ? (
        <QueryErrorAlert title="Could not load point types" error={query.error} onRetry={() => void query.refetch()} />
      ) : (query.data ?? []).length === 0 ? (
        <Text size="sm" c="dimmed" ta="center" py="lg">No point types found.</Text>
      ) : (
        <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md">
          {(query.data ?? []).map((p) => <PassiveCard key={p.id} pointType={p} />)}
        </SimpleGrid>
      )}
    </Stack>
  );
}

export function passiveSummary(p: PassivePointsDto) {
  const interval = Math.max(1, p.intervalMinutes);
  const perHour = (n: number) => Math.round((n * 60) / interval);
  const lurker = p.allViewers;
  const active = p.allViewers + p.activeViewers;
  const sub = active + p.subscribers;
  return {
    interval,
    rows: [
      { label: 'Lurkers (All Viewers)', perInterval: lurker, perHour: perHour(lurker), color: undefined },
      { label: 'Active Viewers (All + Active)', perInterval: active, perHour: perHour(active), color: 'ptbInfo' },
      { label: 'Subscribers (All + Active + Sub)', perInterval: sub, perHour: perHour(sub), color: 'ptbSuccess' },
    ],
  };
}

function PassiveCard({ pointType }: { pointType: PointTypeAdminDto }) {
  const queryClient = useQueryClient();
  const row = useRowDraft<PassivePointsDto>(pointType.passive);
  const v = row.value;
  const summary = passiveSummary(v);
  const name = pointType.name;

  const mutation = useMutation({
    mutationFn: (vars: { rev: number; passive: PassivePointsDto }) => savePassivePoints(pointType.id, vars.passive),
    onSuccess: async (_, vars) => {
      await queryClient.invalidateQueries({ queryKey: pointSettingsKeys.pointTypes });
      row.clearIf(vars.rev);
      notifications.show({ title: 'Passive Points Saved', message: `Saved passive points settings for ${name}.`, color: 'ptbSuccess' });
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: apiErrorMessage(err), color: 'ptbError' }),
  });

  const amountInput = (key: 'allViewers' | 'activeViewers' | 'subscribers', label: string, description: string) => (
    <NumberInput
      label={label}
      description={description}
      min={0}
      allowDecimal={false}
      allowNegative={false}
      thousandSeparator=","
      value={v[key]}
      onChange={(n) => typeof n === 'number' && row.set({ [key]: n } as Partial<PassivePointsDto>)}
      onBlur={() => {
        const clamped = clampInt(v[key], 0, Number.MAX_SAFE_INTEGER);
        if (clamped !== v[key]) row.set({ [key]: clamped } as Partial<PassivePointsDto>);
      }}
    />
  );

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group justify="space-between" align="flex-start" wrap="nowrap">
          <div>
            <Text fw={700}>{name}</Text>
            {pointType.description && <Text size="xs" c="dimmed">{pointType.description}</Text>}
          </div>
          <Switch
            label={v.enabled ? 'Enabled' : 'Disabled'}
            aria-label={`Enable passive points for ${name}`}
            checked={v.enabled}
            onChange={(e) => row.set({ enabled: e.currentTarget.checked })}
          />
        </Group>
        <NumberInput
          label="Payout Interval (Minutes)"
          description="How often passive points are awarded for this point type while the stream is live (minimum 1 minute)."
          min={PASSIVE_INTERVAL_MIN}
          max={PASSIVE_INTERVAL_MAX}
          allowDecimal={false}
          allowNegative={false}
          value={v.intervalMinutes}
          onChange={(n) => typeof n === 'number' && row.set({ intervalMinutes: n })}
          onBlur={() => {
            const clamped = clampInt(v.intervalMinutes, PASSIVE_INTERVAL_MIN, PASSIVE_INTERVAL_MAX);
            if (clamped !== v.intervalMinutes) row.set({ intervalMinutes: clamped });
          }}
        />
        <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
          {amountInput('allViewers', 'All Viewers', 'Base points for everyone in chat')}
          {amountInput('activeViewers', 'Active Viewers Bonus', 'Extra points for active chatters & subs')}
          {amountInput('subscribers', 'Subscribers Bonus', 'Extra points for subscribers')}
        </SimpleGrid>
        <Paper withBorder p="sm" radius="sm">
          <Text size="xs" fw={700} c="dimmed" tt="uppercase">
            Effective payout summary (every {summary.interval} min / per hour)
          </Text>
          <Divider my={6} />
          <Stack gap={4}>
            {summary.rows.map((r) => (
              <Group key={r.label} justify="space-between">
                <Text size="sm">{r.label}</Text>
                <Badge variant="light" color={r.color ?? 'gray'}>
                  {numberFormat.format(r.perInterval)} ({numberFormat.format(r.perHour)} / hr)
                </Badge>
              </Group>
            ))}
          </Stack>
        </Paper>
        <Group>
          <Button
            leftSection={<Save size={15} />}
            disabled={!row.draft}
            loading={mutation.isPending}
            onClick={() => row.draft && mutation.mutate({ rev: row.draft.rev, passive: v })}
          >
            Save {name} Passive Settings
          </Button>
        </Group>
      </Stack>
    </Card>
  );
}
