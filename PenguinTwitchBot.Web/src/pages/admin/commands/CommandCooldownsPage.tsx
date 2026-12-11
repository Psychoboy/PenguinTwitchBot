import {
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
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Clock, RefreshCw, RotateCcw } from 'lucide-react';
import { fetchActiveCooldowns, resetActiveCooldown } from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { HelpButton } from '../../../components/help/HelpButton';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';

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

  if (query.isLoading) return <Container fluid py="md"><Skeleton height={220} /></Container>;
  if (query.isError) return <Container fluid py="md"><QueryErrorAlert title="Failed to load cooldowns" error={query.error} onRetry={() => void query.refetch()} /></Container>;

  const items = query.data ?? [];

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" wrap="wrap">
          <Group gap="xs">
            <Clock size={24} color="var(--ptb-primary)" />
            <Stack gap={0}>
              <Title order={2}>Active Command Cooldowns</Title>
              <Text size="xs" c="dimmed">
                Inspect active user and global command cooldown timers, with the ability to reset timers on demand.
              </Text>
            </Stack>
            <HelpButton topic="command-cooldowns" />
          </Group>
          <Group gap="xs">
            <Badge color="ptbInfo" variant="light" size="md">
              {items.length} Active {items.length === 1 ? 'Cooldown' : 'Cooldowns'}
            </Badge>
            <Button size="xs" variant="outline" leftSection={<RefreshCw size={14} />} onClick={() => void query.refetch()}>
              Refresh
            </Button>
          </Group>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          {items.length === 0 ? (
            <Alert color="ptbInfo">No commands are currently on cooldown.</Alert>
          ) : (
            <Table.ScrollContainer minWidth={500}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Command</Table.Th>
                    <Table.Th>Scope / User</Table.Th>
                    <Table.Th>Cooldown Expiration</Table.Th>
                    <Table.Th ta="right">Action</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {items.map((c) => (
                    <Table.Tr key={c.id}>
                      <Table.Td><Text size="xs" fw={600}>!{c.commandName}</Text></Table.Td>
                      <Table.Td>
                        {c.isGlobal ? (
                          <Badge size="xs" color="ptbInfo">Global</Badge>
                        ) : (
                          <Badge size="xs" color="gray" variant="light">{c.userName}</Badge>
                        )}
                      </Table.Td>
                      <Table.Td><Text size="xs">{new Date(c.expiresAtUtc).toLocaleString()}</Text></Table.Td>
                      <Table.Td ta="right">
                        <Button
                          size="xs"
                          variant="outline"
                          leftSection={<RotateCcw size={13} />}
                          loading={resetMutation.isPending && resetMutation.variables === c.id}
                          onClick={() => resetMutation.mutate(c.id)}
                        >
                          Reset
                        </Button>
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
