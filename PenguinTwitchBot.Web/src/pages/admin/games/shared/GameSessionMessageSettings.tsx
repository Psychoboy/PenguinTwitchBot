import { Paper, Stack, Switch, Text, TextInput } from '@mantine/core';

export interface GameSessionMessageSettingsValue {
  announceSessionStatusInChat: boolean;
  sessionStartChatMessageTemplate: string;
  sessionEndChatMessageTemplate: string;
}

interface GameSessionMessageSettingsProps {
  value: GameSessionMessageSettingsValue;
  onChange: (patch: Partial<GameSessionMessageSettingsValue>) => void;
  sessionNoun?: string;
  requiredStartAnnouncement?: boolean;
  startMessageHelperText?: string;
  endMessageHelperText?: string;
}

export function GameSessionMessageSettings({
  value,
  onChange,
  sessionNoun = 'Round',
  requiredStartAnnouncement = false,
  startMessageHelperText = 'Available placeholders include {duration}; some games also support {theme}, {condition}, and {distance}.',
  endMessageHelperText = 'Available placeholders: {count}, {duration}.',
}: GameSessionMessageSettingsProps) {
  return (
    <Paper withBorder p="md" radius="sm">
      <Stack gap="sm">
        <div>
          <Text fw={700} size="sm">{sessionNoun} Chat Messages</Text>
          <Text size="xs" c="dimmed">
            Configure the chat announcements shown when a {sessionNoun.toLowerCase()} starts and ends.
          </Text>
        </div>

        <Switch
          label={
            requiredStartAnnouncement
              ? `Use Custom ${sessionNoun} Messages`
              : `Announce ${sessionNoun} Start & End in Chat`
          }
          checked={value.announceSessionStatusInChat}
          onChange={(e) => onChange({ announceSessionStatusInChat: e.currentTarget.checked })}
        />

        {requiredStartAnnouncement && (
          <Text size="xs" c="dimmed">
            Standard boarding and vote prompts are always announced; this setting controls the custom voyage notices.
          </Text>
        )}

        {value.announceSessionStatusInChat && (
          <>
            <TextInput
              label={`${sessionNoun} Start Chat Message`}
              description={startMessageHelperText}
              value={value.sessionStartChatMessageTemplate}
              onChange={(e) => onChange({ sessionStartChatMessageTemplate: e.currentTarget.value })}
            />
            <TextInput
              label={`${sessionNoun} End Chat Message`}
              description={endMessageHelperText}
              value={value.sessionEndChatMessageTemplate}
              onChange={(e) => onChange({ sessionEndChatMessageTemplate: e.currentTarget.value })}
            />
          </>
        )}
      </Stack>
    </Paper>
  );
}
