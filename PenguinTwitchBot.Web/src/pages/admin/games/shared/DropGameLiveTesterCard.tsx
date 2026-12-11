import { Button, Divider, Group, Paper, Stack, Text, TextInput } from '@mantine/core';
import { Play, Square } from 'lucide-react';
import type { ReactNode } from 'react';

interface DropGameLiveTesterCardProps {
  title: string;
  username: string;
  onUsernameChange: (val: string) => void;
  emoteInput: string;
  onEmoteInputChange: (val: string) => void;
  emoteHelperText?: string;
  gameEnabled: boolean;
  defaultDurationSeconds: number;
  busy?: boolean;
  onStartRound: () => void;
  onStopRound: () => void;
  extraInputs?: ReactNode;
  children: ReactNode;
}

export function DropGameLiveTesterCard({
  title,
  username,
  onUsernameChange,
  emoteInput,
  onEmoteInputChange,
  emoteHelperText = 'Leave blank to test the active theme default sprite, or enter an emote code or image URL.',
  gameEnabled,
  defaultDurationSeconds,
  busy = false,
  onStartRound,
  onStopRound,
  extraInputs,
  children,
}: DropGameLiveTesterCardProps) {
  return (
    <Paper withBorder p="md" radius="sm" className="ptb-surface">
      <Stack gap="sm">
        <Text fw={700} size="sm">{title}</Text>
        <TextInput
          size="xs"
          label="Test Player Name"
          value={username}
          onChange={(e) => onUsernameChange(e.currentTarget.value)}
        />
        {extraInputs}
        <TextInput
          size="xs"
          label="Test Emote Code or Image URL (Optional)"
          description={emoteHelperText}
          value={emoteInput}
          onChange={(e) => onEmoteInputChange(e.currentTarget.value)}
        />

        <Stack gap="xs">{children}</Stack>

        <Divider label="Session Controls" labelPosition="left" />
        <Group grow gap="xs">
          <Button
            size="xs"
            color="ptbSuccess"
            leftSection={<Play size={14} />}
            disabled={!gameEnabled}
            loading={busy}
            onClick={onStartRound}
          >
            Start Round ({defaultDurationSeconds}s)
          </Button>
          <Button
            size="xs"
            variant="outline"
            color="ptbError"
            leftSection={<Square size={14} />}
            loading={busy}
            onClick={onStopRound}
          >
            Stop Round
          </Button>
        </Group>
      </Stack>
    </Paper>
  );
}
