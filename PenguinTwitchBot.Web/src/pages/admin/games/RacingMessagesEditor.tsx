import { Accordion, ActionIcon, Grid, Paper, Stack, Text, TextInput, Tooltip } from '@mantine/core';
import { RotateCcw } from 'lucide-react';
import type { RacingMessageSettingsDto } from '../../../api/dropGamesApi';

interface RacingMessagesEditorProps {
  messages: RacingMessageSettingsDto;
  defaultMessages: RacingMessageSettingsDto;
  onChange: (next: RacingMessageSettingsDto) => void;
}

interface MessageFieldSpec {
  key: keyof RacingMessageSettingsDto;
  label: string;
  description?: string;
  resetToEmpty?: boolean;
  spanSm?: number;
}

const BROADCAST_FIELDS: MessageFieldSpec[] = [
  {
    key: 'sessionStart',
    label: 'Lobby Open Announcement',
    description: 'Placeholders: {duration}, {laps}, {mode}, {theme}',
  },
  {
    key: 'sessionEnd',
    label: 'Race Finish Announcement',
    description: 'Placeholders: {count}, {duration}',
  },
  {
    key: 'raceStart',
    label: 'Green Flag / Heat Start Announcement',
    description: 'Placeholders: {heat}, {count}, {total}, {heatNumber}',
  },
  {
    key: 'heatComplete',
    label: 'Heat Complete / Qualifiers Advancing',
    description: 'Placeholders: {heat}, {total}, {qualifiers}',
  },
  {
    key: 'championshipFinalStart',
    label: 'Championship Final Green Flag',
    description: 'Placeholders: {count}',
  },
  {
    key: 'championshipFinalComplete',
    label: 'Championship Final Results Announcement',
    description: 'Placeholders: {results}, {winner}, {first}, {second}, {third}, {time}',
  },
  {
    key: 'derbyFinalComplete',
    label: 'Demolition Derby Final Results Announcement',
    description: 'Placeholders: {results}, {winner}, {first}, {second}, {third}, {kills}',
  },
  {
    key: 'raceComplete',
    label: 'Single Race Complete Announcement',
    description: 'Placeholders: {results}, {winner}, {first}, {second}, {third}, {time}',
  },
];

const WINNERS_FIELDS: MessageFieldSpec[] = [
  {
    key: 'raceWin',
    label: '1st Place Winner Announcement',
    description: 'Placeholders: {user}, {time}, {points}',
  },
  {
    key: 'derbyChampion',
    label: 'Demolition Derby Champion Announcement',
    description: 'Placeholders: {user}, {kills}, {points}, {time}',
  },
  {
    key: 'derbyKnockout',
    label: 'Derby Totaled Knockout Announcement',
    description: 'Placeholders: {attacker}, {victim}, {attackerKills}',
  },
  {
    key: 'timeTrialComplete',
    label: 'Time Trial Lap Finished Announcement',
    description: 'Placeholders: {user}, {time}, {wrecks}',
  },
];

const COMMAND_RESPONSE_FIELDS: MessageFieldSpec[] = [
  {
    key: 'raceInProgress',
    label: 'Race Currently In Progress Response',
    description: 'Placeholders: {user}',
  },
  {
    key: 'noLobbyOpen',
    label: 'No Race Registration Open Response',
    description: 'Placeholders: {user}',
  },
  {
    key: 'gridFull',
    label: 'Starting Grid Full Response',
    description: 'Placeholders: {user}, {max}',
  },
  {
    key: 'userJoined',
    label: 'Racer Joined Starting Grid (Optional)',
    description: 'Placeholders: {user}, {position}. Leave empty to avoid chat flood.',
    resetToEmpty: true,
  },
  {
    key: 'alreadyJoined',
    label: 'Racer Already Registered (Optional)',
    description: 'Placeholders: {user}. Leave empty for quiet deduplication.',
    resetToEmpty: true,
  },
];

const OVERLAY_BANNER_FIELDS: MessageFieldSpec[] = [
  {
    key: 'overlayLobbyTitle',
    label: 'Lobby Banner Title',
    description: 'Placeholders: {mode}',
    spanSm: 6,
  },
  {
    key: 'overlayLobbySubtitle',
    label: 'Lobby Subtitle Prompt',
    description: 'Placeholders: {seconds}, {count}, {max}',
    spanSm: 6,
  },
  {
    key: 'overlayPodiumTitle',
    label: 'Podium Banner Title',
    spanSm: 4,
  },
  {
    key: 'overlayDerbyPodiumTitle',
    label: 'Derby Podium Banner Title',
    spanSm: 4,
  },
  {
    key: 'overlayTimeTrialTitle',
    label: 'Time Trial Result Header',
    spanSm: 4,
  },
  {
    key: 'overlayNewRecord',
    label: 'New Track Record Text',
    spanSm: 4,
  },
];

export function RacingMessagesEditor({
  messages,
  defaultMessages,
  onChange,
}: RacingMessagesEditorProps) {
  const updateField = (key: keyof RacingMessageSettingsDto, value: string) => {
    onChange({ ...messages, [key]: value });
  };

  const renderFields = (fields: MessageFieldSpec[]) => (
    <Grid gap="sm">
      {fields.map((field) => {
        const defaultValue = field.resetToEmpty ? '' : (defaultMessages[field.key] ?? '');
        return (
          <Grid.Col key={String(field.key)} span={{ base: 12, sm: field.spanSm ?? 12 }}>
            <TextInput
              label={field.label}
              description={field.description}
              value={messages[field.key] ?? ''}
              onChange={(e) => updateField(field.key, e.currentTarget.value)}
              rightSection={
                <Tooltip label="Reset to default">
                  <ActionIcon
                    variant="subtle"
                    color="gray"
                    aria-label={`Reset ${field.label} to default`}
                    onClick={() => updateField(field.key, defaultValue)}
                  >
                    <RotateCcw size={16} />
                  </ActionIcon>
                </Tooltip>
              }
            />
          </Grid.Col>
        );
      })}
    </Grid>
  );

  return (
    <Paper withBorder p="md" radius="sm" className="ptb-surface">
      <Stack gap="sm">
        <div>
          <Text fw={600} size="lg">
            Race Chat & Overlay Messages
          </Text>
          <Text size="sm" c="dimmed">
            Customize any default message used by the Racing Game in Twitch chat and on the stream overlay. Clear a field to disable the message or click the restore icon to revert to its default response.
          </Text>
        </div>

        <Accordion multiple variant="separated" defaultValue={['broadcast', 'winners']}>
          <Accordion.Item value="broadcast">
            <Accordion.Control>Broadcast & Race Announcements</Accordion.Control>
            <Accordion.Panel>{renderFields(BROADCAST_FIELDS)}</Accordion.Panel>
          </Accordion.Item>

          <Accordion.Item value="winners">
            <Accordion.Control>Winners & Race Outcomes</Accordion.Control>
            <Accordion.Panel>{renderFields(WINNERS_FIELDS)}</Accordion.Panel>
          </Accordion.Item>

          <Accordion.Item value="commands">
            <Accordion.Control>Viewer Command Responses (!race)</Accordion.Control>
            <Accordion.Panel>{renderFields(COMMAND_RESPONSE_FIELDS)}</Accordion.Panel>
          </Accordion.Item>

          <Accordion.Item value="overlay">
            <Accordion.Control>Overlay On-Screen Banners & Titles</Accordion.Control>
            <Accordion.Panel>{renderFields(OVERLAY_BANNER_FIELDS)}</Accordion.Panel>
          </Accordion.Item>
        </Accordion>
      </Stack>
    </Paper>
  );
}
