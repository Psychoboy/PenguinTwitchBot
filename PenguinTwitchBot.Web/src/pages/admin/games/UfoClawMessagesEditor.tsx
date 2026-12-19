import type { UfoClawMessageSettingsDto } from '../../../api/ufoClawApi';
import { GameMessagesEditor, type GameMessageField } from './shared/GameMessagesEditor';

interface UfoClawMessagesEditorProps {
  messages: UfoClawMessageSettingsDto;
  defaultMessages: UfoClawMessageSettingsDto;
  onChange: (next: UfoClawMessageSettingsDto) => void;
}

const RESULT_PLACEHOLDERS = 'Placeholders: {winner}, {value}, {set}, {count}';

const SECTIONS: { value: string; title: string; fields: GameMessageField<UfoClawMessageSettingsDto>[] }[] = [
  {
    value: 'broadcast',
    title: 'Announcements',
    fields: [
      { key: 'entriesOpen', label: 'Entries Open Announcement' },
      { key: 'entriesClose', label: 'Entries Closed Announcement', description: 'Placeholders: {count}' },
      { key: 'grabStart', label: 'Grab Start Announcement', description: 'Placeholders: {set}, {count}' },
    ],
  },
  {
    value: 'winners',
    title: 'Results',
    fields: [
      {
        key: 'prizeResult',
        label: 'Prize Result Announcement',
        description: `${RESULT_PLACEHOLDERS}. Also used for %WinningMessage% in actions.`,
      },
      {
        key: 'viewerResult',
        label: 'Viewer Result Announcement',
        description: 'Placeholders: {winner}, {count}. Also used for %WinningMessage% in actions.',
      },
    ],
  },
  {
    value: 'commands',
    title: 'Viewer Command Responses (!joinclaw)',
    fields: [
      { key: 'entriesClosedReply', label: 'Entries Not Open Response', description: 'Placeholders: {user}' },
      { key: 'entriesFullReply', label: 'Draw Full Response', description: 'Placeholders: {user}, {max}' },
      {
        key: 'joined',
        label: 'Viewer Joined (Optional)',
        description: 'Placeholders: {user}, {count}. Leave empty to avoid chat flood.',
      },
      {
        key: 'alreadyJoined',
        label: 'Viewer Already Joined (Optional)',
        description: 'Placeholders: {user}, {count}. Leave empty to ignore repeats.',
      },
    ],
  },
  {
    value: 'overlay',
    title: 'Overlay On-Screen Text',
    fields: [
      { key: 'overlayPrizeResult', label: 'Prize Result Text', description: RESULT_PLACEHOLDERS, spanSm: 6 },
      { key: 'overlayViewerResult', label: 'Viewer Result Text', description: 'Placeholders: {winner}, {count}', spanSm: 6 },
    ],
  },
];

export function UfoClawMessagesEditor(props: UfoClawMessagesEditorProps) {
  return (
    <GameMessagesEditor
      {...props}
      title="UFO Claw Chat & Overlay Messages"
      sections={SECTIONS}
      defaultOpen={['broadcast', 'winners']}
    />
  );
}
