import { Button, Card, Group, NumberInput, SimpleGrid, Skeleton, Stack, Text } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Save } from 'lucide-react';
import { useState } from 'react';
import { APP_RETENTION_LIMITS, fetchAppRetention, saveAppRetention, type AppRetentionDto } from '../../../api/appSettingsAdminApi';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { errorMessage } from './appSettingsShared';

const RETENTION_KEY = ['admin-app-settings', 'retention'];
const BACKUP_RETENTION_KEY = ['admin-backups', 'retention'];

type RetentionField = keyof AppRetentionDto;

interface RetentionDraft extends AppRetentionDto {
  rev: number;
}

const FIELDS: { key: RetentionField; label: string; description: string }[] = [
  { key: 'chatHistoryMonths', label: 'Chat History Months To Keep', description: 'Months to keep chat messages in the database. 0 deletes all chat history at the next cleanup.' },
  { key: 'ipLogMonths', label: 'IP Log Months To Keep', description: 'Months to retain viewer IP connection records. 0 deletes all IP records at the next cleanup.' },
  { key: 'ttsMaxAgeHours', label: 'TTS Audio Max Age (Hours)', description: 'Hours before cached TTS audio files are deleted.' },
  { key: 'clipsMaxAgeDays', label: 'Clips Cache Max Age (Days)', description: 'Days before cached clip video files are removed.' },
  { key: 'usageAnalyticsDays', label: 'Usage Analytics Days To Keep', description: 'Days of daily usage counts kept for the Analytics page.' },
];

function clampField(field: RetentionField, value: number) {
  const { min, max } = APP_RETENTION_LIMITS[field];
  const n = Number.isFinite(value) ? Math.round(value) : min;
  return Math.min(max, Math.max(min, n));
}

export function RetentionTab() {
  const queryClient = useQueryClient();
  const [draft, setDraft] = useState<RetentionDraft | null>(null);
  const query = useQuery({ queryKey: RETENTION_KEY, queryFn: ({ signal }) => fetchAppRetention(signal) });
  const saved = query.data;
  const values: RetentionDraft | null = draft ?? (saved ? { ...saved, rev: 0 } : null);

  const edit = (patch: Partial<AppRetentionDto>) =>
    setDraft((current) => {
      const base = current ?? values!;
      return { ...base, ...patch, rev: base.rev + 1 };
    });

  const mutation = useMutation({
    mutationFn: (vars: RetentionDraft) =>
      saveAppRetention({
        chatHistoryMonths: vars.chatHistoryMonths,
        ipLogMonths: vars.ipLogMonths,
        ttsMaxAgeHours: vars.ttsMaxAgeHours,
        clipsMaxAgeDays: vars.clipsMaxAgeDays,
        usageAnalyticsDays: vars.usageAnalyticsDays,
      }),
    onSuccess: (next, vars) => {
      queryClient.setQueryData<AppRetentionDto>(RETENTION_KEY, next);
      void queryClient.invalidateQueries({ queryKey: BACKUP_RETENTION_KEY, exact: true });
      setDraft((current) => (current && current.rev === vars.rev ? null : current));
      notifications.show({ title: 'Settings Saved', message: 'Retention settings saved.', color: 'ptbSuccess' });
    },
    onError: (err) => notifications.show({ title: 'Save failed', message: errorMessage(err), color: 'ptbError' }),
  });

  const isDefault = values !== null && FIELDS.every(({ key }) => values[key] === APP_RETENTION_LIMITS[key].defaultValue);

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="md">
        <Stack gap={2}>
          <Text fw={700}>Data Retention &amp; Disk Pruning</Text>
          <Text size="xs" c="dimmed">
            Control database growth and prevent disk exhaustion. Background jobs clean records older than these limits.
          </Text>
        </Stack>
        {query.isLoading ? (
          <Skeleton height={160} />
        ) : !values ? (
          <QueryErrorAlert title="Could not load retention settings" error={query.error} onRetry={() => void query.refetch()} />
        ) : (
          <>
            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="md">
              {FIELDS.map(({ key, label, description }) => (
                <NumberInput
                  key={key}
                  label={label}
                  description={description}
                  min={APP_RETENTION_LIMITS[key].min}
                  max={APP_RETENTION_LIMITS[key].max}
                  allowDecimal={false}
                  allowNegative={false}
                  value={values[key]}
                  disabled={mutation.isPending}
                  onChange={(v) => typeof v === 'number' && edit({ [key]: v })}
                  onBlur={() => {
                    const c = clampField(key, values[key]);
                    if (c !== values[key]) edit({ [key]: c });
                  }}
                />
              ))}
            </SimpleGrid>
            <Group gap="sm">
              <Button leftSection={<Save size={15} />} disabled={!draft} loading={mutation.isPending} onClick={() => draft && mutation.mutate(draft)}>
                Save Retention Settings
              </Button>
              <Button
                variant="outline"
                disabled={isDefault || mutation.isPending}
                onClick={() =>
                  edit(Object.fromEntries(FIELDS.map(({ key }) => [key, APP_RETENTION_LIMITS[key].defaultValue])) as Partial<AppRetentionDto>)
                }
              >
                Reset to Defaults
              </Button>
              {draft && (
                <Button variant="subtle" color="gray" disabled={mutation.isPending} onClick={() => setDraft(null)}>
                  Discard Changes
                </Button>
              )}
            </Group>
          </>
        )}
      </Stack>
    </Card>
  );
}
