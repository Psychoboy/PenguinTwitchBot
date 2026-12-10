import { Alert, Badge, Checkbox, Group, PasswordInput, Stack, Text } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import { useRef, useState } from 'react';
import { savedSecretPlaceholder } from '../../../../utils/secrets';
import { SECRET_MAX, testIntegration, type IntegrationProvider, type IntegrationTestResultDto } from '../../../../api/accountsAdminApi';

export const SETTINGS_KEY = ['admin-integrations'];

export function errorMessage(err: unknown) {
  return err instanceof Error ? err.message : 'Error';
}

export function notifySaved(message: string) {
  notifications.show({ title: 'Settings Saved', message, color: 'ptbSuccess' });
}

export function notifySaveFailed(err: unknown) {
  notifications.show({ title: 'Save failed', message: errorMessage(err), color: 'ptbError' });
}

interface SecretFieldProps {
  label: string;
  description: string;
  hasSaved: boolean;
  value: string;
  clear?: boolean;
  disabled?: boolean;
  onChange: (value: string) => void;
  onClearChange?: (clear: boolean) => void;
}

export function SecretField({ label, description, hasSaved, value, clear = false, disabled, onChange, onClearChange }: SecretFieldProps) {
  return (
    <Stack gap={6}>
      <PasswordInput
        label={label}
        description={hasSaved ? `${description} A value is saved; leave blank to keep it.` : description}
        maxLength={SECRET_MAX}
        autoComplete="new-password"
        placeholder={clear ? undefined : savedSecretPlaceholder(hasSaved)}
        value={value}
        disabled={disabled || clear}
        onChange={(e) => onChange(e.currentTarget.value)}
      />
      {hasSaved && onClearChange && (
        <Checkbox
          label={`Remove the saved ${label.toLowerCase()}`}
          checked={clear}
          disabled={disabled}
          onChange={(e) => onClearChange(e.currentTarget.checked)}
        />
      )}
    </Stack>
  );
}

/**
 * Runs integration test probes and keeps only the latest result, so a slow earlier probe cannot overwrite a newer one.
 */
export function useIntegrationTest(provider: IntegrationProvider) {
  const [result, setResult] = useState<IntegrationTestResultDto | null>(null);
  const seq = useRef(0);
  const mutation = useMutation({
    mutationFn: (vars: { id: number; apiKey: string | null; location?: string | null }) =>
      testIntegration(provider, vars.apiKey, vars.location),
    onSuccess: (next, vars) => {
      if (vars.id === seq.current) setResult(next);
    },
    onError: (err, vars) => {
      if (vars.id === seq.current) notifications.show({ title: 'Test failed', message: errorMessage(err), color: 'ptbError' });
    },
  });
  const run = (apiKey: string | null, location?: string | null) => {
    seq.current += 1;
    setResult(null);
    mutation.mutate({ id: seq.current, apiKey, location });
  };
  return { result, run, pending: mutation.isPending };
}

export function TestResultAlert({ result }: { result: IntegrationTestResultDto | null }) {
  if (!result) return null;
  return (
    <Alert color={result.success ? 'ptbSuccess' : 'ptbError'} variant="light" role="status">
      <Stack gap={4}>
        <Group gap="xs">
          <Text fw={700} size="sm">
            {result.summary}
          </Text>
          <Badge size="sm" color={result.success ? 'ptbSuccess' : 'ptbError'}>
            HTTP {result.statusCode}
          </Badge>
          <Badge size="sm" variant="outline" color="gray">
            {result.latencyMs} ms
          </Badge>
        </Group>
        {result.details && <Text size="sm">{result.details}</Text>}
        {result.errorMessage && (
          <Text size="xs" c="ptbError">
            Error: {result.errorMessage}
          </Text>
        )}
      </Stack>
    </Alert>
  );
}
