import {
  Alert,
  Badge,
  Button,
  Code,
  Container,
  Divider,
  Group,
  Modal,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Text,
  Textarea,
  TextInput,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, ArrowLeft, Plus, Save, Sparkles, Ticket } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { createActionFromRecipe } from '../../../api/actionsAdminApi';
import { fetchQueuesAdmin } from '../../../api/commandsAdminApi';
import { fetchRaffleDefaults, saveRaffleDefault } from '../../../api/gamesAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';

interface RaffleWizardDraft {
  raffleName: string;
  raffleKey: string;
  joinCommandName: string;
  startCommandName: string;
  endCommandName: string;
  pointTypeId: string;
  includeStarterMessages: boolean;
  durationSeconds: number;
  announcementIntervalSeconds: number;
  winnerCount: number;
  useRandomTotalAward: boolean;
  totalAward: number;
  randomTotalAwardMinimum: number;
  randomTotalAwardMaximum: number;
  announcement1: string;
  announcement2: string;
  announcement3: string;
  groupName: string;
  queueName: string;
}

function slugifyRaffleKey(name: string): string {
  return name
    .trim()
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '')
    .slice(0, 40);
}

function createInitialWizardDraft(defaultQueueName = 'Default'): RaffleWizardDraft {
  return {
    raffleName: 'Timed Raffle',
    raffleKey: 'timedraffle',
    joinCommandName: 'jointimedraffle',
    startCommandName: 'starttimedraffle',
    endCommandName: 'endtimedraffle',
    pointTypeId: '',
    includeStarterMessages: true,
    durationSeconds: 600,
    announcementIntervalSeconds: 120,
    winnerCount: 1,
    useRandomTotalAward: false,
    totalAward: 0,
    randomTotalAwardMinimum: 1,
    randomTotalAwardMaximum: 100,
    announcement1: '%raffle_name% is still open! Join with !%raffle_join_command%.',
    announcement2: '',
    announcement3: '',
    groupName: 'Raffles',
    queueName: defaultQueueName,
  };
}

