import { Button, Group, Stack, Text, Title } from '@mantine/core';
import { ArrowLeft, type LucideIcon } from 'lucide-react';
import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { HelpButton } from './help/HelpButton';

interface PageHeaderProps {
  icon: LucideIcon;
  title: ReactNode;
  description?: ReactNode;
  helpTopic?: string;
  badge?: ReactNode;
  actions?: ReactNode;
  back?: { to: string; label: string };
}

export function PageHeader({ icon: Icon, title, description, helpTopic, badge, actions, back }: PageHeaderProps) {
  return (
    <Group justify="space-between" align="flex-end" wrap="wrap" gap="sm">
      <Stack gap={2} maw="100%">
        {back && (
          <Button component={Link} to={back.to} variant="subtle" size="compact-xs" leftSection={<ArrowLeft size={14} />} style={{ alignSelf: 'flex-start' }}>
            {back.label}
          </Button>
        )}
        <Group gap="xs">
          <Icon size={26} color="var(--ptb-primary)" />
          <Title order={2}>{title}</Title>
          {helpTopic && <HelpButton topic={helpTopic} />}
          {badge}
        </Group>
        {description && (
          <Text size="xs" c="dimmed">
            {description}
          </Text>
        )}
      </Stack>
      {actions && <Group gap="xs">{actions}</Group>}
    </Group>
  );
}
