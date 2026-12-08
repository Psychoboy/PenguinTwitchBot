import {
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Group,
  Modal,
  SimpleGrid,
  Stack,
  Switch,
  Tabs,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { useDisclosure } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { Bell, CheckCircle2, ExternalLink, Info, Palette, Sparkles, Terminal } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useSignalR } from '../../realtime/SignalRProvider';
import { usePtbTheme } from '../../theme/ThemeProvider';

export function PreviewSandboxPage() {
  const { activeTheme, isDarkMode, toggleDarkMode, themes } = usePtbTheme();
  const { status: signalRStatus } = useSignalR();
  const [modalOpened, { open: openModal, close: closeModal }] = useDisclosure(false);
  const [sampleInput, setSampleInput] = useState('');

  const activePalette = activeTheme
    ? isDarkMode
      ? activeTheme.darkPalette
      : activeTheme.lightPalette
    : null;

  const swatches = [
    { label: 'Primary', value: activePalette?.primary },
    { label: 'Secondary', value: activePalette?.secondary },
    { label: 'Info', value: activePalette?.info },
    { label: 'Success', value: activePalette?.success },
    { label: 'Warning', value: activePalette?.warning },
    { label: 'Error', value: activePalette?.error },
    { label: 'Surface', value: activePalette?.surface },
    { label: 'Background', value: activePalette?.background },
  ];

  return (
    <Container size="xl" py="sm">
      <Stack gap="lg">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <div>
            <Group gap="xs">
              <Sparkles size={22} />
              <Title order={2}>Theme &amp; UI Preview Sandbox</Title>
            </Group>
            <Text c="dimmed" size="sm" mt={4}>
              Client-side React + Mantine preview driven by your live database themes and SignalR hub with zero Blazor circuit.
            </Text>
          </div>
          <Group gap="sm">
            <Button component={Link} to="/preview/commands" leftSection={<Terminal size={16} />}>
              Open Viewer Commands Preview
            </Button>
            <Button component="a" href="/commands" variant="outline" rightSection={<ExternalLink size={14} />}>
              Compare Blazor /commands
            </Button>
          </Group>
        </Group>

        <SimpleGrid cols={{ base: 1, md: 3 }} spacing="md">
          <Card withBorder className="ptb-surface" padding="md">
            <Group justify="space-between" mb="xs">
              <Text fw={600}>Active Theme</Text>
              <Palette size={18} />
            </Group>
            <Text size="lg" fw={700}>
              {activeTheme?.name ?? 'Default'}
            </Text>
            <Text size="xs" c="dimmed" mt={4}>
              {themes.length} enabled theme(s) loaded from /api/v1/themes
            </Text>
            <Switch
              mt="md"
              checked={isDarkMode}
              onChange={toggleDarkMode}
              label={isDarkMode ? 'Dark mode enabled' : 'Light mode enabled'}
            />
          </Card>

          <Card withBorder className="ptb-surface" padding="md">
            <Group justify="space-between" mb="xs">
              <Text fw={600}>SignalR Hub</Text>
              <CheckCircle2 size={18} />
            </Group>
            <Badge
              size="lg"
              color={signalRStatus === 'connected' ? 'ptbSuccess' : 'ptbWarning'}
              variant="light"
            >
              {signalRStatus}
            </Badge>
            <Text size="xs" c="dimmed" mt="sm">
              Connected directly to /mainhub for live stream status updates with automatic cleanup on unmount.
            </Text>
          </Card>

          <Card withBorder className="ptb-surface" padding="md">
            <Group justify="space-between" mb="xs">
              <Text fw={600}>Zero Blazor Circuit</Text>
              <Info size={18} />
            </Group>
            <Text size="sm">
              All UI state, filtering, dialogs, and theme swaps run locally in your browser without server render-tree diffing.
            </Text>
          </Card>
        </SimpleGrid>

        <Card withBorder className="ptb-surface" padding="md">
          <Text fw={600} mb="sm">
            Resolved Palette Tokens
          </Text>
          <SimpleGrid cols={{ base: 2, sm: 4, md: 8 }} spacing="sm">
            {swatches.map((swatch) => (
              <Stack key={swatch.label} gap={4}>
                <div
                  style={{
                    height: 36,
                    borderRadius: 6,
                    backgroundColor: swatch.value ?? 'transparent',
                    border: '1px solid var(--ptb-divider)',
                  }}
                />
                <Text size="xs" fw={600}>
                  {swatch.label}
                </Text>
                <Text size="xs" c="dimmed">
                  {swatch.value ?? 'unset'}
                </Text>
              </Stack>
            ))}
          </SimpleGrid>
        </Card>

        <Card withBorder className="ptb-surface" padding="md">
          <Tabs defaultValue="controls">
            <Tabs.List mb="md">
              <Tabs.Tab value="controls">Interactive Controls</Tabs.Tab>
              <Tabs.Tab value="alerts">Alerts &amp; Badges</Tabs.Tab>
            </Tabs.List>

            <Tabs.Panel value="controls">
              <Stack gap="md">
                <TextInput
                  label="Instant Local Input (No Server Round-Trip)"
                  placeholder="Type here to feel local responsiveness..."
                  value={sampleInput}
                  onChange={(e) => setSampleInput(e.currentTarget.value)}
                />
                <Group gap="sm">
                  <Button
                    leftSection={<Bell size={16} />}
                    onClick={() =>
                      notifications.show({
                        title: 'Toast Notification',
                        message: sampleInput ? `You typed: ${sampleInput}` : 'Theme-aware Mantine notification!',
                        color: 'ptbPrimary',
                      })
                    }
                  >
                    Trigger Notification
                  </Button>
                  <Button variant="light" onClick={openModal}>
                    Open Modal Dialog
                  </Button>
                </Group>
              </Stack>
            </Tabs.Panel>

            <Tabs.Panel value="alerts">
              <Stack gap="sm">
                <Alert color="ptbSuccess" title="Success Alert">
                  Theme tokens map cleanly to Mantine semantic colors.
                </Alert>
                <Alert color="ptbWarning" title="Warning Alert">
                  Switching themes in the top bar updates both this SPA and Blazor pages via the shared cookie.
                </Alert>
                <Group gap="xs">
                  <Badge color="ptbPrimary">Primary</Badge>
                  <Badge color="ptbSecondary">Secondary</Badge>
                  <Badge color="ptbInfo">Info</Badge>
                  <Badge color="ptbSuccess">Success</Badge>
                  <Badge color="ptbWarning">Warning</Badge>
                  <Badge color="ptbError">Error</Badge>
                </Group>
              </Stack>
            </Tabs.Panel>
          </Tabs>
        </Card>
      </Stack>

      <Modal opened={modalOpened} onClose={closeModal} title="Preview Dialog" centered>
        <Text size="sm" mb="md">
          Dialogs render and close immediately on the client without triggering a server-side Blazor re-render.
        </Text>
        <Group justify="flex-end">
          <Button onClick={closeModal}>Close</Button>
        </Group>
      </Modal>
    </Container>
  );
}
