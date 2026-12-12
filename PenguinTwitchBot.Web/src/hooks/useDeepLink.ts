import { useCallback, useState } from 'react';
import { useSearchParams } from 'react-router-dom';

// Runs onOpen each time the parameter changes, so Quick Jump also works while already on the page.
export function useDeepLink(param: string, ready: boolean, onOpen: (id: string) => void) {
  const [searchParams, setSearchParams] = useSearchParams();
  const id = searchParams.get(param);
  const [handled, setHandled] = useState<string | null>(null);

  if (ready && id !== handled) {
    setHandled(id);
    if (id) onOpen(id);
  }

  return useCallback(() => {
    setSearchParams(
      (prev) => {
        if (!prev.has(param)) return prev;
        const next = new URLSearchParams(prev);
        next.delete(param);
        return next;
      },
      { replace: true }
    );
  }, [param, setSearchParams]);
}
