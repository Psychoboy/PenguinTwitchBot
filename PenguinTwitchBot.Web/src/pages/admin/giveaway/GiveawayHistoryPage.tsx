import {
  ActionIcon,
  Button,
  Card,
  Container,
  Group,
  Modal,
  Skeleton,
  Stack,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
  UnstyledButton,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowDown, ArrowUp, Eye, EyeOff, History, Pencil, Search } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  fetchGiveawayWinnersAdmin,
  updateGiveawayWinner,
  type GiveawayWinnerAdminDto,
} from '../../../api/liveToolsApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { HelpButton } from '../../../components/help/HelpButton';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { UnmatchedBadge } from '../../../components/UnmatchedBadge';

export function GiveawayHistoryPage() {
  return (
    <AdminAccessGuard>
      <GiveawayHistoryContent />
    </AdminAccessGuard>
  );
}

function GiveawayHistoryContent() {
  const queryClient = useQueryClient();
  const [revealSensitive, setRevealSensitive] = useState(false);
  const [search, setSearch] = useState('');
  const [sortBy, setSortBy] = useState<'username' | 'prize' | 'winningDateUtc' | 'prizeTier' | 'email' | 'claimedBy'>('winningDateUtc');
  const [sortDir, setSortDir] = useState<'asc' | 'desc'>('desc');
  const [editing, setEditing] = useState<GiveawayWinnerAdminDto | null>(null);
  const [editPrize, setEditPrize] = useState('');
  const [editTier, setEditTier] = useState('');
  const [editEmail, setEditEmail] = useState('');
  const [editClaimedBy, setEditClaimedBy] = useState('');

  const query = useQuery({
    queryKey: ['giveaway-admin-winners'],
    queryFn: ({ signal }) => fetchGiveawayWinnersAdmin(signal),
  });

  const updateMutation = useMutation({
    mutationFn: () =>
      updateGiveawayWinner(editing!.id, {
        prize: editPrize,
        prizeTier: editTier,
        email: editEmail,
        claimedBy: editClaimedBy,
      }),
    onSuccess: () => {
      setEditing(null);
      notifications.show({ title: 'Updated', message: 'Giveaway winner updated.', color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['giveaway-admin-winners'] });
    },
    onError: (err) => {
      notifications.show({ title: 'Update Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
    },
  });

  const toggleSort = (col: typeof sortBy) => {
    if (sortBy === col) setSortDir((d) => (d === 'asc' ? 'desc' : 'asc'));
    else {
      setSortBy(col);
      setSortDir(col === 'winningDateUtc' ? 'desc' : 'asc');
    }
  };

  const winners = query.data;
  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    const list = (winners ?? []).filter(
      (w) => !term || w.username.toLowerCase().includes(term) || w.prize.toLowerCase().includes(term)
    );
    const dir = sortDir === 'asc' ? 1 : -1;
    return [...list].sort((a, b) => {
      if (sortBy === 'winningDateUtc') {
        return (new Date(a.winningDateUtc).getTime() - new Date(b.winningDateUtc).getTime()) * dir;
      }
      return (a[sortBy] ?? '').localeCompare(b[sortBy] ?? '', undefined, { sensitivity: 'base' }) * dir;
    });
  }, [winners, search, sortBy, sortDir]);

  const openEdit = (w: GiveawayWinnerAdminDto) => {
    setEditing(w);
    setEditPrize(w.prize);
    setEditTier(w.prizeTier);
    setEditEmail(w.email);
    setEditClaimedBy(w.claimedBy);
  };

  if (query.isLoading) {
    return (
      <Container fluid py="md">
        <Skeleton height={280} />
      </Container>
    );
  }

  if (query.isError) {
    return (
      <Container fluid py="md">
        <QueryErrorAlert title="Could not load giveaway history" error={query.error} onRetry={() => void query.refetch()} />
      </Container>
    );
  }

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap" gap="sm">
          <Stack gap={2}>
            <Group gap="xs">
              <History size={26} color="var(--ptb-primary)" />
              <Title order={2}>Giveaway History</Title>
              <HelpButton topic="giveaway-history" />
            </Group>
            <Text size="xs" c="dimmed">
              Review past giveaway winners, prizes, claiming status, and contact information.
            </Text>
          </Stack>
          <Group gap="xs">
            <TextInput
              size="xs"
              placeholder="Filter winners or prizes..."
              leftSection={<Search size={14} />}
              value={search}
              onChange={(e) => setSearch(e.currentTarget.value)}
            />
            <Button
              size="xs"
              variant="outline"
              leftSection={revealSensitive ? <EyeOff size={14} /> : <Eye size={14} />}
              onClick={() => setRevealSensitive((v) => !v)}
            >
              {revealSensitive ? 'Hide Contact Info' : 'Show Contact Info'}
            </Button>
          </Group>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          {filtered.length === 0 ? (
            <Text size="sm" c="dimmed">No giveaway winners found.</Text>
          ) : (
            <Table.ScrollContainer minWidth={640}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    {(
                      [
                        ['username', 'Name'],
                        ['prize', 'Prize'],
                        ['winningDateUtc', 'Date'],
                        ['prizeTier', 'Tier'],
                        ['email', 'Email'],
                        ['claimedBy', 'Claimed By'],
                      ] as const
                    ).map(([col, label]) => (
                      <Table.Th key={col}>
                        <Group gap={4} wrap="nowrap">
                          <UnstyledButton onClick={() => toggleSort(col)} style={{ display: 'inline-flex', alignItems: 'center', gap: 4, fontWeight: 700, fontSize: 'inherit' }}>
                            <span>{label}</span>
                            {sortBy === col && (sortDir === 'asc' ? <ArrowUp size={12} /> : <ArrowDown size={12} />)}
                          </UnstyledButton>
                          {(col === 'email' || col === 'claimedBy') && (
                            <Tooltip label={revealSensitive ? 'Hide contact info' : 'Show contact info'}>
                              <ActionIcon size="xs" variant="subtle" onClick={() => setRevealSensitive((v) => !v)} aria-label={`Toggle ${label} visibility`}>
                                {revealSensitive ? <Eye size={13} /> : <EyeOff size={13} />}
                              </ActionIcon>
                            </Tooltip>
                          )}
                        </Group>
                      </Table.Th>
                    ))}
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {filtered.map((w) => (
                    <Table.Tr key={w.id}>
                      <Table.Td>
                        <Group gap={6} wrap="nowrap">
                          <Text size="xs" fw={600}>{w.username}</Text>
                          {!w.isMatched && <UnmatchedBadge tooltip="No known viewer has this name any more. This is the name they won under." />}
                        </Group>
                      </Table.Td>
                      <Table.Td><Text size="xs">{w.prize}</Text></Table.Td>
                      <Table.Td><Text size="xs">{new Date(w.winningDateUtc).toLocaleDateString()}</Text></Table.Td>
                      <Table.Td><Text size="xs">{w.prizeTier || '-'}</Text></Table.Td>
                      <Table.Td><Text size="xs">{revealSensitive ? (w.email || '-') : '<Hidden>'}</Text></Table.Td>
                      <Table.Td><Text size="xs">{revealSensitive ? (w.claimedBy || '-') : '<Hidden>'}</Text></Table.Td>
                      <Table.Td ta="right">
                        <Tooltip label="Edit winner record">
                          <ActionIcon size="sm" variant="subtle" onClick={() => openEdit(w)} aria-label={`Edit ${w.username}`}>
                            <Pencil size={14} />
                          </ActionIcon>
                        </Tooltip>
                      </Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
          )}
        </Card>
      </Stack>

      <Modal
        closeOnClickOutside={!updateMutation.isPending}
        closeOnEscape={!updateMutation.isPending}
        withCloseButton={!updateMutation.isPending} opened={Boolean(editing)} onClose={() => setEditing(null)} title={`Edit Winner: ${editing?.username ?? ''}`} centered>
        <Stack gap="sm">
          <TextInput label="Prize" value={editPrize} onChange={(e) => setEditPrize(e.currentTarget.value)} />
          <TextInput label="Tier" value={editTier} onChange={(e) => setEditTier(e.currentTarget.value)} />
          <TextInput
            label="Email"
            type={revealSensitive ? 'text' : 'password'}
            value={editEmail}
            onChange={(e) => setEditEmail(e.currentTarget.value)}
          />
          <TextInput
            label="Claimed By"
            type={revealSensitive ? 'text' : 'password'}
            value={editClaimedBy}
            onChange={(e) => setEditClaimedBy(e.currentTarget.value)}
          />
          <Group justify="flex-end" pt="xs">
            <Button disabled={updateMutation.isPending} variant="default" onClick={() => setEditing(null)}>Cancel</Button>
            <Button loading={updateMutation.isPending} onClick={() => updateMutation.mutate()}>
              Save
            </Button>
          </Group>
        </Stack>
      </Modal>
    </Container>
  );
}
