import type { RacingMessageSettingsDto } from '../../../api/dropGamesApi';
import { GameMessagesEditor, type GameMessageField } from './shared/GameMessagesEditor';

interface RacingMessagesEditorProps {
  messages: RacingMessageSettingsDto;
  defaultMessages: RacingMessageSettingsDto;
  onChange: (next: RacingMessageSettingsDto) => void;
}

const BROADCAST_FIELDS: GameMessageField<RacingMessageSettingsDto>[] = [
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

const WINNERS_FIELDS: GameMessageField<RacingMessageSettingsDto>[] = [
  {
    key: 'raceWin',
    label: '1st Place Winner Announcement',
    description: 'Placeholders: {user}, {time}, {score}',
  },
  {
    key: 'derbyChampion',
    label: 'Demolition Derby Champion Announcement',
    description: 'Placeholders: {user}, {kills}, {score}, {time}',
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

const COMMAND_RESPONSE_FIELDS: GameMessageField<RacingMessageSettingsDto>[] = [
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
  },
  {
    key: 'alreadyJoined',
    label: 'Racer Already Registered (Optional)',
    description: 'Placeholders: {user}. Leave empty for quiet deduplication.',
  },
];

const OVERLAY_BANNER_FIELDS: GameMessageField<RacingMessageSettingsDto>[] = [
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

const SECTIONS = [
  { value: 'broadcast', title: 'Broadcast & Race Announcements', fields: BROADCAST_FIELDS },
  { value: 'winners', title: 'Winners & Race Outcomes', fields: WINNERS_FIELDS },
  { value: 'commands', title: 'Viewer Command Responses (!race)', fields: COMMAND_RESPONSE_FIELDS },
  { value: 'overlay', title: 'Overlay On-Screen Banners & Titles', fields: OVERLAY_BANNER_FIELDS },
];

export function RacingMessagesEditor(props: RacingMessagesEditorProps) {
  return (
    <GameMessagesEditor
      {...props}
      title="Race Chat & Overlay Messages"
      sections={SECTIONS}
      defaultOpen={['broadcast', 'winners']}
    />
  );
}
