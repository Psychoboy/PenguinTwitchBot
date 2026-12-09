import type { IRetryPolicy, RetryContext } from '@microsoft/signalr';

export const INITIAL_RETRY_DELAYS_MS = [2000, 4000, 8000, 15000, 30000];
const RECONNECT_RETRY_DELAYS_MS = [0, 2000, 5000, 10000, 15000, 30000];

/**
 * SignalR reconnect policy that backs off cleanly and caps at 30s indefinitely
 * (with slight jitter on delayed retries so open viewer tabs do not thundering-herd
 * the server after a bot restart or update).
 */
export function createInfiniteReconnectPolicy(): IRetryPolicy {
  return {
    nextRetryDelayInMilliseconds(retryContext: RetryContext): number {
      const base =
        RECONNECT_RETRY_DELAYS_MS[
          Math.min(retryContext.previousRetryCount, RECONNECT_RETRY_DELAYS_MS.length - 1)
        ];
      if (base === 0) {
        return 0;
      }
      const jitter = Math.round(base * (Math.random() * 0.2 - 0.1));
      return Math.max(1000, base + jitter);
    },
  };
}
