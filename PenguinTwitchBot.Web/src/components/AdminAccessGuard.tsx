import { Alert, Container, Skeleton } from '@mantine/core';
import { Lock } from 'lucide-react';
import type { ReactNode } from 'react';
import { useAppBootstrap } from '../hooks/useAppBootstrap';

interface AdminAccessGuardProps {
  role?: 'editor' | 'streamer' | 'moderator' | 'staff';
  children: ReactNode;
}

export function AdminAccessGuard({ role = 'editor', children }: AdminAccessGuardProps) {
  const { isLoading, isStreamer, isEditorOrStreamer, isModeratorOrStreamer, isStaff } = useAppBootstrap();

  if (isLoading) {
    return (
      <Container fluid py="md">
        <Skeleton height={280} />
      </Container>
    );
  }

  const allowed =
    role === 'streamer'
      ? isStreamer
      : role === 'moderator'
        ? isModeratorOrStreamer
        : role === 'staff'
          ? isStaff
          : isEditorOrStreamer;

  if (!allowed) {
    const message =
      role === 'streamer'
        ? 'Only the Streamer can access this page.'
        : role === 'moderator'
          ? 'Only Streamers and Moderators can access this page.'
          : role === 'staff'
            ? 'Only Streamers, Editors, and Moderators can access this page.'
            : 'Only Streamers and Editors can access this page.';
    return (
      <Container size="sm" py="xl">
        <Alert color="ptbWarning" icon={<Lock size={16} />} title="Access Restricted">
          {message}
        </Alert>
      </Container>
    );
  }

  return <>{children}</>;
}
