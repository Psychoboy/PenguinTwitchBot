import { Badge, Tooltip } from '@mantine/core';

export function UnmatchedBadge({ label = 'Not matched', tooltip }: { label?: string; tooltip: string }) {
  return (
    <Tooltip label={tooltip} multiline maw={280}>
      <Badge size="xs" variant="light" color="ptbWarning">{label}</Badge>
    </Tooltip>
  );
}
