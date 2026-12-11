import { Alert, Card, Divider, Group, Skeleton, Stack, Table, Text } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { CalendarDays, CalendarX, Radio } from 'lucide-react';
import { fetchHomepageSchedule, HOMEPAGE_SCHEDULE_KEY } from '../../../api/homepageApi';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';

const DATE_FORMAT: Intl.DateTimeFormatOptions = {
  weekday: 'long',
  month: 'long',
  day: 'numeric',
  hour: 'numeric',
  minute: '2-digit',
  second: '2-digit',
};

function formatLocal(iso: string): string {
  const date = new Date(iso);
  return Number.isNaN(date.getTime()) ? iso : date.toLocaleString(undefined, DATE_FORMAT);
}

export function StreamScheduleWidget() {
  const query = useQuery({
    queryKey: HOMEPAGE_SCHEDULE_KEY,
    queryFn: ({ signal }) => fetchHomepageSchedule(signal),
    staleTime: 5 * 60 * 1000,
  });

  const streams = query.data ?? [];

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group gap="xs">
          <CalendarDays size={20} color="var(--ptb-info)" />
          <Text fw={600} size="lg">
            Stream Schedule
          </Text>
        </Group>
        <Divider color="var(--ptb-divider)" />
        {query.isError && !query.data ? (
          <QueryErrorAlert title="Could not load the schedule" error={query.error} onRetry={() => void query.refetch()} />
        ) : query.isLoading ? (
          <Skeleton height={120} />
        ) : streams.length === 0 ? (
          <Alert color="ptbInfo" icon={<CalendarX size={16} />}>
            No upcoming streams scheduled yet. Check back soon!
          </Alert>
        ) : (
          <Table highlightOnHover verticalSpacing="xs" className="ptb-table">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Title</Table.Th>
                <Table.Th>Start</Table.Th>
                <Table.Th>End</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {streams.map((stream) => (
                <Table.Tr key={`${stream.start}-${stream.title}`}>
                  <Table.Td>
                    <Group gap={6} wrap="nowrap">
                      <Radio size={14} color="var(--ptb-primary)" />
                      <Text size="sm">{stream.title}</Text>
                    </Group>
                  </Table.Td>
                  <Table.Td>{formatLocal(stream.start)}</Table.Td>
                  <Table.Td>{formatLocal(stream.end)}</Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        )}
      </Stack>
    </Card>
  );
}
