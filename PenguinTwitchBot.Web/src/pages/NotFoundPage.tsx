import { Button, Container, Group, Stack, Text, Title } from '@mantine/core';
import { Home, SearchX } from 'lucide-react';
import { Link, useLocation } from 'react-router-dom';

export function NotFoundPage() {
  const location = useLocation();
  return (
    <Container size="sm" py="xl">
      <Stack align="center" gap="md">
        <SearchX size={48} color="var(--ptb-text-secondary)" />
        <Title order={2}>Page Not Found</Title>
        <Text c="dimmed" ta="center">
          There is no page at <code>{location.pathname}</code>. It may have moved or been removed.
        </Text>
        <Group>
          <Button component={Link} to="/" leftSection={<Home size={16} />}>
            Go to Home
          </Button>
          <Button component={Link} to="/commands" variant="default">
            View Commands
          </Button>
        </Group>
      </Stack>
    </Container>
  );
}
