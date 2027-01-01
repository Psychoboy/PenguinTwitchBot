import {
  ActionIcon,
  Badge,
  Button,
  Card,
  Container,
  Group,
  Pagination,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Tabs,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  ArrowDown,
  ArrowRight,
  ArrowUp,
  Clock,
  Flame,
  Gamepad2,
  GripVertical,
  Medal,
  Plus,
  Search,
  Trash2,
  Trophy,
  Volume2,
} from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { fetchAppBootstrap } from '../../api/appApi';
import {
  fetchLeaderboardEntries,
  fetchLeaderboardsLayout,
  fetchSubscriberLeaderboard,
  resetLeaderboardsLayout,
  saveLeaderboardsLayout,
  type LeaderboardPointTypeDto,
  type LeaderboardWidgetDefinitionDto,
  type LeaderboardWidgetDto,
} from '../../api/viewerApi';
import { QueryErrorAlert } from '../../components/QueryErrorAlert';
import { useDragReorder } from '../../hooks/useDragReorder';
import { GameLeadersPanel } from './GameLeadersPanel';

const PAGE_SIZE_OPTIONS = ['10', '25', '50', '100'];

function renderRankBadge(rank: number) {
  if (rank === 1) return <Badge color="yellow" variant="filled">#1</Badge>;
  if (rank === 2) return <Badge color="gray" variant="filled">#2</Badge>;
  if (rank === 3) return <Badge color="orange" variant="filled">#3</Badge>;
  return <Text size="sm" c="dimmed">#{rank}</Text>;
}

function formatTier(tier?: string | null): string | null {
  if (!tier) return null;
  if (tier === '1000') return 'Tier 1';
  if (tier === '2000') return 'Tier 2';
  if (tier === '3000') return 'Tier 3';
  return tier;
}

export function TopSubscribersCard({
  title,
  mode,
  showViewAllLink = false,
}: {
  title: string;
  mode: 'total' | 'consecutive' | 'toggle';
  showViewAllLink?: boolean;
}) {
  const [selectedMetric, setMetric] = useState<'total' | 'consecutive'>(
    mode === 'consecutive' ? 'consecutive' : 'total'
  );
  const metric = mode === 'toggle' ? selectedMetric : mode;

  const query = useQuery({
    queryKey: ['leaderboard-subscribers', metric],
    queryFn: ({ signal }) => fetchSubscriberLeaderboard(metric, 10, signal),
    placeholderData: (prev) => prev,
  });

  const entries = query.data?.items ?? [];

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Group justify="space-between" mb="sm" gap="xs" wrap="wrap">
        <Group gap="xs">
          {metric === 'consecutive' ? <Flame size={18} /> : <Medal size={18} />}
          <Text fw={600}>{title}</Text>
        </Group>
        <Group gap={6}>
          {mode === 'toggle' && (
            <>
              <Button
                size="compact-xs"
                variant={metric === 'total' ? 'filled' : 'outline'}
                onClick={() => setMetric('total')}
              >
                Total
              </Button>
              <Button
                size="compact-xs"
                color="ptbSecondary"
                variant={metric === 'consecutive' ? 'filled' : 'outline'}
                onClick={() => setMetric('consecutive')}
              >
                Consecutive
              </Button>
            </>
          )}
          {showViewAllLink && (
            <Button component={Link} to="/leaderboards" size="compact-xs" variant="subtle" rightSection={<ArrowRight size={14} />}>
              Leaderboards
            </Button>
          )}
        </Group>
      </Group>

      {query.isError && !query.data ? (
        <QueryErrorAlert title="Could not load subscribers" error={query.error} onRetry={() => void query.refetch()} />
      ) : query.isLoading ? (
        <Stack gap="xs">
          <Skeleton height={28} />
          <Skeleton height={28} />
          <Skeleton height={28} />
        </Stack>
      ) : entries.length === 0 ? (
        <Text size="sm" c="dimmed" py="sm">
          No current subscriber month data recorded yet.
        </Text>
      ) : (
        <Table highlightOnHover verticalSpacing="xs" className="ptb-table">
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Rank</Table.Th>
              <Table.Th>Subscriber</Table.Th>
              <Table.Th ta="right">{metric === 'consecutive' ? 'Consecutive Months' : 'Total Months'}</Table.Th>
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {entries.map((entry) => {
              const months = metric === 'consecutive' ? entry.consecutiveMonths : entry.totalMonths;
              const tierLabel = formatTier(entry.tier);
              return (
                <Table.Tr key={`${entry.rank}-${entry.displayName}`}>
                  <Table.Td>{renderRankBadge(entry.rank)}</Table.Td>
                  <Table.Td>
                    <Group gap="xs" wrap="nowrap">
                      <Text size="sm">{entry.displayName}</Text>
                      {tierLabel && (
                        <Badge size="xs" variant="outline" color="ptbPrimary">
                          {tierLabel}
                        </Badge>
                      )}
                    </Group>
                  </Table.Td>
                  <Table.Td ta="right">
                    <Text size="sm" fw={600}>
                      {months} {months === 1 ? 'month' : 'months'}
                    </Text>
                  </Table.Td>
                </Table.Tr>
              );
            })}
          </Table.Tbody>
        </Table>
      )}
    </Card>
  );
}

