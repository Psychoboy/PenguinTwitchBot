import {
  Alert,
  Anchor,
  Badge,
  Box,
  Button,
  Card,
  Container,
  Group,
  Modal,
  NumberInput,
  SegmentedControl,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Tabs,
  Text,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Save } from 'lucide-react';
import { useState } from 'react';
import {
  ANALYTICS_RETENTION_LIMITS,
  fetchAnalyticsSettings,
  fetchAnalyticsSummary,
  fetchAnalyticsViewer,
  saveAnalyticsSettings,
  type AnalyticsArea,
  type AnalyticsCategoryDto,
  type AnalyticsSettingsDto,
  type AnalyticsSummaryDto,
} from '../../../api/analyticsAdminApi';
import { ApiError } from '../../../api/client';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { StatTile } from '../../../components/StatTile';

const SETTINGS_KEY = ['admin-analytics', 'settings'];

const RANGES = [
  { value: '7', label: '7 days' },
  { value: '30', label: '30 days' },
  { value: '90', label: '90 days' },
  { value: '365', label: '1 year' },
];

const AREAS: { value: AnalyticsArea; label: string; description: string }[] = [
  { value: 'Commands', label: 'Commands & Rewards', description: 'Chat commands run, denied or on cooldown, plus channel point redemptions.' },
  { value: 'Emotes', label: 'Emotes', description: 'Emotes used in chat messages.' },
  { value: 'Games', label: 'Games', description: 'Minigames joined from chat or the web.' },
  { value: 'Actions', label: 'Actions', description: 'Actions run and failed, and which sub-action types ran.' },
  { value: 'Fishing', label: 'Fishing', description: 'Fish caught, gear and bait used, bought, broken and repaired.' },
  { value: 'PageViews', label: 'Pages', description: 'Website pages opened, counted as totals only.' },
];

const CATEGORY_LABELS: Record<string, string> = {
  Command: 'Commands Run',
  CommandDenied: 'Denied (Permission)',
  CommandCooldown: 'Blocked By Cooldown',
  Reward: 'Channel Point Redemptions',
  Emote: 'Emotes',
  Minigame: 'Games Played',
  Action: 'Actions Run',
  ActionFailure: 'Action Failures',
  SubAction: 'Sub-Action Types',
  FishCaught: 'Fish Caught',
  FishingItemUsed: 'Gear & Bait Used',
  FishingPurchase: 'Shop Purchases',
  FishingRepair: 'Repairs',
  FishingBroken: 'Gear Broken',
  PageView: 'Page Views',
};

const AREA_KEYS: (keyof AnalyticsSettingsDto)[] = ['commands', 'emotes', 'games', 'actions', 'fishing', 'pageViews'];

const numberFormat = new Intl.NumberFormat();

function categoryLabel(category: string) {
  return CATEGORY_LABELS[category] ?? category;
}

function errorMessage(err: unknown) {
  return err instanceof ApiError || err instanceof Error ? err.message : 'Something went wrong.';
}

export function UsageAnalyticsPage() {
  return (
    <AdminAccessGuard>
      <UsageAnalyticsContent />
    </AdminAccessGuard>
  );
}

function UsageAnalyticsContent() {
  const [tab, setTab] = useState<string>('Commands');
  const [days, setDays] = useState('30');

  return (
    <Container size="xl" py="md">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <Stack gap={2}>
            <Title order={2}>Usage Analytics</Title>
            <Text size="sm" c="dimmed">
              See what viewers actually use and what nobody touches, to decide where to spend time next.
            </Text>
          </Stack>
          {tab !== 'settings' && <SegmentedControl aria-label="Date range" data={RANGES} value={days} onChange={setDays} />}
        </Group>
        <Tabs value={tab} onChange={(value) => setTab(value ?? 'Commands')} keepMounted={false}>
          <Tabs.List>
            {AREAS.map((area) => (
              <Tabs.Tab key={area.value} value={area.value}>
                {area.label}
              </Tabs.Tab>
            ))}
            <Tabs.Tab value="settings">Settings</Tabs.Tab>
          </Tabs.List>
          {AREAS.map((area) => (
            <Tabs.Panel key={area.value} value={area.value} pt="md">
              <AreaPanel area={area.value} description={area.description} days={Number(days)} />
            </Tabs.Panel>
          ))}
          <Tabs.Panel value="settings" pt="md">
            <SettingsPanel />
          </Tabs.Panel>
        </Tabs>
      </Stack>
    </Container>
  );
}

