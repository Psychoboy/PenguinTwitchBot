import { Text, Tooltip, type TextProps } from '@mantine/core';
import { formatRelativeTime } from '../utils/format';

interface RelativeTimeProps extends TextProps {
  value: string | null;
  emptyLabel?: string;
  dateOnly?: boolean;
}

export function RelativeTime({ value, emptyLabel = 'Never', dateOnly = false, ...textProps }: RelativeTimeProps) {
  if (!value) {
    return (
      <Text size="sm" c="dimmed" {...textProps}>
        {emptyLabel}
      </Text>
    );
  }

  const date = new Date(value);
  return (
    <Tooltip label={dateOnly ? date.toLocaleDateString() : date.toLocaleString()}>
      <Text size="sm" component="span" {...textProps}>
        {formatRelativeTime(value)}
      </Text>
    </Tooltip>
  );
}
