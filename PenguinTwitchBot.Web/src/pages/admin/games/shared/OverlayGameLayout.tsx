import { Alert, Badge, Button, Container, Paper, Skeleton, Stack } from '@mantine/core';
import { AlertCircle, ExternalLink, Save, type LucideIcon } from 'lucide-react';
import type { ReactNode } from 'react';
import { AdminAccessGuard } from '../../../../components/AdminAccessGuard';
import { PageHeader } from '../../../../components/PageHeader';
import { QueryErrorAlert } from '../../../../components/QueryErrorAlert';

interface OverlayGameLayoutProps {
  title: string;
  description: string;
  icon: LucideIcon;
  featureEnabled?: boolean;
  disabledMessage?: string;
  isLoading?: boolean;
  error?: unknown;
  onRetry: () => void;
  overlayUrl?: string;
  onSave?: () => void;
  saving?: boolean;
  saveDisabled?: boolean;
  saveLabel?: string;
  headerActions?: ReactNode;
  helpTopic?: string;
  statusBar?: ReactNode;
  children: ReactNode;
}

export function OverlayGameLayout({
  title,
  description,
  icon,
  featureEnabled = true,
  disabledMessage = 'Minigames are currently disabled. Enable them on the Bot Settings page.',
  isLoading = false,
  error = null,
  onRetry,
  overlayUrl,
  onSave,
  saving = false,
  saveDisabled = false,
  saveLabel = 'Save Settings',
  headerActions,
  helpTopic,
  statusBar,
  children,
}: OverlayGameLayoutProps) {
  return (
    <AdminAccessGuard>
      <Container fluid py="sm">
        <Stack gap="md">
          <PageHeader
            icon={icon}
            title={title}
            description={description}
            helpTopic={helpTopic}
            back={{ to: '/games', label: 'All Games' }}
            badge={
              <Badge size="sm" variant="outline" color={featureEnabled ? 'ptbSuccess' : 'gray'}>
                {featureEnabled ? 'Enabled' : 'Disabled'}
              </Badge>
            }
            actions={
              <>
                {headerActions}
                {overlayUrl && (
                  <Button
                    component="a"
                    href={overlayUrl}
                    target="_blank"
                    rel="noopener noreferrer"
                    variant="outline"
                    size="sm"
                    rightSection={<ExternalLink size={14} />}
                  >
                    Open Overlay
                  </Button>
                )}
                {onSave && (
                  <Button
                    size="sm"
                    leftSection={<Save size={15} />}
                    loading={saving}
                    disabled={saveDisabled || isLoading}
                    onClick={onSave}
                  >
                    {saveLabel}
                  </Button>
                )}
              </>
            }
          />

          {!featureEnabled ? (
            <Alert color="ptbWarning" icon={<AlertCircle size={16} />}>
              {disabledMessage}
            </Alert>
          ) : isLoading ? (
            <Stack gap="sm">
              <Skeleton height={64} />
              <Skeleton height={360} />
            </Stack>
          ) : error ? (
            <QueryErrorAlert title={`Could not load ${title}`} error={error} onRetry={onRetry} />
          ) : (
            <>
              {statusBar && (
                <Paper withBorder p="sm" radius="sm" className="ptb-surface">
                  {statusBar}
                </Paper>
              )}
              {children}
            </>
          )}
        </Stack>
      </Container>
    </AdminAccessGuard>
  );
}
