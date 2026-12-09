import {
  Alert,
  Anchor,
  Badge,
  Button,
  Divider,
  Group,
  Modal,
  Paper,
  ScrollArea,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Text,
  Title,
} from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { AlertCircle, ArrowDownLeft, ArrowUpRight, CheckCircle2, ChevronRight, XCircle } from 'lucide-react';
import { fetchActionHistoryDetail } from '../../../api/commandsAdminApi';

function formatDuration(ms?: number | null): string {
  if (ms == null || Number.isNaN(ms)) return '-';
  if (ms < 1000) return `${Math.round(ms)}ms`;
  const seconds = ms / 1000;
  if (seconds < 60) return `${seconds.toFixed(2)}s`;
  return `${(seconds / 60).toFixed(2)}m`;
}

function formatTimeMs(iso?: string | null): string {
  if (!iso) return '';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '';
  const hh = String(d.getHours()).padStart(2, '0');
  const mm = String(d.getMinutes()).padStart(2, '0');
  const ss = String(d.getSeconds()).padStart(2, '0');
  const ms = String(d.getMilliseconds()).padStart(3, '0');
  return `${hh}:${mm}:${ss}.${ms}`;
}

function stateBadgeColor(state: string): string {
  switch (state) {
    case 'Pending':
      return 'ptbWarning';
    case 'Running':
      return 'ptbInfo';
    case 'Completed':
      return 'ptbSuccess';
    case 'Failed':
      return 'ptbError';
    default:
      return 'gray';
  }
}

function depthBorderColor(depth: number): string {
  switch (depth % 4) {
    case 0:
      return 'var(--ptb-primary)';
    case 1:
      return 'var(--ptb-secondary)';
    case 2:
      return 'var(--ptb-tertiary)';
    default:
      return 'var(--ptb-info)';
  }
}

interface ActionExecutionDetailsModalProps {
  logId: string | null;
  onClose: () => void;
  onSelectLog?: (logId: string) => void;
}

