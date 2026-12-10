import { Button, Card, Group, SimpleGrid, Skeleton, Stack, Text, TextInput } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Save } from 'lucide-react';
import { useState, type ReactNode } from 'react';
import {
  APP_TEXT_LIMITS,
  fetchAppGeneral,
  saveApplicationTitle,
  saveSupportLinks,
  saveWeatherLocation,
  type AppGeneralSettingsDto,
} from '../../../api/appSettingsAdminApi';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { errorMessage } from './appSettingsShared';

export const GENERAL_KEY = ['admin-app-settings', 'general'];

export function GeneralSettingsTab() {
  const query = useQuery({ queryKey: GENERAL_KEY, queryFn: ({ signal }) => fetchAppGeneral(signal) });
  const settings = query.data;

  if (query.isLoading) return <Skeleton height={260} />;
  if (query.isError || !settings) {
    return <QueryErrorAlert title="Could not load general settings" error={query.error} onRetry={() => void query.refetch()} />;
  }

  return (
    <Stack gap="md">
      <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md">
        <TextSettingCard
          title="Application Branding"
          description="This title is displayed as the application name in browser window titles and the navigation header."
          label="Application Title"
          helper={`Leave blank to use the default: ${settings.defaultApplicationTitle}`}
          field="applicationTitle"
          saved={settings.applicationTitle}
          maxLength={APP_TEXT_LIMITS.title}
          saveLabel="Save Application Title"
          successMessage="Application title saved."
          save={saveApplicationTitle}
          invalidateBootstrap
        />
        <TextSettingCard
          title="Weather Defaults"
          description={
            <>
              Fallback location used when viewers run <code>!weather</code> without arguments.
            </>
          }
          label="Default Location"
          helper="Postal code or city name. Leave blank for no default."
          field="weatherDefaultLocation"
          saved={settings.weatherDefaultLocation}
          maxLength={APP_TEXT_LIMITS.location}
          saveLabel="Save Default Location"
          successMessage="Weather default location saved."
          save={saveWeatherLocation}
        />
      </SimpleGrid>
      <TextSettingCard
        title="Support Links"
        description="The Star Citizen referral URL shown in the navigation Support section. Keep the default to support the developer, or use your own referral code."
        label="Star Citizen Referral URL"
        helper="Full http or https URL. Leave blank to restore the default."
        field="starCitizenReferralUrl"
        saved={settings.starCitizenReferralUrl}
        maxLength={APP_TEXT_LIMITS.url}
        saveLabel="Save Support Link"
        successMessage="Support link saved."
        save={saveSupportLinks}
        invalidateBootstrap
      />
    </Stack>
  );
}

interface TextSettingCardProps {
  title: string;
  description: ReactNode;
  label: string;
  helper: string;
  field: 'applicationTitle' | 'weatherDefaultLocation' | 'starCitizenReferralUrl';
  saved: string;
  maxLength: number;
  saveLabel: string;
  successMessage: string;
  save: (value: string) => Promise<AppGeneralSettingsDto>;
  invalidateBootstrap?: boolean;
}

function TextSettingCard({
  title,
  description,
  label,
  helper,
  field,
  saved,
  maxLength,
  saveLabel,
  successMessage,
  save,
  invalidateBootstrap = false,
}: TextSettingCardProps) {
  const queryClient = useQueryClient();
  const [draft, setDraft] = useState<{ value: string; rev: number } | null>(null);
  const value = draft?.value ?? saved;

  const mutation = useMutation({
    mutationFn: (vars: { value: string; rev: number }) => save(vars.value),
    onSuccess: (next, vars) => {
      queryClient.setQueryData<AppGeneralSettingsDto>(GENERAL_KEY, (current) => (current ? { ...current, [field]: next[field] } : next));
      setDraft((current) => (current && current.rev === vars.rev ? null : current));
      if (invalidateBootstrap) void queryClient.invalidateQueries({ queryKey: ['app-bootstrap'] });
      notifications.show({ title: 'Settings Saved', message: successMessage, color: 'ptbSuccess' });
    },
    onError: (err) => notifications.show({ title: 'Save failed', message: errorMessage(err), color: 'ptbError' }),
  });

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm" h="100%" justify="space-between">
        <Stack gap="sm">
          <Stack gap={2}>
            <Text fw={700}>{title}</Text>
            <Text size="xs" c="dimmed">
              {description}
            </Text>
          </Stack>
          <TextInput
            label={label}
            description={helper}
            maxLength={maxLength}
            value={value}
            disabled={mutation.isPending}
            onChange={(e) => {
              const next = e.currentTarget.value;
              setDraft((current) => ({ value: next, rev: (current?.rev ?? 0) + 1 }));
            }}
          />
        </Stack>
        <Group gap="sm">
          <Button
            leftSection={<Save size={15} />}
            disabled={!draft}
            loading={mutation.isPending}
            onClick={() => draft && mutation.mutate(draft)}
          >
            {saveLabel}
          </Button>
          {draft && (
            <Button variant="subtle" color="gray" disabled={mutation.isPending} onClick={() => setDraft(null)}>
              Discard Changes
            </Button>
          )}
        </Group>
      </Stack>
    </Card>
  );
}
