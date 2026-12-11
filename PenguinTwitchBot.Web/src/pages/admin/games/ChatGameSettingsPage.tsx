import {
  ActionIcon,
  Alert,
  Anchor,
  Badge,
  Button,
  Card,
  Code,
  Container,
  Divider,
  Group,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Tabs,
  Text,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, ArrowLeft, Coins, Pencil, Save, Settings, Zap } from 'lucide-react';
import { useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import {
  fetchDefaultCommandsAdmin,
  type DefaultCommandAdminDto,
} from '../../../api/commandsAdminApi';
import {
  fetchChatGameSettings,
  fetchGamesHub,
  runChatGameExtraAction,
  saveChatGameSettings,
  setGameFeatureEnabled,
  type ChatGameSettingFieldDto,
} from '../../../api/gamesAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { DefaultCommandEditorModal } from '../commands/DefaultCommandEditorModal';
import { GameOutcomeAutomationPanel } from './shared/GameOutcomeAutomationPanel';
import { HelpButton } from '../../../components/help/HelpButton';

const MAX_BET_OVERRIDE_KEY = 'MaxBetOverride';

export function ChatGameSettingsPage() {
  const [searchParams] = useSearchParams();
  const gameId = searchParams.get('game')?.trim() || '';
  const queryClient = useQueryClient();

  const [activeTab, setActiveTab] = useState<string | null>('settings');
  const [draftState, setDraftState] = useState<{
    gameId: string;
    rev: number;
    values: Record<string, unknown>;
    pointTypeId: string | null;
  } | null>(null);
  const [validationError, setValidationError] = useState<string | null>(null);
  const [editingCommand, setEditingCommand] = useState<DefaultCommandAdminDto | null>(null);
  const [loadingCommandId, setLoadingCommandId] = useState<string | null>(null);

  const openCommandEditor = async (commandId: string) => {
    setLoadingCommandId(commandId);
    try {
      const allCommands = await queryClient.fetchQuery({
        queryKey: ['admin-default-commands'],
        queryFn: ({ signal }) => fetchDefaultCommandsAdmin(signal),
      });
      const match = allCommands.find((c) => c.id === commandId);
      if (!match) {
        notifications.show({
          color: 'ptbWarning',
          message: 'Default command details could not be found.',
        });
        return;
      }
      setEditingCommand(match);
    } catch (err) {
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to load default command.',
      });
    } finally {
      setLoadingCommandId(null);
    }
  };

  const hubQuery = useQuery({
    queryKey: ['admin-games-hub'],
    queryFn: ({ signal }) => fetchGamesHub(signal),
    enabled: !gameId,
  });

  const gameQuery = useQuery({
    queryKey: ['admin-chat-game', gameId],
    queryFn: ({ signal }) => fetchChatGameSettings(gameId, signal),
    enabled: Boolean(gameId),
  });

  const data = gameQuery.data;
  const currentValues =
    draftState && draftState.gameId === gameId
      ? draftState.values
      : (data?.values ?? {});
  const currentPointTypeId =
    draftState && draftState.gameId === gameId
      ? draftState.pointTypeId
      : (data?.selectedPointTypeId ?? null);

  const updateField = (key: string, value: unknown) => {
    setValidationError(null);
    setDraftState((prev) => ({
      gameId,
      rev: prev?.gameId === gameId ? prev.rev + 1 : 1,
      values: { ...(prev?.gameId === gameId ? prev.values : (data?.values ?? {})), [key]: value },
      pointTypeId: prev?.gameId === gameId ? prev.pointTypeId : (data?.selectedPointTypeId ?? null),
    }));
  };

  const updatePointType = (nextId: string | null) => {
    setValidationError(null);
    setDraftState((prev) => ({
      gameId,
      rev: prev?.gameId === gameId ? prev.rev + 1 : 1,
      values: { ...(prev?.gameId === gameId ? prev.values : (data?.values ?? {})) },
      pointTypeId: nextId,
    }));
  };

  const toggleFeatureMutation = useMutation({
    mutationFn: ({ featureKey, enabled }: { featureKey: string; enabled: boolean }) =>
      setGameFeatureEnabled(featureKey, enabled),
    onSuccess: (_, vars) => {
      void queryClient.invalidateQueries({ queryKey: ['admin-chat-game', gameId] });
      void queryClient.invalidateQueries({ queryKey: ['admin-games-hub'] });
      notifications.show({
        color: 'ptbSuccess',
        message: `${data?.title ?? 'Game'} ${vars.enabled ? 'enabled' : 'disabled'}.`,
      });
    },
    onError: (err) => {
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to update game status.',
      });
    },
  });

  const saveMutation = useMutation({
    mutationFn: (vars: {
      gameId: string;
      rev: number | null;
      values: Record<string, unknown>;
      pointTypeId: string | null;
    }) => saveChatGameSettings(vars.gameId, vars.values, vars.pointTypeId),
    onSuccess: (_, vars) => {
      setValidationError(null);
      setDraftState((prev) => {
        if (!prev || (prev.gameId === vars.gameId && vars.rev !== null && prev.rev === vars.rev)) {
          return null;
        }
        return prev;
      });
      void queryClient.invalidateQueries({ queryKey: ['admin-chat-game', vars.gameId] });
      notifications.show({
        color: 'ptbSuccess',
        message: `${data?.title ?? 'Game'} settings saved.`,
      });
    },
    onError: (err) => {
      setValidationError(err instanceof Error ? err.message : 'Failed to save settings.');
    },
  });

  const extraActionMutation = useMutation({
    mutationFn: (index: number) => runChatGameExtraAction(gameId, index),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['admin-chat-game', gameId] });
      notifications.show({ color: 'ptbSuccess', message: 'Action completed.' });
    },
    onError: (err) => {
      setValidationError(err instanceof Error ? err.message : 'Action failed.');
    },
  });

  const renderField = (field: ChatGameSettingFieldDto) => {
    const raw = currentValues[field.key];
    let control: React.ReactNode;
    switch (field.fieldType) {
      case 'Int':
        control = (
          <NumberInput
            label={field.label}
            description={field.helperText ?? undefined}
            required={field.required}
            min={field.min ?? undefined}
            max={field.max ?? undefined}
            allowDecimal={false}
            value={typeof raw === 'number' ? raw : Number(raw ?? 0)}
            onChange={(v) => updateField(field.key, typeof v === 'number' ? v : 0)}
          />
        );
        break;
      case 'Double':
        control = (
          <NumberInput
            label={field.label}
            description={field.helperText ?? undefined}
            required={field.required}
            min={field.min ?? undefined}
            max={field.max ?? undefined}
            step={0.1}
            value={typeof raw === 'number' ? raw : Number(raw ?? 0)}
            onChange={(v) => updateField(field.key, typeof v === 'number' ? v : 0)}
          />
        );
        break;
      case 'Bool':
        control = (
          <Switch
            label={field.label}
            description={field.helperText ?? undefined}
            checked={Boolean(raw)}
            onChange={(e) => updateField(field.key, e.currentTarget.checked)}
          />
        );
        break;
      default:
        control = (
          <TextInput
            label={field.label}
            description={field.helperText ?? undefined}
            required={field.required}
            value={typeof raw === 'string' ? raw : String(raw ?? '')}
            onChange={(e) => updateField(field.key, e.currentTarget.value)}
          />
        );
        break;
    }

    return (
      <Stack key={field.key} gap={4}>
        {control}
        {field.key === MAX_BET_OVERRIDE_KEY && (
          <Anchor href="/settings/points" size="xs">
            Global Max Bet defaults
          </Anchor>
        )}
      </Stack>
    );
  };

  if (!gameId) {
    const chatGames = hubQuery.data?.games.filter((g) => g.kind === 'Chat') ?? [];
    return (
      <AdminAccessGuard>
        <Container fluid px="md" py="sm">
          <Stack gap="md">
            <Paper withBorder p="md" radius="sm" className="ptb-surface">
              <Group justify="space-between" align="center">
                <Group gap="xs" align="center">
                  <div>
                    <Title order={2}>Game Settings</Title>
                    <Text size="xs" c="dimmed">
                      Choose a chat game to configure its settings, commands, and outcome automations.
                    </Text>
                  </div>
                  <HelpButton topic="game-settings" />
                </Group>
                <Button component={Link} to="/games" variant="subtle" size="xs" leftSection={<ArrowLeft size={14} />}>
                  All Games
                </Button>
              </Group>
            </Paper>

            {hubQuery.isLoading ? (
              <Skeleton height={220} />
            ) : hubQuery.isError ? (
              <Alert color="ptbError" icon={<AlertCircle size={16} />}>
                {hubQuery.error instanceof Error ? hubQuery.error.message : 'Failed to load chat games.'}
              </Alert>
            ) : (
              <SimpleGrid cols={{ base: 1, sm: 2, md: 3 }} spacing="sm">
                {chatGames.map((game) => (
                  <Card key={game.id} withBorder padding="md" radius="sm" className="ptb-surface">
                    <Stack gap="xs" style={{ height: '100%' }}>
                      <Group justify="space-between" align="center">
                        <Text fw={700} size="sm">{game.title}</Text>
                        <Badge size="xs" variant="outline" color={game.enabled ? 'ptbSuccess' : 'gray'}>
                          {game.enabled ? 'Enabled' : 'Disabled'}
                        </Badge>
                      </Group>
                      <Text size="xs" c="dimmed" style={{ flex: 1 }}>
                        {game.description}
                      </Text>
                      <Text size="xs">
                        Command: <Code>{game.commandLabel}</Code>
                      </Text>
                      <Button
                        component={Link}
                        to={game.route}
                        variant="outline"
                        size="xs"
                        leftSection={<Settings size={13} />}
                      >
                        Configure game
                      </Button>
                    </Stack>
                  </Card>
                ))}
              </SimpleGrid>
            )}
          </Stack>
        </Container>
      </AdminAccessGuard>
    );
  }

  return (
    <AdminAccessGuard>
      <Container fluid px="md" py="sm">
        <Stack gap="md">
          {gameQuery.isLoading ? (
            <Stack gap="sm">
              <Skeleton height={80} />
              <Skeleton height={260} />
            </Stack>
          ) : gameQuery.isError || !data ? (
            <Alert color="ptbError" icon={<AlertCircle size={16} />}>
              <Group justify="space-between">
                <Text size="sm">
                  {gameQuery.error instanceof Error ? gameQuery.error.message : 'Failed to load game settings.'}
                </Text>
                <Button size="xs" variant="light" color="ptbError" onClick={() => void gameQuery.refetch()}>
                  Retry
                </Button>
              </Group>
            </Alert>
          ) : (
            <>
              <Group justify="space-between" align="center" wrap="wrap" gap="sm">
                <Group gap="sm" align="center" wrap="wrap">
                  <Button component={Link} to="/games" variant="subtle" size="xs" leftSection={<ArrowLeft size={14} />}>
                    All Games
                  </Button>
                  <div>
                    <Group gap="xs" align="center">
                      <Title order={2}>{data.title}</Title>
                      <Badge variant="outline" color={data.enabled ? 'ptbSuccess' : 'gray'}>
                        {data.enabled ? 'Enabled' : 'Disabled'}
                      </Badge>
                      <HelpButton topic={data.helpTopic ?? 'game-settings'} />
                    </Group>
                    <Text size="xs" c="dimmed">{data.description}</Text>
                  </div>
                </Group>

                <Switch
                  label="Game enabled"
                  checked={data.enabled}
                  disabled={!data.hasFeature || toggleFeatureMutation.isPending}
                  onChange={(e) =>
                    toggleFeatureMutation.mutate({
                      featureKey: data.featureKey,
                      enabled: e.currentTarget.checked,
                    })
                  }
                />
              </Group>

              {data.commands.length > 0 ? (
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="xs">
                    <Text fw={700} size="sm">Commands</Text>
                    <Table striped highlightOnHover>
                      <Table.Thead>
                        <Table.Tr>
                          <Table.Th>Configured command</Table.Th>
                          <Table.Th>System command</Table.Th>
                          <Table.Th>Cooldowns</Table.Th>
                          <Table.Th>Status</Table.Th>
                          <Table.Th ta="right">Edit</Table.Th>
                        </Table.Tr>
                      </Table.Thead>
                      <Table.Tbody>
                        {data.commands.map((cmd) => (
                          <Table.Tr key={cmd.id}>
                            <Table.Td><Code>!{cmd.customCommandName}</Code></Table.Td>
                            <Table.Td><Code>!{cmd.commandName}</Code></Table.Td>
                            <Table.Td>{cmd.cooldowns}</Table.Td>
                            <Table.Td>
                              <Badge
                                size="xs"
                                color={cmd.disabled || cmd.disabledByFeature ? 'ptbWarning' : 'ptbSuccess'}
                              >
                                {cmd.disabledByFeature
                                  ? 'Feature disabled'
                                  : cmd.disabled
                                    ? 'Disabled'
                                    : 'Enabled'}
                              </Badge>
                            </Table.Td>
                            <Table.Td ta="right">
                              <Tooltip label="Edit command name, permissions, and cooldowns">
                                <ActionIcon
                                  variant="subtle"
                                  size="sm"
                                  loading={loadingCommandId === cmd.id}
                                  onClick={() => void openCommandEditor(cmd.id)}
                                  aria-label={`Edit ${cmd.customCommandName}`}
                                >
                                  <Pencil size={14} />
                                </ActionIcon>
                              </Tooltip>
                            </Table.Td>
                          </Table.Tr>
                        ))}
                      </Table.Tbody>
                    </Table>
                  </Stack>
                </Paper>
              ) : (
                <Alert color="ptbInfo" variant="light">
                  No registered commands were found for this game. Open Default Commands to review its command registration.
                </Alert>
              )}

              <Tabs value={activeTab} onChange={setActiveTab}>
                <Tabs.List mb="md">
                  <Tabs.Tab value="settings" leftSection={<Settings size={14} />}>
                    Settings
                  </Tabs.Tab>
                  {data.hasOutcomeAutomations && (
                    <Tabs.Tab value="automation" leftSection={<Zap size={14} />}>
                      Automation
                    </Tabs.Tab>
                  )}
                </Tabs.List>

                <Tabs.Panel value="settings">
                  <Stack gap="md">
                    {validationError && (
                      <Alert
                        color="ptbError"
                        icon={<AlertCircle size={16} />}
                        withCloseButton
                        onClose={() => setValidationError(null)}
                      >
                        {validationError}
                      </Alert>
                    )}

                    {data.pointsGameName && (
                      <Paper withBorder p="md" radius="sm" className="ptb-surface">
                        <Stack gap="xs">
                          <Group gap="xs">
                            <Coins size={18} color="var(--ptb-primary)" />
                            <div>
                              <Text fw={700} size="sm">Point Type</Text>
                              <Text size="xs" c="dimmed">Which point currency this game uses</Text>
                            </div>
                          </Group>
                          <Divider />
                          <Select
                            label="Point Type"
                            data={data.pointTypes.map((pt) => ({ value: pt.id, label: pt.name }))}
                            value={currentPointTypeId}
                            onChange={updatePointType}
                          />
                        </Stack>
                      </Paper>
                    )}

                    {data.sections.map((section) => (
                      <Paper key={section.title} withBorder p="md" radius="sm" className="ptb-surface">
                        <Stack gap="sm">
                          <div>
                            <Text fw={700} size="sm">{section.title}</Text>
                            {section.description && (
                              <Text size="xs" c="dimmed">{section.description}</Text>
                            )}
                          </div>
                          <Divider />
                          {section.columns === 2 ? (
                            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                              {section.fields.map(renderField)}
                            </SimpleGrid>
                          ) : (
                            <Stack gap="sm">
                              {section.fields.map(renderField)}
                            </Stack>
                          )}
                        </Stack>
                      </Paper>
                    ))}

                    <Group gap="sm" wrap="wrap">
                      <Button
                        leftSection={<Save size={15} />}
                        loading={saveMutation.isPending}
                        onClick={() =>
                          saveMutation.mutate({
                            gameId,
                            rev: draftState?.gameId === gameId ? draftState.rev : null,
                            values: currentValues,
                            pointTypeId: currentPointTypeId,
                          })
                        }
                      >
                        Save Settings
                      </Button>
                      {data.extraActions.map((act) => (
                        <Button
                          key={act.index}
                          variant="outline"
                          color={act.color === 'Error' ? 'ptbError' : act.color === 'Warning' ? 'ptbWarning' : 'ptbPrimary'}
                          loading={extraActionMutation.isPending}
                          onClick={() => extraActionMutation.mutate(act.index)}
                        >
                          {act.label}
                        </Button>
                      ))}
                    </Group>
                  </Stack>
                </Tabs.Panel>

                {data.hasOutcomeAutomations && (
                  <Tabs.Panel value="automation">
                    <Paper withBorder p="md" radius="sm" className="ptb-surface">
                      <GameOutcomeAutomationPanel
                        defaultCommandName={data.defaultCommandName}
                        gameTitle={data.title}
                        enabled={activeTab === 'automation'}
                      />
                    </Paper>
                  </Tabs.Panel>
                )}
              </Tabs>
            </>
          )}
        </Stack>

        <DefaultCommandEditorModal
          command={editingCommand}
          onClose={() => setEditingCommand(null)}
          onSaved={() => {
            void queryClient.invalidateQueries({ queryKey: ['admin-chat-game', gameId] });
          }}
        />
      </Container>
    </AdminAccessGuard>
  );
}
