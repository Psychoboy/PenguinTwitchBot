import {
  Accordion,
  ActionIcon,
  Button,
  Grid,
  Group,
  Paper,
  Stack,
  Text,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { RotateCcw, Save } from 'lucide-react';
import type {
  StarshipExpeditionSettingsDto,
  StarshipMessageSettingsDto,
} from '../../../../api/starshipApi';
import { GameOutcomeAutomationPanel } from '../shared/GameOutcomeAutomationPanel';
import { GameSessionMessageSettings } from '../shared/GameSessionMessageSettings';

interface MessageFieldSpec {
  key: keyof StarshipMessageSettingsDto;
  label: string;
  description: string;
  spanSm?: number;
}

const JOIN_FIELDS: MessageFieldSpec[] = [
  {
    key: 'joinSuccess',
    label: 'Joined Crew (Boarding / Cruising)',
    description: 'Placeholders: {user}, {crewCount}, {shareNote}',
  },
  {
    key: 'joinSuccessEventOpen',
    label: 'Joined Crew (During Active Event)',
    description: 'Placeholders: {user}, {crewCount}',
  },
  {
    key: 'alreadyAboard',
    label: 'Already Aboard (Outside Events)',
    description: 'Placeholders: {user}, {crewCount}',
  },
  {
    key: 'alreadyAboardEventOpen',
    label: 'Already Aboard (Active Event, Has Not Voted)',
    description: 'Placeholders: {user}, {crewCount}',
  },
  {
    key: 'alreadyVotedEventOpen',
    label: 'Already Aboard (Active Event, Already Voted)',
    description: 'Placeholders: {user}, {crewCount}',
  },
];

const VOTE_FIELDS: MessageFieldSpec[] = [
  {
    key: 'voteRecorded',
    label: 'Vote Recorded',
    description: 'Placeholders: {user}, {choice}, {tally}, {plural}, {enrollNote}',
  },
  {
    key: 'votePrompt',
    label: 'Missing Choice Prompt',
    description: 'Placeholders: {user}',
  },
];

const MOD_FIELDS: MessageFieldSpec[] = [
  { key: 'startSuccess', label: 'Start Success', description: 'Placeholders: {user}, {duration}', spanSm: 6 },
  { key: 'startNotAuthorized', label: 'Start Not Authorized', description: 'Placeholders: {user}', spanSm: 6 },
  { key: 'stopAborted', label: 'Stop / Voyage Aborted', description: 'Placeholders: {user}', spanSm: 6 },
  { key: 'stopNoneActive', label: 'Stop / No Voyage Active', description: 'Placeholders: {user}', spanSm: 6 },
  { key: 'stopNotAuthorized', label: 'Stop Not Authorized', description: 'Placeholders: {user}', spanSm: 6 },
  { key: 'advanceNotAuthorized', label: 'Advance Not Authorized', description: 'Placeholders: {user}', spanSm: 6 },
];

const ROLE_FIELDS: MessageFieldSpec[] = [
  { key: 'roleAssigned', label: 'Role Assigned', description: 'Placeholders: {user}, {role}', spanSm: 6 },
  { key: 'roleHandoff', label: 'Role Handed Off', description: 'Placeholders: {user}, {role}, {previous}', spanSm: 6 },
  { key: 'roleMovedUp', label: 'Role Moved Up', description: 'Placeholders: {user}, {role}', spanSm: 6 },
  { key: 'roleVacant', label: 'Role Left Empty', description: 'Placeholders: {role}, {previous}', spanSm: 6 },
  { key: 'roleManualAssigned', label: 'Assigned by Moderator', description: 'Placeholders: {user}, {role}, {previous}', spanSm: 6 },
  { key: 'roleManualCleared', label: 'Cleared by Moderator', description: 'Placeholders: {role}, {previous}', spanSm: 6 },
  { key: 'rolesList', label: '!starship roles Reply', description: 'Placeholders: {user}, {roles}', spanSm: 6 },
  { key: 'roleNotAuthorized', label: '!starship role Not Authorized', description: 'Placeholders: {user}', spanSm: 6 },
];

const BROADCAST_FIELDS: MessageFieldSpec[] = [
  { key: 'help', label: 'Commands Help', description: 'Placeholders: {user}' },
  {
    key: 'eventOpened',
    label: 'Event Opened Chat Broadcast',
    description:
      'Placeholders: {title}, {sector}, {description}, {note}, {rarity}, {choices}, {duration}. Applies to regular events; station stops with ship disclosure use the fixed hull-and-supplies message. Clearing disables both.',
  },
  {
    key: 'eventStepAdvanced',
    label: 'Step Advanced Chat Broadcast',
    description: 'Placeholders: {title}, {sector}, {narrative}, {note}, {rarity}, {choices}, {duration}',
  },
];

interface StarshipMessagesTabProps {
  settings: StarshipExpeditionSettingsDto;
  defaultMessages: StarshipMessageSettingsDto;
  active: boolean;
  saving: boolean;
  onPatch: (patch: Partial<StarshipExpeditionSettingsDto>) => void;
  onSave: () => void;
}

export function StarshipMessagesTab({
  settings,
  defaultMessages,
  active,
  saving,
  onPatch,
  onSave,
}: StarshipMessagesTabProps) {
  const updateMsg = (key: keyof StarshipMessageSettingsDto, val: string) => {
    onPatch({ messages: { ...settings.messages, [key]: val } });
  };

  const renderFields = (fields: MessageFieldSpec[]) => (
    <Grid gap="sm">
      {fields.map((field) => (
        <Grid.Col key={String(field.key)} span={{ base: 12, sm: field.spanSm ?? 12 }}>
          <TextInput
            size="xs"
            label={field.label}
            description={field.description}
            value={settings.messages[field.key] ?? ''}
            onChange={(e) => updateMsg(field.key, e.currentTarget.value)}
            rightSection={
              <Tooltip label="Reset to default">
                <ActionIcon
                  size="sm"
                  variant="subtle"
                  color="gray"
                  aria-label={`Reset ${field.label} to default`}
                  onClick={() => updateMsg(field.key, defaultMessages[field.key] ?? '')}
                >
                  <RotateCcw size={14} />
                </ActionIcon>
              </Tooltip>
            }
          />
        </Grid.Col>
      ))}
    </Grid>
  );

  return (
    <Grid gap="md" align="flex-start">
      <Grid.Col span={{ base: 12, lg: 7 }}>
        <Stack gap="md">
          <GameSessionMessageSettings
            value={settings}
            onChange={onPatch}
            sessionNoun="Voyage"
            requiredStartAnnouncement
            startMessageHelperText="Available placeholders: {duration}."
            endMessageHelperText="Available placeholders: {count}, {duration}, {result}."
          />

          <Paper withBorder p="md" radius="sm" className="ptb-surface">
            <Stack gap="sm">
              <Group justify="space-between" align="center" wrap="wrap">
                <div>
                  <Text fw={700} size="sm">
                    Default Chat Responses & Overrides
                  </Text>
                  <Text size="xs" c="dimmed">
                    Clear a field to disable a message, or click the restore icon to revert to default.
                  </Text>
                </div>
                <Button
                  size="xs"
                  leftSection={<Save size={13} />}
                  loading={saving}
                  disabled={saving}
                  onClick={onSave}
                >
                  Save Messages
                </Button>
              </Group>

              <Accordion multiple variant="separated" defaultValue={['join', 'vote']}>
                <Accordion.Item value="join">
                  <Accordion.Control>Crew Join Responses</Accordion.Control>
                  <Accordion.Panel>{renderFields(JOIN_FIELDS)}</Accordion.Panel>
                </Accordion.Item>
                <Accordion.Item value="vote">
                  <Accordion.Control>Voting Responses</Accordion.Control>
                  <Accordion.Panel>{renderFields(VOTE_FIELDS)}</Accordion.Panel>
                </Accordion.Item>
                <Accordion.Item value="mod">
                  <Accordion.Control>Moderator Controls</Accordion.Control>
                  <Accordion.Panel>{renderFields(MOD_FIELDS)}</Accordion.Panel>
                </Accordion.Item>
                <Accordion.Item value="roles">
                  <Accordion.Control>Crew Roles</Accordion.Control>
                  <Accordion.Panel>{renderFields(ROLE_FIELDS)}</Accordion.Panel>
                </Accordion.Item>
                <Accordion.Item value="broadcast">
                  <Accordion.Control>Announcements & General Help</Accordion.Control>
                  <Accordion.Panel>{renderFields(BROADCAST_FIELDS)}</Accordion.Panel>
                </Accordion.Item>
              </Accordion>
            </Stack>
          </Paper>
        </Stack>
      </Grid.Col>

      <Grid.Col span={{ base: 12, lg: 5 }}>
        <Paper withBorder p="md" radius="sm" className="ptb-surface">
          <GameOutcomeAutomationPanel
            defaultCommandName="starship"
            gameTitle="Starship Expedition"
            enabled={active}
          />
        </Paper>
      </Grid.Col>
    </Grid>
  );
}
