import { Button, Group, NumberInput, Popover, Slider, Stack, Text, Tooltip } from '@mantine/core';
import { useState } from 'react';
import { clampDb, formatDb, isMutedDb, MAX_DB, MIN_DB, SLIDER_MIN_DB } from './audioDecibels';

interface DecibelVolumeSliderProps {
  label?: string;
  valueDb: number;
  onChange: (nextDb: number) => void;
  disabled?: boolean;
}

export function DecibelVolumeSlider({
  label = 'Volume',
  valueDb,
  onChange,
  disabled = false,
}: DecibelVolumeSliderProps) {
  const [opened, setOpened] = useState(false);
  const [draftDb, setDraftDb] = useState<number>(valueDb);
  const [error, setError] = useState<string | null>(null);

  const sliderValue = isMutedDb(valueDb)
    ? SLIDER_MIN_DB
    : Math.max(SLIDER_MIN_DB, Math.min(MAX_DB, valueDb));

  const openPopover = () => {
    if (disabled) return;
    setDraftDb(isMutedDb(valueDb) ? MIN_DB : clampDb(valueDb));
    setError(null);
    setOpened(true);
  };

  const applyDraft = () => {
    if (!Number.isFinite(draftDb) || draftDb < MIN_DB || draftDb > MAX_DB) {
      setError(`Enter a value between ${MIN_DB} and ${MAX_DB} dB.`);
      return;
    }
    onChange(clampDb(draftDb));
    setOpened(false);
  };

  return (
    <Group align="center" gap="md" wrap="nowrap">
      <Popover opened={opened} onChange={setOpened} position="bottom-start" withArrow shadow="md">
        <Popover.Target>
          <Tooltip label="Double-click (or press Enter) to enter exact dB (0 to -100)">
            <span
              role="button"
              tabIndex={disabled ? -1 : 0}
              aria-disabled={disabled}
              aria-label={`${label}: ${formatDb(valueDb)}. Activate to enter exact decibels.`}
              onDoubleClick={openPopover}
              onKeyDown={(e) => {
                if (!disabled && (e.key === 'Enter' || e.key === ' ')) {
                  e.preventDefault();
                  openPopover();
                }
              }}
              style={{
                minWidth: 118,
                cursor: disabled ? 'default' : 'pointer',
                userSelect: 'none',
                display: 'inline-flex',
                alignItems: 'center',
                borderBottom: disabled ? 'none' : '1px dashed var(--mantine-color-dimmed)',
                paddingBottom: 1,
              }}
            >
              <Text size="xs" c={isMutedDb(valueDb) ? 'ptbError' : undefined}>
                {label}: <strong>{formatDb(valueDb)}</strong>
              </Text>
            </span>
          </Tooltip>
        </Popover.Target>
        <Popover.Dropdown p="sm" style={{ minWidth: 240 }}>
          <Stack gap="xs">
            <Text size="xs" fw={700}>Exact Volume (dB)</Text>
            <NumberInput
              size="xs"
              min={MIN_DB}
              max={MAX_DB}
              step={0.5}
              suffix=" dB"
              description="0 dB (full) to -100 dB (muted)"
              error={error}
              value={draftDb}
              onChange={(v) => {
                setError(null);
                setDraftDb(typeof v === 'number' ? v : Number.parseFloat(String(v)));
              }}
              onKeyDown={(e) => {
                if (e.key === 'Enter') {
                  e.preventDefault();
                  applyDraft();
                } else if (e.key === 'Escape') {
                  setOpened(false);
                }
              }}
            />
            <Group justify="space-between" gap="xs">
              <Button
                size="compact-xs"
                variant="subtle"
                color="ptbError"
                onClick={() => {
                  onChange(MIN_DB);
                  setOpened(false);
                }}
              >
                Mute
              </Button>
              <Group gap="xs">
                <Button size="compact-xs" variant="subtle" onClick={() => setOpened(false)}>
                  Cancel
                </Button>
                <Button size="compact-xs" onClick={applyDraft}>
                  Apply
                </Button>
              </Group>
            </Group>
          </Stack>
        </Popover.Dropdown>
      </Popover>

      <div style={{ flex: 1 }}>
        <Slider
          min={SLIDER_MIN_DB}
          max={MAX_DB}
          step={1}
          disabled={disabled}
          value={sliderValue}
          label={(val) => (val <= SLIDER_MIN_DB ? 'Muted' : `${val} dB`)}
          onChange={(val) => {
            if (disabled) return;
            onChange(val <= SLIDER_MIN_DB ? MIN_DB : clampDb(val));
          }}
        />
      </div>
    </Group>
  );
}
