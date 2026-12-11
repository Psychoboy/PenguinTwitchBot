import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Group,
  Modal,
  ScrollArea,
  Skeleton,
  Stack,
  Table,
  Text,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useQuery } from '@tanstack/react-query';
import { Braces, Copy, Search } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  fetchAvailableVariables,
  type SaveSubActionPayload,
  type SaveTriggerPayload,
} from '../../../../api/actionsAdminApi';
import { QueryErrorAlert } from '../../../../components/QueryErrorAlert';

function formatToken(name: string): string {
  if (name === '$math') return '$math()$';
  return name.startsWith('$') ? name : `%${name}%`;
}

interface AvailableVariablesModalProps {
  opened: boolean;
  actionId?: string | null;
  actionName?: string | null;
  isCatchSubAction?: boolean;
  triggers?: SaveTriggerPayload[];
  previousSubActions?: SaveSubActionPayload[];
  onClose: () => void;
}

export function AvailableVariablesModal({
  opened,
  actionId,
  actionName,
  isCatchSubAction = false,
  triggers,
  previousSubActions,
  onClose,
}: AvailableVariablesModalProps) {
  const [search, setSearch] = useState('');
  const [selectedCategory, setSelectedCategory] = useState<string | null>(null);

  const contextSignature = useMemo(
    () =>
      JSON.stringify({
        triggers: (triggers ?? []).map((t) => [t.type, t.name, t.configuration, t.enabled, t.commandId, t.defaultCommandId, t.keywordId, t.timerGroupId]),
        prev: (previousSubActions ?? []).map((s) => [s.subActionType, s.text, s.enabled, s.properties]),
      }),
    [triggers, previousSubActions],
  );

  const query = useQuery({
    queryKey: ['admin-action-available-variables', actionId ?? 'none', isCatchSubAction, contextSignature],
    queryFn: () => fetchAvailableVariables(actionId, isCatchSubAction, triggers, previousSubActions),
    enabled: opened,
    staleTime: 0,
  });

  const variables = useMemo(() => query.data ?? [], [query.data]);

  const categories = useMemo(() => {
    const map = new Map<string, number>();
    for (const v of variables) {
      map.set(v.category, (map.get(v.category) ?? 0) + 1);
    }
    return Array.from(map.entries());
  }, [variables]);

  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return variables.filter((v) => {
      if (selectedCategory && v.category.toLowerCase() !== selectedCategory.toLowerCase()) return false;
      if (!term) return true;
      return (
        v.name.toLowerCase().includes(term) ||
        v.description.toLowerCase().includes(term) ||
        v.source.toLowerCase().includes(term) ||
        (v.exampleValue ?? '').toLowerCase().includes(term)
      );
    });
  }, [variables, search, selectedCategory]);

  const copyToken = async (name: string) => {
    const token = formatToken(name);
    try {
      await navigator.clipboard.writeText(token);
      notifications.show({ title: 'Copied', message: `Copied ${token} to clipboard`, color: 'ptbInfo' });
    } catch {
      notifications.show({ title: 'Copy Failed', message: `Could not copy ${token}`, color: 'ptbWarning' });
    }
  };

  return (
    <Modal
      opened={opened}
      onClose={onClose}
      title={
        <Group gap="xs">
          <Braces size={18} color="var(--ptb-primary)" />
          <Text fw={700}>
            Available Variables{actionName ? ` (${actionName})` : ''}
          </Text>
        </Group>
      }
      centered
      size="xl"
    >
      <Stack gap="sm">
        <Text size="xs" c="dimmed">
          These variables are dynamically resolved based on this action&apos;s triggers, caller actions, preceding subactions, and globals. Click any variable token to copy it to your clipboard.
        </Text>

        {query.isLoading ? (
          <Skeleton height={220} />
        ) : query.isError && !query.data ? (
          <QueryErrorAlert title="Failed to resolve available variables" error={query.error} onRetry={() => void query.refetch()} />
        ) : (
          <>
            <Group justify="space-between" wrap="wrap" gap="xs">
              <TextInput
                size="xs"
                placeholder="Search variables (name, source, description)..."
                leftSection={<Search size={14} />}
                value={search}
                onChange={(e) => setSearch(e.currentTarget.value)}
                style={{ flex: 1, maxWidth: 420 }}
              />
              <Text size="xs" c="dimmed">
                Showing {filtered.length} of {variables.length} {variables.length === 1 ? 'variable' : 'variables'}
              </Text>
            </Group>

            {categories.length > 1 && (
              <Group gap={6} wrap="wrap">
                <Badge
                  size="sm"
                  style={{ cursor: 'pointer' }}
                  color={selectedCategory === null ? 'ptbPrimary' : 'gray'}
                  variant={selectedCategory === null ? 'filled' : 'outline'}
                  onClick={() => setSelectedCategory(null)}
                >
                  All ({variables.length})
                </Badge>
                {categories.map(([cat, count]) => (
                  <Badge
                    key={cat}
                    size="sm"
                    style={{ cursor: 'pointer' }}
                    color={selectedCategory === cat ? 'ptbPrimary' : 'gray'}
                    variant={selectedCategory === cat ? 'filled' : 'outline'}
                    onClick={() => setSelectedCategory(cat)}
                  >
                    {cat} ({count})
                  </Badge>
                ))}
              </Group>
            )}

            {filtered.length === 0 ? (
              <Alert color="ptbInfo" variant="light">No variables match the selected filter.</Alert>
            ) : (
              <ScrollArea.Autosize mah="52vh">
                <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Variable Token</Table.Th>
                      <Table.Th>Description</Table.Th>
                      <Table.Th>Source</Table.Th>
                      <Table.Th>Example</Table.Th>
                      <Table.Th ta="center">Copy</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {filtered.map((v) => {
                      const token = formatToken(v.name);
                      return (
                        <Table.Tr key={`${v.category}-${v.name}`}>
                          <Table.Td>
                            <Tooltip label="Click to copy token">
                              <Badge
                                size="sm"
                                color="ptbPrimary"
                                variant="outline"
                                style={{ cursor: 'pointer', fontFamily: 'monospace' }}
                                onClick={() => void copyToken(v.name)}
                              >
                                {token}
                              </Badge>
                            </Tooltip>
                          </Table.Td>
                          <Table.Td><Text size="xs">{v.description}</Text></Table.Td>
                          <Table.Td><Text size="xs" c="dimmed">{v.source}</Text></Table.Td>
                          <Table.Td>
                            <Text size="xs" ff="monospace" c={v.exampleValue ? undefined : 'dimmed'}>
                              {v.exampleValue || '-'}
                            </Text>
                          </Table.Td>
                          <Table.Td ta="center">
                            <Tooltip label="Copy token">
                              <ActionIcon size="sm" variant="subtle" onClick={() => void copyToken(v.name)} aria-label={`Copy ${token}`}>
                                <Copy size={13} />
                              </ActionIcon>
                            </Tooltip>
                          </Table.Td>
                        </Table.Tr>
                      );
                    })}
                  </Table.Tbody>
                </Table>
              </ScrollArea.Autosize>
            )}
          </>
        )}

        <Group justify="flex-end" pt="xs">
          <Button onClick={onClose}>Close</Button>
        </Group>
      </Stack>
    </Modal>
  );
}
