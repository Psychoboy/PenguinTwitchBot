import { useQuery } from '@tanstack/react-query';
import { fetchAppBootstrap } from '../api/client';

export const APP_BOOTSTRAP_STALE_TIME_MS = 5 * 60 * 1000;

export function useAppBootstrap() {
  const query = useQuery({
    queryKey: ['app-bootstrap'],
    queryFn: ({ signal }) => fetchAppBootstrap(signal),
    staleTime: APP_BOOTSTRAP_STALE_TIME_MS,
  });

  const bootstrap = query.data;
  const user = bootstrap?.user;
  const isAuthenticated = user?.isAuthenticated ?? false;
  const isStreamer = user?.roles.some((r) => r.toLowerCase() === 'streamer') ?? false;
  const isEditorOrStreamer =
    isStreamer || (user?.roles.some((r) => r.toLowerCase() === 'editor') ?? false);
  const isModeratorOrStreamer =
    isStreamer || (user?.roles.some((r) => r.toLowerCase() === 'moderator') ?? false);
  const isStaff = isEditorOrStreamer || isModeratorOrStreamer;
  const canViewIpData = isEditorOrStreamer && isModeratorOrStreamer;

  return {
    ...query,
    bootstrap,
    user,
    isAuthenticated,
    isStreamer,
    isEditorOrStreamer,
    isModeratorOrStreamer,
    isStaff,
    canViewIpData,
  };
}
