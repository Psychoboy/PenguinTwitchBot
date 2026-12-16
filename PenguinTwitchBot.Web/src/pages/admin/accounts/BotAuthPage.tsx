import {
  Alert,
  Badge,
  Button,
  Card,
  Checkbox,
  Container,
  Divider,
  Group,
  PasswordInput,
  SimpleGrid,
  Skeleton,
  Stack,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Bot, Info, KeyRound, LogIn, MessageSquare, RefreshCw, Save, ShieldCheck, Tv, Undo2 } from 'lucide-react';
import type { ReactNode } from 'react';
import { useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  BOT_SIGN_IN_URL,
  CLIENT_ID_MAX,
  SECRET_MAX,
  STREAMER_SIGN_IN_URL,
  TWITCH_LOGIN_PATTERN,
  extensionSecretError,
  fetchBotAuthStatus,
  refreshBotToken,
  saveTwitchAppConfig,
  secretRequestValue,
  sendBotTestPing,
  validateStreamerToken,
  type BotAuthActionResultDto,
  type BotAuthStatusDto,
} from '../../../api/accountsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { savedSecretPlaceholder } from '../../../utils/secrets';
import { HelpButton } from '../../../components/help/HelpButton';

const QUERY_KEY = ['admin-bot-auth'];

interface ConfigDraft {
  rev: number;
  broadcasterName: string;
  botUsername: string;
  clientId: string;
  clientSecret: string;
  extensionSecret: string;
  clearExtensionSecret: boolean;
}

function errorMessage(err: unknown) {
  return err instanceof Error ? err.message : 'Error';
}

function statusColor(status: string) {
  switch (status) {
    case 'Connected':
      return 'ptbSuccess';
    case 'AuthenticationDisconnected':
      return 'ptbWarning';
    case 'Unavailable':
      return 'ptbError';
    default:
      return 'gray';
  }
}

function draftFrom(status: BotAuthStatusDto): ConfigDraft {
  return {
    rev: 0,
    broadcasterName: status.broadcasterName ?? '',
    botUsername: status.botUsername ?? '',
    clientId: status.clientId ?? '',
    clientSecret: '',
    extensionSecret: '',
    clearExtensionSecret: false,
  };
}

function validate(draft: ConfigDraft, status: BotAuthStatusDto): string | null {
  if (!TWITCH_LOGIN_PATTERN.test(draft.broadcasterName.trim())) {
    return 'Broadcaster channel name must be a Twitch username (letters, numbers, and underscores, up to 25 characters).';
  }
  if (!TWITCH_LOGIN_PATTERN.test(draft.botUsername.trim())) {
    return 'Bot account username must be a Twitch username (letters, numbers, and underscores, up to 25 characters).';
  }
  const clientId = draft.clientId.trim();
  if (!clientId || /\s/.test(clientId)) return 'Client ID is required and cannot contain spaces.';
  if (!status.hasClientSecret && !draft.clientSecret.trim()) return 'Enter the client secret for your Twitch application.';
  return draft.clearExtensionSecret ? null : extensionSecretError(draft.extensionSecret);
}

export function BotAuthPage() {
  return (
    <AdminAccessGuard role="streamer">
      <BotAuthContent />
    </AdminAccessGuard>
  );
}

