import {
  ActionIcon,
  Alert,
  Button,
  Group,
  Modal,
  Skeleton,
  Stack,
  Text,
  Textarea,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useQuery } from '@tanstack/react-query';
import { Copy, Eye, EyeOff, Link2 } from 'lucide-react';
import { useState } from 'react';
import { fetchActionApiInfo } from '../../../../api/actionsAdminApi';
import { QueryErrorAlert } from '../../../../components/QueryErrorAlert';

interface ActionApiInfoModalProps {
  opened: boolean;
  actionId: string | null;
  actionName: string;
  onClose: () => void;
}

export function ActionApiInfoModal({
  opened,
  actionId,
  actionName,
  onClose,
}: ActionApiInfoModalProps) {
  const [showSecret, setShowSecret] = useState(false);

  const query = useQuery({
    queryKey: ['admin-action-api-info', actionId],
    queryFn: ({ signal }) => fetchActionApiInfo(actionId!, signal),
    enabled: opened && Boolean(actionId),
  });

  const baseUri = typeof window !== 'undefined' ? window.location.origin.replace(/\/$/, '') : '';
  const urlById = actionId ? `${baseUri}/actions/${actionId}` : '';
  const urlByName = actionName.trim() ? `${baseUri}/actions/${encodeURIComponent(actionName.trim())}` : '';
  const queryExample = urlById ? `${urlById}?target=someuser&amount=100` : '';
  const curlExample = queryExample ? `curl -X POST -H "webauth:<webauth>" "${queryExample}"` : '';

  const copyText = async (text: string, label: string) => {
    if (!text) return;
    try {
      await navigator.clipboard.writeText(text);
      notifications.show({ title: 'Copied', message: `${label} copied to clipboard.`, color: 'ptbInfo' });
    } catch {
      notifications.show({ title: 'Copy Failed', message: `Could not copy ${label.toLowerCase()}.`, color: 'ptbWarning' });
    }
  };

  const info = query.data;
  const headerValue = info?.webAuth ? `webauth:${info.webAuth}` : '';

  const handleClose = () => {
    setShowSecret(false);
    onClose();
  };

  return (
    <Modal
      opened={opened}
      onClose={handleClose}
      title={
        <Group gap="xs">
          <Link2 size={18} color="var(--ptb-primary)" />
          <Text fw={700}>API: {actionName}</Text>
        </Group>
      }
      centered
      size="lg"
    >
      <Stack gap="sm">
        <Text size="sm">
          Send a <strong>POST</strong> (or PUT) request to queue this action from external tools such as a StreamDeck web request plugin.
        </Text>

        <TextInput label="Method" value="POST" readOnly />

        <TextInput
          label="URL (by ID)"
          value={urlById}
          readOnly
          rightSection={
            <Tooltip label="Copy URL">
              <ActionIcon variant="subtle" onClick={() => void copyText(urlById, 'URL')} aria-label="Copy URL by ID">
                <Copy size={14} />
              </ActionIcon>
            </Tooltip>
          }
        />

        {urlByName && (
          <TextInput
            label="URL (by name)"
            description="Breaks if the action is renamed or another action has the same name."
            inputWrapperOrder={['label', 'input', 'description', 'error']}
            value={urlByName}
            readOnly
            rightSection={
              <Tooltip label="Copy URL">
                <ActionIcon variant="subtle" onClick={() => void copyText(urlByName, 'URL')} aria-label="Copy URL by name">
                  <Copy size={14} />
                </ActionIcon>
              </Tooltip>
            }
          />
        )}

        {query.isLoading ? (
          <Skeleton height={56} />
        ) : query.isError && !query.data ? (
          <QueryErrorAlert title="Failed to load webauth configuration" error={query.error} onRetry={() => void query.refetch()} />
        ) : info && !info.isStreamer ? (
          <Alert color="ptbInfo" variant="light">
            The <strong>webauth</strong> header value is only visible to the streamer.
          </Alert>
        ) : info && !info.hasWebAuth ? (
          <Alert color="ptbWarning" variant="light">
            No <strong>webauth</strong> value is configured. Set one in settings before using the API.
          </Alert>
        ) : info?.webAuth ? (
          <>
            <Group align="flex-end" gap="xs" wrap="nowrap">
              <TextInput
                label="Header (name:value)"
                readOnly
                style={{ flex: 1 }}
                value={showSecret ? headerValue : 'webauth:••••••••••••'}
                rightSection={
                  <Tooltip label="Copy Header">
                    <ActionIcon variant="subtle" onClick={() => void copyText(headerValue, 'Header')} aria-label="Copy header">
                      <Copy size={14} />
                    </ActionIcon>
                  </Tooltip>
                }
              />
              <Tooltip label={showSecret ? 'Hide secret' : 'Show secret'}>
                <ActionIcon
                  size="lg"
                  variant="default"
                  onClick={() => setShowSecret((s) => !s)}
                  aria-label={showSecret ? 'Hide webauth header' : 'Show webauth header'}
                >
                  {showSecret ? <EyeOff size={16} /> : <Eye size={16} />}
                </ActionIcon>
              </Tooltip>
            </Group>
            <Alert color="ptbWarning" variant="light" py="xs">
              Keep this header private. Anyone with it can run any command or action as the streamer.
            </Alert>
          </>
        ) : null}

        <Alert color="ptbInfo" variant="light" py="xs">
          Extra parameters can be added to the URL as a query string and are available in the action as variables.
          <br />
          Example: <code>{queryExample}</code>
          <br />
          Use them in sub actions as <code>%target%</code> and <code>%amount%</code>.
        </Alert>

        <Textarea
          label="curl example"
          value={curlExample}
          readOnly
          rows={2}
          styles={{ input: { fontFamily: 'monospace', fontSize: 12 } }}
          rightSection={
            <Tooltip label="Copy curl command">
              <ActionIcon variant="subtle" onClick={() => void copyText(curlExample, 'curl command')} aria-label="Copy curl command">
                <Copy size={14} />
              </ActionIcon>
            </Tooltip>
          }
        />

        <Group justify="flex-end" pt="xs">
          <Button variant="default" onClick={handleClose}>Close</Button>
        </Group>
      </Stack>
    </Modal>
  );
}