function AreaPanel({ area, description, days }: { area: AnalyticsArea; description: string; days: number }) {
  const [viewer, setViewer] = useState<{ userId: string; label: string } | null>(null);
  const query = useQuery({
    queryKey: ['admin-analytics', 'summary', area, days],
    queryFn: ({ signal }) => fetchAnalyticsSummary(area, days, signal),
  });

  if (query.isLoading) return <Skeleton height={320} />;
  if (query.isError && !query.data) {
    return <QueryErrorAlert title="Could not load usage analytics" error={query.error} onRetry={() => void query.refetch()} />;
  }
  if (!query.data) return null;
  const summary = query.data;
  const total = summary.categories.reduce((sum, c) => sum + c.total, 0);

  return (
    <Stack gap="md">
      <Text size="sm" c="dimmed">
        {description} Showing {summary.from} to {summary.to}.
      </Text>
      {!summary.enabled && (
        <Alert color="ptbWarning" title="Tracking is off for this area">
          New activity is not being recorded. Turn it back on in the Settings tab.
        </Alert>
      )}
      <SimpleGrid cols={{ base: 2, sm: 4 }} spacing="sm">
        {summary.categories.map((c) => (
          <StatTile key={c.category} label={categoryLabel(c.category)} value={numberFormat.format(c.total)} />
        ))}
      </SimpleGrid>
      <TrendCard summary={summary} />
      {total === 0 ? (
        <Text c="dimmed" ta="center" py="md">
          Nothing recorded in this range yet.
        </Text>
      ) : (
        <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md">
          {summary.categories
            .filter((c) => c.total > 0)
            .map((c) => (
              <CategoryCard key={c.category} category={c} />
            ))}
        </SimpleGrid>
      )}
      {summary.topViewers.length > 0 && (
        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="xs">
            <Text fw={700}>Most Active Viewers</Text>
            <Text size="xs" c="dimmed">
              Select a viewer to see everything they used in this range.
            </Text>
            <Group gap="xs">
              {summary.topViewers.map((v) => (
                <Button key={v.name} size="compact-sm" variant="light" onClick={() => setViewer({ userId: v.name, label: v.displayName || v.name })}>
                  {v.displayName || v.name} ({numberFormat.format(v.count)})
                </Button>
              ))}
            </Group>
          </Stack>
        </Card>
      )}
      {summary.unused.length > 0 && (
        <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md">
          {summary.unused.map((group) => (
            <Card key={group.label} withBorder className="ptb-surface" padding="md">
              <Stack gap="xs">
                <Group justify="space-between">
                  <Text fw={700}>{group.label}</Text>
                  <Badge variant="light">{group.items.length}</Badge>
                </Group>
                {group.items.length === 0 ? (
                  <Text size="sm" c="dimmed">
                    None. Everything here saw use.
                  </Text>
                ) : (
                  <Group gap={6}>
                    {group.items.map((item) => (
                      <Badge key={item} variant="outline" color="gray" tt="none">
                        {item}
                      </Badge>
                    ))}
                  </Group>
                )}
              </Stack>
            </Card>
          ))}
        </SimpleGrid>
      )}
      <ViewerModal userId={viewer?.userId ?? null} label={viewer?.label ?? null} days={days} onClose={() => setViewer(null)} />
    </Stack>
  );
}

const LABELLED_BAR_LIMIT = 31;

function formatDay(day: string, withYear = false) {
  return new Date(`${day}T00:00:00Z`).toLocaleDateString(undefined, {
    timeZone: 'UTC',
    month: 'short',
    day: 'numeric',
    ...(withYear ? { year: 'numeric' } : {}),
  });
}

