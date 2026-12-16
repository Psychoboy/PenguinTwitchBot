import {
  ActionIcon,
  Alert,
  Anchor,
  Badge,
  Button,
  Card,
  Container,
  Group,
  Modal,
  Progress,
  SimpleGrid,
  Skeleton,
  Stack,
  Text,
  ThemeIcon,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Check, Circle, Copy, DatabaseBackup, MessageSquare, Rocket } from 'lucide-react';
import { useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { sendBotTestPing } from '../../../api/accountsAdminApi';
import { fetchStarterPacks, STARTER_PACKS_KEY, type StarterPackDto } from '../../../api/actionsAdminApi';
import { DOCS_URL } from '../../../api/docs';
import {
  createStarterOverlay,
  fetchGettingStarted,
  GETTING_STARTED_KEY,
  setGettingStartedDismissed,
  type GettingStartedDto,
} from '../../../api/gettingStartedApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { StarterPackForm } from '../actions/manage/StarterPackForm';
import { finishedSteps, REQUIRED_STEPS } from './steps';

const REFRESH_MS = 5000;

function showError(title: string, error: unknown) {
  notifications.show({ title, message: error instanceof Error ? error.message : 'Please try again.', color: 'ptbError' });
}

async function copyText(text: string, what: string) {
  try {
    await navigator.clipboard.writeText(text);
    notifications.show({ message: `${what} copied.`, color: 'ptbSuccess' });
  } catch {
    // The browser only allows copying on localhost and HTTPS.
    notifications.show({ title: `Copy this ${what.toLowerCase()}`, message: text, color: 'ptbInfo', autoClose: false });
  }
}

export function GettingStartedPage() {
  return (
    <AdminAccessGuard role="streamer">
      <GettingStartedContent />
    </AdminAccessGuard>
  );
}

function GettingStartedContent() {
  const queryClient = useQueryClient();
  const query = useQuery({
    queryKey: GETTING_STARTED_KEY,
    queryFn: ({ signal }) => fetchGettingStarted(signal),
    refetchInterval: REFRESH_MS,
  });
  const update = (next: GettingStartedDto) => queryClient.setQueryData(GETTING_STARTED_KEY, next);
  const dismiss = useMutation({
    mutationFn: setGettingStartedDismissed,
    onSuccess: update,
    onError: (error) => showError('Could not save that', error),
  });

  const status = query.data;
  if (query.isLoading) return <Container size="md" py="sm"><Skeleton height={480} /></Container>;
  if (!status) {
    return (
      <Container size="md" py="sm">
        <QueryErrorAlert title="Could not load Getting Started" error={query.error} onRetry={() => void query.refetch()} />
      </Container>
    );
  }

  const done = finishedSteps(status);
  const allDone = done === REQUIRED_STEPS;

  return (
    <Container size="md" py="sm">
      <Stack gap="md">
        <Group gap="xs">
          <Rocket size={26} color="var(--ptb-primary)" />
          <Title order={2}>Getting Started</Title>
        </Group>
        <Stack gap={6}>
          <Text size="sm" c="dimmed">
            {allDone ? 'Everything is set up. The links below help you go further.' : `${done} of ${REQUIRED_STEPS} steps done. This page updates by itself.`}
          </Text>
          <Progress value={(done / REQUIRED_STEPS) * 100} aria-label="Steps done" />
        </Stack>

        <Step title="Connect your Twitch account" done={status.streamerConnected} guide="help/troubleshooting#i-can-t-sign-in">
          <Text size="sm">
            {status.streamerConnected
              ? `Signed in as ${status.broadcasterName}.`
              : "The bot can't reach your channel. Check your sign-in, or wait a moment if the bot just started."}
          </Text>
          {!status.streamerConnected && (
            <Button component={Link} to="/settings/bot-auth" size="xs" variant="light">Open Bot Authentication</Button>
          )}
        </Step>

        <TestMessageStep status={status} />

        <Step title="Make the bot a moderator" done={status.botIsModerator} guide="start/setup">
          <Text size="sm">
            {status.botIsModerator
              ? 'The bot can post links, send messages quickly and use moderation features.'
              : 'Without this, Twitch limits how fast the bot can chat and may block its links. Type this in your Twitch chat:'}
          </Text>
          {!status.botIsModerator && status.botUsername && <CopyLine text={`/mod ${status.botUsername}`} what="Command" />}
        </Step>

        <StarterPacksStep status={status} />

        <OverlayStep status={status} onUpdated={update} />

        <Step title="Connect other services" done={status.hasIntegration} optional guide="reference/integrations">
          <Text size="sm">YouTube for song requests, Discord, weather and OpenAI. Add only what you want to use.</Text>
          <Button component={Link} to="/settings/integrations" size="xs" variant="light">Open Integrations</Button>
        </Step>

        <Alert icon={<DatabaseBackup size={16} />} title="Backups are already on">
          The bot backs itself up every time it starts. Copy those files to another drive now and then.{' '}
          <Anchor component={Link} to="/backups" size="sm">See your backups</Anchor>
        </Alert>

        <Group justify="space-between">
          <Anchor size="sm" href={`${DOCS_URL}start/first-steps`} target="_blank" rel="noreferrer">Read the guide for these steps</Anchor>
          {!status.completed && (
            <Button variant="subtle" size="xs" loading={dismiss.isPending} onClick={() => dismiss.mutate(!status.dismissed)}>
              {status.dismissed ? 'Show this on the home page again' : 'Hide this from the home page'}
            </Button>
          )}
        </Group>
      </Stack>
    </Container>
  );
}

function Step({ title, done, optional, guide, children }: { title: string; done: boolean; optional?: boolean; guide: string; children: ReactNode }) {
  return (
    <Card withBorder className="ptb-surface" padding="md" component="section" aria-label={title}>
      <Group align="flex-start" wrap="nowrap" gap="sm">
        <ThemeIcon radius="xl" size="md" color={done ? 'ptbSuccess' : 'gray'} variant={done ? 'filled' : 'light'} aria-label={done ? 'Done' : 'Not done yet'} role="img">
          {done ? <Check size={16} /> : <Circle size={14} />}
        </ThemeIcon>
        <Stack gap="xs" align="flex-start" style={{ flex: 1, minWidth: 0 }}>
          <Group justify="space-between" w="100%" gap="xs">
            <Group gap="xs">
              <Text fw={600}>{title}</Text>
              {optional && <Badge variant="light" color="gray">Optional</Badge>}
            </Group>
            <Anchor size="xs" href={`${DOCS_URL}${guide}`} target="_blank" rel="noreferrer" aria-label={`Guide: ${title}`}>Guide</Anchor>
          </Group>
          {children}
        </Stack>
      </Group>
    </Card>
  );
}

function CopyLine({ text, what }: { text: string; what: string }) {
  return (
    <Group gap={4} wrap="nowrap">
      <Text ff="monospace" size="sm">{text}</Text>
      <Tooltip label={`Copy ${what.toLowerCase()}`}>
        <ActionIcon variant="subtle" size="sm" aria-label={`Copy ${what.toLowerCase()}`} onClick={() => void copyText(text, what)}>
          <Copy size={14} />
        </ActionIcon>
      </Tooltip>
    </Group>
  );
}

function TestMessageStep({ status }: { status: GettingStartedDto }) {
  const queryClient = useQueryClient();
  const ping = useMutation({
    mutationFn: sendBotTestPing,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: GETTING_STARTED_KEY }),
  });
  const problem = ping.isError ? ping.error.message : ping.data && !ping.data.success ? ping.data.message : null;

  return (
    <Step title="Check that the bot can chat" done={status.botTested} guide="help/troubleshooting#the-bot-doesn-t-talk">
      <Text size="sm">
        {status.botTested
          ? `${status.botUsername} sent a message to your chat.`
          : 'Send a test message, then look for it in your Twitch chat.'}
      </Text>
      <Button size="xs" variant={status.botTested ? 'subtle' : 'filled'} leftSection={<MessageSquare size={14} />} loading={ping.isPending} onClick={() => ping.mutate()}>
        {status.botTested ? 'Send another' : 'Send a test message'}
      </Button>
      {problem && (
        <Alert color="ptbError" w="100%">
          {problem} <Anchor component={Link} to="/settings/bot-auth" size="sm">Check the bot's sign-in</Anchor>
        </Alert>
      )}
    </Step>
  );
}

