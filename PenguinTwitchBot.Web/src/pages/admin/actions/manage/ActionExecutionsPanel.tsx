import {
  Badge,
  Button,
  Group,
  Paper,
  Select,
  Skeleton,
  Stack,
  Table,
  Text,
  TextInput,
} from '@mantine/core';
import {
  Eye,
  History,
  RefreshCw,
  Search,
} from 'lucide-react';
import { formatMilliseconds } from '../../../../utils/format';
import type { ManageActionsEditor } from './useManageActions';

export function ActionExecutionsPanel({ editor }: { editor: ManageActionsEditor }) {
  const {
    navigate,
    setInspectLogId,
    execSearch,
    setExecSearch,
    execStateFilter,
    setExecStateFilter,
    activeAction: editorAction,
    executionsQuery,
    filteredExecutions,
  } = editor;
  if (!editorAction) return null;
  const activeAction = editorAction;

  return (
    <Paper withBorder p="md" radius="sm">
      <Stack gap="xs">
        <Group justify="space-between" wrap="wrap">
          <Group gap="xs">
            <History size={16} color="var(--ptb-primary)" />
            <Text fw={700} size="sm" c="var(--ptb-primary)">Recent Executions</Text>
          </Group>
          <Group gap="xs">
            <Badge size="xs" color="ptbInfo" variant="light">{filteredExecutions.length} shown</Badge>
            <Button
              size="xs"
              variant="subtle"
              leftSection={<RefreshCw size={13} />}
              loading={executionsQuery.isFetching}
              onClick={() => void executionsQuery.refetch()}
            >
              Refresh
            </Button>
            <Button
              size="xs"
              variant="outline"
              onClick={() => navigate(`/actions/history?actionId=${encodeURIComponent(activeAction.id)}`)}
            >
              Full History
            </Button>
          </Group>
        </Group>

        <Group gap="xs" wrap="wrap">
          <TextInput
            size="xs"
            placeholder="Search execution logs"
            leftSection={<Search size={13} />}
            value={execSearch}
            onChange={(e) => setExecSearch(e.currentTarget.value)}
            style={{ flex: 1, minWidth: 180 }}
          />
          <Select
            size="xs"
            placeholder="All States"
            clearable
            data={['Pending', 'Running', 'Completed', 'Failed', 'Cancelled']}
            value={execStateFilter}
            onChange={setExecStateFilter}
            w={150}
          />
        </Group>

        {executionsQuery.isLoading ? (
          <Skeleton height={80} />
        ) : filteredExecutions.length === 0 ? (
          <Text size="xs" c="dimmed">No execution history found for this action.</Text>
        ) : (
          <Table.ScrollContainer minWidth={480}>
            <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>State</Table.Th>
                  <Table.Th>Queued</Table.Th>
                  <Table.Th>Duration</Table.Th>
                  <Table.Th>Error</Table.Th>
                  <Table.Th ta="right">Actions</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {filteredExecutions.map((ex) => (
                  <Table.Tr key={ex.id} style={{ cursor: 'pointer' }} onClick={() => setInspectLogId(ex.id)}>
                    <Table.Td>
                      <Badge
                        size="xs"
                        color={
                          ex.state === 'Completed'
                            ? 'ptbSuccess'
                            : ex.state === 'Failed'
                              ? 'ptbError'
                              : ex.state === 'Running'
                                ? 'ptbInfo'
                                : ex.state === 'Pending'
                                  ? 'ptbWarning'
                                  : 'gray'
                        }
                      >
                        {ex.state}
                      </Badge>
                    </Table.Td>
                    <Table.Td><Text size="xs">{new Date(ex.enqueuedAtUtc).toLocaleString()}</Text></Table.Td>
                    <Table.Td><Text size="xs">{formatMilliseconds(ex.totalTimeMs)}</Text></Table.Td>
                    <Table.Td>
                      <Text size="xs" c={ex.errorMessage ? 'ptbError' : 'dimmed'} lineClamp={1}>
                        {ex.errorMessage || '-'}
                      </Text>
                    </Table.Td>
                    <Table.Td ta="right" onClick={(e) => e.stopPropagation()}>
                      <Button
                        size="xs"
                        variant="outline"
                        leftSection={<Eye size={13} />}
                        onClick={() => setInspectLogId(ex.id)}
                      >
                        View Details
                      </Button>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        )}
      </Stack>
    </Paper>
  );
}
