import { Alert, Badge, Button, Group, Loader, Select, SimpleGrid, Stack, Switch, Text, TextInput } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, Play, RefreshCw, RotateCcw, Save, TriangleAlert } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import {
  lookupDiscord,
  restartDiscordService,
  saveDiscordIntegration,
  secretRequestValue,
  type DiscordLookupDto,
  type DiscordOptionDto,
  type IntegrationSettingsDto,
} from '../../../../api/accountsAdminApi';
import { SETTINGS_KEY, SecretField, TestResultAlert, errorMessage, notifySaveFailed, useIntegrationTest } from './integrationShared';

type IdField = 'serverId' | 'broadcastChannelId' | 'pingRoleId' | 'memberRoleId';

interface DiscordDraft {
  rev: number;
  enabled: boolean;
  token: string;
  serverId: string;
  broadcastChannelId: string;
  pingRoleId: string;
  memberRoleId: string;
  restartAfterSave: boolean;
}

const ID_PATTERN = /^\d*$/;

function optionsWith(options: DiscordOptionDto[], selected: string, prefix = '') {
  const data = [{ value: '0', label: '(none)' }, ...options.map((o) => ({ value: o.id, label: `${prefix}${o.name}` }))];
  if (selected && selected !== '0' && !options.some((o) => o.id === selected)) {
    data.push({ value: selected, label: `Unknown (${selected})` });
  }
  return data;
}

