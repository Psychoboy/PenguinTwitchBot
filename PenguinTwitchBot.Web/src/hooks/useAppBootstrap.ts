import { useQuery } from '@tanstack/react-query';
import { fetchAppBootstrap } from '../api/client';

export function useAppBootstrap() {
  const query = useQuery({
    queryKey: ['app-bootstrap'],
    queryFn: ({ signal }) => fetchAppBootstrap(signal),
    staleTime: 60 * 1000,
  });

  const bootstrap = query.data;
  const user = bootstrap?.user;
  const isAuthenticated = user?.isAuthenticated ?? false;
  const isStreamer = user?.roles.some((r) => r.toLowerCase() === 'streamer') ?? false;
  const isEditorOrStreamer =
    isStreamer || (user?.roles.some((r) => r.toLowerCase() === 'editor') ?? false);

  return {
    ...query,
    bootstrap,
    user,
    isAuthenticated,
    isStreamer,
    isEditorOrStreamer,
  };
}
