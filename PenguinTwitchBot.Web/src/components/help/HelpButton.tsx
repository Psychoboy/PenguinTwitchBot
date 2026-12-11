import { ActionIcon, Button, Tooltip } from '@mantine/core';
import { CircleHelp } from 'lucide-react';
import { useState } from 'react';
import { HelpDialog } from './HelpDialog';

interface HelpButtonProps {
  topic: string;
  label?: string;
}

export function HelpButton({ topic, label }: HelpButtonProps) {
  const [opened, setOpened] = useState(false);
  const name = label ?? 'Help';

  return (
    <>
      {label ? (
        <Button variant="outline" leftSection={<CircleHelp size={15} />} onClick={() => setOpened(true)}>
          {label}
        </Button>
      ) : (
        <Tooltip label={name}>
          <ActionIcon variant="subtle" color="gray" size="lg" aria-label={name} onClick={() => setOpened(true)}>
            <CircleHelp size={20} />
          </ActionIcon>
        </Tooltip>
      )}
      <HelpDialog topic={topic} opened={opened} onClose={() => setOpened(false)} />
    </>
  );
}
