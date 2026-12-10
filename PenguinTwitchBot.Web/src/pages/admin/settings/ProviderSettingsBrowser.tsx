import { Badge, Button, Card, Group, SimpleGrid, Skeleton, Stack, Text, UnstyledButton } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { ArrowLeft, ChevronRight, Settings2 } from 'lucide-react';
import { useState } from 'react';
import { fetchSettingsProviders, type SettingsProviderGroup } from '../../../api/settingsAdminApi';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { ProviderSettingsPanel } from './ProviderSettingsPanel';

interface ProviderSettingsBrowserProps {
  group: SettingsProviderGroup;
  hideDisabledFeatures: boolean;
  backLabel: string;
  emptyText: string;
}

export function ProviderSettingsBrowser({ group, hideDisabledFeatures, backLabel, emptyText }: ProviderSettingsBrowserProps) {
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const query = useQuery({
    queryKey: ['admin-settings-providers', group],
    queryFn: ({ signal }) => fetchSettingsProviders(group, signal),
  });

  if (query.isLoading) {
    return (
      <SimpleGrid cols={{ base: 1, sm: 2 }}>
        {[0, 1].map((i) => <Skeleton key={i} height={80} />)}
      </SimpleGrid>
    );
  }
  if (query.isError) {
    return <QueryErrorAlert title="Could not load settings" error={query.error} onRetry={() => void query.refetch()} />;
  }

  const providers = (query.data ?? []).filter((p) => !hideDisabledFeatures || p.featureEnabled);
  const selected = providers.find((p) => p.id === selectedId);

  if (selected) {
    return (
      <Stack gap="md">
        <Group gap="xs">
          <Button variant="subtle" size="xs" leftSection={<ArrowLeft size={14} />} onClick={() => setSelectedId(null)}>
            {backLabel}
          </Button>
          <Text fw={700}>{selected.title}</Text>
        </Group>
        <ProviderSettingsPanel key={selected.id} providerId={selected.id} />
      </Stack>
    );
  }

  if (providers.length === 0) {
    return (
      <Text size="sm" c="dimmed" ta="center" py="lg">
        {emptyText}
      </Text>
    );
  }

  return (
    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="md">
      {providers.map((p) => (
        <UnstyledButton key={p.id} onClick={() => setSelectedId(p.id)} aria-label={`Configure ${p.title}`}>
          <Card withBorder className="ptb-surface" padding="md" h="100%">
            <Group wrap="nowrap" align="center">
              <Settings2 size={24} color="var(--ptb-primary)" />
              <Stack gap={2} style={{ flex: 1 }}>
                <Group gap="xs">
                  <Text fw={700}>{p.title}</Text>
                  {!p.featureEnabled && (
                    <Badge size="xs" variant="light" color="ptbWarning">
                      Feature disabled
                    </Badge>
                  )}
                </Group>
                {p.description && (
                  <Text size="xs" c="dimmed">
                    {p.description}
                  </Text>
                )}
              </Stack>
              <ChevronRight size={18} />
            </Group>
          </Card>
        </UnstyledButton>
      ))}
    </SimpleGrid>
  );
}
