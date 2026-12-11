import { Code, Container, Group, Stack, Text, Title } from '@mantine/core';
import { Gift } from 'lucide-react';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ProviderSettingsBrowser } from './ProviderSettingsBrowser';
import { HelpButton } from '../../../components/help/HelpButton';

export function LoyaltyBonusesPage() {
  return (
    <AdminAccessGuard>
      <Container fluid py="sm">
        <Stack gap="md">
          <Stack gap={2}>
            <Group gap="xs">
              <Gift size={26} color="var(--ptb-primary)" />
              <Title order={2}>Loyalty Bonuses</Title>
              <HelpButton topic="loyalty-bonuses" />
            </Group>
            <Text size="xs" c="dimmed">
              Configure points awarded for Twitch events (subs, cheers) and the one-time per-stream bonus point claim. Dynamic
              variables like <Code>{'{Name}'}</Code> and <Code>{'{Amount}'}</Code> are replaced at runtime.
            </Text>
          </Stack>
          <ProviderSettingsBrowser
            group="loyalty"
            hideDisabledFeatures
            backLabel="All Settings"
            emptyText="No loyalty bonus features are enabled. Enable them from the feature settings to configure them here."
          />
        </Stack>
      </Container>
    </AdminAccessGuard>
  );
}
