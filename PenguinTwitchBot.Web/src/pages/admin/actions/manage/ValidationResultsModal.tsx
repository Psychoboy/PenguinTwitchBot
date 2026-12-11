import {
  Alert,
  Anchor,
  Badge,
  Button,
  Group,
  Modal,
  ScrollArea,
  Skeleton,
  Stack,
  Table,
  Text,
} from '@mantine/core';
import { useMutation } from '@tanstack/react-query';
import { AlertCircle, AlertTriangle, Bug, CheckCircle2, RefreshCw } from 'lucide-react';
import { useEffect } from 'react';
import { validateAllActions } from '../../../../api/actionsAdminApi';

interface ValidationResultsModalProps {
  opened: boolean;
  onClose: () => void;
}

export function ValidationResultsModal({ opened, onClose }: ValidationResultsModalProps) {
  const mutation = useMutation({
    mutationFn: validateAllActions,
  });

  const runValidation = mutation.mutate;
  useEffect(() => {
    if (opened) {
      runValidation();
    }
  }, [opened, runValidation]);

  const result = mutation.data;

  return (
    <Modal
      closeOnClickOutside={!mutation.isPending}
      closeOnEscape={!mutation.isPending}
      withCloseButton={!mutation.isPending}
      opened={opened}
      onClose={onClose}
      title={
        <Group gap="xs">
          <Bug size={18} color="var(--ptb-primary)" />
          <Text fw={700}>Validation Results</Text>
        </Group>
      }
      centered
      size="lg"
    >
      <Stack gap="md">
        {mutation.isPending ? (
          <Stack gap="xs">
            <Text size="sm" c="dimmed">Running validation checks...</Text>
            <Skeleton height={160} />
          </Stack>
        ) : mutation.isError ? (
          <Alert color="ptbError" icon={<AlertCircle size={16} />}>
            {mutation.error instanceof Error ? mutation.error.message : 'Error running validation.'}
          </Alert>
        ) : result ? (
          <>
            {!result.hasIssues ? (
              <Alert color="ptbSuccess" icon={<CheckCircle2 size={16} />}>
                No validation issues found! All triggers and subactions reference valid entities.
              </Alert>
            ) : (
              <>
                <Alert color="ptbWarning" icon={<AlertTriangle size={16} />}>
                  Found <strong>{result.errorCount} error(s)</strong> and <strong>{result.warningCount} warning(s)</strong>.
                </Alert>

                <ScrollArea.Autosize mah="45vh">
                  <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <Table.Th>Severity</Table.Th>
                        <Table.Th>Item</Table.Th>
                        <Table.Th>Issue</Table.Th>
                        <Table.Th>Action</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {result.issues.map((issue, idx) => (
                        <Table.Tr key={`${issue.entityName}-${idx}`}>
                          <Table.Td>
                            <Badge size="sm" color={issue.severity === 'Error' ? 'ptbError' : 'ptbWarning'}>
                              {issue.severity}
                            </Badge>
                          </Table.Td>
                          <Table.Td><Text size="xs" fw={600}>{issue.entityName}</Text></Table.Td>
                          <Table.Td><Text size="xs">{issue.message}</Text></Table.Td>
                          <Table.Td><Text size="xs" c="dimmed">{issue.relatedActionName || '-'}</Text></Table.Td>
                        </Table.Tr>
                      ))}
                    </Table.Tbody>
                  </Table>
                </ScrollArea.Autosize>

                <Anchor href="/validation-status" size="sm">
                  Open Validation Status for details and fix suggestions
                </Anchor>
              </>
            )}

            <Text size="xs" c="dimmed">
              Validation completed at {new Date(result.validationDateUtc).toLocaleString()}
            </Text>
          </>
        ) : null}

        <Group justify="space-between">
          <Button
            size="xs"
            variant="subtle"
            leftSection={<RefreshCw size={14} />}
            loading={mutation.isPending}
            onClick={() => mutation.mutate()}
          >
            Re-run Validation
          </Button>
          <Button onClick={onClose}>Close</Button>
        </Group>
      </Stack>
    </Modal>
  );
}
