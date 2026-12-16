import {
  Accordion,
  Alert,
  Anchor,
  Button,
  Center,
  Code,
  Container,
  CopyButton,
  Group,
  List,
  Loader,
  Paper,
  PasswordInput,
  Radio,
  Stack,
  Stepper,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { Check, Copy, LogIn } from 'lucide-react';
import { useCallback, useEffect, useState, type ReactNode } from 'react';
import {
  authorizeAccount,
  cancelSetup,
  chooseStreamerAsBot,
  completeSetup,
  fetchSetupState,
  hasBotStarted,
  saveTwitchApp,
  testDatabase,
  unlockSetup,
  type SetupAccount,
  type SetupState,
} from './setupApi';

const STEP_KEY = 'ptb_setup_step';
const START_TIMEOUT_MS = 120_000;
const AFTER_SETUP_URL = '/setup-login';

type Run = (work: () => Promise<void>) => Promise<void>;

interface StepProps {
  state: SetupState;
  setState: (state: SetupState) => void;
  busy: boolean;
  run: Run;
  next: () => void;
}

function errorMessage(error: unknown): string {
  return error instanceof Error ? error.message : 'Something went wrong. Please try again.';
}

/** The furthest step that can be shown, given what has been answered so far. */
export function highestStep(state: SetupState): number {
  if (!state.clientId || !state.hasClientSecret) return 1;
  if (!state.streamerLogin) return 2;
  if (!state.botLogin) return 3;
  return 4;
}

function savedStep(): number {
  return Number(window.sessionStorage.getItem(STEP_KEY)) || 0;
}

export function SetupApp() {
  const [state, setState] = useState<SetupState | null>(null);
  const [step, setStep] = useState(savedStep);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [starting, setStarting] = useState(false);

  const load = useCallback(async (isCurrent: () => boolean = () => true) => {
    try {
      const latest = await fetchSetupState();
      if (isCurrent()) setState(latest);
    } catch (err) {
      if (isCurrent()) setError(errorMessage(err));
    }
  }, []);

  useEffect(() => {
    fetchSetupState().then(setState, (err: unknown) => setError(errorMessage(err)));
  }, []);

  const goTo = (target: number) => {
    setError(null);
    window.sessionStorage.setItem(STEP_KEY, String(target));
    setStep(target);
  };

  const run: Run = async (work) => {
    setBusy(true);
    setError(null);
    try {
      await work();
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setBusy(false);
    }
  };

  const startBot = () => {
    window.sessionStorage.removeItem(STEP_KEY);
    setStarting(true);
  };

  let content: ReactNode;
  if (starting) {
    content = <StartingBot />;
  } else if (!state) {
    content = error ? null : (
      <Center py="xl">
        <Loader aria-label="Loading setup" />
      </Center>
    );
  } else if (!state.authorized) {
    content = !state.redirectUriAllowed ? <UnsafeAddress /> : <UnlockStep busy={busy} run={run} onUnlocked={load} />;
  } else {
    const active = Math.min(step, highestStep(state));
    const props: StepProps = { state, setState, busy, run, next: () => goTo(active + 1) };
    content = (
      <Stack gap="lg">
        <Stepper active={active} onStepClick={goTo} size="sm">
          {['Welcome', 'Twitch app', 'Your account', 'Bot account', 'Finish'].map((label, index) => (
            <Stepper.Step key={label} label={label} allowStepSelect={index <= highestStep(state)} />
          ))}
        </Stepper>
        {active === 0 && <WelcomeStep {...props} onCancel={() => run(async () => { await cancelSetup(); startBot(); })} />}
        {active === 1 && <TwitchAppStep {...props} />}
        {active === 2 && <StreamerStep {...props} />}
        {active === 3 && <BotStep {...props} reload={load} />}
        {active === 4 && <FinishStep {...props} onFinished={startBot} />}
      </Stack>
    );
  }

  return (
    <Container size="md" py="xl">
      <Stack gap="md">
        <Title order={1} size="h2">
          Set up Penguin Twitch Bot
        </Title>
        <Paper withBorder p="lg">
          <Stack gap="md">
            {error && (
              <Alert color="ptbError" role="alert">
                {error}
              </Alert>
            )}
            {content}
          </Stack>
        </Paper>
      </Stack>
    </Container>
  );
}

function UnsafeAddress() {
  const port = window.location.port || '5000';
  return (
    <Alert color="ptbWarning" title="Setup can't be used at this address">
      Twitch only allows sign-ins from <Code>localhost</Code> or an <Code>https://</Code> address. If the bot runs on this computer,
      open <Code>{`http://localhost:${port}`}</Code>. If it runs on another one, first run{' '}
      <Code>{`ssh -L ${port}:localhost:${port} your-server`}</Code> on this computer, then open that same address.
    </Alert>
  );
}

function UnlockStep({ busy, run, onUnlocked }: { busy: boolean; run: Run; onUnlocked: () => Promise<void> }) {
  const [code, setCode] = useState('');
  return (
    <form
      onSubmit={(event) => {
        event.preventDefault();
        void run(async () => {
          await unlockSetup(code);
          await onUnlocked();
        });
      }}
    >
      <Stack gap="md">
        <Text>
          You are opening setup from another computer. Enter the setup code shown in the bot&apos;s console window or log.
          With Docker, run <Code>docker logs</Code> to see it.
        </Text>
        <TextInput label="Setup code" value={code} onChange={(event) => setCode(event.currentTarget.value)} autoComplete="off" />
        <Group>
          <Button type="submit" loading={busy} disabled={!code.trim()}>
            Continue
          </Button>
        </Group>
      </Stack>
    </form>
  );
}

function WelcomeStep({ state, busy, next, onCancel }: StepProps & { onCancel: () => void }) {
  return (
    <Stack gap="md">
      {state.isRerun ? (
        <Text>
          Your current settings are filled in, and only what you change is saved. The bot stays offline until you finish or
          cancel.
        </Text>
      ) : (
        <>
          <Text>This takes about five minutes. You will:</Text>
          <List>
            <List.Item>Create a free Twitch application, so Twitch knows about your bot</List.Item>
            <List.Item>Sign in with your streaming account</List.Item>
            <List.Item>Choose which account the bot chats with: your own, or a separate one</List.Item>
          </List>
          <Text c="dimmed" size="sm">
            Discord, YouTube song requests, weather and AI are optional. You can add them from the dashboard afterwards.
          </Text>
        </>
      )}
      <Group>
        <Button onClick={next}>{state.isRerun ? 'Review settings' : 'Get started'}</Button>
        {state.isRerun && (
          <Button variant="default" loading={busy} onClick={onCancel}>
            Cancel and start the bot
          </Button>
        )}
      </Group>
    </Stack>
  );
}

function CopyText({ value, label }: { value: string; label: string }) {
  return (
    <Group gap="xs" wrap="nowrap">
      <Code style={{ overflowWrap: 'anywhere' }}>{value}</Code>
      <CopyButton value={value}>
        {({ copied, copy }) => (
          <Button size="compact-xs" variant="default" style={{ flexShrink: 0 }} onClick={copy} aria-label={label} leftSection={copied ? <Check size={12} /> : <Copy size={12} />}>
            {copied ? 'Copied' : 'Copy'}
          </Button>
        )}
      </CopyButton>
    </Group>
  );
}

function TwitchAppStep({ state, setState, busy, run, next }: StepProps) {
  const [clientId, setClientId] = useState(state.clientId);
  const [clientSecret, setClientSecret] = useState('');
  const keepsSecret = state.hasClientSecret && clientId.trim() === state.clientId;
  const unchanged = keepsSecret && !clientSecret.trim();

  return (
    <form
      onSubmit={(event) => {
        event.preventDefault();
        if (unchanged) {
          next();
          return;
        }
        void run(async () => {
          setState(await saveTwitchApp(clientId, clientSecret));
          next();
        });
      }}
    >
      <Stack gap="md">
        <List type="ordered" spacing="xs">
          <List.Item>
            Open{' '}
            <Anchor c="ptbPrimary.3" href="https://dev.twitch.tv/console/apps/create" target="_blank" rel="noreferrer">
              the Twitch developer console
            </Anchor>{' '}
            and log in with your streaming account. Twitch requires two-factor authentication for this.
          </List.Item>
          <List.Item>Enter any name that is not already taken, such as &quot;YourChannel Bot&quot;.</List.Item>
          <List.Item>
            Under OAuth Redirect URLs, add exactly:
            <CopyText value={state.redirectUri} label="Copy redirect URL" />
          </List.Item>
          <List.Item>
            Set Category to <b>Chat Bot</b> and Client Type to <b>Confidential</b>, then click Create.
          </List.Item>
          <List.Item>
            Click <b>Manage</b> next to your new app. Copy the Client ID, then click <b>New Secret</b> and copy that too.
          </List.Item>
        </List>
        <TextInput label="Client ID" required value={clientId} onChange={(event) => setClientId(event.currentTarget.value)} autoComplete="off" />
        <PasswordInput
          label="Client Secret"
          required={!keepsSecret}
          placeholder={keepsSecret ? 'Saved. Leave blank to keep it.' : undefined}
          value={clientSecret}
          onChange={(event) => setClientSecret(event.currentTarget.value)}
          autoComplete="off"
        />
        {state.streamerLogin && clientId.trim() !== state.clientId && (
          <Alert color="ptbWarning">Changing the Client ID means signing in to both accounts again.</Alert>
        )}
        <Group>
          <Button type="submit" loading={busy}>
            {unchanged ? 'Next' : 'Check and continue'}
          </Button>
        </Group>
      </Stack>
    </form>
  );
}

function SignInProblem({ state }: { state: SetupState }) {
  return state.signInError ? (
    <Alert color="ptbError" role="alert">
      {state.signInError}
    </Alert>
  ) : null;
}

function openTwitch(account: SetupAccount, run: Run) {
  return run(async () => {
    const { url } = await authorizeAccount(account, false);
    window.location.assign(url);
  });
}

function StreamerStep({ state, busy, run, next }: StepProps) {
  return (
    <Stack gap="md">
      <SignInProblem state={state} />
      {state.streamerLogin ? (
        <Alert color="ptbSuccess">
          Your streaming channel is <b>{state.streamerLogin}</b>. If that is not right, sign in again.
        </Alert>
      ) : (
        <Text>Sign in with the account you stream from. Twitch will show what the bot is allowed to do; choose Authorize.</Text>
      )}
      <Group>
        {state.streamerLogin && <Button onClick={next}>Next</Button>}
        <Button
          variant={state.streamerLogin ? 'default' : 'filled'}
          loading={busy}
          leftSection={<LogIn size={16} />}
          onClick={() => void openTwitch('Streamer', run)}
        >
          {state.streamerLogin ? 'Sign in again' : 'Sign in with Twitch'}
        </Button>
      </Group>
    </Stack>
  );
}

function BotStep({ state, setState, busy, run, next, reload }: StepProps & { reload: (isCurrent: () => boolean) => Promise<void> }) {
  const [link, setLink] = useState<string | null>(null);

  useEffect(() => {
    if (!link) return undefined;
    let current = true;
    const timer = window.setInterval(() => void reload(() => current), 3000);
    return () => {
      current = false;
      window.clearInterval(timer);
    };
  }, [link, reload]);

  return (
    <Stack gap="md">
      <SignInProblem state={state} />
      {state.botLogin ? (
        <Alert color="ptbSuccess">
          The bot will chat as <b>{state.botLogin}</b>.
        </Alert>
      ) : (
        <Text>
          Which account should the bot chat with? A separate account gives it its own name in chat. You can create one for free
          on Twitch, or use your own account.
        </Text>
      )}
      <Group>
        {state.botLogin && <Button onClick={next}>Next</Button>}
        <Button variant="default" loading={busy} leftSection={<LogIn size={16} />} onClick={() => void openTwitch('Bot', run)}>
          Sign in with a bot account
        </Button>
        <Button
          variant="default"
          loading={busy}
          onClick={() =>
            void run(async () => {
              setLink(null);
              setState(await chooseStreamerAsBot());
            })
          }
        >
          Use {state.streamerLogin}
        </Button>
      </Group>
      <Text size="sm" c="dimmed">
        Twitch may still have you signed in as {state.streamerLogin}. Choose &quot;Not you?&quot; there to switch, or use a link in
        a private window.
      </Text>
      {link ? (
        <Stack gap="xs">
          <Text size="sm">
            Open this link in a private window or another browser <b>on this computer</b>. This page updates by itself. The link
            works once, for 10 minutes.
          </Text>
          <CopyText value={link} label="Copy sign-in link" />
        </Stack>
      ) : (
        <Group>
          <Button
            variant="subtle"
            size="compact-sm"
            loading={busy}
            onClick={() => void run(async () => setLink((await authorizeAccount('Bot', true)).url))}
          >
            Get a link for another browser
          </Button>
        </Group>
      )}
    </Stack>
  );
}

function FinishStep({ state, busy, run, onFinished }: StepProps & { onFinished: () => void }) {
  const saved = state.database;
  const [provider, setProvider] = useState<string>(saved?.provider ?? 'sqlite');
  const [sqlitePath, setSqlitePath] = useState(saved?.sqlitePath ?? '');
  const [connection, setConnection] = useState('');
  const [testResult, setTestResult] = useState<string | null>(null);
  const missingConnection = provider === 'postgres' && !connection.trim() && !saved?.hasPostgresConnection;

  return (
    <Stack gap="md">
      <Text>
        Channel: <b>{state.streamerLogin}</b>
        <br />
        Bot chats as: <b>{state.botLogin}</b>
      </Text>
      {state.streamerLogin !== state.botLogin && (
        <Alert color="ptbInfo">
          After the bot starts, type <Code>/mod {state.botLogin}</Code> in your chat so it can moderate and isn&apos;t slowed down.
        </Alert>
      )}
      <Accordion variant="contained" defaultValue={provider === 'postgres' ? 'database' : null}>
        <Accordion.Item value="database">
          <Accordion.Control>Advanced: database</Accordion.Control>
          <Accordion.Panel>
            <Stack gap="md">
              <Radio.Group value={provider} onChange={setProvider} label="Where to store the bot's data">
                <Stack gap="xs" mt="xs">
                  <Radio value="sqlite" label="SQLite: a single file, nothing to install (recommended)" />
                  <Radio value="postgres" label="PostgreSQL: if you already run a database server" />
                </Stack>
              </Radio.Group>
              {state.isRerun && provider !== saved?.provider && (
                <Alert color="ptbWarning">Switching databases does not copy your existing commands, points or viewers.</Alert>
              )}
              {provider === 'sqlite' ? (
                <TextInput
                  label="Database file"
                  description="Leave blank for the default, Data/PenguinTwitchBot.sqlite."
                  value={sqlitePath}
                  onChange={(event) => setSqlitePath(event.currentTarget.value)}
                />
              ) : (
                <>
                  <PasswordInput
                    label="Connection string"
                    description="Example: Host=localhost;Database=twitchbot;Username=postgres;Password=secret"
                    placeholder={saved?.hasPostgresConnection ? 'Saved. Leave blank to keep it.' : undefined}
                    value={connection}
                    onChange={(event) => {
                      setConnection(event.currentTarget.value);
                      setTestResult(null);
                    }}
                  />
                  <Group>
                    <Button
                      variant="default"
                      disabled={!connection.trim()}
                      loading={busy}
                      onClick={() =>
                        void run(async () => {
                          setTestResult(null);
                          setTestResult((await testDatabase(connection)).message);
                        })
                      }
                    >
                      Test connection
                    </Button>
                    {testResult && <Text size="sm">{testResult}</Text>}
                  </Group>
                </>
              )}
            </Stack>
          </Accordion.Panel>
        </Accordion.Item>
      </Accordion>
      <Group>
        <Button
          loading={busy}
          disabled={missingConnection}
          onClick={() =>
            void run(async () => {
              await completeSetup({ provider, sqlitePath, postgresConnectionString: connection.trim() || null });
              onFinished();
            })
          }
        >
          Save and start the bot
        </Button>
      </Group>
    </Stack>
  );
}

function StartingBot() {
  const [timedOut, setTimedOut] = useState(false);

  useEffect(() => {
    const started = Date.now();
    const timer = window.setInterval(async () => {
      if (await hasBotStarted()) {
        window.clearInterval(timer);
        window.location.assign(AFTER_SETUP_URL);
      } else if (Date.now() - started > START_TIMEOUT_MS) {
        setTimedOut(true);
      }
    }, 1500);
    return () => window.clearInterval(timer);
  }, []);

  return (
    <Stack align="center" gap="md" py="lg">
      <Loader />
      <Text>Starting the bot. The dashboard opens here when it&apos;s ready, usually within a minute.</Text>
      {timedOut && (
        <Alert color="ptbWarning" title="This is taking longer than expected">
          Check the bot&apos;s console window, or the newest file in its <Code>Logs</Code> folder, for an error. This page opens the
          dashboard as soon as the bot is ready.
        </Alert>
      )}
    </Stack>
  );
}
