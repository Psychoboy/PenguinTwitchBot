import { Alert, Button, Stack, Text } from '@mantine/core';
import { AlertCircle } from 'lucide-react';

interface QueryErrorAlertProps {
  title: string;
  error: unknown;
  onRetry: () => void;
}

export function QueryErrorAlert({ title, error, onRetry }: QueryErrorAlertProps) {
  return (
    <Alert color="ptbError" icon={<AlertCircle size={16} />} title={title}>
      <Stack gap="xs" align="flex-start">
        <Text size="sm">{error instanceof Error ? error.message : 'Unexpected error'}</Text>
        <Button size="xs" variant="light" onClick={onRetry}>
          Retry
        </Button>
      </Stack>
    </Alert>
  );
}
