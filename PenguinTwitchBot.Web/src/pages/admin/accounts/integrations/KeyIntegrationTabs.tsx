import { Alert, Button, Group, Stack, Switch, Text, TextInput } from '@mantine/core';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Play, Save } from 'lucide-react';
import { useState } from 'react';
import {
  INTEGRATION_JSON_PATH_MAX,
  INTEGRATION_LOCATION_MAX,
  INTEGRATION_URL_MAX,
  saveOpenAiIntegration,
  saveWeatherIntegration,
  saveYoutubeIntegration,
  secretRequestValue,
  type IntegrationSettingsDto,
} from '../../../../api/accountsAdminApi';
import { SETTINGS_KEY, SecretField, TestResultAlert, notifySaveFailed, notifySaved, useIntegrationTest } from './integrationShared';

function isValidLookupUrl(url: string) {
  if (!url.includes('{0}')) return false;
  try {
    const parsed = new URL(url.replaceAll('{0}', 'test'));
    return parsed.protocol === 'http:' || parsed.protocol === 'https:';
  } catch {
    return false;
  }
}

interface YoutubeDraft {
  rev: number;
  apiKey: string;
  clearKey: boolean;
  songLookupUrl: string;
  songLookupJsonPath: string;
  songLookupApiFallback: boolean;
}

export function YoutubeTab({ settings }: { settings: IntegrationSettingsDto }) {
  const queryClient = useQueryClient();
  const youtube = settings.youtube;
  const [draft, setDraft] = useState<YoutubeDraft | null>(null);
  const values: YoutubeDraft = draft ?? {
    rev: 0,
    apiKey: '',
    clearKey: false,
    songLookupUrl: youtube.songLookupUrl,
    songLookupJsonPath: youtube.songLookupJsonPath,
    songLookupApiFallback: youtube.songLookupApiFallback,
  };
  const edit = (patch: Partial<Omit<YoutubeDraft, 'rev'>>) =>
    setDraft((current) => {
      const base = current ?? values;
      return { ...base, ...patch, rev: base.rev + 1 };
    });
  const test = useIntegrationTest('youtube');
  const urlError = values.songLookupUrl.trim() && !isValidLookupUrl(values.songLookupUrl.trim()) ? 'Lookup URL must be an http(s) URL containing {0}.' : null;

  const saveMutation = useMutation({
    mutationFn: (vars: YoutubeDraft) =>
      saveYoutubeIntegration({
        apiKey: secretRequestValue(vars.apiKey, vars.clearKey),
        songLookupUrl: vars.songLookupUrl.trim(),
        songLookupJsonPath: vars.songLookupJsonPath.trim(),
        songLookupApiFallback: vars.songLookupApiFallback,
      }),
    onSuccess: (next, vars) => {
      queryClient.setQueryData(SETTINGS_KEY, next);
      setDraft((current) => (current && current.rev === vars.rev ? null : current));
      notifySaved('YouTube settings saved.');
    },
    onError: notifySaveFailed,
  });

  const canTest = !values.clearKey && (youtube.hasApiKey || values.apiKey.trim().length > 0);

  return (
    <Stack gap="md">
      <Stack gap={2}>
        <Text fw={700}>YouTube Data API v3</Text>
        <Text size="xs" c="dimmed">
          Required for song request commands to search YouTube, retrieve video metadata, and queue tracks.
        </Text>
      </Stack>
      <SecretField
        label="YouTube API Key"
        description="Obtain a key from the Google Cloud Console with YouTube Data API v3 enabled."
        hasSaved={youtube.hasApiKey}
        value={values.apiKey}
        clear={values.clearKey}
        disabled={saveMutation.isPending}
        onChange={(apiKey) => edit({ apiKey })}
        onClearChange={(clearKey) => edit({ clearKey, apiKey: '' })}
      />
      <TextInput
        label="Song Search Lookup URL"
        placeholder={youtube.defaultSongLookupUrl}
        description="Used by !sr when the viewer gives a title instead of a link. Leave blank for the default."
        maxLength={INTEGRATION_URL_MAX}
        value={values.songLookupUrl}
        error={urlError}
        disabled={saveMutation.isPending}
        onChange={(e) => edit({ songLookupUrl: e.currentTarget.value })}
      />
      <Alert color="ptbInfo" variant="light">
        <Text size="sm">
          The URL is requested with GET, and <code>{'{0}'}</code> is replaced with the URL-encoded search text. Default:{' '}
          <code>{youtube.defaultSongLookupUrl}</code>. With no JSON path the response body must be only the YouTube video ID (or a
          youtube.com/watch?v= link). With a JSON path the value at that path is used, for example <code>items[0].id.videoId</code>{' '}
          (YouTube API), <code>[0].videoId</code> (Invidious), or <code>items[0].url</code> (Piped).
        </Text>
      </Alert>
      <TextInput
        label="Response JSON Path (optional)"
        description="Leave blank if the URL returns just the video ID as plain text."
        maxLength={INTEGRATION_JSON_PATH_MAX}
        value={values.songLookupJsonPath}
        disabled={saveMutation.isPending}
        onChange={(e) => edit({ songLookupJsonPath: e.currentTarget.value })}
      />
      <Switch
        label="Fall back to YouTube API search when the lookup fails (uses 100 quota units per search)"
        checked={values.songLookupApiFallback}
        disabled={saveMutation.isPending}
        onChange={(e) => edit({ songLookupApiFallback: e.currentTarget.checked })}
      />
      <Group gap="sm">
        <Button leftSection={<Save size={15} />} disabled={!draft || !!urlError} loading={saveMutation.isPending} onClick={() => saveMutation.mutate(values)}>
          Save YouTube Settings
        </Button>
        <Button
          variant="outline"
          color="ptbSecondary"
          leftSection={<Play size={15} />}
          disabled={!canTest}
          loading={test.pending}
          onClick={() => test.run(secretRequestValue(values.apiKey, false))}
        >
          Test Connection
        </Button>
        {draft && (
          <Button variant="subtle" color="gray" disabled={saveMutation.isPending} onClick={() => setDraft(null)}>
            Discard Changes
          </Button>
        )}
      </Group>
      <TestResultAlert result={test.result} />
    </Stack>
  );
}

