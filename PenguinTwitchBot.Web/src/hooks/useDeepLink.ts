import { useCallback, useState } from 'react';
import { useSearchParams } from 'react-router-dom';

// Runs onOpen each time the parameter changes, so Quick Jump also works while already on the page.
// onOpen returns false when the record is not loaded yet; the link then stays pending until it is.
export function useDeepLink(param: string, ready: boolean, onOpen: (id: string) => boolean | void) {
  const [searchParams, setSearchParams] = useSearchParams();
  const id = searchParams.get(param);
  const [handled, setHandled] = useState<string | null>(null);

  if (ready && id !== handled && (!id || onOpen(id) !== false)) {
    setHandled(id);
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