function BotAuthContent() {
  const queryClient = useQueryClient();
  const query = useQuery({ queryKey: QUERY_KEY, queryFn: ({ signal }) => fetchBotAuthStatus(signal) });
  const status = query.data;
  const [searchParams] = useSearchParams();
  const wrongBotAccount = searchParams.get('wrongBotAccount');

  const onAction = (result: BotAuthActionResultDto) => {
    queryClient.setQueryData<BotAuthStatusDto>(QUERY_KEY, result.status);
    notifications.show({
      title: result.success ? 'Success' : 'Action did not complete',
      message: result.message,
      color: result.success ? 'ptbSuccess' : 'ptbWarning',
    });
  };
  const onActionError = (err: unknown) => notifications.show({ title: 'Request failed', message: errorMessage(err), color: 'ptbError' });

  const validateMutation = useMutation({ mutationFn: validateStreamerToken, onSuccess: onAction, onError: onActionError });
  const refreshBotMutation = useMutation({ mutationFn: refreshBotToken, onSuccess: onAction, onError: onActionError });
  const pingMutation = useMutation({ mutationFn: sendBotTestPing, onSuccess: onAction, onError: onActionError });

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <Stack gap={2}>
            <Group gap="xs">
              <ShieldCheck size={26} color="var(--ptb-primary)" />
              <Title order={2}>Bot &amp; Streamer Authentication</Title>
              <HelpButton topic="bot-auth" />
            </Group>
            <Text size="xs" c="dimmed">
              Manage Twitch OAuth connections, view active status, configure developer credentials, and refresh access tokens.
            </Text>
          </Stack>
          <Button
            variant="outline"
            color="gray"
            leftSection={<RefreshCw size={15} />}
            loading={query.isFetching && !query.isLoading}
            onClick={() =>
              void query.refetch().then((r) => {
                if (r.isSuccess) notifications.show({ title: 'Status Updated', message: 'Authentication status updated.', color: 'ptbInfo' });
              })
            }
          >
            Refresh Status
          </Button>
        </Group>

        {wrongBotAccount && (
          <Alert color="ptbWarning" title="Wrong Twitch account">
            You signed in as {wrongBotAccount}, which is not the configured bot account, so nothing was changed. Sign in with the bot
            account, or change the bot username below first.
          </Alert>
        )}

        {query.isLoading ? (
          <Skeleton height={420} />
        ) : !status ? (
          <QueryErrorAlert title="Could not load authentication status" error={query.error} onRetry={() => void query.refetch()} />
        ) : (
          <>
            <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md">
              <AccountCard
                icon={<Tv size={18} />}
                title="Streamer Account"
                subtitle="Broadcaster & Channel Manager"
                ok={status.streamerConnected}
                okLabel="Connected"
                badLabel="Disconnected"
                rows={[
                  ['Channel name', status.broadcasterName ?? 'Unknown'],
                  ['Broadcaster user ID', <Text key="id" size="sm" ff="monospace">{status.broadcasterUserId ?? 'Not loaded'}</Text>],
                  [
                    'Helix service status',
                    <Badge key="status" size="sm" variant="outline" color={statusColor(status.streamerStatus)}>
                      {status.streamerStatus}
                    </Badge>,
                  ],
                ]}
                warning={
                  status.streamerConnected
                    ? null
                    : 'Streamer account token is missing or expired. Sign in to grant permissions for channel rewards, raids, and EventSub.'
                }
                actions={
                  <>
                    <Button component="a" href={STREAMER_SIGN_IN_URL} leftSection={<LogIn size={15} />}>
                      Sign In as Streamer
                    </Button>
                    <Button variant="outline" leftSection={<RefreshCw size={15} />} loading={validateMutation.isPending} onClick={() => validateMutation.mutate()}>
                      Validate &amp; Refresh
                    </Button>
                  </>
                }
              />
              <AccountCard
                icon={<Bot size={18} />}
                title="Bot Account"
                subtitle="Chatbot & Announcement Actor"
                ok={status.botTokenValid}
                okLabel="Token Active"
                badLabel="Token Disconnected"
                rows={[
                  ['Bot username', status.botUsername ?? 'Not configured'],
                  ['Chat channel', `#${status.broadcasterName ?? 'unknown'}`],
                  [
                    'Bot token status',
                    <Badge key="bot" size="sm" variant="outline" color={status.botTokenValid ? 'ptbSuccess' : 'ptbError'}>
                      {status.botTokenValid ? 'Valid / Active' : 'Invalid / Expired'}
                    </Badge>,
                  ],
                ]}
                warning={status.botTokenValid ? null : 'Bot token is invalid or expired. Sign in with your bot account or refresh the existing token.'}
                actions={
                  <>
                    <Button component="a" href={BOT_SIGN_IN_URL} color="ptbSecondary" leftSection={<Bot size={15} />}>
                      Sign In as Bot
                    </Button>
                    <Button
                      variant="outline"
                      color="ptbSecondary"
                      leftSection={<RefreshCw size={15} />}
                      loading={refreshBotMutation.isPending}
                      onClick={() => refreshBotMutation.mutate()}
                    >
                      Refresh Token
                    </Button>
                    <Button
                      variant="outline"
                      color="gray"
                      leftSection={<MessageSquare size={15} />}
                      disabled={!status.botTokenValid}
                      loading={pingMutation.isPending}
                      onClick={() => pingMutation.mutate()}
                    >
                      Test Ping
                    </Button>
                  </>
                }
              />
            </SimpleGrid>

            <AppConfigCard status={status} />
          </>
        )}
      </Stack>
    </Container>
  );
}

