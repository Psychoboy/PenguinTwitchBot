import {
  ActionIcon,
  Alert,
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
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, Eye, EyeOff, History, Pencil, Search } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  fetchGiveawayWinnersAdmin,
  updateGiveawayWinner,
  type GiveawayWinnerAdminDto,
} from '../../../api/liveToolsApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';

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

  const winners = query.data;
  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return (winners ?? []).filter(
      (w) => !term || w.username.toLowerCase().includes(term) || w.prize.toLowerCase().includes(term)
    );
  }, [winners, search]);

  const openEdit = (w: GiveawayWinnerAdminDto) => {
    setEditing(w);
    setEditPrize(w.prize);
    setEditTier(w.prizeTier);
    setEditEmail(w.email);
    setEditClaimedBy(w.claimedBy);
  };

  if (query.isLoading) {
    return (
      <Container size="xl" py="md">
        <Skeleton height={280} />
      </Container>
    );
  }

  if (query.isError) {
    return (
      <Container size="xl" py="md">
        <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load giveaway history">
          {query.error instanceof Error ? query.error.message : 'Unexpected error'}
        </Alert>
      </Container>
    );
  }

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap" gap="sm">
          <Stack gap={2}>
            <Group gap="xs">
              <History size={26} color="var(--ptb-primary)" />
              <Title order={2}>Giveaway History</Title>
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
                    <Table.Th>Name</Table.Th>
                    <Table.Th>Prize</Table.Th>
                    <Table.Th>Date</Table.Th>
                    <Table.Th>Tier</Table.Th>
                    <Table.Th>Email</Table.Th>
                    <Table.Th>Claimed By</Table.Th>
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {filtered.map((w) => (
                    <Table.Tr key={w.id}>
                      <Table.Td><Text size="xs" fw={600}>{w.username}</Text></Table.Td>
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

      <Modal opened={Boolean(editing)} onClose={() => setEditing(null)} title={`Edit Winner: ${editing?.username ?? ''}`} centered>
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
            <Button variant="default" onClick={() => setEditing(null)}>Cancel</Button>
            <Button loading={updateMutation.isPending} onClick={() => updateMutation.mutate()}>
              Save
            </Button>
          </Group>
        </Stack>
      </Modal>
    </Container>
  );
}
