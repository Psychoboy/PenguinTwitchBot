import { Container, Stack, Tabs } from '@mantine/core';
import { useQueryClient } from '@tanstack/react-query';
import { BarChart3, FlaskConical, Stethoscope, Trophy } from 'lucide-react';
import { PageHeader } from '../../../components/PageHeader';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { CHECKUP_KEY, FishingCheckupTab } from './FishingCheckupTab';
import { FishingPricingTab } from './FishingPricingTab';
import { FishingWhatIfTab, WHAT_IF_KEY } from './FishingWhatIfTab';

export function FishingBalanceAnalysisPage() {
  return (
    <AdminAccessGuard>
      <Container fluid py="sm">
        <FishingBalanceAnalysisContent />
      </Container>
    </AdminAccessGuard>
  );
}

function FishingBalanceAnalysisContent() {
  const queryClient = useQueryClient();
  const refreshResults = () => {
    void queryClient.invalidateQueries({ queryKey: CHECKUP_KEY });
    void queryClient.invalidateQueries({ queryKey: WHAT_IF_KEY });
  };

  return (
    <Stack gap="md">
      <PageHeader
        icon={BarChart3}
        title="Balance Analysis"
        description="See whether fishing is balanced, and change prices or odds if it isn't."
        helpTopic="fishing-balance"
      />

      <Tabs defaultValue="checkup" keepMounted={false}>
        <Tabs.List mb="md">
          <Tabs.Tab value="checkup" leftSection={<Stethoscope size={14} />}>Checkup</Tabs.Tab>
          <Tabs.Tab value="pricing" leftSection={<Trophy size={14} />}>Dynamic Pricing</Tabs.Tab>
          <Tabs.Tab value="what-if" leftSection={<FlaskConical size={14} />}>What If</Tabs.Tab>
        </Tabs.List>
        <Tabs.Panel value="checkup"><FishingCheckupTab /></Tabs.Panel>
        <Tabs.Panel value="pricing"><FishingPricingTab onChanged={refreshResults} /></Tabs.Panel>
        <Tabs.Panel value="what-if"><FishingWhatIfTab /></Tabs.Panel>
      </Tabs>
    </Stack>
  );
}
