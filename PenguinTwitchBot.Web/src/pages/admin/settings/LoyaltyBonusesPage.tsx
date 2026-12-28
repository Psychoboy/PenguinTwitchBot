import { Code, Container, Stack } from '@mantine/core';
import { Gift } from 'lucide-react';
import { PageHeader } from '../../../components/PageHeader';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ProviderSettingsBrowser } from './ProviderSettingsBrowser';

export function LoyaltyBonusesPage() {
  return (
    <AdminAccessGuard>
      <Container fluid py="sm">
        <Stack gap="md">
          <PageHeader
            icon={Gift}
            title="Loyalty Bonuses"
            description={
              <>
                Configure points awarded for Twitch events (subs, cheers) and the one-time per-stream bonus point claim. Dynamic
                variables like <Code>{'{Name}'}</Code> and <Code>{'{Amount}'}</Code> are replaced at runtime.
              </>
            }
            helpTopic="loyalty-bonuses"
          />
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