function TrendCard({ summary }: { summary: AnalyticsSummaryDto }) {
  const byDay = new Map(summary.daily.map((d) => [d.day, d.count]));
  const points: { day: string; count: number }[] = [];
  const start = new Date(`${summary.from}T00:00:00Z`);
  const end = new Date(`${summary.to}T00:00:00Z`);
  for (let d = start; d <= end; d = new Date(d.getTime() + 86_400_000)) {
    const day = d.toISOString().slice(0, 10);
    points.push({ day, count: byDay.get(day) ?? 0 });
  }
  const max = Math.max(1, ...points.map((p) => p.count));
  const total = points.reduce((sum, p) => sum + p.count, 0);
  const peak = points.reduce((best, p) => (p.count > best.count ? p : best), points[0]);
  const showLabels = points.length <= LABELLED_BAR_LIMIT;

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="xs">
        <Group justify="space-between" align="baseline" wrap="wrap">
          <Text fw={700}>Daily Activity</Text>
          <Text size="xs" c="dimmed">
            {numberFormat.format(total)} total
            {peak && peak.count > 0 && ` | Peak ${numberFormat.format(peak.count)} on ${formatDay(peak.day)}`}
          </Text>
        </Group>
        <Group gap={6} align="stretch" wrap="nowrap">
          <Stack justify="space-between" gap={0} pb={2} style={{ height: 120 }}>
            <Text size="10px" c="dimmed" ta="right">
              {numberFormat.format(max)}
            </Text>
            <Text size="10px" c="dimmed" ta="right">
              0
            </Text>
          </Stack>
          <Box style={{ display: 'flex', gap: 2, height: 120, flex: 1, minWidth: 0 }} aria-label="Daily activity chart">
            {points.map((p) => (
              <Tooltip key={p.day} label={`${formatDay(p.day, true)}: ${numberFormat.format(p.count)}`} withinPortal events={{ hover: true, focus: true, touch: true }}>
                <Box
                  data-testid="trend-day"
                  aria-label={`${formatDay(p.day, true)}: ${numberFormat.format(p.count)}`}
                  tabIndex={0}
                  style={{ flex: 1, minWidth: 1, display: 'flex', flexDirection: 'column', justifyContent: 'flex-end', alignItems: 'center', cursor: 'default' }}
                >
                  {showLabels && p.count > 0 && (
                    <Text size="9px" c="dimmed" lh={1.2} style={{ whiteSpace: 'nowrap' }}>
                      {numberFormat.format(p.count)}
                    </Text>
                  )}
                  <Box
                    data-testid="trend-bar"
                    style={{
                      width: '100%',
                      height: `${Math.max(2, (p.count / max) * (showLabels ? 85 : 100))}%`,
                      background: p.count > 0 ? 'var(--mantine-primary-color-filled)' : 'var(--mantine-color-default-border)',
                      borderRadius: 2,
                    }}
                  />
                </Box>
              </Tooltip>
            ))}
          </Box>
        </Group>
        <Group justify="space-between" pl={28}>
          <Text size="10px" c="dimmed">
            {formatDay(summary.from)}
          </Text>
          <Text size="10px" c="dimmed">
            {formatDay(summary.to)}
          </Text>
        </Group>
      </Stack>
    </Card>
  );
}