interface AccountCardProps {
  icon: ReactNode;
  title: string;
  subtitle: string;
  ok: boolean;
  okLabel: string;
  badLabel: string;
  rows: [string, ReactNode][];
  warning: string | null;
  actions: ReactNode;
}

function AccountCard({ icon, title, subtitle, ok, okLabel, badLabel, rows, warning, actions }: AccountCardProps) {
  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm" h="100%" justify="space-between">
        <Stack gap="sm">
          <Group justify="space-between" wrap="nowrap">
            <Group gap="xs" wrap="nowrap">
              {icon}
              <Stack gap={0}>
                <Text fw={700}>{title}</Text>
                <Text size="xs" c="dimmed">
                  {subtitle}
                </Text>
              </Stack>
            </Group>
            <Badge color={ok ? 'ptbSuccess' : 'ptbError'} variant="filled">
              {ok ? okLabel : badLabel}
            </Badge>
          </Group>
          <Divider />
          {rows.map(([label, value]) => (
            <Group key={label} justify="space-between" wrap="nowrap">
              <Text size="sm" c="dimmed">
                {label}
              </Text>
              {typeof value === 'string' ? (
                <Text size="sm" fw={600}>
                  {value}
                </Text>
              ) : (
                value
              )}
            </Group>
          ))}
          {warning && (
            <Alert color="ptbWarning" variant="light" p="xs">
              <Text size="sm">{warning}</Text>
            </Alert>
          )}
        </Stack>
        <Group gap="sm">{actions}</Group>
      </Stack>
    </Card>
  );
}

