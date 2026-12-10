import { Badge, Button, Card, Skeleton, Stack, Switch, Table, Text } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CircleCheck, CirclePause, RotateCw } from 'lucide-react';
import { fetchFeatureServices, restartFeature, setFeatureEnabled, type FeatureServiceDto } from '../../../api/appSettingsAdminApi';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { errorMessage } from './appSettingsShared';

const FEATURES_KEY = ['admin-app-settings', 'features'];

type FeatureAction = { type: 'toggle'; feature: FeatureServiceDto; enabled: boolean } | { type: 'restart'; feature: FeatureServiceDto };

export function FeatureServicesTab() {
  const queryClient = useQueryClient();
  const query = useQuery({ queryKey: FEATURES_KEY, queryFn: ({ signal }) => fetchFeatureServices(signal) });

  const mutation = useMutation({
    mutationFn: (action: FeatureAction) =>
      action.type === 'toggle' ? setFeatureEnabled(action.feature.key, action.enabled) : restartFeature(action.feature.key),
    onSuccess: (next, action) => {
      queryClient.setQueryData<FeatureServiceDto[]>(FEATURES_KEY, next);
      const verb = action.type === 'restart' ? 'restarted' : action.enabled ? 'enabled' : 'disabled';
      notifications.show({ title: 'Feature Updated', message: `${action.feature.displayName} ${verb}.`, color: 'ptbSuccess' });
    },
    onError: (err, action) => {
      notifications.show({
        title: action.type === 'restart' ? 'Restart failed' : 'Update failed',
        message: errorMessage(err),
        color: 'ptbError',
      });
      void queryClient.invalidateQueries({ queryKey: FEATURES_KEY, exact: true });
    },
  });

  const pendingKey = mutation.isPending ? mutation.variables?.feature.key : undefined;

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="md">
        <Stack gap={2}>
          <Text fw={700}>Runtime Feature Services</Text>
          <Text size="xs" c="dimmed">
            Enable or disable optional background services without taking down the bot. Core services are always active.
          </Text>
        </Stack>
        {query.isLoading ? (
          <Skeleton height={240} />
        ) : query.isError || !query.data ? (
          <QueryErrorAlert title="Could not load feature services" error={query.error} onRetry={() => void query.refetch()} />
        ) : query.data.length === 0 ? (
          <Text c="dimmed" ta="center" py="lg">
            No feature services are registered.
          </Text>
        ) : (
          <Table.ScrollContainer minWidth={760}>
            <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Feature</Table.Th>
                  <Table.Th>Description</Table.Th>
                  <Table.Th>Type</Table.Th>
                  <Table.Th>Enabled</Table.Th>
                  <Table.Th>Status</Table.Th>
                  <Table.Th ta="right">Actions</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {query.data.map((feature) => (
                  <Table.Tr key={feature.key}>
                    <Table.Td>
                      <Text size="sm" fw={600}>
                        {feature.displayName}
                      </Text>
                    </Table.Td>
                    <Table.Td>
                      <Text size="sm" c={feature.description ? undefined : 'dimmed'}>
                        {feature.description || '-'}
                      </Text>
                    </Table.Td>
                    <Table.Td>
                      <Badge size="sm" variant="outline" color={feature.isCore ? 'ptbSecondary' : 'gray'}>
                        {feature.isCore ? 'Core' : 'Optional'}
                      </Badge>
                    </Table.Td>
                    <Table.Td>
                      {feature.isCore ? (
                        <Badge size="sm" variant="outline" color="ptbSuccess">
                          Always On
                        </Badge>
                      ) : (
                        <Switch
                          aria-label={`Enable ${feature.displayName}`}
                          checked={feature.isEnabled}
                          disabled={mutation.isPending}
                          onChange={(e) => mutation.mutate({ type: 'toggle', feature, enabled: e.currentTarget.checked })}
                        />
                      )}
                    </Table.Td>
                    <Table.Td>
                      <Badge
                        size="sm"
                        color={feature.isRunning ? 'ptbSuccess' : 'ptbWarning'}
                        leftSection={feature.isRunning ? <CircleCheck size={12} /> : <CirclePause size={12} />}
                      >
                        {feature.isRunning ? 'Running' : 'Stopped'}
                      </Badge>
                    </Table.Td>
                    <Table.Td ta="right">
                      <Button
                        size="xs"
                        variant="outline"
                        leftSection={<RotateCw size={13} />}
                        disabled={!feature.isEnabled || mutation.isPending}
                        loading={pendingKey === feature.key && mutation.variables?.type === 'restart'}
                        onClick={() => mutation.mutate({ type: 'restart', feature })}
                        aria-label={`Restart ${feature.displayName}`}
                      >
                        Restart
                      </Button>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        )}
      </Stack>
    </Card>
  );
}
