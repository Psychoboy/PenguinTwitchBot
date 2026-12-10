import { Paper, Text } from '@mantine/core';
import type { ReactNode } from 'react';

interface StatTileProps {
  label: string;
  value: ReactNode;
  hint?: ReactNode;
  color?: string;
}

export function StatTile({ label, value, hint, color }: StatTileProps) {
  return (
    <Paper withBorder className="ptb-surface" p="sm" radius="sm">
      <Text size="xs" c="dimmed" tt="uppercase" fw={700}>
        {label}
      </Text>
      <Text fw={700} size="xl" c={color}>
        {value}
      </Text>
      {hint && (
        <Text size="xs" c="dimmed" truncate="end">
          {hint}
        </Text>
      )}
    </Paper>
  );
}