interface KeyDraft {
  rev: number;
  enabled: boolean;
  apiKey: string;
  location: string;
}

interface KeyTabProps {
  settings: IntegrationSettingsDto;
}

function useKeyDraft(hasKey: boolean, location: string) {
  const [draft, setDraft] = useState<KeyDraft | null>(null);
  const values: KeyDraft = draft ?? { rev: 0, enabled: hasKey, apiKey: '', location };
  const edit = (patch: Partial<Omit<KeyDraft, 'rev'>>) =>
    setDraft((current) => {
      const base = current ?? values;
      return { ...base, ...patch, rev: base.rev + 1 };
    });
  const missingKey = values.enabled && !hasKey && !values.apiKey.trim();
  return { draft, setDraft, values, edit, missingKey };
}

export function WeatherTab({ settings }: KeyTabProps) {
  const queryClient = useQueryClient();
  const weather = settings.weather;
  const { draft, setDraft, values, edit, missingKey } = useKeyDraft(weather.hasApiKey, weather.defaultLocation);
  const test = useIntegrationTest('weather');

  const saveMutation = useMutation({
    mutationFn: (vars: KeyDraft) =>
      saveWeatherIntegration({ apiKey: secretRequestValue(vars.apiKey, !vars.enabled), defaultLocation: vars.location.trim() }),
    onSuccess: (next, vars) => {
      queryClient.setQueryData(SETTINGS_KEY, next);
      setDraft((current) => (current && current.rev === vars.rev ? null : current));
      notifySaved('Weather settings saved.');
    },
    onError: notifySaveFailed,
  });

  return (
    <Stack gap="md">
      <Stack gap={2}>
        <Text fw={700}>WeatherAPI Integration</Text>
        <Text size="xs" c="dimmed">
          Enables the !weather chat command to query current conditions and forecasts.
        </Text>
      </Stack>
      <Switch
        label="Enable weather commands"
        checked={values.enabled}
        disabled={saveMutation.isPending}
        onChange={(e) => edit({ enabled: e.currentTarget.checked, apiKey: '' })}
      />
      {values.enabled && (
        <>
          <SecretField
            label="WeatherAPI Key"
            description="API key from weatherapi.com."
            hasSaved={weather.hasApiKey}
            value={values.apiKey}
            disabled={saveMutation.isPending}
            onChange={(apiKey) => edit({ apiKey })}
          />
          <TextInput
            label="Default Location"
            description="Default location for !weather and the test probe (for example a city name or postal code)"
            maxLength={INTEGRATION_LOCATION_MAX}
            maw={360}
            value={values.location}
            disabled={saveMutation.isPending}
            onChange={(e) => edit({ location: e.currentTarget.value })}
          />
        </>
      )}
      {missingKey && (
        <Text size="sm" c="ptbError">
          Enter an API key or turn the integration off.
        </Text>
      )}
      <Group gap="sm">
        <Button leftSection={<Save size={15} />} disabled={!draft || missingKey} loading={saveMutation.isPending} onClick={() => saveMutation.mutate(values)}>
          Save Weather Settings
        </Button>
        {values.enabled && (
          <Button
            variant="outline"
            color="ptbSecondary"
            leftSection={<Play size={15} />}
            disabled={missingKey}
            loading={test.pending}
            onClick={() => test.run(secretRequestValue(values.apiKey, false), values.location.trim() || null)}
          >
            Test Connection
          </Button>
        )}
        {draft && (
          <Button variant="subtle" color="gray" disabled={saveMutation.isPending} onClick={() => setDraft(null)}>
            Discard Changes
          </Button>
        )}
      </Group>
      {values.enabled && <TestResultAlert result={test.result} />}
    </Stack>
  );
}

