import { Alert, Stack } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { AlertCircle, AlertTriangle, CheckCircle2, Info } from 'lucide-react';
import { useState } from 'react';
import { dismissAnnouncement, fetchAnnouncements } from '../api/client';

function storageKey(scope: string, revision: string): string {
  return `penguin.announcement.${scope}.${revision}`;
}

function isLocallyDismissed(scope: string, revision: string): boolean {
  try {
    return window.localStorage.getItem(storageKey(scope, revision)) === 'dismissed';
  } catch {
    return false;
  }
}

function getSeverityMeta(severity: string) {
  switch (severity.toLowerCase()) {
    case 'success':
      return { color: 'ptbSuccess', icon: <CheckCircle2 size={16} /> };
    case 'warning':
      return { color: 'ptbWarning', icon: <AlertTriangle size={16} /> };
    case 'error':
      return { color: 'ptbError', icon: <AlertCircle size={16} /> };
    default:
      return { color: 'ptbInfo', icon: <Info size={16} /> };
  }
}

export function AnnouncementBanners() {
  const [dismissedRevisions, setDismissedRevisions] = useState<string[]>([]);

  const query = useQuery({
    queryKey: ['announcements'],
    queryFn: ({ signal }) => fetchAnnouncements(signal),
    staleTime: 60 * 1000,
    refetchInterval: 60 * 1000,
  });

  const data = query.data;
  if (!data || data.items.length === 0) {
    return null;
  }

  const visible = data.items.filter(
    (item) =>
      !dismissedRevisions.includes(item.revision) && !isLocallyDismissed(data.browserScope, item.revision)
  );

  if (visible.length === 0) {
    return null;
  }

  const handleDismiss = (revision: string) => {
    setDismissedRevisions((prev) => [...prev, revision]);
    try {
      window.localStorage.setItem(storageKey(data.browserScope, revision), 'dismissed');
    } catch {
      // Ignore storage errors
    }
    void dismissAnnouncement(revision).catch(() => {
      // Ignore server dismissal errors for anonymous/offline users
    });
  };

  return (
    <Stack gap="xs" mb="md">
      {visible.map((announcement) => {
        const meta = getSeverityMeta(announcement.severity);
        return (
          <Alert
            key={announcement.revision}
            color={meta.color}
            icon={meta.icon}
            withCloseButton
            closeButtonLabel="Dismiss announcement"
            onClose={() => handleDismiss(announcement.revision)}
          >
            <div
              className="github-markdown announcement-message"
              style={{ minWidth: 0, overflowWrap: 'anywhere' }}
              dangerouslySetInnerHTML={{ __html: announcement.messageHtml }}
            />
          </Alert>
        );
      })}
    </Stack>
  );
}