function StarterPacksStep({ status }: { status: GettingStartedDto }) {
  const queryClient = useQueryClient();
  const [pack, setPack] = useState<StarterPackDto | null>(null);
  const packsQuery = useQuery({ queryKey: STARTER_PACKS_KEY, queryFn: ({ signal }) => fetchStarterPacks(signal) });

  return (
    <Step title="Add your first commands and alerts" done={status.hasAction} guide="guides/first-command">
      <Text size="sm">A starter pack creates several things at once. You choose which, and can change them later.</Text>
      {packsQuery.isError && !packsQuery.data && (
        <QueryErrorAlert title="Could not load the starter packs" error={packsQuery.error} onRetry={() => void packsQuery.refetch()} />
      )}
      <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="xs" w="100%">
        {packsQuery.data?.map((item) => (
          <Card key={item.id} withBorder padding="sm">
            <Stack gap="xs" h="100%" justify="space-between">
              <div>
                <Text fw={600} size="sm">{item.title}</Text>
                <Text size="xs" c="dimmed">{item.description}</Text>
              </div>
              <Button size="xs" variant="light" aria-label={`Choose from ${item.title}`} onClick={() => setPack(item)}>Choose</Button>
            </Stack>
          </Card>
        ))}
      </SimpleGrid>
      <Anchor component={Link} to="/actions/manage" size="sm">Or make your own under Manage Actions</Anchor>

      <Modal opened={pack !== null} onClose={() => setPack(null)} size="lg" centered title={<Text fw={600}>Starter pack: {pack?.title}</Text>}>
        {pack && (
          <StarterPackForm
            pack={pack}
            onCreated={() => void queryClient.invalidateQueries({ queryKey: GETTING_STARTED_KEY })}
            onDone={() => setPack(null)}
          />
        )}
      </Modal>
    </Step>
  );
}