export function OpenAiTab({ settings }: KeyTabProps) {
  const queryClient = useQueryClient();
  const openAi = settings.openAi;
  const { draft, setDraft, values, edit, missingKey } = useKeyDraft(openAi.hasApiKey, '');
  const test = useIntegrationTest('openai');

  const saveMutation = useMutation({
    mutationFn: (vars: KeyDraft) => saveOpenAiIntegration({ apiKey: secretRequestValue(vars.apiKey, !vars.enabled) }),
    onSuccess: (next, vars) => {
      queryClient.setQueryData(SETTINGS_KEY, next);
      setDraft((current) => (current && current.rev === vars.rev ? null : current));
      notifySaved('OpenAI settings saved.');
    },
    onError: notifySaveFailed,
  });

  return (
    <Stack gap="md">
      <Stack gap={2}>
        <Text fw={700}>OpenAI Integration</Text>
        <Text size="xs" c="dimmed">
          Used for AI-powered chat responses and automated streamer shoutouts.
        </Text>
      </Stack>
      <Switch
        label="Enable AI-powered features"
        checked={values.enabled}
        disabled={saveMutation.isPending}
        onChange={(e) => edit({ enabled: e.currentTarget.checked, apiKey: '' })}
      />
      {values.enabled && (
        <SecretField
          label="OpenAI API Key"
          description="API secret key from platform.openai.com/api-keys."
          hasSaved={openAi.hasApiKey}
          value={values.apiKey}
          disabled={saveMutation.isPending}
          onChange={(apiKey) => edit({ apiKey })}
        />
      )}
      {missingKey && (
        <Text size="sm" c="ptbError">
          Enter an API key or turn the integration off.
        </Text>
      )}
      <Group gap="sm">
        <Button leftSection={<Save size={15} />} disabled={!draft || missingKey} loading={saveMutation.isPending} onClick={() => saveMutation.mutate(values)}>
          Save OpenAI Settings
        </Button>
        {values.enabled && (
          <Button
            variant="outline"
            color="ptbSecondary"
            leftSection={<Play size={15} />}
            disabled={missingKey}
            loading={test.pending}
            onClick={() => test.run(secretRequestValue(values.apiKey, false))}
          >
            Test Connection
          </Button>
        )}
        {draft && (
          <Button variant="subtle" color="gray" disabled={saveMutation.isPending} onClick={() => setDraft(null)}>
            Discard Changes
          </Button>
        )}
      </Group>
      {values.enabled && <TestResultAlert result={test.result} />}
    </Stack>
  );
}