export function ActionExecutionDetailsModal({
  logId,
  onClose,
  onSelectLog,
}: ActionExecutionDetailsModalProps) {
  const query = useQuery({
    queryKey: ['admin-action-history-detail', logId],
    queryFn: ({ signal }) => fetchActionHistoryDetail(logId!, signal),
    enabled: Boolean(logId),
  });

  const detail = query.data;
  const beforeVars = detail?.variablesBefore ?? {};
  const afterVars = detail?.variablesAfter ?? null;
  const beforeKeys = Object.keys(beforeVars).sort();
  const afterKeys = afterVars ? Object.keys(afterVars).sort() : [];

  return (
    <Modal
      opened={Boolean(logId)}
      onClose={onClose}
      title="Action Execution Details"
      centered
      size="xl"
    >
      {query.isLoading ? (
        <Skeleton height={240} />
      ) : query.isError || !detail ? (
        <Alert color="ptbError" icon={<AlertCircle size={16} />}>
          {query.error instanceof Error ? query.error.message : 'Execution log not found or expired from memory.'}
        </Alert>
      ) : (
        <ScrollArea.Autosize mah="76vh" pr="xs">
          <Stack gap="md">
            <Stack gap="xs">
              <Title order={4}>{detail.actionName}</Title>
              <Divider />
            </Stack>

            {detail.parentActionLogId && (
              <Alert color="ptbInfo" variant="light" py="xs">
                <Group gap="xs">
                  <ArrowDownLeft size={15} />
                  <Text size="sm">
                    This action was called by:{' '}
                    {onSelectLog ? (
                      <Anchor
                        component="button"
                        type="button"
                        fw={700}
                        onClick={() => onSelectLog(detail.parentActionLogId!)}
                      >
                        {detail.parentActionName || 'Parent Action'}
                      </Anchor>
                    ) : (
                      <strong>{detail.parentActionName || 'Parent Action'}</strong>
                    )}
                  </Text>
                </Group>
              </Alert>
            )}

            {/* State & Queue */}
            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
              <Stack gap={4}>
                <Text size="xs" c="dimmed" fw={600}>State</Text>
                <div>
                  <Badge size="sm" color={stateBadgeColor(detail.state)}>
                    {detail.state}
                  </Badge>
                </div>
              </Stack>
              <Stack gap={4}>
                <Text size="xs" c="dimmed" fw={600}>Queue</Text>
                <div>
                  <Badge
                    size="sm"
                    color={detail.queueName.toLowerCase() === 'default' ? 'ptbPrimary' : 'gray'}
                    variant={detail.queueName.toLowerCase() === 'default' ? 'filled' : 'light'}
                  >
                    {detail.queueName}
                  </Badge>
                </div>
              </Stack>
            </SimpleGrid>

            {/* Timestamps */}
            <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
              <Stack gap={2}>
                <Text size="xs" c="dimmed" fw={600}>Queued At</Text>
                <Text size="sm">{new Date(detail.enqueuedAtUtc).toLocaleString()}</Text>
              </Stack>
              <Stack gap={2}>
                <Text size="xs" c="dimmed" fw={600}>Started At</Text>
                <Text size="sm">{detail.startedAtUtc ? new Date(detail.startedAtUtc).toLocaleString() : 'Not started'}</Text>
              </Stack>
              <Stack gap={2}>
                <Text size="xs" c="dimmed" fw={600}>Completed At</Text>
                <Text size="sm">{detail.completedAtUtc ? new Date(detail.completedAtUtc).toLocaleString() : 'Not completed'}</Text>
              </Stack>
            </SimpleGrid>

            {/* Durations */}
            {(detail.waitTimeMs != null || detail.executionTimeMs != null || detail.totalTimeMs != null) && (
              <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
                <Stack gap={2}>
                  <Text size="xs" c="dimmed" fw={600}>Time to Start</Text>
                  <Text size="sm">{formatDuration(detail.waitTimeMs)}</Text>
                </Stack>
                <Stack gap={2}>
                  <Text size="xs" c="dimmed" fw={600}>Execution Time</Text>
                  <Text size="sm">{formatDuration(detail.executionTimeMs)}</Text>
                </Stack>
                <Stack gap={2}>
                  <Text size="xs" c="dimmed" fw={600}>Total Duration</Text>
                  <Text size="sm">{formatDuration(detail.totalTimeMs)}</Text>
                </Stack>
              </SimpleGrid>
            )}

            {detail.errorMessage && (
              <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Error Message">
                {detail.errorMessage}
              </Alert>
            )}

            {/* SubAction Execution Flow */}
            {detail.subActionLogs.length > 0 && (
              <Stack gap="xs">
                <Divider />
                <Title order={5}>SubAction Execution Flow ({detail.subActionLogs.length})</Title>
                <Paper
                  p="xs"
                  radius="sm"
                  style={{
                    backgroundColor: 'var(--ptb-background-gray, rgba(0, 0, 0, 0.2))',
                    maxHeight: 400,
                    overflowY: 'auto',
                  }}
                >
                  <Stack gap="xs">
                    {detail.subActionLogs.map((sa, idx) => (
                      <Paper
                        key={`${sa.subActionType}-${idx}`}
                        withBorder
                        p="sm"
                        radius="xs"
                        style={{
                          marginLeft: Math.min(sa.depth, 6) * 20,
                          borderLeft: `3px solid ${depthBorderColor(sa.depth)}`,
                        }}
                      >
                        <Stack gap={6}>
                          <Group gap="xs" wrap="wrap">
                            {sa.isSuccess ? (
                              <CheckCircle2 size={16} color="var(--ptb-success)" />
                            ) : (
                              <XCircle size={16} color="var(--ptb-error)" />
                            )}
                            <Text size="sm" fw={700}>{sa.subActionType}</Text>
                            {sa.description && (
                              <Text size="sm" c="dimmed">- {sa.description}</Text>
                            )}
                            {sa.durationMs != null && (
                              <Badge size="sm" color="ptbInfo">{formatDuration(sa.durationMs)}</Badge>
                            )}
                          </Group>

                          {!sa.isSuccess && sa.errorMessage && (
                            <Alert color="ptbError" py="xs">
                              {sa.errorMessage}
                            </Alert>
                          )}

                          {sa.messages.length > 0 && (
                            <Paper p="xs" radius="xs" style={{ backgroundColor: 'var(--ptb-surface)' }}>
                              <Stack gap={4}>
                                {sa.messages.map((m, mi) => (
                                  <Group key={mi} gap={4} align="flex-start" wrap="nowrap">
                                    <ChevronRight size={14} color="var(--ptb-text-secondary)" style={{ marginTop: 3, flexShrink: 0 }} />
                                    <Text size="xs" style={{ flex: 1, wordBreak: 'break-word' }}>{m}</Text>
                                  </Group>
                                ))}
                              </Stack>
                            </Paper>
                          )}

                          <Text size="xs" c="dimmed">
                            Started: {formatTimeMs(sa.startedAtUtc)}
                            {sa.completedAtUtc ? ` | Completed: ${formatTimeMs(sa.completedAtUtc)}` : ''}
                          </Text>

                          {sa.childActionLogId && (
                            <Alert color="ptbInfo" variant="light" py="xs">
                              <Group gap="xs" wrap="wrap">
                                <ArrowUpRight size={14} />
                                <Text size="xs">
                                  This subaction spawned a child action:{' '}
                                  {onSelectLog ? (
                                    <Anchor
                                      component="button"
                                      type="button"
                                      size="xs"
                                      fw={700}
                                      onClick={() => onSelectLog(sa.childActionLogId!)}
                                    >
                                      {sa.childActionName || 'View Child Action'}
                                    </Anchor>
                                  ) : (
                                    <strong>{sa.childActionName || 'Child Action'}</strong>
                                  )}
                                </Text>
                                {sa.childActionState && (
                                  <Badge size="xs" color={stateBadgeColor(sa.childActionState)}>
                                    {sa.childActionState}
                                  </Badge>
                                )}
                              </Group>
                            </Alert>
                          )}
                        </Stack>
                      </Paper>
                    ))}
                  </Stack>
                </Paper>
              </Stack>
            )}

            {/* Variables Before Execution */}
            <Stack gap="xs">
              <Divider />
              <Title order={5}>Variables Before Execution ({beforeKeys.length})</Title>
              {beforeKeys.length === 0 ? (
                <Alert color="ptbInfo" variant="light" py="xs">
                  No variables were passed to this action.
                </Alert>
              ) : (
                <ScrollArea.Autosize mah={300}>
                  <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <Table.Th>Key</Table.Th>
                        <Table.Th>Value</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {beforeKeys.map((k) => (
                        <Table.Tr key={k}>
                          <Table.Td><Text size="xs" fw={700}>{k}</Text></Table.Td>
                          <Table.Td><Text size="xs" style={{ wordBreak: 'break-word' }}>{beforeVars[k]}</Text></Table.Td>
                        </Table.Tr>
                      ))}
                    </Table.Tbody>
                  </Table>
                </ScrollArea.Autosize>
              )}
            </Stack>

            {/* Variables After Execution */}
            {afterVars !== null && (
              <Stack gap="xs">
                <Divider />
                <Title order={5}>Variables After Execution ({afterKeys.length})</Title>
                {afterKeys.length > 0 && (
                  <ScrollArea.Autosize mah={300}>
                    <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
                      <Table.Thead>
                        <Table.Tr>
                          <Table.Th>Key</Table.Th>
                          <Table.Th>Value</Table.Th>
                          <Table.Th>Changed</Table.Th>
                        </Table.Tr>
                      </Table.Thead>
                      <Table.Tbody>
                        {afterKeys.map((k) => {
                          const isNew = !(k in beforeVars);
                          const isMod = !isNew && beforeVars[k] !== afterVars[k];
                          return (
                            <Table.Tr key={k}>
                              <Table.Td><Text size="xs" fw={700}>{k}</Text></Table.Td>
                              <Table.Td><Text size="xs" style={{ wordBreak: 'break-word' }}>{afterVars[k]}</Text></Table.Td>
                              <Table.Td>
                                {isMod && <Badge size="sm" color="ptbWarning">Modified</Badge>}
                                {isNew && <Badge size="sm" color="ptbSuccess">New</Badge>}
                              </Table.Td>
                            </Table.Tr>
                          );
                        })}
                      </Table.Tbody>
                    </Table>
                  </ScrollArea.Autosize>
                )}
              </Stack>
            )}
          </Stack>
        </ScrollArea.Autosize>
      )}
      <Divider my="sm" />
      <Group justify="flex-end">
        <Button onClick={onClose}>Close</Button>
      </Group>
    </Modal>
  );
}
