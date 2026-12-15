import {
  ActionIcon,
  Badge,
  Button,
  Group,
  Modal,
  Paper,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Tabs,
  Text,
  TextInput,
  Timeline,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery } from '@tanstack/react-query';
import { Eye, History, RefreshCw, Search, Users } from 'lucide-react';
import { useMemo, useRef, useState } from 'react';
import {
  crewRoleName,
  type CrewRoleId,
  fetchStarshipHistory,
  fetchStarshipHistoryDetail,
  type StarshipCrewRolesSnapshotDto,
  type StarshipHistoryDetailDto,
} from '../../../../api/starshipApi';
import { QueryErrorAlert } from '../../../../components/QueryErrorAlert';

function statusColor(status: string, returnReason?: string | null): string {
  if (returnReason === 'HullDepleted') return 'ptbWarning';
  if (status === 'Returned') return 'ptbSuccess';
  if (status === 'Aborted') return 'ptbError';
  return 'ptbInfo';
}

function outcomeColor(outcome: string): string {
  if (outcome.includes('Success') && !outcome.includes('Partial')) return 'ptbSuccess';
  if (outcome.includes('Partial')) return 'ptbWarning';
  if (outcome.includes('Failure')) return 'ptbError';
  return 'ptbInfo';
}

function formatDateTime(iso?: string | null): string {
  if (!iso) return 'In Progress';
  const d = new Date(iso);
  return Number.isNaN(d.getTime()) ? iso : d.toLocaleString();
}

function describeMemberRoles(roles: StarshipCrewRolesSnapshotDto, userId: string): string {
  return roles.assignments
    .filter((item) => item.userId.toLowerCase() === userId.toLowerCase())
    .map((item) => {
      const name = crewRoleName(roles.rules, item.roleId as CrewRoleId);
      return item.endedAtSequence == null ? name : `${name} (legs ${item.assignedAtSequence}-${item.endedAtSequence})`;
    })
    .join(', ');
}

