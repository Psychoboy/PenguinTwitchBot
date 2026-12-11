import { Button, ColorInput, Group, Stack, TextInput } from '@mantine/core';
import { useState } from 'react';

const SWATCHES = ['#FF0000', '#FF8800', '#FFDD00', '#00CC44', '#00BBFF', '#3355FF', '#9933FF', '#FF33AA', '#FFFFFF', '#000000'];

export function obsColorToPicker(value: string): string {
  const v = value.trim();
  if (/^#[0-9a-f]{6}$/i.test(v)) return `${v.toUpperCase()}FF`;
  if (/^#[0-9a-f]{8}$/i.test(v)) return `#${v.slice(3, 9)}${v.slice(1, 3)}`.toUpperCase();
  return '';
}

export function pickerColorToObs(value: string): string {
  const v = value.trim();
  if (/^#[0-9a-f]{6}$/i.test(v)) return v.toUpperCase();
  if (/^#[0-9a-f]{8}$/i.test(v)) {
    const alpha = v.slice(7, 9).toUpperCase();
    const rgb = v.slice(1, 7).toUpperCase();
    return alpha === 'FF' ? `#${rgb}` : `#${alpha}${rgb}`;
  }
  return v;
}

interface ObsColorFieldProps {
  label: string;
  description?: string;
  required?: boolean;
  value: string;
  onChange: (value: string) => void;
  renderTextAssist: () => React.ReactNode;
}

export function ObsColorField({ label, description, required, value, onChange, renderTextAssist }: ObsColorFieldProps) {
  const [textMode, setTextMode] = useState(() => value.includes('%') || value.includes('$'));
  const [pickerText, setPickerText] = useState(() => obsColorToPicker(value));

  return (
    <Stack gap={4}>
      {textMode ? (
        <>
          <TextInput
            label={label}
            description={description}
            required={required}
            placeholder="#RRGGBB, #AARRGGBB or %variable%"
            value={value}
            onChange={(e) => onChange(e.currentTarget.value)}
          />
          {renderTextAssist()}
        </>
      ) : (
        <ColorInput
          label={label}
          description="Pick a color. Transparency is kept."
          required={required}
          format="hexa"
          swatches={SWATCHES}
          swatchesPerRow={10}
          value={pickerText}
          onChange={(v) => {
            setPickerText(v);
            if (/^#[0-9a-f]{6}([0-9a-f]{2})?$/i.test(v.trim())) onChange(pickerColorToObs(v));
          }}
        />
      )}
      <Group>
        <Button size="compact-xs" variant="subtle" onClick={() => {
            if (textMode) setPickerText(obsColorToPicker(value));
            setTextMode(!textMode);
          }}>
          {textMode ? 'Use color picker' : 'Use a variable or typed value'}
        </Button>
      </Group>
    </Stack>
  );
}
