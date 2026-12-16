import { apiFetch } from '../api/client';

export type SetupAccount = 'Streamer' | 'Bot';

export interface SetupState {
  authorized: boolean;
  isRerun: boolean;
  redirectUri: string;
  redirectUriAllowed: boolean;
  clientId: string;
  hasClientSecret: boolean;
  streamerLogin: string | null;
  botLogin: string | null;
  signInError: string | null;
  database: { provider: 'sqlite' | 'postgres'; sqlitePath: string; hasPostgresConnection: boolean } | null;
}

export interface CompleteSetupRequest {
  provider: string;
  sqlitePath: string;
  postgresConnectionString: string | null;
}

function post<T>(path: string, body: unknown = {}): Promise<T> {
  return apiFetch<T>(`/api/setup/${path}`, {
    method: 'POST',
    body: JSON.stringify(body),
    headers: { 'X-PTB-Setup': '1' },
  });
}

export const fetchSetupState = () => apiFetch<SetupState>('/api/setup/state');
export const unlockSetup = (code: string) => post<void>('unlock', { code });
export const saveTwitchApp = (clientId: string, clientSecret: string) =>
  post<SetupState>('twitch-app', { clientId, clientSecret: clientSecret || null });
export const authorizeAccount = (account: SetupAccount, otherBrowser: boolean) =>
  post<{ url: string }>('authorize', { account, otherBrowser });
export const chooseStreamerAsBot = () => post<SetupState>('use-streamer-as-bot');
export const testDatabase = (connectionString: string) => post<{ message: string }>('test-database', { connectionString });
export const completeSetup = (request: CompleteSetupRequest) => post<void>('complete', request);
export const cancelSetup = () => post<void>('cancel');

/** Setup answers this address itself; once the real bot has taken over the port it returns 404. */
export async function hasBotStarted(): Promise<boolean> {
  try {
    const response = await fetch('/api/setup/state', { cache: 'no-store' });
    return response.status === 404;
  } catch {
    return false;
  }
}
