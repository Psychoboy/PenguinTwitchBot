import {
  ActionIcon,
  Alert,
  Anchor,
  AppShell,
  Avatar,
  Badge,
  Button,
  Group,
  Menu,
  Stack,
  Text,
  Tooltip,
} from '@mantine/core';
import { useDisclosure } from '@mantine/hooks';
import {
  AlertTriangle,
  Check,
  CloudOff,
  BookOpen,
  Code2,
  LogIn,
  LogOut,
  Menu as MenuIcon,
  Moon,
  Palette,
  Radio,
  Rocket,
  Sun,
  User,
} from 'lucide-react';
import { useEffect } from 'react';
import { Link, Outlet, useLocation } from 'react-router-dom';
import { DOCS_URL } from '../api/docs';
import { useAppBootstrap } from '../hooks/useAppBootstrap';
import { useSignalR } from '../realtime/SignalRProvider';
import { usePtbTheme } from '../theme/ThemeProvider';
import { AnnouncementBanners } from './AnnouncementBanners';
import { AppNavigation } from './AppNavigation';
import { AppUpdateBanner } from './AppUpdateBanner';

export function AppShellLayout() {
  const [mobileOpened, { toggle: toggleMobile, close: closeMobile }] = useDisclosure();
  const [desktopOpened, { toggle: toggleDesktop }] = useDisclosure(true);
  const location = useLocation();
  const { themes, activeThemeId, isDarkMode, selectTheme, toggleDarkMode } = usePtbTheme();
  const { status: signalRStatus, streamOnlineOverride, twitchServiceStatusOverride } = useSignalR();

  const { bootstrap, user, isAuthenticated, isStreamer, isEditorOrStreamer, isModeratorOrStreamer, isStaff } = useAppBootstrap();

  useEffect(() => {
    closeMobile();
  }, [location.pathname, closeMobile]);

  useEffect(() => {
    if (bootstrap?.sessionRevoked) {
      window.location.assign('/session-ended');
    }
  }, [bootstrap?.sessionRevoked]);

  const appTitle = bootstrap?.applicationTitle ?? 'Penguin Twitch Bot';
  const streamOnline = streamOnlineOverride ?? bootstrap?.streamOnline ?? false;
  const twitchStatus = twitchServiceStatusOverride ?? bootstrap?.twitchServiceStatus ?? 'Connected';
  const features = bootstrap?.features ?? {};
  const returnUrl = encodeURIComponent(`${location.pathname}${location.search}`);

  const isFeatureEnabled = (key: string, defaultValue = true): boolean => {
    const entry = Object.entries(features).find(([k]) => k.toLowerCase() === key.toLowerCase());
    return entry ? entry[1] : defaultValue;
  };

  return (
    <AppShell
      header={{ height: 60 }}
      navbar={{
        width: 260,
        breakpoint: 'md',
        collapsed: { mobile: !mobileOpened, desktop: !desktopOpened },
      }}
      padding="md"
    >
      <AppShell.Header className="ptb-header">
        <Group h="100%" px="md" justify="space-between" wrap="nowrap">
          <Group gap="sm" wrap="nowrap">
            <ActionIcon
              variant="subtle"
              color="currentColor"
              onClick={toggleMobile}
              hiddenFrom="md"
              aria-label="Toggle navigation menu"
            >
              <MenuIcon size={20} />
            </ActionIcon>
            <ActionIcon
              variant="subtle"
              color="currentColor"
              onClick={toggleDesktop}
              visibleFrom="md"
              aria-label="Toggle navigation menu"
            >
              <MenuIcon size={20} />
            </ActionIcon>
            <Text fw={600} size="lg" truncate>
              {appTitle}
            </Text>
          </Group>

          <Group gap="sm" wrap="nowrap">
            {isStreamer && twitchStatus === 'AuthenticationDisconnected' && (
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

            {isStreamer && twitchStatus === 'Unavailable' && (
              <Alert
                color="ptbWarning"
                variant="filled"
                py={4}
                px="xs"
                icon={<CloudOff size={16} />}
                visibleFrom="md"
              >
                <Text size="xs" fw={700}>
                  TWITCH SERVICE UNAVAILABLE
                </Text>
              </Alert>
            )}

            {signalRStatus === 'reconnecting' && (
              <Badge color="ptbWarning" variant="light" size="sm">
                Reconnecting...
              </Badge>
            )}

            <Tooltip label={`Realtime hub: ${signalRStatus}`}>
              <Badge
                color={streamOnline ? 'ptbSuccess' : 'ptbError'}
                variant="filled"
                leftSection={<Radio size={12} />}
                visibleFrom="sm"
                style={{ flexShrink: 0 }}
              >
                {streamOnline ? 'Stream is Online' : 'Stream is Offline'}
              </Badge>
            </Tooltip>
            <Tooltip label={`${streamOnline ? 'Stream is Online' : 'Stream is Offline'} (${signalRStatus})`}>
              <Badge
                color={streamOnline ? 'ptbSuccess' : 'ptbError'}
                variant="filled"
                leftSection={<Radio size={12} />}
                hiddenFrom="sm"
                style={{ flexShrink: 0 }}
              >
                {streamOnline ? 'Live' : 'Offline'}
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
                        {theme.name} {theme.isDefault ? '(Default)' : ''}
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
                  <Button
                    variant="subtle"
                    color="currentColor"
                    size="compact-sm"
                    leftSection={
                      user.avatarUrl ? (
                        <Avatar src={user.avatarUrl} size={24} radius="xl" alt={user.username ?? 'User'} />
                      ) : (
                        <User size={16} />
                      )
                    }
                  >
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
              <Button
                component="a"
                href={`/signin?r=${returnUrl}`}
                variant="subtle"
                color="currentColor"
                size="compact-sm"
                leftSection={<LogIn size={16} />}
              >
                Sign In
              </Button>
            )}
          </Group>
        </Group>
      </AppShell.Header>

      <AppShell.Navbar className="ptb-navbar" p="xs">
        <AppNavigation
          ctx={{ isAuthenticated, isStreamer, isEditorOrStreamer, isModeratorOrStreamer, isFeatureEnabled }}
        />

        <AppShell.Section pt="xs" style={{ borderTop: '1px solid var(--ptb-divider)' }}>
          <Stack gap={4} px="xs">
            {isStaff && (
              <Anchor href={DOCS_URL} target="_blank" rel="noreferrer" size="xs">
                <Group gap={6}>
                  <BookOpen size={14} />
                  <span>Documentation</span>
                </Group>
              </Anchor>
            )}
            <Anchor
              href={bootstrap?.supportLinks.gitHubUrl ?? 'https://github.com/Psychoboy/PenguinTwitchBot'}
              target="_blank"
              rel="noreferrer"
              size="xs"
            >
              <Group gap={6}>
                <Code2 size={14} />
                <span>GitHub</span>
              </Group>
            </Anchor>
            <Anchor
              href={bootstrap?.supportLinks.starCitizenReferralUrl ?? 'https://www.robertsspaceindustries.com/enlist?referral=STAR-6564-JQ7N'}
              target="_blank"
              rel="noreferrer"
              size="xs"
            >
              <Group gap={6}>
                <Rocket size={14} />
                <span>Star Citizen Referral</span>
              </Group>
            </Anchor>
            {bootstrap?.upgradeAvailable ? (
              <Anchor component={Link} to="/settings/updates" size="xs">
                v{bootstrap.currentVersion} - <strong>Upgrade available</strong>
              </Anchor>
            ) : isStreamer ? (
              <Anchor component={Link} to="/settings/updates" size="xs" c="dimmed">
                v{bootstrap?.currentVersion ?? '0.0.0'}
              </Anchor>
            ) : (
              <Text size="xs" c="dimmed">
                v{bootstrap?.currentVersion ?? '0.0.0'}
              </Text>
            )}
          </Stack>
        </AppShell.Section>
      </AppShell.Navbar>

      <AppShell.Main className="ptb-main">
        <AppUpdateBanner />
        <AnnouncementBanners />
        <Outlet />
      </AppShell.Main>
    </AppShell>
  );
}
