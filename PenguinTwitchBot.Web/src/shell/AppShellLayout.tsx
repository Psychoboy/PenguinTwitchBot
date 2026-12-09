import {
  ActionIcon,
  Alert,
  AppShell,
  Badge,
  Burger,
  Button,
  Divider,
  Group,
  Menu,
  NavLink,
  ScrollArea,
  Text,
  Tooltip,
} from '@mantine/core';
import { useDisclosure } from '@mantine/hooks';
import { useQuery } from '@tanstack/react-query';
import {
  AlertTriangle,
  Check,
  ExternalLink,
  Home,
  LogIn,
  LogOut,
  Moon,
  Palette,
  Radio,
  Settings,
  Sparkles,
  Sun,
  Terminal,
  Trophy,
  User,
} from 'lucide-react';
import { Link, Outlet, useLocation } from 'react-router-dom';
import { fetchAppBootstrap } from '../api/client';
import { useSignalR } from '../realtime/SignalRProvider';
import { usePtbTheme } from '../theme/ThemeProvider';

export function AppShellLayout() {
  const [mobileOpened, { toggle: toggleMobile }] = useDisclosure();
  const [desktopOpened, { toggle: toggleDesktop }] = useDisclosure(true);
  const location = useLocation();
  const { themes, activeThemeId, isDarkMode, selectTheme, toggleDarkMode } = usePtbTheme();
  const { status: signalRStatus, streamOnlineOverride } = useSignalR();

  const bootstrapQuery = useQuery({
    queryKey: ['app-bootstrap'],
    queryFn: ({ signal }) => fetchAppBootstrap(signal),
    staleTime: 60 * 1000,
  });

  const bootstrap = bootstrapQuery.data;
  const appTitle = bootstrap?.applicationTitle ?? 'Penguin Twitch Bot';
  const streamOnline = streamOnlineOverride ?? bootstrap?.streamOnline ?? false;
  const user = bootstrap?.user;
  const isStreamer = user?.roles.some((r) => r.toLowerCase() === 'streamer') ?? false;
  const isEditorOrStreamer =
    isStreamer || (user?.roles.some((r) => r.toLowerCase() === 'editor') ?? false);

  return (
    <AppShell
      header={{ height: 60 }}
      navbar={{
        width: 260,
        breakpoint: 'sm',
        collapsed: { mobile: !mobileOpened, desktop: !desktopOpened },
      }}
      padding="md"
    >
      <AppShell.Header className="ptb-header">
        <Group h="100%" px="md" justify="space-between" wrap="nowrap">
          <Group gap="sm" wrap="nowrap">
            <Burger opened={mobileOpened} onClick={toggleMobile} hiddenFrom="sm" size="sm" color="currentColor" />
            <Burger opened={desktopOpened} onClick={toggleDesktop} visibleFrom="sm" size="sm" color="currentColor" />
            <Text fw={600} size="lg" truncate>
              {appTitle}
            </Text>
            <Badge size="xs" variant="light" color="ptbPrimary">
              SPA Preview
            </Badge>
          </Group>

          <Group gap="sm" wrap="nowrap">
            {isStreamer && bootstrap?.twitchServiceStatus === 'AuthenticationDisconnected' && (
              <Alert
                color="ptbError"
                variant="filled"
                py={4}
                px="xs"
                icon={<AlertTriangle size={16} />}
                visibleFrom="md"
              >
                <Group gap="xs" wrap="nowrap">
                  <Text size="xs" fw={700}>
                    STREAMER ACCOUNT NOT CONNECTED
                  </Text>
                  <Button component="a" href="/settings/bot-auth" size="compact-xs" color="ptbWarning">
                    Connect Now
                  </Button>
                </Group>
              </Alert>
            )}

            <Tooltip label={`Realtime hub: ${signalRStatus}`}>
              <Badge
                color={streamOnline ? 'ptbSuccess' : 'ptbError'}
                variant="filled"
                leftSection={<Radio size={12} />}
              >
                {streamOnline ? 'Stream is Online' : 'Stream is Offline'}
              </Badge>
            </Tooltip>

            {themes.length > 1 && (
              <Menu shadow="md" width={220} position="bottom-end">
                <Menu.Target>
                  <Tooltip label="Select Theme">
                    <ActionIcon variant="subtle" color="currentColor" aria-label="Select Theme">
                      <Palette size={18} />
                    </ActionIcon>
                  </Tooltip>
                </Menu.Target>
                <Menu.Dropdown className="ptb-surface">
                  <Menu.Label>Themes</Menu.Label>
                  {themes.map((theme) => {
                    const selected = theme.id.toLowerCase() === activeThemeId.toLowerCase();
                    return (
                      <Menu.Item
                        key={theme.id}
                        leftSection={selected ? <Check size={14} /> : <span style={{ width: 14, display: 'inline-block' }} />}
                        onClick={() => selectTheme(theme.id)}
                      >
                        {theme.name}
                      </Menu.Item>
                    );
                  })}
                </Menu.Dropdown>
              </Menu>
            )}

            <Tooltip label={isDarkMode ? 'Switch to Light Mode' : 'Switch to Dark Mode'}>
              <ActionIcon
                variant="subtle"
                color="currentColor"
                onClick={toggleDarkMode}
                aria-label="Toggle color scheme"
              >
                {isDarkMode ? <Sun size={18} /> : <Moon size={18} />}
              </ActionIcon>
            </Tooltip>

            {user?.isAuthenticated ? (
              <Menu shadow="md" width={180} position="bottom-end">
                <Menu.Target>
                  <Button variant="subtle" color="currentColor" size="compact-sm" leftSection={<User size={16} />}>
                    {user.username ?? 'Account'}
                  </Button>
                </Menu.Target>
                <Menu.Dropdown className="ptb-surface">
                  <Menu.Label>{user.roles.join(', ') || 'Viewer'}</Menu.Label>
                  <Menu.Item component="a" href="/signout" leftSection={<LogOut size={14} />}>
                    Sign Out
                  </Menu.Item>
                </Menu.Dropdown>
              </Menu>
            ) : (
              <Button component="a" href="/signin" variant="subtle" color="currentColor" size="compact-sm" leftSection={<LogIn size={16} />}>
                Login
              </Button>
            )}
          </Group>
        </Group>
      </AppShell.Header>

      <AppShell.Navbar className="ptb-navbar" p="xs">
        <AppShell.Section grow component={ScrollArea}>
          <Text size="xs" tt="uppercase" fw={700} c="dimmed" px="sm" py={6}>
            SPA Preview
          </Text>
          <NavLink
            component={Link}
            to="/preview"
            label="Theme & UI Sandbox"
            leftSection={<Sparkles size={16} />}
            active={location.pathname === '/preview'}
            className="ptb-nav-link"
          />
          <NavLink
            component={Link}
            to="/preview/commands"
            label="Viewer Commands (Preview)"
            leftSection={<Terminal size={16} />}
            active={location.pathname === '/preview/commands'}
            className="ptb-nav-link"
          />

          <Divider my="sm" color="var(--ptb-divider)" />

          <Text size="xs" tt="uppercase" fw={700} c="dimmed" px="sm" py={6}>
            Blazor App (Same Origin)
          </Text>
          <NavLink
            component="a"
            href="/"
            label="Home"
            leftSection={<Home size={16} />}
            rightSection={<ExternalLink size={12} />}
            className="ptb-nav-link"
          />
          <NavLink
            component="a"
            href="/commands"
            label="Commands (Blazor)"
            leftSection={<Terminal size={16} />}
            rightSection={<ExternalLink size={12} />}
            className="ptb-nav-link"
          />
          <NavLink
            component="a"
            href="/leaderboards"
            label="Leaderboards (Blazor)"
            leftSection={<Trophy size={16} />}
            rightSection={<ExternalLink size={12} />}
            className="ptb-nav-link"
          />

          {isEditorOrStreamer && (
            <>
              <Divider my="sm" color="var(--ptb-divider)" />
              <Text size="xs" tt="uppercase" fw={700} c="dimmed" px="sm" py={6}>
                Admin Shortcuts
              </Text>
              <NavLink
                component="a"
                href="/settings/themes"
                label="Theme Settings (Blazor)"
                leftSection={<Palette size={16} />}
                rightSection={<ExternalLink size={12} />}
                className="ptb-nav-link"
              />
              <NavLink
                component="a"
                href="/settings/app"
                label="App Settings (Blazor)"
                leftSection={<Settings size={16} />}
                rightSection={<ExternalLink size={12} />}
                className="ptb-nav-link"
              />
            </>
          )}
        </AppShell.Section>
      </AppShell.Navbar>

      <AppShell.Main className="ptb-main">
        <Outlet />
      </AppShell.Main>
    </AppShell>
  );
}
