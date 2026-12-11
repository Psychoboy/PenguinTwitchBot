import { Alert, Badge, Button, Container, Group, Paper, Skeleton, Stack, Text, Title } from '@mantine/core';
import { AlertCircle, ArrowLeft, ExternalLink, Save } from 'lucide-react';
import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { AdminAccessGuard } from '../../../../components/AdminAccessGuard';
import { HelpButton } from '../../../../components/help/HelpButton';

interface OverlayGameLayoutProps {
  title: string;
  description: string;
  icon: ReactNode;
  featureEnabled?: boolean;
  disabledMessage?: string;
  isLoading?: boolean;
  error?: string | null;
  onRetry?: () => void;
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

/**
 * Unified shell for all drop/physics overlay games (Parachute, Plinko, Balloon, Curling, Golf, Racing)
 * so headers, back navigation, overlay links, live control bars, and save actions stay consistent.
 */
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
      <Container fluid px="md" py="sm">
        <Stack gap="md">
          <Group justify="space-between" align="center" wrap="wrap" gap="sm">
            <Group gap="sm" align="center" wrap="wrap">
              <Button component={Link} to="/games" variant="subtle" size="xs" leftSection={<ArrowLeft size={14} />}>
                All Games
              </Button>
              {icon}
              <div>
                <Group gap="xs" align="center">
                  <Title order={2}>{title}</Title>
                  <Badge size="sm" variant="outline" color={featureEnabled ? 'ptbSuccess' : 'gray'}>
                    {featureEnabled ? 'Enabled' : 'Disabled'}
                  </Badge>
                  {helpTopic && <HelpButton topic={helpTopic} />}
                </Group>
                <Text size="xs" c="dimmed">{description}</Text>
              </div>
            </Group>

            <Group gap="xs" wrap="wrap">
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
            </Group>
          </Group>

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
            <Alert color="ptbError" icon={<AlertCircle size={16} />}>
              <Group justify="space-between" gap="xs">
                <Text size="sm">{error}</Text>
                {onRetry && (
                  <Button size="xs" variant="light" color="ptbError" onClick={onRetry}>
                    Retry
                  </Button>
                )}
              </Group>
            </Alert>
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