function AppConfigCard({ status }: { status: BotAuthStatusDto }) {
  const queryClient = useQueryClient();
  const [draft, setDraft] = useState<ConfigDraft | null>(null);
  const [showErrors, setShowErrors] = useState(false);
  const values = draft ?? draftFrom(status);
  const edit = (patch: Partial<Omit<ConfigDraft, 'rev'>>) =>
    setDraft((current) => {
      const base = current ?? values;
      return { ...base, ...patch, rev: base.rev + 1 };
    });
  const validationError = validate(values, status);

  const saveMutation = useMutation({
    mutationFn: (vars: ConfigDraft) =>
      saveTwitchAppConfig({
        broadcasterName: vars.broadcasterName.trim(),
        botUsername: vars.botUsername.trim(),
        clientId: vars.clientId.trim(),
        clientSecret: secretRequestValue(vars.clientSecret, false),
        extensionSecret: secretRequestValue(vars.extensionSecret, vars.clearExtensionSecret),
      }),
    onSuccess: (next, vars) => {
      queryClient.setQueryData<BotAuthStatusDto>(QUERY_KEY, next);
      setDraft((current) => (current && current.rev === vars.rev ? null : current));
      setShowErrors(false);
      notifications.show({ title: 'Configuration Saved', message: 'Twitch application and extension settings saved.', color: 'ptbSuccess' });
    },
    onError: (err) => notifications.show({ title: 'Save failed', message: errorMessage(err), color: 'ptbError' }),
  });

  const submit = () => {
    if (validationError) {
      setShowErrors(true);
      return;
    }
    saveMutation.mutate(values);
  };

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="md">
        <Group justify="space-between" align="flex-start" wrap="wrap">
          <Group gap="xs" wrap="nowrap">
            <KeyRound size={18} />
            <Stack gap={0}>
              <Text fw={700}>Twitch Developer Application &amp; Extension</Text>
              <Text size="xs" c="dimmed">
                API credentials, channel identities, and the Twitch Extension secret, stored in appsettings.secrets.json.
              </Text>
            </Stack>
          </Group>
          <Group gap={6}>
            <Badge variant="outline" color={status.clientId ? 'ptbSuccess' : 'ptbWarning'}>
              {status.clientId ? 'Client ID Configured' : 'Missing Client ID'}
            </Badge>
            <Badge variant="outline" color={status.hasClientSecret ? 'ptbSuccess' : 'ptbWarning'}>
              {status.hasClientSecret ? 'Client Secret Configured' : 'Missing Client Secret'}
            </Badge>
            <Badge variant="outline" color={status.hasExtensionSecret ? 'ptbInfo' : 'gray'}>
              {status.hasExtensionSecret ? 'Extension Secret Active' : 'Extension Secret Not Set'}
            </Badge>
          </Group>
        </Group>

        <Alert color="ptbInfo" variant="light" icon={<Info size={16} />}>
          The Twitch Extension secret takes effect immediately. Changing the Client ID or channel names may require signing in again
          above or restarting the bot.
        </Alert>

        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="md">
          <TextInput
            label="Broadcaster Channel Name"
            description="Your Twitch username / channel name"
            leftSection={<Tv size={14} />}
            maxLength={25}
            value={values.broadcasterName}
            disabled={saveMutation.isPending}
            onChange={(e) => edit({ broadcasterName: e.currentTarget.value })}
          />
          <TextInput
            label="Bot Account Username"
            description="The Twitch username of your bot account"
            leftSection={<Bot size={14} />}
            maxLength={25}
            value={values.botUsername}
            disabled={saveMutation.isPending}
            onChange={(e) => edit({ botUsername: e.currentTarget.value })}
          />
          <TextInput
            label="Twitch Application Client ID"
            description="From Twitch Developer Console > Manage Application"
            leftSection={<KeyRound size={14} />}
            maxLength={CLIENT_ID_MAX}
            value={values.clientId}
            disabled={saveMutation.isPending}
            onChange={(e) => edit({ clientId: e.currentTarget.value })}
          />
          <PasswordInput
            label="Twitch Application Client Secret"
            description={
              status.hasClientSecret
                ? 'A secret is saved. Leave blank to keep it, or enter a new one to replace it.'
                : 'Generated client secret for your Twitch Developer Application'
            }
            maxLength={SECRET_MAX}
            autoComplete="new-password"
            placeholder={savedSecretPlaceholder(status.hasClientSecret)}
            value={values.clientSecret}
            disabled={saveMutation.isPending}
            onChange={(e) => edit({ clientSecret: e.currentTarget.value })}
          />
        </SimpleGrid>
        <Stack gap={6}>
          <PasswordInput
            label="Twitch Extension Shared Secret"
            description={
              status.hasExtensionSecret
                ? 'A secret is saved. Leave blank to keep it, or enter a new Base64 secret to replace it.'
                : 'Base64-encoded secret from Twitch Developer Console > Extensions > Extension Configuration. Used to verify extension tokens.'
            }
            maxLength={SECRET_MAX}
            autoComplete="new-password"
            placeholder={values.clearExtensionSecret ? undefined : savedSecretPlaceholder(status.hasExtensionSecret)}
            value={values.extensionSecret}
            disabled={saveMutation.isPending || values.clearExtensionSecret}
            error={!values.clearExtensionSecret ? extensionSecretError(values.extensionSecret) : null}
            onChange={(e) => edit({ extensionSecret: e.currentTarget.value })}
          />
          {status.hasExtensionSecret && (
            <Checkbox
              label="Remove the saved extension secret"
              checked={values.clearExtensionSecret}
              disabled={saveMutation.isPending}
              onChange={(e) => edit({ clearExtensionSecret: e.currentTarget.checked, extensionSecret: '' })}
            />
          )}
        </Stack>

        {showErrors && validationError && (
          <Alert color="ptbError" variant="light">
            {validationError}
          </Alert>
        )}

        <Group justify="flex-end" gap="sm">
          <Button
            variant="outline"
            color="gray"
            leftSection={<Undo2 size={15} />}
            disabled={!draft || saveMutation.isPending}
            onClick={() => {
              setDraft(null);
              setShowErrors(false);
            }}
          >
            Reset
          </Button>
          <Button leftSection={<Save size={15} />} disabled={!draft} loading={saveMutation.isPending} onClick={submit}>
            Save Configuration
          </Button>
        </Group>
      </Stack>
    </Card>
  );
}
