import { MantineProvider } from '@mantine/core';
import { act, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { SetupApp, highestStep } from './SetupApp';
import type { SetupState } from './setupApi';

const complete: SetupState = {
  authorized: true,
  isRerun: false,
  redirectUri: 'http://localhost:5000/redirect',
  redirectUriAllowed: true,
  clientId: 'client',
  hasClientSecret: true,
  streamerLogin: 'streamer',
  botLogin: 'my_bot',
  signInError: null,
  database: { provider: 'sqlite', sqlitePath: '', hasPostgresConnection: false },
};

function json(body: unknown, status = 200) {
  return Promise.resolve(new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } }));
}

function renderSetup(state: Partial<SetupState>, step = 0) {
  window.sessionStorage.setItem('ptb_setup_step', String(step));
  const spy = vi.spyOn(globalThis, 'fetch').mockImplementation((input) =>
    String(input).endsWith('/state')
      ? json({ ...complete, ...state })
      : String(input).endsWith('/twitch-app')
        ? json({ title: 'Setup', detail: 'Twitch did not accept that', status: 400 }, 400)
        : Promise.resolve(new Response(null, { status: 204 }))
  );
  render(
    <MantineProvider>
      <SetupApp />
    </MantineProvider>
  );
  return spy;
}

beforeEach(() => window.sessionStorage.clear());
afterEach(() => vi.restoreAllMocks());

describe('SetupApp', () => {
  it('only allows steps whose answers are in place', () => {
    expect(highestStep({ ...complete, hasClientSecret: false })).toBe(1);
    expect(highestStep({ ...complete, streamerLogin: null })).toBe(2);
    expect(highestStep({ ...complete, botLogin: null })).toBe(3);
    expect(highestStep(complete)).toBe(4);
  });

  it('asks other computers for the code', async () => {
    renderSetup({ authorized: false });
    expect(await screen.findByLabelText('Setup code')).toBeInTheDocument();
  });

  it('explains which address to use instead of asking for the code over plain http', async () => {
    renderSetup({ authorized: false, redirectUriAllowed: false });
    expect(await screen.findByText("Setup can't be used at this address")).toBeInTheDocument();
    expect(screen.queryByLabelText('Setup code')).not.toBeInTheDocument();
  });

  it('ignores a status check that was still running when the bot account was chosen', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    let answerPoll: (response: Response) => void = () => {};
    const waiting = { ...complete, botLogin: null };
    let reads = 0;
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = String(input);
      if (url.endsWith('/authorize')) return json({ url: 'https://id.twitch.tv/x' });
      if (url.endsWith('/use-streamer-as-bot')) return json({ ...complete, botLogin: 'streamer' });
      return ++reads === 1 ? json(waiting) : new Promise((resolve) => (answerPoll = resolve));
    });
    window.sessionStorage.setItem('ptb_setup_step', '3');
    render(
      <MantineProvider>
        <SetupApp />
      </MantineProvider>
    );
    try {
      fireEvent.click(await screen.findByRole('button', { name: 'Get a link for another browser' }));
      await screen.findByText('https://id.twitch.tv/x');
      await act(() => vi.advanceTimersByTimeAsync(3000));
      expect(reads).toBe(2);
      fireEvent.click(screen.getByRole('button', { name: 'Use streamer' }));
      await screen.findByRole('button', { name: 'Next' });
      await act(async () => {
        answerPoll(await json(waiting));
        await vi.advanceTimersByTimeAsync(10);
      });
      expect(screen.getByRole('button', { name: 'Next' })).toBeInTheDocument();
    } finally {
      vi.useRealTimers();
    }
  });

  it('offers cancel only when the bot is already set up', async () => {
    renderSetup({ isRerun: true });
    expect(await screen.findByRole('button', { name: 'Cancel and start the bot' })).toBeInTheDocument();
  });

  it('shows the reason when Twitch rejects the application details', async () => {
    renderSetup({ clientId: '', hasClientSecret: false, streamerLogin: null, botLogin: null }, 1);
    fireEvent.change(await screen.findByLabelText(/Client ID/), { target: { value: 'client' } });
    fireEvent.change(screen.getByLabelText(/Client Secret/), { target: { value: 'bad' } });
    fireEvent.click(screen.getByRole('button', { name: 'Check and continue' }));
    expect(await screen.findByText('Twitch did not accept that')).toBeInTheDocument();
  });

  it('saves and then waits for the bot', async () => {
    const spy = renderSetup({}, 4);
    fireEvent.click(await screen.findByRole('button', { name: 'Save and start the bot' }));
    expect(await screen.findByText(/Starting the bot/)).toBeInTheDocument();
    const call = spy.mock.calls.find(([url]) => String(url).endsWith('/complete'));
    expect(JSON.parse(String(call?.[1]?.body))).toEqual({ provider: 'sqlite', sqlitePath: '', postgresConnectionString: null });
  });
});
