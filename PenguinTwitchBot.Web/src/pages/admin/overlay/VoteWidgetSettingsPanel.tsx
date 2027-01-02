import {
  Accordion,
  ActionIcon,
  Autocomplete,
  Button,
  Divider,
  Group,
  Input,
  NumberInput,
  SegmentedControl,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Text,
  TextInput,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import { Play, Plus, Trash2 } from 'lucide-react';
import { testOverlayVote } from '../../../api/overlayApi';
import { parseJsonSettings } from './OverlayWidgetTilePreview';
import {
  DEFAULT_VOTE_SETTINGS,
  DEFAULT_VOTE_TEXTS,
  MAX_VOTE_OPTIONS,
  sampleMoment,
  sampleOptionCount,
  VOTE_PRESETS,
  type VoteKind,
  type VoteMoment,
  type VoteSample,
  type VoteWidgetSettings,
} from './voteWidgetSettings';
import { FONT_FAMILIES, WidgetColorInput } from './widgetFields';

type KeysOf<T> = { [K in keyof VoteWidgetSettings]: VoteWidgetSettings[K] extends T ? K : never }[keyof VoteWidgetSettings];

interface VoteWidgetSettingsPanelProps {
  kind: VoteKind;
  customSettings: string | null | undefined;
  sample: VoteSample;
  onSampleChange: (sample: VoteSample) => void;
  onChange: (settings: VoteWidgetSettings) => void;
}

const TEXT_LABELS: Record<string, string> = {
  votingText: 'While voting',
  lockedText: 'When locked',
  resultText: 'Result',
  tieText: 'Tie',
  endedEarlyText: 'Ended early',
  cancelledText: 'Cancelled',
};

export function VoteWidgetSettingsPanel({ kind, customSettings, sample, onSampleChange, onChange }: VoteWidgetSettingsPanelProps) {
  const isPoll = kind === 'poll';
  const s = parseJsonSettings(customSettings, DEFAULT_VOTE_SETTINGS);
  const patch = (p: Partial<VoteWidgetSettings>) => onChange({ ...s, ...p });

  const optionCount = sampleOptionCount(kind, sample);

  const testMutation = useMutation({
    mutationFn: () => testOverlayVote(kind, optionCount),
    onSuccess: () =>
      notifications.show({ title: 'Test started', message: 'The overlay plays it for 20 seconds, using your saved settings.', color: 'ptbInfo' }),
    onError: (err) =>
      notifications.show({ title: 'Test not started', message: err instanceof Error ? err.message : 'Could not start the test.', color: 'ptbError' }),
  });

  const number = (key: KeysOf<number>, label: string, min: number, max: number, step = 1) => (
    <NumberInput
      size="xs"
      label={label}
      min={min}
      max={max}
      step={step}
      allowDecimal={false}
      value={s[key]}
      onChange={(v) => typeof v === 'number' && patch({ [key]: v })}
    />
  );
  const toggle = (key: KeysOf<boolean>, label: string) => (
    <Switch size="xs" label={label} checked={s[key]} onChange={(e) => patch({ [key]: e.currentTarget.checked })} />
  );
  const color = (key: KeysOf<string>, label: string, translucent = false) => (
    <WidgetColorInput label={label} translucent={translucent} value={s[key]} onChange={(v) => patch({ [key]: v })} />
  );
  const select = (key: KeysOf<string>, label: string, data: Array<{ value: string; label: string }>) => (
    <Select size="xs" label={label} data={data} allowDeselect={false} value={s[key]} onChange={(v) => v && patch({ [key]: v })} />
  );

  return (
    <Stack gap="xs">
      <Divider />
      <Text fw={700} size="xs">{isPoll ? 'Poll Settings' : 'Prediction Settings'}</Text>
      <Text size="11px" c="dimmed">
        Shows only while a Twitch {kind} runs, then shows the result for a moment.
      </Text>

      <Input.Wrapper size="xs" label="Preview">
        <SegmentedControl
          size="xs"
          fullWidth
          aria-label="Preview"
          data={
            isPoll
              ? [{ value: 'active', label: 'Voting' }, { value: 'ended', label: 'Result' }, { value: 'cancelled', label: 'Ended early' }]
              : [
                  { value: 'active', label: 'Voting' },
                  { value: 'locked', label: 'Locked' },
                  { value: 'ended', label: 'Result' },
                  { value: 'cancelled', label: 'Cancelled' },
                ]
          }
          value={sampleMoment(kind, sample)}
          onChange={(v) => onSampleChange({ ...sample, moment: v as VoteMoment })}
        />
      </Input.Wrapper>
      <NumberInput
        size="xs"
        label="Options in the example"
        min={2}
        max={MAX_VOTE_OPTIONS[kind]}
        allowDecimal={false}
        value={optionCount}
        onChange={(v) => typeof v === 'number' && v >= 2 && onSampleChange({ ...sample, options: v })}
      />
      <Button size="xs" variant="light" leftSection={<Play size={13} />} loading={testMutation.isPending} onClick={() => testMutation.mutate()}>
        Test on stream
      </Button>

      <Input.Wrapper size="xs" label="Starting look" description="Replaces colors and card style. Texts and timing stay.">
        <SimpleGrid cols={2} spacing={6} mt={4}>
          {VOTE_PRESETS.map((preset) => (
            <Button key={preset.name} size="compact-xs" variant="default" onClick={() => patch(preset.look)}>
              {preset.name}
            </Button>
          ))}
        </SimpleGrid>
      </Input.Wrapper>

      <Accordion multiple defaultValue={['layout']} variant="contained" styles={{ label: { fontSize: 12, fontWeight: 600, paddingBlock: 8 }, content: { padding: 8 } }}>
        <Accordion.Item value="layout">
          <Accordion.Control>Layout and text</Accordion.Control>
          <Accordion.Panel>
            <Stack gap="xs">
              {toggle('duel', 'Head to head with two options')}
              {select('align', 'Position in the widget', [{ value: 'top', label: 'Top' }, { value: 'center', label: 'Center' }, { value: 'bottom', label: 'Bottom' }])}
              <Autocomplete size="xs" label="Font family" data={FONT_FAMILIES} value={s.fontFamily} onChange={(fontFamily) => patch({ fontFamily })} />
              <SimpleGrid cols={2} spacing="xs">
                {number('titleSize', 'Title size (px)', 8, 120)}
                {number('textSize', 'Text size (px)', 8, 120)}
                {number('fontWeight', 'Font weight', 100, 900, 100)}
                {number('barHeight', 'Bar height (px)', 2, 120)}
                {number('padding', 'Padding (px)', 0, 120)}
                {number('gap', 'Spacing (px)', 0, 80)}
              </SimpleGrid>
            </Stack>
          </Accordion.Panel>
        </Accordion.Item>

        <Accordion.Item value="colors">
          <Accordion.Control>Colors and card</Accordion.Control>
          <Accordion.Panel>
            <Stack gap="xs">
              {color('textColor', 'Text')}
              {color('mutedColor', 'Numbers and total')}
              {color('accentColor', 'Label, leader and time bar')}
              {color('winnerColor', 'Winner')}
              {color('cardColor', 'Card background', true)}
              {color('trackColor', 'Empty part of bars', true)}
              {!isPoll && toggle('useTwitchColors', "Use Twitch's blue and pink")}
              <Input.Wrapper size="xs" label="Bar colors" description="Used in order, then repeated.">
                <Stack gap={6} mt={4}>
                  {s.barColors.map((barColor, index) => (
                    <Group key={index} gap={6} wrap="nowrap" align="flex-end">
                      <div style={{ flex: 1 }}>
                        <WidgetColorInput
                          label={`Bar ${index + 1}`}
                          value={barColor}
                          onChange={(v) => patch({ barColors: s.barColors.map((c, i) => (i === index ? v : c)) })}
                        />
                      </div>
                      <ActionIcon
                        size={30}
                        variant="subtle"
                        color="ptbError"
                        aria-label={`Remove bar color ${index + 1}`}
                        disabled={s.barColors.length === 1}
                        onClick={() => patch({ barColors: s.barColors.filter((_, i) => i !== index) })}
                      >
                        <Trash2 size={13} />
                      </ActionIcon>
                    </Group>
                  ))}
                  <Button
                    size="compact-xs"
                    variant="subtle"
                    leftSection={<Plus size={12} />}
                    disabled={s.barColors.length >= 10}
                    onClick={() => patch({ barColors: [...s.barColors, '#ffffff'] })}
                  >
                    Add color
                  </Button>
                </Stack>
              </Input.Wrapper>
              {color('borderColor', 'Border', true)}
              <SimpleGrid cols={2} spacing="xs">
                {number('borderWidth', 'Border width', 0, 20)}
                {number('borderRadius', 'Corner radius', 0, 100)}
              </SimpleGrid>
              <TextInput size="xs" label="Text shadow" value={s.textShadow} onChange={(e) => patch({ textShadow: e.currentTarget.value })} />
              <TextInput size="xs" label="Card shadow" value={s.cardShadow} onChange={(e) => patch({ cardShadow: e.currentTarget.value })} />
            </Stack>
          </Accordion.Panel>
        </Accordion.Item>

        <Accordion.Item value="show">
          <Accordion.Control>What to show</Accordion.Control>
          <Accordion.Panel>
            <Stack gap="xs">
              {toggle('showTitle', 'Title')}
              {toggle('showCounts', isPoll ? 'Votes' : 'Channel points')}
              {toggle('showPercent', 'Percentages')}
              {toggle('showTotal', isPoll ? 'Total votes' : 'Total points')}
              {!isPoll && toggle('showUsers', 'Number of people')}
              {!isPoll && toggle('showRatio', 'Payout ratio')}
              {toggle('showCountdown', 'Countdown')}
              {toggle('showTimeBar', 'Time bar')}
            </Stack>
          </Accordion.Panel>
        </Accordion.Item>

        <Accordion.Item value="motion">
          <Accordion.Control>Animation and timing</Accordion.Control>
          <Accordion.Panel>
            <Stack gap="xs">
              {number('barAnimationMs', 'Bar movement (ms)', 0, 5000, 100)}
              {select('barAnimation', 'Bar style', [{ value: 'smooth', label: 'Smooth' }, { value: 'springy', label: 'Springy' }])}
              {select('entrance', 'Appear and disappear', [
                { value: 'fade', label: 'Fade' },
                { value: 'slide', label: 'Slide' },
                { value: 'pop', label: 'Pop' },
                { value: 'none', label: 'No animation' },
              ])}
              {toggle('celebrate', 'Celebrate the winner')}
              {number('resultSeconds', 'Show the result for (seconds)', 1, 600)}
              {!isPoll && (
                <NumberInput
                  size="xs"
                  label="Hide after locking (seconds)"
                  description="It comes back for the result. 0 keeps it on screen."
                  min={0}
                  max={3600}
                  allowDecimal={false}
                  value={s.lockedHideSeconds}
                  onChange={(v) => typeof v === 'number' && patch({ lockedHideSeconds: v })}
                />
              )}
            </Stack>
          </Accordion.Panel>
        </Accordion.Item>

        <Accordion.Item value="texts">
          <Accordion.Control>Texts</Accordion.Control>
          <Accordion.Panel>
            <Stack gap="xs">
              {Object.entries(DEFAULT_VOTE_TEXTS[kind]).map(([key, fallback]) => (
                <TextInput
                  key={key}
                  size="xs"
                  label={TEXT_LABELS[key]}
                  placeholder={fallback}
                  maxLength={100}
                  value={s[key as KeysOf<string>]}
                  onChange={(e) => patch({ [key]: e.currentTarget.value })}
                />
              ))}
            </Stack>
          </Accordion.Panel>
        </Accordion.Item>
      </Accordion>
    </Stack>
  );
}
