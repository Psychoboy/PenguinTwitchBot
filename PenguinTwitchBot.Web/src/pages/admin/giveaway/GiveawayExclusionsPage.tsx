import {
  ActionIcon,
  Alert,
  Anchor,
  Button,
  Card,
  Container,
  Grid,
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
import { AlertCircle, Plus, Trash2, UserX } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import {
  addGiveawayExclusion,
  deleteGiveawayExclusion,
  fetchGiveawayExclusions,
  type GiveawayExclusionDto,
} from '../../../api/liveToolsApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { HelpButton } from '../../../components/help/HelpButton';

export function GiveawayExclusionsPage() {
  return (
    <AdminAccessGuard>
      <GiveawayExclusionsContent />
    </AdminAccessGuard>
  );
}

function GiveawayExclusionsContent() {
  const queryClient = useQueryClient();
  const [username, setUsername] = useState('');
  const [expireDate, setExpireDate] = useState('');
  const [reason, setReason] = useState('');
  const [confirmDelete, setConfirmDelete] = useState<GiveawayExclusionDto | null>(null);

  const query = useQuery({
    queryKey: ['giveaway-exclusions'],
    queryFn: ({ signal }) => fetchGiveawayExclusions(signal),
  });

  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['giveaway-exclusions'] });

  const addMutation = useMutation({
    mutationFn: () =>
      addGiveawayExclusion({
        username: username.trim(),
        expireDateTimeUtc: expireDate ? new Date(`${expireDate}T00:00:00Z`).toISOString() : null,
        reason: reason.trim() || null,
      }),
    onSuccess: (created) => {
      setUsername('');
      setExpireDate('');
      setReason('');
      notifications.show({ title: 'Exclusion Added', message: `Excluded '${created.username}'.`, color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Add Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteGiveawayExclusion(id),
    onSuccess: () => {
      setConfirmDelete(null);
      notifications.show({ title: 'Exclusion Removed', message: 'Exclusion deleted.', color: 'ptbInfo' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  if (query.isLoading) {
    return (
      <Container fluid py="md">
        <Skeleton height={260} />
      </Container>
    );
  }

  if (query.isError) {
    return (
      <Container fluid py="md">
        <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load exclusions">
          {query.error instanceof Error ? query.error.message : 'Unexpected error'}
        </Alert>
      </Container>
    );
  }

  const exclusions = query.data ?? [];

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Stack gap={2}>
          <Group gap="xs">
            <UserX size={26} color="var(--ptb-primary)" />
            <Title order={2}>Giveaway Exclusions</Title>
            <HelpButton topic="giveaway-exclusions" />
          </Group>
          <Text size="xs" c="dimmed">
            Manage disqualified users, bots, and cooldown exclusions prevented from entering giveaways.
          </Text>
        </Stack>

        <Grid gap="md">
          <Grid.Col span={{ base: 12, md: 7 }}>
            <Card withBorder className="ptb-surface" padding="md">
              {exclusions.length === 0 ? (
                <Text size="sm" c="dimmed">No giveaway exclusions configured.</Text>
              ) : (
                <Table.ScrollContainer minWidth={420}>
                  <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <Table.Th>Name</Table.Th>
                        <Table.Th>Expiration (UTC)</Table.Th>
                        <Table.Th>Reason</Table.Th>
                        <Table.Th ta="right">Actions</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {exclusions.map((item) => (
                        <Table.Tr key={item.id}>
                          <Table.Td>
                            <Anchor component={Link} to={`/community/viewers/edit?name=${encodeURIComponent(item.username)}`} size="xs">
                              {item.username}
                            </Anchor>
                          </Table.Td>
                          <Table.Td>
                            <Text size="xs">
                              {item.expireDateTimeUtc ? item.expireDateTimeUtc.slice(0, 10) : 'Never'}
                            </Text>
                          </Table.Td>
                          <Table.Td><Text size="xs">{item.reason || '-'}</Text></Table.Td>
                          <Table.Td ta="right">
                            <Tooltip label="Delete exclusion">
                              <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => setConfirmDelete(item)} aria-label={`Delete ${item.username}`}>
                                <Trash2 size={14} />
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
          </Grid.Col>

          <Grid.Col span={{ base: 12, md: 5 }}>
            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Title order={5}>Add Exclusion</Title>
                <TextInput
                  label="Username"
                  required
                  value={username}
                  onChange={(e) => setUsername(e.currentTarget.value)}
                />
                <TextInput
                  label="Expiration Date (UTC, optional)"
                  type="date"
                  value={expireDate}
                  onChange={(e) => setExpireDate(e.currentTarget.value)}
                />
                <TextInput
                  label="Reason (optional)"
                  value={reason}
                  onChange={(e) => setReason(e.currentTarget.value)}
                />
                <Button
                  leftSection={<Plus size={14} />}
                  loading={addMutation.isPending}
                  disabled={!username.trim()}
                  onClick={() => addMutation.mutate()}
                >
                  Add Exclusion
                </Button>
              </Stack>
            </Card>
          </Grid.Col>
        </Grid>
      </Stack>

      <Modal opened={Boolean(confirmDelete)} onClose={() => setConfirmDelete(null)} title="Delete Exclusion" centered>
        {confirmDelete && (
          <Stack gap="md">
            <Text size="sm">
              Delete exclusion for <strong>{confirmDelete.username}</strong>? This cannot be undone.
            </Text>
            <Group justify="flex-end">
              <Button variant="default" onClick={() => setConfirmDelete(null)}>Cancel</Button>
              <Button color="ptbError" loading={deleteMutation.isPending} onClick={() => deleteMutation.mutate(confirmDelete.id)}>
                Delete
              </Button>
            </Group>
          </Stack>
        )}
      </Modal>
    </Container>
  );
}