export function RaffleDefaultsPage() {
  const queryClient = useQueryClient();
  const [selectedMap, setSelectedMap] = useState<Record<string, string | null>>({});
  const [savingGames, setSavingGames] = useState<Set<string>>(() => new Set());
  const [wizardOpen, setWizardOpen] = useState(false);
  const [wizardDraft, setWizardDraft] = useState<RaffleWizardDraft>(() => createInitialWizardDraft());
  const [touchedFields, setTouchedFields] = useState({
    key: false,
    join: false,
    start: false,
    end: false,
    queue: false,
  });
  const [wizardError, setWizardError] = useState<string | null>(null);

  const query = useQuery({
    queryKey: ['admin-raffle-defaults'],
    queryFn: ({ signal }) => fetchRaffleDefaults(signal),
  });

  const queuesQuery = useQuery({
    queryKey: ['admin-queues'],
    queryFn: ({ signal }) => fetchQueuesAdmin(signal),
    enabled: wizardOpen,
  });

  const queueNames = (queuesQuery.data ?? []).map((q) => q.name).filter(Boolean);
  const defaultQueueName =
    queueNames.find((n) => n.toLowerCase() === 'raffles') ??
    queueNames.find((n) => n.toLowerCase() === 'default') ??
    queueNames[0] ??
    'Default';
  const effectiveQueueName = touchedFields.queue
    ? wizardDraft.queueName
    : queueNames.includes(wizardDraft.queueName)
      ? wizardDraft.queueName
      : defaultQueueName;
  const queueOptions = Array.from(new Set([...queueNames, defaultQueueName]));

  const saveMutation = useMutation({
    mutationFn: ({ pointGameName, pointTypeId }: { pointGameName: string; pointTypeId: string }) =>
      saveRaffleDefault(pointGameName, pointTypeId),
    onMutate: ({ pointGameName }) => {
      setSavingGames((prev) => {
        const next = new Set(prev);
        next.add(pointGameName);
        return next;
      });
    },
    onSuccess: (_, vars) => {
      void queryClient.invalidateQueries({ queryKey: ['admin-raffle-defaults'] });
      notifications.show({
        color: 'ptbSuccess',
        message: `Default point type for ${vars.pointGameName} saved.`,
      });
    },
    onError: (err) => {
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Could not save raffle default.',
      });
    },
    onSettled: (_data, _err, vars) => {
      setSavingGames((prev) => {
        const next = new Set(prev);
        next.delete(vars.pointGameName);
        return next;
      });
    },
  });

  const createRaffleMutation = useMutation({
    mutationFn: () =>
      createActionFromRecipe('timed-raffle', {
        actionName: wizardDraft.raffleName.trim() || 'Timed Raffle',
        groupName: wizardDraft.groupName.trim() || 'Raffles',
        queueName: effectiveQueueName.trim() || defaultQueueName,
        commandName: '',
        parameters: {
          RaffleName: wizardDraft.raffleName.trim(),
          RaffleKey: wizardDraft.raffleKey.trim(),
          JoinCommandName: wizardDraft.joinCommandName.trim().replace(/^!+/, ''),
          StartCommandName: wizardDraft.startCommandName.trim().replace(/^!+/, ''),
          EndCommandName: wizardDraft.endCommandName.trim().replace(/^!+/, ''),
          PointTypeId: wizardDraft.pointTypeId,
          IncludeStarterMessages: wizardDraft.includeStarterMessages ? 'true' : 'false',
          DurationSeconds: String(wizardDraft.durationSeconds),
          AnnouncementIntervalSeconds: String(wizardDraft.announcementIntervalSeconds),
          WinnerCount: String(wizardDraft.winnerCount),
          UseRandomTotalAward: wizardDraft.useRandomTotalAward ? 'true' : 'false',
          TotalAward: String(wizardDraft.totalAward),
          RandomTotalAwardMinimum: String(wizardDraft.randomTotalAwardMinimum),
          RandomTotalAwardMaximum: String(wizardDraft.randomTotalAwardMaximum),
          Announcement1: wizardDraft.announcement1.trim(),
          Announcement2: wizardDraft.announcement2.trim(),
          Announcement3: wizardDraft.announcement3.trim(),
        },
      }),
    onSuccess: (created) => {
      setWizardOpen(false);
      setWizardError(null);
      void queryClient.invalidateQueries({ queryKey: ['admin-raffle-defaults'] });
      notifications.show({
        title: 'Timed Raffle Created',
        message: `Created raffle commands and actions for '${created.name}'.`,
        color: 'ptbSuccess',
      });
    },
    onError: (err) => {
      setWizardError(err instanceof Error ? err.message : 'Failed to create timed raffle.');
    },
  });

  const openWizard = () => {
    setWizardDraft(createInitialWizardDraft(defaultQueueName));
    setTouchedFields({ key: false, join: false, start: false, end: false, queue: false });
    setWizardError(null);
    setWizardOpen(true);
  };

  const data = query.data;
  const pointTypeOptions = (data?.pointTypes ?? []).map((pt) => ({ value: pt.id, label: pt.name }));
  const wizardPointTypeOptions = [
    { value: '', label: 'Default (use raffle key mapping)' },
    ...pointTypeOptions,
  ];

  const wizardInvalid =
    !wizardDraft.raffleName.trim() ||
    !wizardDraft.raffleKey.trim() ||
    !wizardDraft.joinCommandName.trim() ||
    !wizardDraft.startCommandName.trim() ||
    !wizardDraft.endCommandName.trim() ||
    !wizardDraft.announcement1.trim() ||
    wizardDraft.announcementIntervalSeconds > wizardDraft.durationSeconds ||
    (wizardDraft.useRandomTotalAward &&
      wizardDraft.randomTotalAwardMaximum <= wizardDraft.randomTotalAwardMinimum);

  return (
    <AdminAccessGuard>
      <Container fluid px="md" py="sm">
        <Stack gap="md">
          <Group justify="space-between" align="center" wrap="wrap" gap="sm">
            <Group gap="sm" align="center" wrap="wrap">
              <Button component={Link} to="/games" variant="subtle" size="xs" leftSection={<ArrowLeft size={14} />}>
                All Games
              </Button>
              <Ticket size={24} color="var(--ptb-primary)" />
              <div>
                <Title order={2}>Raffle Defaults</Title>
                <Text size="xs" c="dimmed">
                  Choose the default point type used by each saved raffle start action, or create a new timed raffle.
                </Text>
              </div>
            </Group>

            <Button size="sm" leftSection={<Plus size={15} />} onClick={openWizard}>
              Create Timed Raffle
            </Button>
          </Group>

          <Alert color="ptbInfo" variant="light">
            A point-type override saved on a Raffle Start action takes precedence. Changing a default here does not edit actions or affect raffles that are already running.
          </Alert>

          {query.isLoading ? (
            <Skeleton height={220} />
          ) : query.isError ? (
            <Alert color="ptbError" icon={<AlertCircle size={16} />}>
              <Group justify="space-between">
                <Text size="sm">
                  {query.error instanceof Error ? query.error.message : 'Could not load raffle defaults.'}
                </Text>
                <Button size="xs" variant="light" color="ptbError" onClick={() => void query.refetch()}>
                  Retry
                </Button>
              </Group>
            </Alert>
          ) : !data || data.entries.length === 0 ? (
            <Alert color="ptbInfo" variant="outline">
              No saved Raffle Start actions were found. Click &quot;Create Timed Raffle&quot; to scaffold one automatically.
            </Alert>
          ) : (
            <Paper withBorder radius="sm" className="ptb-surface" style={{ overflowX: 'auto' }}>
              <Table striped highlightOnHover>
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Raffle</Table.Th>
                    <Table.Th>Point Game</Table.Th>
                    <Table.Th>Action Override</Table.Th>
                    <Table.Th>Default Point Type</Table.Th>
                    <Table.Th ta="right">Action</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {data.entries.map((entry) => {
                    const effectivePointTypeId =
                      entry.pointGameName in selectedMap
                        ? selectedMap[entry.pointGameName]
                        : entry.pointTypeId;
                    const readOnly = entry.isDynamic || entry.isOwnedByOtherSettingsSurface;
                    const isSaving = savingGames.has(entry.pointGameName);

                    return (
                      <Table.Tr key={entry.pointGameName}>
                        <Table.Td>{entry.raffleNames.join(', ')}</Table.Td>
                        <Table.Td>
                          <Code>{entry.pointGameName}</Code>
                        </Table.Td>
                        <Table.Td>
                          {entry.hasExplicitPointTypeOverride ? (
                            <Badge size="xs" variant="outline" color="ptbWarning">
                              One or more starts override
                            </Badge>
                          ) : (
                            <Text size="xs" c="dimmed">None</Text>
                          )}
                        </Table.Td>
                        <Table.Td>
                          {entry.isDynamic ? (
                            <Text size="xs" c="dimmed">
                              Variable-based; set the mapping in the action
                            </Text>
                          ) : entry.isOwnedByOtherSettingsSurface ? (
                            <Text size="xs" c="dimmed">
                              Shared mapping; change it in its owning settings
                            </Text>
                          ) : (
                            <Select
                              size="xs"
                              w={220}
                              data={pointTypeOptions}
                              value={effectivePointTypeId}
                              disabled={pointTypeOptions.length === 0 || isSaving}
                              onChange={(val) =>
                                setSelectedMap((prev) => ({ ...prev, [entry.pointGameName]: val }))
                              }
                            />
                          )}
                        </Table.Td>
                        <Table.Td ta="right">
                          <Button
                            size="compact-xs"
                            variant="outline"
                            leftSection={<Save size={13} />}
                            disabled={readOnly || !effectivePointTypeId || isSaving}
                            loading={isSaving}
                            onClick={() => {
                              if (effectivePointTypeId) {
                                saveMutation.mutate({
                                  pointGameName: entry.pointGameName,
                                  pointTypeId: effectivePointTypeId,
                                });
                              }
                            }}
                          >
                            Save
                          </Button>
                        </Table.Td>
                      </Table.Tr>
                    );
                  })}
                </Table.Tbody>
              </Table>
            </Paper>
          )}
        </Stack>

        <Modal
          opened={wizardOpen}
          onClose={() => setWizardOpen(false)}
          size="xl"
          centered
          title={
            <Group gap="xs">
              <Sparkles size={18} color="var(--ptb-primary)" />
              <Text fw={700}>Create Timed Raffle</Text>
            </Group>
          }
        >
          <Stack gap="sm">
            <Text size="xs" c="dimmed">
              Scaffolds join, start, and end commands along with timed announcement actions and automatic raffle closing.
            </Text>

            {wizardError && (
              <Alert color="ptbError" icon={<AlertCircle size={15} />}>
                {wizardError}
              </Alert>
            )}

            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
              <TextInput
                label="Raffle Name"
                description="Name shown to viewers."
                required
                value={wizardDraft.raffleName}
                onChange={(e) => {
                  const name = e.currentTarget.value;
                  const slug = slugifyRaffleKey(name) || 'timedraffle';
                  setWizardDraft((prev) => ({
                    ...prev,
                    raffleName: name,
                    raffleKey: touchedFields.key ? prev.raffleKey : slug,
                    joinCommandName: touchedFields.join ? prev.joinCommandName : `join${slug}`,
                    startCommandName: touchedFields.start ? prev.startCommandName : `start${slug}`,
                    endCommandName: touchedFields.end ? prev.endCommandName : `end${slug}`,
                  }));
                }}
              />
              <TextInput
                label="Raffle Key"
                description="Unique internal key used by raffle actions."
                required
                value={wizardDraft.raffleKey}
                onChange={(e) => {
                  setTouchedFields((prev) => ({ ...prev, key: true }));
                  const val = e.currentTarget.value;
                  setWizardDraft((prev) => ({ ...prev, raffleKey: val }));
                }}
              />
            </SimpleGrid>

            <Divider label="Chat Commands (without !)" labelPosition="left" />
            <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
              <TextInput
                label="Join Command"
                description="Viewer command to enter"
                required
                value={wizardDraft.joinCommandName}
                onChange={(e) => {
                  setTouchedFields((prev) => ({ ...prev, join: true }));
                  const val = e.currentTarget.value;
                  setWizardDraft((prev) => ({ ...prev, joinCommandName: val }));
                }}
              />
              <TextInput
                label="Start Command"
                description="Moderator command to start"
                required
                value={wizardDraft.startCommandName}
                onChange={(e) => {
                  setTouchedFields((prev) => ({ ...prev, start: true }));
                  const val = e.currentTarget.value;
                  setWizardDraft((prev) => ({ ...prev, startCommandName: val }));
                }}
              />
              <TextInput
                label="End Command"
                description="Moderator command to end early"
                required
                value={wizardDraft.endCommandName}
                onChange={(e) => {
                  setTouchedFields((prev) => ({ ...prev, end: true }));
                  const val = e.currentTarget.value;
                  setWizardDraft((prev) => ({ ...prev, endCommandName: val }));
                }}
              />
            </SimpleGrid>

            <Divider label="Award & Timing" labelPosition="left" />
            <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
              <Select
                label="Award Point Type"
                description="Leave on Default to use Raffle Defaults."
                data={wizardPointTypeOptions}
                value={wizardDraft.pointTypeId}
                onChange={(val) => setWizardDraft((prev) => ({ ...prev, pointTypeId: val ?? '' }))}
              />
              <NumberInput
                label="Winner Count"
                min={1}
                max={100}
                allowDecimal={false}
                value={wizardDraft.winnerCount}
                onChange={(v) =>
                  typeof v === 'number' && setWizardDraft((prev) => ({ ...prev, winnerCount: v }))
                }
              />
              <NumberInput
                label="Duration (seconds)"
                description="60 to 86400 seconds"
                min={60}
                max={86400}
                allowDecimal={false}
                value={wizardDraft.durationSeconds}
                onChange={(v) =>
                  typeof v === 'number' && setWizardDraft((prev) => ({ ...prev, durationSeconds: v }))
                }
              />
            </SimpleGrid>

            <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
              <NumberInput
                label="Announcement Cadence (sec)"
                description="30 to 3600 seconds (<= duration)"
                min={30}
                max={3600}
                allowDecimal={false}
                error={
                  wizardDraft.announcementIntervalSeconds > wizardDraft.durationSeconds
                    ? 'Cannot exceed duration'
                    : undefined
                }
                value={wizardDraft.announcementIntervalSeconds}
                onChange={(v) =>
                  typeof v === 'number' &&
                  setWizardDraft((prev) => ({ ...prev, announcementIntervalSeconds: v }))
                }
              />
              {!wizardDraft.useRandomTotalAward ? (
                <NumberInput
                  label="Total Award"
                  description="Fixed pool split among winners"
                  min={0}
                  allowDecimal={false}
                  value={wizardDraft.totalAward}
                  onChange={(v) =>
                    typeof v === 'number' && setWizardDraft((prev) => ({ ...prev, totalAward: v }))
                  }
                />
              ) : (
                <>
                  <NumberInput
                    label="Random Award Minimum"
                    min={0}
                    max={1000000}
                    allowDecimal={false}
                    value={wizardDraft.randomTotalAwardMinimum}
                    onChange={(v) =>
                      typeof v === 'number' &&
                      setWizardDraft((prev) => ({ ...prev, randomTotalAwardMinimum: v }))
                    }
                  />
                  <NumberInput
                    label="Random Award Maximum"
                    min={1}
                    max={1000000}
                    allowDecimal={false}
                    error={
                      wizardDraft.randomTotalAwardMaximum <= wizardDraft.randomTotalAwardMinimum
                        ? 'Must be greater than minimum'
                        : undefined
                    }
                    value={wizardDraft.randomTotalAwardMaximum}
                    onChange={(v) =>
                      typeof v === 'number' &&
                      setWizardDraft((prev) => ({ ...prev, randomTotalAwardMaximum: v }))
                    }
                  />
                </>
              )}
            </SimpleGrid>

            <Group gap="lg" wrap="wrap">
              <Switch
                label="Randomize total award"
                checked={wizardDraft.useRandomTotalAward}
                onChange={(e) => {
                  const checked = e.currentTarget.checked;
                  setWizardDraft((prev) => ({ ...prev, useRandomTotalAward: checked }));
                }}
              />
              <Switch
                label="Include raffle chat messages (start, joins, and end results)"
                checked={wizardDraft.includeStarterMessages}
                onChange={(e) => {
                  const checked = e.currentTarget.checked;
                  setWizardDraft((prev) => ({ ...prev, includeStarterMessages: checked }));
                }}
              />
            </Group>

            <Divider label="Periodic Announcements" labelPosition="left" />
            <Textarea
              label="Announcement 1"
              required
              minRows={2}
              autosize
              description="Supports %raffle_name% and %raffle_join_command%."
              value={wizardDraft.announcement1}
              onChange={(e) => {
                const val = e.currentTarget.value;
                setWizardDraft((prev) => ({ ...prev, announcement1: val }));
              }}
            />
            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
              <Textarea
                label="Announcement 2 (optional)"
                minRows={2}
                autosize
                value={wizardDraft.announcement2}
                onChange={(e) => {
                  const val = e.currentTarget.value;
                  setWizardDraft((prev) => ({ ...prev, announcement2: val }));
                }}
              />
              <Textarea
                label="Announcement 3 (optional)"
                minRows={2}
                autosize
                value={wizardDraft.announcement3}
                onChange={(e) => {
                  const val = e.currentTarget.value;
                  setWizardDraft((prev) => ({ ...prev, announcement3: val }));
                }}
              />
            </SimpleGrid>

            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
              <TextInput
                label="Action Group"
                value={wizardDraft.groupName}
                onChange={(e) => {
                  const val = e.currentTarget.value;
                  setWizardDraft((prev) => ({ ...prev, groupName: val }));
                }}
              />
              <Select
                label="Execution Queue"
                data={queueOptions}
                value={effectiveQueueName}
                onChange={(val) => {
                  if (!val) return;
                  setTouchedFields((prev) => ({ ...prev, queue: true }));
                  setWizardDraft((prev) => ({ ...prev, queueName: val }));
                }}
              />
            </SimpleGrid>

            <Group justify="flex-end" gap="xs" mt="xs">
              <Button variant="default" onClick={() => setWizardOpen(false)}>
                Cancel
              </Button>
              <Button
                disabled={wizardInvalid}
                loading={createRaffleMutation.isPending}
                leftSection={<Sparkles size={14} />}
                onClick={() => createRaffleMutation.mutate()}
              >
                Create Timed Raffle
              </Button>
            </Group>
          </Stack>
        </Modal>
      </Container>
    </AdminAccessGuard>
  );
}
