import {
  Alert,
  Button,
  Divider,
  Group,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Text,
  TextInput,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, Save } from 'lucide-react';
import { useState } from 'react';
import type { ChatGameSettingFieldDto } from '../../../api/gamesAdminApi';
import { fetchSettingsProvider, saveSettingsProvider } from '../../../api/settingsAdminApi';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';

export const settingsProviderKey = (id: string) => ['admin-settings-provider', id];

interface Draft {
  rev: number;
  values: Record<string, unknown>;
  pointTypeId: string | null;
}

interface SaveVars {
  rev: number;
  values: Record<string, unknown>;
  pointTypeId: string | null;
}

function clamp(value: number, field: ChatGameSettingFieldDto): number {
  let next = value;
  if (field.min != null) next = Math.max(field.min, next);
  if (field.max != null) next = Math.min(field.max, next);
  return next;
}

function toNumber(raw: unknown): number {
  const n = typeof raw === 'number' ? raw : Number(raw ?? 0);
  return Number.isFinite(n) ? n : 0;
}

export function ProviderSettingsPanel({ providerId }: { providerId: string }) {
  const queryClient = useQueryClient();
  const queryKey = settingsProviderKey(providerId);
  const [draft, setDraft] = useState<Draft | null>(null);

  const query = useQuery({ queryKey, queryFn: ({ signal }) => fetchSettingsProvider(providerId, signal) });
  const data = query.data;
  const values = draft?.values ?? data?.values ?? {};
  const pointTypeId = draft ? draft.pointTypeId : data?.selectedPointTypeId ?? null;

  const edit = (patch: Partial<Omit<Draft, 'rev'>>) =>
    setDraft((current) => ({
      rev: (current?.rev ?? 0) + 1,
      values: patch.values ?? current?.values ?? data?.values ?? {},
      pointTypeId: patch.pointTypeId !== undefined ? patch.pointTypeId : current ? current.pointTypeId : data?.selectedPointTypeId ?? null,
    }));

  const updateField = (key: string, value: unknown) => edit({ values: { ...values, [key]: value } });

  const saveMutation = useMutation({
    mutationFn: (vars: SaveVars) => saveSettingsProvider(providerId, vars.values, vars.pointTypeId),
    onSuccess: async (_, vars) => {
      await queryClient.invalidateQueries({ queryKey });
      setDraft((current) => (current && current.rev === vars.rev ? null : current));
      notifications.show({ title: 'Settings Saved', message: `${data?.title ?? 'Settings'} saved.`, color: 'ptbSuccess' });
    },
    onError: (err) =>
      notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  if (query.isLoading) return <Skeleton height={240} />;
  if (query.isError || !data) {
    return <QueryErrorAlert title="Could not load settings" error={query.error} onRetry={() => void query.refetch()} />;
  }

  const renderField = (field: ChatGameSettingFieldDto) => {
    const raw = values[field.key];
    switch (field.fieldType) {
      case 'Int':
      case 'Double': {
        const isInt = field.fieldType === 'Int';
        const current = toNumber(raw);
        return (
          <NumberInput
            key={field.key}
            label={field.label}
            description={field.helperText ?? undefined}
            required={field.required}
            min={field.min ?? undefined}
            max={field.max ?? undefined}
            allowDecimal={!isInt}
            step={isInt ? 1 : 0.1}
            value={current}
            onChange={(v) => typeof v === 'number' && updateField(field.key, v)}
            onBlur={() => {
              const next = clamp(isInt ? Math.round(current) : current, field);
              if (next !== current) updateField(field.key, next);
            }}
          />
        );
      }
      case 'Bool':
        return (
          <Switch
            key={field.key}
            label={field.label}
            description={field.helperText ?? undefined}
            checked={Boolean(raw)}
            onChange={(e) => updateField(field.key, e.currentTarget.checked)}
          />
        );
      default:
        return (
          <TextInput
            key={field.key}
            label={field.label}
            description={field.helperText ?? undefined}
            required={field.required}
            value={typeof raw === 'string' ? raw : String(raw ?? '')}
            onChange={(e) => updateField(field.key, e.currentTarget.value)}
          />
        );
    }
  };

  return (
    <Stack gap="md">
      {!data.featureEnabled && (
        <Alert color="ptbWarning" variant="light" icon={<AlertTriangle size={16} />}>
          This feature is currently disabled. Changes are saved but have no effect until it is enabled.
        </Alert>
      )}

      {data.pointsGameName && (
        <Paper withBorder p="md" radius="sm" className="ptb-surface">
          <Select
            label="Point Type"
            description="The type of points awarded or used by this feature."
            placeholder="Select a point type"
            data={data.pointTypes.map((p) => ({ value: p.id, label: p.name }))}
            value={pointTypeId}
            allowDeselect={false}
            onChange={(v) => v && edit({ pointTypeId: v })}
            maw={360}
          />
        </Paper>
      )}

      {data.sections.map((section) => (
        <Paper key={section.title} withBorder p="md" radius="sm" className="ptb-surface">
          <Stack gap="sm">
            <div>
              <Text fw={700}>{section.title}</Text>
              {section.description && (
                <Text size="xs" c="dimmed">
                  {section.description}
                </Text>
              )}
            </div>
            <Divider />
            {section.columns === 2 ? (
              <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                {section.fields.map(renderField)}
              </SimpleGrid>
            ) : (
              <Stack gap="sm">{section.fields.map(renderField)}</Stack>
            )}
          </Stack>
        </Paper>
      ))}

      <Group>
        <Button
          leftSection={<Save size={15} />}
          loading={saveMutation.isPending}
          disabled={!draft}
          onClick={() => draft && saveMutation.mutate({ rev: draft.rev, values, pointTypeId })}
        >
          Save Settings
        </Button>
        {draft && (
          <Button variant="subtle" color="gray" disabled={saveMutation.isPending} onClick={() => setDraft(null)}>
            Discard Changes
          </Button>
        )}
      </Group>
    </Stack>
  );
}
