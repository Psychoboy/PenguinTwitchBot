import { ColorInput } from '@mantine/core';

export const FONT_FAMILIES = [
  'Inter, system-ui, sans-serif',
  'Roboto, sans-serif',
  'Montserrat, sans-serif',
  'Oswald, sans-serif',
  'Poppins, sans-serif',
  'JetBrains Mono, monospace',
  'Consolas, monospace',
  'Georgia, serif',
  'Impact, sans-serif',
];

interface WidgetColorInputProps {
  label: string;
  description?: string;
  value: string;
  onChange: (color: string) => void;
  translucent?: boolean;
}

export function WidgetColorInput({ translucent = false, ...props }: WidgetColorInputProps) {
  // fixOnBlur would erase CSS values the picker can't parse, such as "transparent".
  return <ColorInput size="xs" format={translucent ? 'rgba' : 'hex'} fixOnBlur={false} {...props} />;
}