export function DiscordTab({ settings }: { settings: IntegrationSettingsDto }) {
  const queryClient = useQueryClient();
  const discord = settings.discord;
  const [draft, setDraft] = useState<DiscordDraft | null>(null);
  const values: DiscordDraft = draft ?? {
    rev: 0,
    enabled: discord.hasToken,
    token: '',
    serverId: discord.serverId,
    broadcastChannelId: discord.broadcastChannelId,
    pingRoleId: discord.pingRoleId,
    memberRoleId: discord.memberRoleId,
    restartAfterSave: false,
  };
  const edit = (patch: Partial<Omit<DiscordDraft, 'rev'>>) =>
    setDraft((current) => {
      const base = current ?? values;
      return { ...base, ...patch, rev: base.rev + 1 };
    });

  const [lookup, setLookup] = useState<DiscordLookupDto | null>(null);
  const [lookupError, setLookupError] = useState<string | null>(null);
  const lookupSeq = useRef(0);
  const lookupMutation = useMutation({
    mutationFn: (vars: { id: number; token: string | null; serverId: string | null }) => lookupDiscord(vars.token, vars.serverId),
    onSuccess: (next, vars) => {
      if (vars.id !== lookupSeq.current) return;
      setLookup(next);
      setLookupError(null);
    },
    onError: (err, vars) => {
      if (vars.id === lookupSeq.current) setLookupError(errorMessage(err));
    },
  });
  const runLookup = (serverId: string | null, token = secretRequestValue(values.token, false)) => {
    lookupSeq.current += 1;
    lookupMutation.mutate({ id: lookupSeq.current, token, serverId });
  };
  const discard = () => {
    const serverChanged = values.serverId !== discord.serverId;
    setDraft(null);
    if (!serverChanged || !lookup) return;
    if (discord.hasToken) {
      setLookup({ ...lookup, channels: [], roles: [] });
      runLookup(discord.serverId !== '0' ? discord.serverId : null, null);
    } else {
      lookupSeq.current += 1;
      setLookup(null);
    }
  };

  const autoLoaded = useRef(false);
  const { mutate: lookupMutate } = lookupMutation;
  useEffect(() => {
    if (autoLoaded.current || !discord.connected) return;
    autoLoaded.current = true;
    lookupSeq.current += 1;
    lookupMutate({ id: lookupSeq.current, token: null, serverId: discord.serverId !== '0' ? discord.serverId : null });
  }, [discord.connected, discord.serverId, lookupMutate]);

  const test = useIntegrationTest('discord');

  const saveMutation = useMutation({
    mutationFn: (vars: DiscordDraft) =>
      saveDiscordIntegration({
        token: secretRequestValue(vars.token, !vars.enabled),
        serverId: vars.serverId.trim() || '0',
        broadcastChannelId: vars.broadcastChannelId.trim() || '0',
        pingRoleId: vars.pingRoleId.trim() || '0',
        memberRoleId: vars.memberRoleId.trim() || '0',
        restartService: vars.restartAfterSave,
      }),
    onSuccess: (result, vars) => {
      queryClient.setQueryData(SETTINGS_KEY, result.settings);
      setDraft((current) => (current && current.rev === vars.rev ? null : current));
      notifications.show({
        title: 'Settings Saved',
        message: result.restarted ? 'Discord settings saved and the Discord service restarted.' : 'Discord settings saved and applied.',
        color: 'ptbSuccess',
      });
    },
    onError: notifySaveFailed,
  });

  const restartMutation = useMutation({
    mutationFn: restartDiscordService,
    onSuccess: (next) => {
      queryClient.setQueryData(SETTINGS_KEY, next);
      notifications.show({ title: 'Discord Restarted', message: 'Discord service restart requested.', color: 'ptbSuccess' });
    },
    onError: (err) => notifications.show({ title: 'Restart failed', message: errorMessage(err), color: 'ptbError' }),
  });

  const busy = saveMutation.isPending || restartMutation.isPending;
  const hasUsableToken = !!values.token.trim() || discord.hasToken;
  const missingToken = values.enabled && !hasUsableToken;
  const idFields: [IdField, string, string][] = [
    ['serverId', 'Server ID', 'Right-click your server and choose Copy Server ID'],
    ['broadcastChannelId', 'Broadcast Channel ID', 'Channel where the bot posts go-live announcements'],
    ['pingRoleId', 'Live Ping Role ID', 'Role pinged when you go live (0 to disable)'],
    ['memberRoleId', 'Live Member Role ID', 'Role assigned to members while you are live (0 to disable)'],
  ];
  const invalidId = idFields.some(([key]) => !ID_PATTERN.test(values[key].trim()));

  return (
    <Stack gap="md">
      <Stack gap={2}>
        <Text fw={700}>Discord Integration</Text>
        <Text size="xs" c="dimmed">
          Connect your Discord bot to post stream announcements, assign live viewer roles, and sync events.
        </Text>
      </Stack>
      <Switch
        label="Enable Discord integration"
        checked={values.enabled}
        disabled={busy}
        onChange={(e) => edit({ enabled: e.currentTarget.checked, token: '' })}
      />

      {values.enabled && (
        <>
          <SecretField
            label="Bot Token"
            description="Bot token from the Discord Developer Portal (Bot tab)."
            hasSaved={discord.hasToken}
            value={values.token}
            disabled={busy}
            onChange={(token) => edit({ token })}
          />
          <Switch
            label="Restart Discord service after saving"
            checked={values.restartAfterSave}
            disabled={busy}
            onChange={(e) => edit({ restartAfterSave: e.currentTarget.checked })}
          />
          <Group gap="sm">
            {discord.connected ? (
              <Badge color="ptbSuccess" leftSection={<CheckCircle2 size={12} />}>
                Bot Connected
              </Badge>
            ) : (
              <Badge color="gray" leftSection={<TriangleAlert size={12} />}>
                Bot Not Connected
              </Badge>
            )}
            <Button
              size="xs"
              variant="outline"
              leftSection={<RefreshCw size={13} />}
              disabled={!hasUsableToken}
              loading={lookupMutation.isPending}
              onClick={() => runLookup(values.serverId !== '0' ? values.serverId : null)}
            >
              Refresh from Token
            </Button>
            <Button
              size="xs"
              variant="outline"
              color="ptbSecondary"
              leftSection={<Play size={13} />}
              disabled={!hasUsableToken}
              loading={test.pending}
              onClick={() => test.run(secretRequestValue(values.token, false))}
            >
              Test Connection
            </Button>
            {lookupMutation.isPending && <Loader size="xs" />}
          </Group>
          <TestResultAlert result={test.result} />
          {lookupError && (
            <Alert color="ptbError" variant="light">
              {lookupError}
            </Alert>
          )}

          {lookup && lookup.guilds.length > 0 ? (
            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="md">
              <Select
                label="Server"
                data={lookup.guilds.map((g) => ({ value: g.id, label: g.name }))}
                value={lookup.guilds.some((g) => g.id === values.serverId) ? values.serverId : null}
                allowDeselect={false}
                disabled={busy}
                onChange={(serverId) => {
                  if (!serverId || serverId === values.serverId) return;
                  edit({ serverId, broadcastChannelId: '0', pingRoleId: '0', memberRoleId: '0' });
                  setLookup((current) => (current ? { ...current, channels: [], roles: [] } : current));
                  runLookup(serverId);
                }}
              />
              {lookup.channels.length > 0 || lookup.roles.length > 0 ? (
                <>
                  <Select
                    label="Broadcast Channel"
                    description="Channel where the bot posts go-live announcements"
                    data={optionsWith(lookup.channels, values.broadcastChannelId, '#')}
                    value={values.broadcastChannelId}
                    allowDeselect={false}
                    disabled={busy}
                    onChange={(v) => v && edit({ broadcastChannelId: v })}
                  />
                  <Select
                    label="Live Ping Role"
                    description="Role pinged when you go live"
                    data={optionsWith(lookup.roles, values.pingRoleId)}
                    value={values.pingRoleId}
                    allowDeselect={false}
                    disabled={busy}
                    onChange={(v) => v && edit({ pingRoleId: v })}
                  />
                  <Select
                    label="Live Member Role"
                    description="Role assigned to members while you are live"
                    data={optionsWith(lookup.roles, values.memberRoleId)}
                    value={values.memberRoleId}
                    allowDeselect={false}
                    disabled={busy}
                    onChange={(v) => v && edit({ memberRoleId: v })}
                  />
                </>
              ) : (
                !lookupMutation.isPending && (
                  <Alert color="ptbInfo" variant="light">
                    Select a server to load its channels and roles.
                  </Alert>
                )
              )}
            </SimpleGrid>
          ) : (
            <>
              <Alert color="ptbInfo" variant="light">
                Click <strong>Refresh from Token</strong> to load servers, channels, and roles from Discord, or enter IDs manually below.
              </Alert>
              <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="md">
                {idFields.map(([key, label, description]) => (
                  <TextInput
                    key={key}
                    label={label}
                    description={description}
                    inputMode="numeric"
                    maxLength={20}
                    value={values[key]}
                    error={!ID_PATTERN.test(values[key].trim()) ? 'Digits only' : null}
                    disabled={busy}
                    onChange={(e) => edit({ [key]: e.currentTarget.value })}
                  />
                ))}
              </SimpleGrid>
            </>
          )}
        </>
      )}

      {missingToken && (
        <Text size="sm" c="ptbError">
          Enter a bot token or turn the integration off.
        </Text>
      )}
      <Group gap="sm">
        <Button
          leftSection={<Save size={15} />}
          disabled={!draft || missingToken || invalidId}
          loading={saveMutation.isPending}
          onClick={() => saveMutation.mutate(values)}
        >
          Save Discord Settings
        </Button>
        <Button
          variant="outline"
          color="ptbSecondary"
          leftSection={<RotateCcw size={15} />}
          disabled={!discord.hasToken || saveMutation.isPending}
          loading={restartMutation.isPending}
          onClick={() => restartMutation.mutate()}
        >
          Restart Discord Service
        </Button>
        {draft && (
          <Button variant="subtle" color="gray" disabled={busy} onClick={discard}>
            Discard Changes
          </Button>
        )}
      </Group>
    </Stack>
  );
}
