import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Group,
  Skeleton,
  Stack,
  Table,
  Text,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, Clock, RefreshCw, Trash2 } from 'lucide-react';
import { fetchActiveCooldowns, resetActiveCooldown } from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';

export function CommandCooldownsPage() {
  return (
    <AdminAccessGuard>
      <CommandCooldownsContent />
    </AdminAccessGuard>
  );
}

function CommandCooldownsContent() {
  const queryClient = useQueryClient();
  const query = useQuery({
    queryKey: ['admin-command-cooldowns'],
    queryFn: ({ signal }) => fetchActiveCooldowns(signal),
    refetchInterval: 5000,
  });

  const resetMutation = useMutation({
    mutationFn: (id: string) => resetActiveCooldown(id),
    onSuccess: () => {
      notifications.show({ title: 'Cooldown Reset', message: 'Command cooldown cleared.', color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['admin-command-cooldowns'] });
    },
    onError: (err) => notifications.show({ title: 'Reset Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  if (query.isLoading) return <Container size="xl" py="md"><Skeleton height={220} /></Container>;
  if (query.isError) return <Container size="xl" py="md"><Alert color="ptbError" icon={<AlertCircle size={16} />}>{query.error instanceof Error ? query.error.message : 'Error'}</Alert></Container>;

  const items = query.data ?? [];

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group justify="space-between">
          <Group gap="xs">
            <Clock size={24} color="var(--ptb-primary)" />
            <Title order={2}>Command Cooldowns</Title>
            <Badge color="ptbInfo" variant="light">{items.length}</Badge>
          </Group>
          <Button size="xs" variant="outline" leftSection={<RefreshCw size={14} />} onClick={() => void query.refetch()}>
            Refresh
          </Button>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          {items.length === 0 ? (
            <Alert color="ptbInfo">No active command cooldowns.</Alert>
          ) : (
            <Table.ScrollContainer minWidth={500}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Command</Table.Th>
                    <Table.Th>Scope</Table.Th>
                    <Table.Th>User</Table.Th>
                    <Table.Th>Expires At</Table.Th>
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {items.map((c) => (
                    <Table.Tr key={c.id}>
                      <Table.Td><Text size="xs" fw={600}>!{c.commandName}</Text></Table.Td>
                      <Table.Td><Badge size="xs" color={c.isGlobal ? 'ptbWarning' : 'ptbInfo'}>{c.isGlobal ? 'Global' : 'User'}</Badge></Table.Td>
                      <Table.Td><Text size="xs">{c.isGlobal ? '-' : c.userName}</Text></Table.Td>
                      <Table.Td><Text size="xs">{new Date(c.expiresAtUtc).toLocaleTimeString()}</Text></Table.Td>
                      <Table.Td ta="right">
                        <Tooltip label="Clear cooldown">
                          <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => resetMutation.mutate(c.id)} aria-label={`Clear ${c.commandName}`}>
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
      </Stack>
    </Container>
  );
}