function CategoryCard({ category }: { category: AnalyticsCategoryDto }) {
  const top = category.topItems[0]?.count ?? 1;
  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="xs">
        <Group justify="space-between">
          <Text fw={700}>{categoryLabel(category.category)}</Text>
          <Text size="sm" c="dimmed">
            {numberFormat.format(category.total)} total
          </Text>
        </Group>
        <Table striped highlightOnHover verticalSpacing={4}>
          <Table.Tbody>
            {category.topItems.map((item) => (
              <Table.Tr key={item.name}>
                <Table.Td style={{ wordBreak: 'break-word' }}>
                  {item.imageUrl ? (
                    <Group gap={8} wrap="nowrap">
                      <img
                        key={item.imageUrl}
                        src={item.imageUrl}
                        alt=""
                        width={28}
                        height={28}
                        loading="lazy"
                        referrerPolicy="no-referrer"
                        style={{ objectFit: 'contain', flexShrink: 0 }}
                        onError={(e) => {
                          e.currentTarget.style.display = 'none';
                        }}
                      />
                      <span>{item.name}</span>
                    </Group>
                  ) : (
                    item.name
                  )}
                </Table.Td>
                <Table.Td w="40%">
                  <Box
                    style={{
                      height: 6,
                      width: `${Math.max(2, (item.count / top) * 100)}%`,
                      background: 'var(--mantine-primary-color-light-color)',
                      borderRadius: 3,
                    }}
                  />
                </Table.Td>
                <Table.Td ta="right" w={80}>
                  {numberFormat.format(item.count)}
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      </Stack>
    </Card>
  );
}

function ViewerModal({ userId, label, days, onClose }: { userId: string | null; label: string | null; days: number; onClose: () => void }) {
  const query = useQuery({
    queryKey: ['admin-analytics', 'viewer', userId, days],
    queryFn: ({ signal }) => fetchAnalyticsViewer(userId!, days, signal),
    enabled: userId !== null,
  });

  return (
    <Modal opened={userId !== null} onClose={onClose} title={userId ? `Usage for ${query.data?.displayName || label || userId}` : ''} size="lg">
      {query.isLoading ? (
        <Skeleton height={160} />
      ) : query.isError && !query.data ? (
        <QueryErrorAlert title="Could not load this viewer" error={query.error} onRetry={() => void query.refetch()} />
      ) : !query.data || query.data.categories.length === 0 ? (
        <Text c="dimmed">Nothing recorded for this viewer in this range.</Text>
      ) : (
        <Stack gap="md">
          {query.data.categories.map((c) => (
            <CategoryCard key={c.category} category={c} />
          ))}
        </Stack>
      )}
    </Modal>
  );
}

interface SettingsDraft extends AnalyticsSettingsDto {
  rev: number;
}

function SettingsPanel() {
  const queryClient = useQueryClient();
  const [draft, setDraft] = useState<SettingsDraft | null>(null);
  const query = useQuery({ queryKey: SETTINGS_KEY, queryFn: ({ signal }) => fetchAnalyticsSettings(signal) });
  const values: SettingsDraft | null = draft ?? (query.data ? { ...query.data, rev: 0 } : null);

  const edit = (patch: Partial<AnalyticsSettingsDto>) =>
    setDraft((current) => {
      const base = current ?? values!;
      return { ...base, ...patch, rev: base.rev + 1 };
    });

  const mutation = useMutation({
    mutationFn: (vars: SettingsDraft) =>
      saveAnalyticsSettings({
        commands: vars.commands,
        emotes: vars.emotes,
        games: vars.games,
        actions: vars.actions,
        fishing: vars.fishing,
        pageViews: vars.pageViews,
        retentionDays: vars.retentionDays,
      }),
    onSuccess: (next, vars) => {
      queryClient.setQueryData<AnalyticsSettingsDto>(SETTINGS_KEY, next);
      void queryClient.invalidateQueries({ queryKey: ['admin-app-settings', 'retention'], exact: true });
      setDraft((current) => (current && current.rev === vars.rev ? null : current));
      notifications.show({ title: 'Settings Saved', message: 'Usage analytics settings saved.', color: 'ptbSuccess' });
    },
    onError: (err) => notifications.show({ title: 'Save failed', message: errorMessage(err), color: 'ptbError' }),
  });

  if (query.isLoading) return <Skeleton height={240} />;
  if (!values) {
    return <QueryErrorAlert title="Could not load analytics settings" error={query.error} onRetry={() => void query.refetch()} />;
  }

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="md">
        <Stack gap={2}>
          <Text fw={700}>What To Track</Text>
          <Text size="xs" c="dimmed">
            Turning an area off stops new counts. Counts already stored stay until they age out.
          </Text>
        </Stack>
        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
          {AREAS.map((area, i) => {
            const key = AREA_KEYS[i];
            return (
              <Switch
                key={area.value}
                label={area.label}
                description={area.description}
                checked={Boolean(values[key])}
                disabled={mutation.isPending}
                onChange={(e) => edit({ [key]: e.currentTarget.checked })}
              />
            );
          })}
        </SimpleGrid>
        <NumberInput
          label="Days To Keep"
          description={
            <>
              Daily counts older than this are deleted. Also editable under{' '}
              <Anchor href="/settings/app?tab=retention" size="xs">
                Bot Settings, Retention
              </Anchor>
              .
            </>
          }
          min={ANALYTICS_RETENTION_LIMITS.min}
          max={ANALYTICS_RETENTION_LIMITS.max}
          clampBehavior="blur"
          allowDecimal={false}
          maw={260}
          value={values.retentionDays}
          disabled={mutation.isPending}
          onChange={(v) => edit({ retentionDays: typeof v === 'number' ? v : ANALYTICS_RETENTION_LIMITS.min })}
        />
        <Group justify="flex-end">
          <Button leftSection={<Save size={16} />} loading={mutation.isPending} disabled={draft === null} onClick={() => mutation.mutate(values)}>
            Save
          </Button>
        </Group>
      </Stack>
    </Card>
  );
}