function StandardLeaderboardCard({
  widget,
  pointTypes,
  catalog,
}: {
  widget: LeaderboardWidgetDto;
  pointTypes: LeaderboardPointTypeDto[];
  catalog: LeaderboardWidgetDefinitionDto[];
}) {
  const [search, setSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(search, 350);
  const [requestedPage, setRequestedPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [knownTotalPages, setKnownTotalPages] = useState<number | null>(null);

  const page = knownTotalPages !== null ? Math.min(requestedPage, knownTotalPages) : requestedPage;

  const query = useQuery({
    queryKey: ['leaderboard-entries', widget.id, widget.type, widget.pointTypeId, debouncedSearch, page, pageSize],
    queryFn: async ({ signal }) => {
      const result = await fetchLeaderboardEntries(
        {
          type: widget.type,
          pointTypeId: widget.pointTypeId,
          search: debouncedSearch,
          page,
          pageSize,
        },
        signal
      );
      const nextTotal = Math.max(1, Math.ceil(result.totalCount / result.pageSize));
      setKnownTotalPages(nextTotal);
      if (page > nextTotal) {
        setRequestedPage(nextTotal);
      }
      return result;
    },
    placeholderData: (prev) => prev,
  });

  const resolvedTitle = (() => {
    if (widget.title && widget.title.trim()) return widget.title.trim();
    if (widget.type.toLowerCase() === 'point-leaderboard') {
      const match = pointTypes.find((p) => p.id === (widget.pointTypeId ?? pointTypes[0]?.id));
      return match?.name ?? 'Point Leaderboard';
    }
    const def = catalog.find((d) => d.type.toLowerCase() === widget.type.toLowerCase());
    return def?.displayName ?? widget.type;
  })();

  const icon = (() => {
    const t = widget.type.toLowerCase();
    if (t === 'loudest') return <Volume2 size={18} />;
    if (t === 'watched-time') return <Clock size={18} />;
    return <Trophy size={18} />;
  })();

  const data = query.data;
  const totalPages = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1;
  const displayPage = Math.min(data?.page ?? page, totalPages);
  const rangeStart = data && data.totalCount > 0 ? (displayPage - 1) * data.pageSize + 1 : 0;
  const rangeEnd = data ? Math.min(displayPage * data.pageSize, data.totalCount) : 0;

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Group justify="space-between" mb="sm" gap="xs" wrap="wrap">
        <Group gap="xs">
          {icon}
          <Text fw={600}>{resolvedTitle}</Text>
        </Group>
        <TextInput
          size="xs"
          placeholder="Search..."
          leftSection={<Search size={14} />}
          value={search}
          onChange={(e) => {
            setSearch(e.currentTarget.value);
            setRequestedPage(1);
          }}
          w={180}
          aria-label={`Search ${resolvedTitle}`}
        />
      </Group>

      {query.isLoading ? (
        <Stack gap="xs">
          <Skeleton height={28} />
          <Skeleton height={28} />
          <Skeleton height={28} />
        </Stack>
      ) : data && data.items.length > 0 ? (
        <>
          <Table highlightOnHover verticalSpacing="xs" className="ptb-table">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Rank</Table.Th>
                <Table.Th>Name</Table.Th>
                <Table.Th ta="right">Amount</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {data.items.map((item) => (
                <Table.Tr key={`${item.rank}-${item.name}`}>
                  <Table.Td>{renderRankBadge(item.rank)}</Table.Td>
                  <Table.Td>{item.name}</Table.Td>
                  <Table.Td ta="right">
                    <Text size="sm" fw={600}>
                      {item.displayAmount}
                    </Text>
                  </Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
          {data.totalCount > 0 && (
            <Group justify="space-between" align="center" mt="sm" gap="xs" wrap="wrap">
              <Group gap={6} align="center">
                <Text size="xs" c="dimmed">
                  Rows:
                </Text>
                <Select
                  size="xs"
                  w={72}
                  allowDeselect={false}
                  data={PAGE_SIZE_OPTIONS}
                  value={String(pageSize)}
                  onChange={(val) => {
                    if (val) {
                      setPageSize(Number(val));
                      setRequestedPage(1);
                    }
                  }}
                  aria-label={`Rows per page for ${resolvedTitle}`}
                />
                <Text size="xs" c="dimmed">
                  {rangeStart}-{rangeEnd} of {data.totalCount}
                </Text>
              </Group>
              {totalPages > 1 && <Pagination value={displayPage} onChange={setRequestedPage} total={totalPages} size="xs" />}
            </Group>
          )}
        </>
      ) : (
        <Text size="sm" c="dimmed" py="sm">
          No matching records found.
        </Text>
      )}
    </Card>
  );
}

export function LeaderboardsPage() {
  const queryClient = useQueryClient();
  const [isEditing, setIsEditing] = useState(false);
  const [view, setView] = useState<string | null>('community');
  const [draftWidgets, setDraftWidgets] = useState<LeaderboardWidgetDto[]>([]);
  const [newWidgetType, setNewWidgetType] = useState<string>('point-leaderboard');

  const bootstrapQuery = useQuery({
    queryKey: ['app-bootstrap'],
    queryFn: ({ signal }) => fetchAppBootstrap(signal),
    staleTime: 60 * 1000,
  });

  const layoutQuery = useQuery({
    queryKey: ['leaderboards-layout'],
    queryFn: ({ signal }) => fetchLeaderboardsLayout(signal),
    staleTime: 60 * 1000,
  });

  const isStreamer =
    bootstrapQuery.data?.user.roles.some((r) => r.toLowerCase() === 'streamer') ?? false;

  const saveMutation = useMutation({
    mutationFn: saveLeaderboardsLayout,
    onSuccess: (updated) => {
      queryClient.setQueryData(['leaderboards-layout'], updated);
      setIsEditing(false);
      notifications.show({ title: 'Saved', message: 'Leaderboards layout saved.', color: 'ptbSuccess' });
    },
    onError: (err) => {
      notifications.show({
        title: 'Save failed',
        message: err instanceof Error ? err.message : 'Unable to save layout.',
        color: 'ptbError',
      });
    },
  });

  const resetMutation = useMutation({
    mutationFn: resetLeaderboardsLayout,
    onSuccess: (updated) => {
      queryClient.setQueryData(['leaderboards-layout'], updated);
      setDraftWidgets(updated.widgets);
      notifications.show({ title: 'Reset', message: 'Leaderboards reset to default.', color: 'ptbInfo' });
    },
  });

  const layout = layoutQuery.data;
  const isMutating = saveMutation.isPending || resetMutation.isPending;

  const enterEditMode = () => {
    setDraftWidgets(layout?.widgets.map((w) => ({ ...w })) ?? []);
    if (layout && !layout.catalog.some((d) => d.type === newWidgetType) && layout.catalog.length > 0) {
      setNewWidgetType(layout.catalog[0].type);
    }
    setIsEditing(true);
  };

  const addWidget = () => {
    if (isMutating || !layout) return;
    const def = layout.catalog.find((d) => d.type === newWidgetType);
    if (!def) return;
    setDraftWidgets((prev) => [
      ...prev,
      {
        id: crypto.randomUUID(),
        type: def.type,
        title: '',
        pointTypeId: def.supportsPointType ? layout.pointTypes[0]?.id ?? null : null,
      },
    ]);
  };

  const moveWidget = (index: number, delta: number) => {
    if (isMutating) return;
    const target = index + delta;
    if (target < 0 || target >= draftWidgets.length) return;
    setDraftWidgets((prev) => {
      const copy = [...prev];
      const [moved] = copy.splice(index, 1);
      copy.splice(target, 0, moved);
      return copy;
    });
  };

  const dragReorder = useDragReorder(draftWidgets, setDraftWidgets, isMutating);

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="center">
          <Group gap="xs">
            <Trophy size={24} />
            <Title order={2}>Leaderboards</Title>
          </Group>
          {isStreamer && !isEditing && view === 'community' && (
            <Button variant="outline" onClick={enterEditMode}>
              Edit Leaderboards
            </Button>
          )}
        </Group>

        <Tabs value={view} onChange={setView}>
          <Tabs.List>
            <Tabs.Tab value="community" leftSection={<Trophy size={14} />}>Community</Tabs.Tab>
            <Tabs.Tab value="games" leftSection={<Gamepad2 size={14} />}>Games</Tabs.Tab>
          </Tabs.List>
        </Tabs>

        {view === 'games' ? <GameLeadersPanel canClear={isStreamer} /> : <>
        {isStreamer && isEditing && layout && (
          <Card withBorder className="ptb-surface" padding="md">
            <Stack gap="md">
              <Group justify="space-between" wrap="wrap" gap="sm">
                <div>
                  <Text fw={600} size="lg">
                    Edit Leaderboards
                  </Text>
                  <Text size="xs" c="dimmed">
                    Add, remove, and reorder leaderboard cards. Changes apply once saved.
                  </Text>
                </div>
                <Group gap="xs">
                  <Button variant="outline" onClick={() => setIsEditing(false)} disabled={isMutating}>
                    Cancel
                  </Button>
                  <Button
                    variant="outline"
                    onClick={() => resetMutation.mutate()}
                    loading={resetMutation.isPending}
                    disabled={isMutating}
                  >
                    Reset to Default
                  </Button>
                  <Button
                    onClick={() => saveMutation.mutate(draftWidgets)}
                    loading={saveMutation.isPending}
                    disabled={isMutating}
                  >
                    Save Layout
                  </Button>
                </Group>
              </Group>

              <Group align="flex-end" gap="sm" wrap="wrap">
                <Select
                  label="Add widget"
                  data={layout.catalog.map((d) => ({ value: d.type, label: d.displayName }))}
                  value={newWidgetType}
                  onChange={(val) => val && setNewWidgetType(val)}
                  disabled={isMutating}
                  w={260}
                />
                <Button variant="light" leftSection={<Plus size={16} />} onClick={addWidget} disabled={isMutating}>
                  Add Widget
                </Button>
              </Group>

              <Stack gap="xs">
                {draftWidgets.map((widget, index) => {
                  const def = layout.catalog.find((d) => d.type.toLowerCase() === widget.type.toLowerCase());
                  return (
                    <Card
                      key={widget.id}
                      withBorder
                      padding="sm"
                      className="ptb-surface ptb-drag-item"
                      {...dragReorder.getItemProps(index)}
                    >
                      <Stack gap="xs">
                        <Group justify="space-between">
                          <Group gap="xs">
                            <span className="ptb-drag-handle" {...dragReorder.getHandleProps(index)}>
                              <GripVertical size={16} />
                            </span>
                            <Text fw={600} size="sm">
                              {def?.displayName ?? widget.type}
                            </Text>
                          </Group>
                          <Group gap={4}>
                            <ActionIcon
                              variant="subtle"
                              disabled={index === 0 || isMutating}
                              onClick={() => moveWidget(index, -1)}
                              aria-label="Move up"
                            >
                              <ArrowUp size={16} />
                            </ActionIcon>
                            <ActionIcon
                              variant="subtle"
                              disabled={index === draftWidgets.length - 1 || isMutating}
                              onClick={() => moveWidget(index, 1)}
                              aria-label="Move down"
                            >
                              <ArrowDown size={16} />
                            </ActionIcon>
                            <ActionIcon
                              variant="subtle"
                              color="ptbError"
                              disabled={isMutating}
                              onClick={() => setDraftWidgets((prev) => prev.filter((_, i) => i !== index))}
                              aria-label="Remove widget"
                            >
                              <Trash2 size={16} />
                            </ActionIcon>
                          </Group>
                        </Group>
                        <Group grow align="flex-end">
                          {def?.supportsTitle && (
                            <TextInput
                              size="xs"
                              label="Custom Title"
                              disabled={isMutating}
                              value={widget.title ?? ''}
                              onChange={(e) => {
                                const val = e.currentTarget.value;
                                setDraftWidgets((prev) =>
                                  prev.map((w, i) => (i === index ? { ...w, title: val } : w))
                                );
                              }}
                            />
                          )}
                          {def?.supportsPointType && (
                            <Select
                              size="xs"
                              label="Point Type"
                              disabled={isMutating}
                              data={layout.pointTypes.map((p) => ({ value: p.id, label: p.name }))}
                              value={widget.pointTypeId ?? null}
                              onChange={(val) =>
                                setDraftWidgets((prev) =>
                                  prev.map((w, i) => (i === index ? { ...w, pointTypeId: val } : w))
                                )
                              }
                            />
                          )}
                        </Group>
                      </Stack>
                    </Card>
                  );
                })}
              </Stack>
            </Stack>
          </Card>
        )}

        {layoutQuery.isError && (
          <QueryErrorAlert title="Could not load leaderboards" error={layoutQuery.error} onRetry={() => void layoutQuery.refetch()} />
        )}

        {layoutQuery.isLoading ? (
          <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="md">
            <Skeleton height={260} />
            <Skeleton height={260} />
          </SimpleGrid>
        ) : (
          <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="md">
            {(layout?.widgets ?? []).map((widget) => {
              const lowerType = widget.type.toLowerCase();
              if (lowerType === 'top-subscribers-total') {
                return (
                  <TopSubscribersCard
                    key={widget.id}
                    title={widget.title?.trim() || 'Top Subscribers (Total Months)'}
                    mode="total"
                  />
                );
              }
              if (lowerType === 'top-subscribers-streak') {
                return (
                  <TopSubscribersCard
                    key={widget.id}
                    title={widget.title?.trim() || 'Top Subscribers (Consecutive Months)'}
                    mode="consecutive"
                  />
                );
              }
              if (lowerType === 'top-subscribers') {
                return (
                  <TopSubscribersCard
                    key={widget.id}
                    title={widget.title?.trim() || 'Top Subscribers'}
                    mode="toggle"
                  />
                );
              }
              return (
                <StandardLeaderboardCard
                  key={widget.id}
                  widget={widget}
                  pointTypes={layout?.pointTypes ?? []}
                  catalog={layout?.catalog ?? []}
                />
              );
            })}
          </SimpleGrid>
        )}
        </>}
      </Stack>
    </Container>
  );
}
