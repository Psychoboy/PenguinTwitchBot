import { Group, Paper, Slider, Stack, Text } from '@mantine/core';
import type { DropGameSoundConfigDto } from '../../../../api/gamesAdminApi';
import { DropGameSoundEditor } from './DropGameSoundEditor';

export interface DropGameSoundItemSpec {
  key: string;
  title: string;
  helperText: string;
}

interface DropGameAudioPanelProps {
  title: string;
  description: string;
  maxConcurrentSounds: number;
  maxConcurrentSoundsLimit?: number;
  onMaxConcurrentSoundsChange: (val: number) => void;
  items: DropGameSoundItemSpec[];
  getSoundConfig: (key: string) => DropGameSoundConfigDto;
  onSoundConfigChange: (key: string, next: DropGameSoundConfigDto) => void;
}

export function DropGameAudioPanel({
  title,
  description,
  maxConcurrentSounds,
  maxConcurrentSoundsLimit = 5,
  onMaxConcurrentSoundsChange,
  items,
  getSoundConfig,
  onSoundConfigChange,
}: DropGameAudioPanelProps) {
  return (
    <Paper withBorder p="md" radius="sm" className="ptb-surface">
      <Stack gap="sm">
        <div>
          <Text fw={700} size="sm">{title}</Text>
          <Text size="xs" c="dimmed">{description}</Text>
        </div>

        <Group align="center" gap="md" wrap="nowrap">
          <Text size="xs" style={{ minWidth: 170 }}>
            Max Concurrent Sounds: <strong>{maxConcurrentSounds}</strong>
          </Text>
          <div style={{ flex: 1 }}>
            <Slider
              min={1}
              max={maxConcurrentSoundsLimit}
              step={1}
              value={maxConcurrentSounds}
              onChange={onMaxConcurrentSoundsChange}
            />
          </div>
        </Group>

        <Stack gap="xs">
          {items.map((item) => (
            <DropGameSoundEditor
              key={item.key}
              title={item.title}
              helperText={item.helperText}
              soundConfig={getSoundConfig(item.key)}
              onSoundConfigChange={(next) => onSoundConfigChange(item.key, next)}
            />
          ))}
        </Stack>
      </Stack>
    </Paper>
  );
}
