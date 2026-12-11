import { Button, Card, Checkbox, Divider, Group, Select, Stack, Text, TextInput, Tooltip } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import { Send, Wrench } from 'lucide-react';
import { useState } from 'react';
import { runStreamerTool, sendHomepageMessage, type StreamerQuickTool } from '../../../api/homepageApi';

const MAX_MESSAGE_LENGTH = 500;

const QUICK_TOOLS: { tool: StreamerQuickTool; label: string; color: string }[] = [
  { tool: 'pause-alerts', label: 'Pause Alerts', color: 'ptbPrimary' },
  { tool: 'resume-alerts', label: 'Resume Alerts', color: 'ptbPrimary' },
  { tool: 'reconnect', label: 'Reconnect', color: 'ptbPrimary' },
  { tool: 'force-online', label: 'Force Online', color: 'ptbPrimary' },
  { tool: 'force-offline', label: 'Force Offline', color: 'ptbError' },
  { tool: 'update-events', label: 'Update Events', color: 'ptbError' },
  { tool: 'update-schedule', label: 'Update Schedule', color: 'ptbError' },
  { tool: 'update-editors', label: 'Update Editors & Mods', color: 'ptbPrimary' },
  { tool: 'cleanup-logs', label: 'Force Cleanup Chat Logs and IP Logs', color: 'ptbPrimary' },
];

function showError(title: string, err: unknown) {
  notifications.show({ title, message: err instanceof Error ? err.message : 'Unexpected error', color: 'ptbError' });
}

export function StreamerToolsWidget() {
  const [sendAs, setSendAs] = useState<'streamer' | 'bot'>('streamer');
  const [sourceOnly, setSourceOnly] = useState(false);
  const [message, setMessage] = useState('');

  const toolMutation = useMutation({
    mutationFn: runStreamerTool,
    onSuccess: (_, tool) => {
      const label = QUICK_TOOLS.find((t) => t.tool === tool)?.label ?? 'Tool';
      notifications.show({ title: 'Done', message: `${label} completed.`, color: 'ptbSuccess' });
    },
    onError: (err) => showError('Tool failed', err),
  });

  const sendMutation = useMutation({
    mutationFn: () => sendHomepageMessage(message.trim(), sendAs, sourceOnly),
    onSuccess: () => setMessage(''),
    onError: (err) => showError('Message not sent', err),
  });

  const canSend = message.trim().length > 0 && !sendMutation.isPending;

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="md">
        <Group gap="xs">
          <Wrench size={20} color="var(--ptb-primary)" />
          <Text fw={600} size="lg">
            Streamer Tools
          </Text>
        </Group>
        <Group gap="xs">
          {QUICK_TOOLS.map(({ tool, label, color }) => (
            <Button
              key={tool}
              size="xs"
              color={color}
              loading={toolMutation.isPending && toolMutation.variables === tool}
              disabled={toolMutation.isPending && toolMutation.variables !== tool}
              onClick={() => toolMutation.mutate(tool)}
            >
              {label}
            </Button>
          ))}
        </Group>
        <Divider color="var(--ptb-divider)" />
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (canSend) sendMutation.mutate();
          }}
        >
          <Stack gap="sm">
            <Select
              label="Send As"
              data={[
                { value: 'streamer', label: 'Streamer' },
                { value: 'bot', label: 'Bot' },
              ]}
              value={sendAs}
              allowDeselect={false}
              onChange={(v) => setSendAs(v === 'bot' ? 'bot' : 'streamer')}
              disabled={sendMutation.isPending}
            />
            {sendAs === 'bot' && (
              <Tooltip
                label="When streaming with other streamers (Stream Together / Shared Chat), send the message only to your own channel rather than all shared chats."
                multiline
                w={320}
              >
                <Checkbox
                  label="Source Only (Own Channel / Stream Together)"
                  checked={sourceOnly}
                  onChange={(e) => setSourceOnly(e.currentTarget.checked)}
                  disabled={sendMutation.isPending}
                />
              </Tooltip>
            )}
            <TextInput
              label="Message"
              value={message}
              maxLength={MAX_MESSAGE_LENGTH}
              onChange={(e) => setMessage(e.currentTarget.value)}
              disabled={sendMutation.isPending}
            />
            <Group justify="flex-end">
              <Button type="submit" leftSection={<Send size={16} />} loading={sendMutation.isPending} disabled={!canSend}>
                Send
              </Button>
            </Group>
          </Stack>
        </form>
      </Stack>
    </Card>
  );
}