export function StarshipHistoryTab() {
  const [search, setSearch] = useState('');
  const [detail, setDetail] = useState<StarshipHistoryDetailDto | null>(null);

  const query = useQuery({
    queryKey: ['admin-starship-history'],
    queryFn: ({ signal }) => fetchStarshipHistory(200, signal),
  });

  const detailSeqRef = useRef(0);

  const detailMutation = useMutation({
    mutationFn: (vars: { id: string; seq: number }) => fetchStarshipHistoryDetail(vars.id),
    onSuccess: (res, vars) => {
      if (vars.seq !== detailSeqRef.current) return;
      setDetail(res);
    },
    onError: (err, vars) => {
      if (vars.seq !== detailSeqRef.current) return;
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Could not load expedition details.',
      });
    },
  });

  const rows = useMemo(() => query.data ?? [], [query.data]);
  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    if (!q) return rows;
    return rows.filter(
      (h) =>
        h.shipName.toLowerCase().includes(q) ||
        h.status.toLowerCase().includes(q) ||
        (h.returnReason ?? '').toLowerCase().includes(q) ||
        h.startedBy.toLowerCase().includes(q) ||
        formatDateTime(h.startedAtUtc).toLowerCase().includes(q),
    );
  }, [rows, search]);

  const returnedSafely = rows.filter(
    (h) => h.status === 'Returned' && h.returnReason !== 'HullDepleted',
  ).length;
  const lostOrAborted = rows.filter(
    (h) => h.returnReason === 'HullDepleted' || h.status === 'Aborted',
  ).length;
  const totalBanked = rows.reduce((sum, h) => sum + (h.totalRewardsPaid || 0), 0);

  if (query.isLoading) {
    return <Skeleton height={240} />;
  }

  if (query.isError) {
    return (
      <QueryErrorAlert title="Failed to load history" error={query.error} onRetry={() => void query.refetch()} />
    );
  }

  return (
    <Stack gap="md">
      <SimpleGrid cols={{ base: 2, md: 4 }} spacing="sm">
        <Paper withBorder p="sm" radius="sm" className="ptb-surface" ta="center">
          <Text size="xs" c="dimmed">Recent Voyages (last 200)</Text>
          <Text fw={700} size="xl">{rows.length}</Text>
        </Paper>
        <Paper withBorder p="sm" radius="sm" className="ptb-surface" ta="center">
          <Text size="xs" c="dimmed">Returned Safely</Text>
          <Text fw={700} size="xl" c="ptbSuccess">{returnedSafely}</Text>
        </Paper>
        <Paper withBorder p="sm" radius="sm" className="ptb-surface" ta="center">
          <Text size="xs" c="dimmed">Hull Depleted / Lost</Text>
          <Text fw={700} size="xl" c="ptbWarning">{lostOrAborted}</Text>
        </Paper>
        <Paper withBorder p="sm" radius="sm" className="ptb-surface" ta="center">
          <Text size="xs" c="dimmed">Points Banked (recent 200)</Text>
          <Text fw={700} size="xl" c="ptbPrimary">{totalBanked.toLocaleString()}</Text>
        </Paper>
      </SimpleGrid>

      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Group justify="space-between" wrap="wrap" gap="xs">
            <Text fw={700} size="sm">
              Expedition Log
            </Text>
            <Group gap="xs">
              <TextInput
                size="xs"
                placeholder="Filter by ship, status, or date..."
                leftSection={<Search size={13} />}
                value={search}
                onChange={(e) => setSearch(e.currentTarget.value)}
                style={{ width: 260 }}
              />
              <Tooltip label="Refresh history">
                <ActionIcon
                  variant="subtle"
                  size="md"
                  aria-label="Refresh history"
                  onClick={() => void query.refetch()}
                >
                  <RefreshCw size={15} />
                </ActionIcon>
              </Tooltip>
            </Group>
          </Group>

          <Table.ScrollContainer minWidth={780}>
            <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Date</Table.Th>
                  <Table.Th>Ship</Table.Th>
                  <Table.Th>Status</Table.Th>
                  <Table.Th>Legs</Table.Th>
                  <Table.Th>Crew</Table.Th>
                  <Table.Th>Events</Table.Th>
                  <Table.Th>Ship State</Table.Th>
                  <Table.Th>Rewards</Table.Th>
                  <Table.Th ta="right">Actions</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {filtered.length === 0 ? (
                  <Table.Tr>
                    <Table.Td colSpan={9}>
                      <Text size="sm" c="dimmed" ta="center" py="md">
                        {rows.length === 0
                          ? 'No past expeditions recorded yet. Completed voyages will appear here.'
                          : 'No expeditions match your filter.'}
                      </Text>
                    </Table.Td>
                  </Table.Tr>
                ) : (
                  filtered.map((h) => (
                    <Table.Tr key={h.expeditionId}>
                      <Table.Td>
                        <Text size="xs">{formatDateTime(h.startedAtUtc)}</Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs" fw={600}>{h.shipName}</Text>
                        <Text size="10px" c="dimmed">Seed: {h.seed}</Text>
                      </Table.Td>
                      <Table.Td>
                        <Badge size="xs" color={statusColor(h.status, h.returnReason)} variant="light">
                          {h.returnReason === 'HullDepleted' ? 'Hull Depleted' : h.status}
                        </Badge>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs">{h.completedLegs} / {h.totalLegs}</Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs">{h.crewCount}</Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs">
                          <Text span c="ptbSuccess">{h.eventsSucceeded} ok</Text> /{' '}
                          <Text span c="ptbError">{h.eventsFailed} fail</Text>
                        </Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs" c="dimmed">
                          {h.hullRemaining != null
                            ? `Hull ${h.hullRemaining}/${h.hullMaximum} · Sup ${h.suppliesRemaining}`
                            : 'N/A'}
                        </Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs" fw={700}>{h.totalRewardsPaid.toLocaleString()}</Text>
                      </Table.Td>
                      <Table.Td ta="right">
                        <Button
                          size="compact-xs"
                          variant="outline"
                          leftSection={<Eye size={12} />}
                          loading={
                            detailMutation.isPending &&
                            detailMutation.variables?.id === h.expeditionId
                          }
                          disabled={detailMutation.isPending}
                          onClick={() => {
                            detailSeqRef.current += 1;
                            detailMutation.mutate({
                              id: h.expeditionId,
                              seq: detailSeqRef.current,
                            });
                          }}
                        >
                          Details
                        </Button>
                      </Table.Td>
                    </Table.Tr>
                  ))
                )}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        </Stack>
      </Paper>

      <Modal
        opened={Boolean(detail)}
        onClose={() => setDetail(null)}
        title={detail ? `Voyage Details - ${detail.row.shipName}` : 'Voyage Details'}
        size="lg"
        centered
      >
        {detail && (
          <Stack gap="md">
            <Paper withBorder p="sm" radius="sm">
              <SimpleGrid cols={{ base: 2, sm: 4 }} spacing="xs">
                <div>
                  <Text size="xs" c="dimmed">Status</Text>
                  <Badge size="xs" color={statusColor(detail.row.status, detail.row.returnReason)}>
                    {detail.row.status}
                    {detail.row.returnReason ? ` (${detail.row.returnReason})` : ''}
                  </Badge>
                </div>
                <div>
                  <Text size="xs" c="dimmed">Legs</Text>
                  <Text size="xs" fw={600}>{detail.row.completedLegs} / {detail.row.totalLegs}</Text>
                </div>
                <div>
                  <Text size="xs" c="dimmed">Crew</Text>
                  <Text size="xs" fw={600}>{detail.row.crewCount} aboard</Text>
                </div>
                <div>
                  <Text size="xs" c="dimmed">Rewards Banked</Text>
                  <Text size="xs" fw={700} c="ptbSuccess">
                    {detail.row.totalRewardsPaid.toLocaleString()} pts
                  </Text>
                </div>
              </SimpleGrid>
            </Paper>

            <Tabs defaultValue="timeline">
              <Tabs.List mb="sm">
                <Tabs.Tab value="timeline" leftSection={<History size={13} />}>
                  Events Timeline ({detail.snapshot.completedEvents.length})
                </Tabs.Tab>
                <Tabs.Tab value="crew" leftSection={<Users size={13} />}>
                  Crew Roster ({detail.snapshot.crew.length})
                </Tabs.Tab>
              </Tabs.List>

              <Tabs.Panel value="timeline">
                {detail.snapshot.completedEvents.length === 0 ? (
                  <Text size="sm" c="dimmed" py="sm">
                    No events completed during this voyage.
                  </Text>
                ) : (
                  <Timeline bulletSize={16} lineWidth={2}>
                    {detail.snapshot.completedEvents.map((ev) => (
                      <Timeline.Item
                        key={`ev-${ev.sequence}`}
                        title={
                          <Group justify="space-between" wrap="wrap" gap="xs">
                            <Text size="xs" fw={700}>
                              Leg {ev.sequence}: {ev.title}
                            </Text>
                            <Group gap={4}>
                              {ev.outcomeRarity && (
                                <Badge size="xs" variant="outline">{ev.outcomeRarity}</Badge>
                              )}
                              <Badge size="xs" color={outcomeColor(ev.outcomeResult)}>
                                {ev.outcomeResult}
                              </Badge>
                            </Group>
                          </Group>
                        }
                      >
                        <Text size="xs" c="dimmed">
                          Sector: {ev.sector}
                          {ev.currentStepId ? ` · Step: ${ev.currentStepId}` : ''}
                        </Text>
                        {ev.outcomeStory && (
                          <Text size="xs" fs="italic" mt={4}>
                            {ev.outcomeStory}
                          </Text>
                        )}
                      </Timeline.Item>
                    ))}
                  </Timeline>
                )}
              </Tabs.Panel>

              <Tabs.Panel value="crew">
                {detail.snapshot.crew.length === 0 ? (
                  <Text size="sm" c="dimmed" py="sm">
                    No crew members joined this expedition.
                  </Text>
                ) : (
                  <Table striped verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <Table.Th>Crew Member</Table.Th>
                        <Table.Th>Joined</Table.Th>
                        {detail.snapshot.crewRoles && <Table.Th>Roles</Table.Th>}
                        <Table.Th>Banked Payouts</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {detail.snapshot.crew.map((member) => {
                        const paidGrouped = new Map<string, number>();
                        const pendingGrouped = new Map<string, number>();
                        for (const p of detail.snapshot.bankedPayouts) {
                          if (p.userId.toLowerCase() === member.userId.toLowerCase()) {
                            const target = p.isPaid === false ? pendingGrouped : paidGrouped;
                            target.set(p.pointTypeName, (target.get(p.pointTypeName) ?? 0) + p.amount);
                          }
                        }
                        const paidText = Array.from(paidGrouped.entries())
                          .map(([pt, amt]) => `${amt.toLocaleString()} ${pt}`)
                          .join(', ');
                        const pendingText = Array.from(pendingGrouped.entries())
                          .map(([pt, amt]) => `${amt.toLocaleString()} ${pt}`)
                          .join(', ');
                        const payoutParts = [
                          paidText ? paidText : '',
                          pendingText ? `Pending: ${pendingText}` : '',
                        ].filter(Boolean);
                        return (
                          <Table.Tr key={member.userId}>
                            <Table.Td>
                              <Text size="xs">{member.displayName} ({member.userName})</Text>
                            </Table.Td>
                            <Table.Td>
                              <Text size="xs">{formatDateTime(member.joinedAtUtc)}</Text>
                            </Table.Td>
                            {detail.snapshot.crewRoles && (
                              <Table.Td>
                                <Text size="xs">{describeMemberRoles(detail.snapshot.crewRoles, member.userId) || '-'}</Text>
                              </Table.Td>
                            )}
                            <Table.Td>
                              <Text size="xs" fw={600}>{payoutParts.join(' · ') || '0'}</Text>
                            </Table.Td>
                          </Table.Tr>
                        );
                      })}
                    </Table.Tbody>
                  </Table>
                )}
              </Tabs.Panel>
            </Tabs>
          </Stack>
        )}
      </Modal>
    </Stack>
  );
}