function OverlayStep({ status, onUpdated }: { status: GettingStartedDto; onUpdated: (status: GettingStartedDto) => void }) {
  const create = useMutation({
    mutationFn: createStarterOverlay,
    onSuccess: onUpdated,
    onError: (error) => showError('Could not create the overlay', error),
  });
  const address = status.overlayLayoutName && status.overlayKey
    ? `${window.location.origin}/overlay.html?key=${encodeURIComponent(status.overlayKey)}&layout=${encodeURIComponent(status.overlayLayoutName)}`
    : null;

  return (
    <Step title="Put the overlay in OBS" done={status.overlayConnected} guide="guides/alerts">
      {!address ? (
        <>
          <Text size="sm">The overlay is a page you add to OBS once. It shows your alerts, fireworks and games.</Text>
          <Button size="xs" loading={create.isPending} onClick={() => create.mutate()}>Create a starter overlay</Button>
        </>
      ) : (
        <>
          <Text size="sm">
            {status.overlayConnected
              ? 'An overlay has connected to the bot.'
              : 'In OBS, add a Browser source, paste this address, and set the size to 1920 × 1080. Keep the address private.'}
          </Text>
          <Group gap="xs">
            <Button size="xs" variant={status.overlayConnected ? 'light' : 'filled'} leftSection={<Copy size={14} />} onClick={() => void copyText(address, 'Address')}>
              Copy address
            </Button>
            <Button component={Link} to="/overlay/editor" size="xs" variant="subtle">Open the Overlay Editor</Button>
          </Group>
        </>
      )}
    </Step>
  );
}
