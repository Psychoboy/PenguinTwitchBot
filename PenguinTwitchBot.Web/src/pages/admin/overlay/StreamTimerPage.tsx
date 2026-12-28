import {
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Divider,
  Group,
  Select,
  Skeleton,
  Stack,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  CalendarClock,
  Info,
  Minus,
  Pencil,
  Play,
  Plus,
  RotateCcw,
  Save,
  Square,
  Timer,
  Trash2,
} from 'lucide-react';
import { useEffect, useState } from 'react';
import {
  adjustStreamTimer,
  configureStreamTimer,
  countDownStreamTimerTo,
  createStreamTimer,
  deleteStreamTimer,
  fetchStreamTimersState,
  resetStreamTimer,
  startStreamTimer,
  stopStreamTimer,
} from '../../../api/liveToolsApi';
import { PageHeader } from '../../../components/PageHeader';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { EditorModal } from '../../../components/EditorModal';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';

const QUICK_AMOUNTS = [
  { label: '10s', seconds: 10 },
  { label: '30s', seconds: 30 },
  { label: '1m', seconds: 60 },
  { label: '5m', seconds: 300 },
  { label: '10m', seconds: 600 },
];

function formatSeconds(totalSeconds: number): string {
  const clamped = Math.max(0, Math.floor(totalSeconds));
  const h = Math.floor(clamped / 3600);
  const m = Math.floor((clamped % 3600) / 60);
  const s = clamped % 60;
  return `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}`;
}

function formatTarget(target: string | Date): string {
  return new Date(target).toLocaleString(undefined, { dateStyle: 'full', timeStyle: 'short' });
}

export function StreamTimerPage() {
  return (
    <AdminAccessGuard>
      <StreamTimerContent />
    </AdminAccessGuard>
  );
}

function StreamTimerContent() {
  const queryClient = useQueryClient();
  const [selectedName, setSelectedName] = useState('Default');
  const [directionOverride, setDirectionOverride] = useState<string | null>(null);
  const [startingTime, setStartingTime] = useState('00:05:00');
  const [targetTime, setTargetTime] = useState('');
  const [amount, setAmount] = useState('60');
  const [newTimerOpen, setNewTimerOpen] = useState(false);
  const [newTimerName, setNewTimerName] = useState('');
  const [confirmDeleteOpen, setConfirmDeleteOpen] = useState(false);
  const [nowMs, setNowMs] = useState(() => Date.now());

  const query = useQuery({
    queryKey: ['stream-timer', selectedName],
    queryFn: ({ signal }) => fetchStreamTimersState(selectedName, signal),
    refetchInterval: 2000,
  });

  const selected = query.data?.selected;
  const activeTimerName = selected?.name ?? selectedName;
  const direction = directionOverride ?? selected?.direction ?? 'up';

  useEffect(() => {
    if (!selected?.isRunning) return;
    const id = setInterval(() => setNowMs(Date.now()), 250);
    return () => clearInterval(id);
  }, [selected?.isRunning]);

  const elapsedSec = selected?.isRunning ? Math.max(0, (nowMs - query.dataUpdatedAt) / 1000) : 0;
  const displaySeconds = selected
    ? selected.direction === 'down'
      ? Math.max(0, selected.currentSeconds - elapsedSec)
      : selected.currentSeconds + elapsedSec
    : 0;

  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['stream-timer'] });

  const createMutation = useMutation({
    mutationFn: (name: string) => createStreamTimer(name),
    onSuccess: (res) => {
      setNewTimerOpen(false);
      setNewTimerName('');
      setSelectedName(res.selected.name);
      setDirectionOverride(null);
      notifications.show({ title: 'Timer Created', message: `Timer '${res.selected.name}' created.`, color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => {
      notifications.show({ title: 'Create Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (name: string) => deleteStreamTimer(name),
    onSuccess: () => {
      setConfirmDeleteOpen(false);
      setSelectedName('Default');
      setDirectionOverride(null);
      notifications.show({ title: 'Timer Deleted', message: 'Timer deleted.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => {
      notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
    },
  });

  const configureMutation = useMutation({
    mutationFn: () => configureStreamTimer(activeTimerName, direction, startingTime),
    onSuccess: (res) => {
      notifications.show({
        title: 'Timer Configured',
        message: `Timer '${res.name}' set to ${res.formattedTime} counting ${res.direction}.`,
        color: 'ptbSuccess',
      });
      invalidate();
    },
    onError: (err) => {
      notifications.show({ title: 'Configure Failed', message: err instanceof Error ? err.message : 'Invalid time.', color: 'ptbError' });
    },
  });

  const countDownToMutation = useMutation({
    mutationFn: (target: Date) => countDownStreamTimerTo(activeTimerName, target),
    onSuccess: (res, target) => {
      setDirectionOverride(null);
      notifications.show({
        title: 'Countdown Started',
        message: `Timer '${res.name}' is counting down to ${formatTarget(target)}.`,
        color: 'ptbSuccess',
      });
      invalidate();
    },
    onError: (err) => {
      notifications.show({ title: 'Countdown Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
    },
  });

  const actionMutation = useMutation({
    mutationFn: async (fn: () => Promise<unknown>) => fn(),
    onSuccess: invalidate,
    onError: (err) => {
      notifications.show({ title: 'Timer Action Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
    },
  });

  if (query.isLoading) {
    return (
      <Container size="md" py="sm">
        <Skeleton height={340} />
      </Container>
    );
  }

  if (!query.data) {
    return (
      <Container size="md" py="sm">
        <QueryErrorAlert title="Could not load stream timers" error={query.error} onRetry={() => void query.refetch()} />
      </Container>
    );
  }

  const timerNames = query.data.timerNames;
  const isDefault = activeTimerName.toLowerCase() === 'default';

  return (
    <Container size="md" py="sm">
      <Stack gap="md">
        <PageHeader icon={Timer} title="Stream Timer" helpTopic="stream-timer" />

        <Alert color="ptbInfo" icon={<Info size={16} />}>
          Controls on-stream timer overlay widgets. Add a <strong>Timer</strong> widget to a layout in the Overlay Editor to show it on stream.
        </Alert>

        <Card withBorder className="ptb-surface" padding="md">
          <Group align="flex-end" wrap="wrap" gap="sm">
            <Select
              label="Active Timer"
              data={timerNames}
              value={selected?.name ?? selectedName}
              onChange={(val) => {
                if (val) {
                  setSelectedName(val);
                  setDirectionOverride(null);
                }
              }}
              w={{ base: '100%', sm: 220 }}
            />
            <Button leftSection={<Plus size={14} />} onClick={() => setNewTimerOpen(true)}>
              New Timer
            </Button>
            {!isDefault && (
              <Button variant="outline" color="ptbError" leftSection={<Trash2 size={14} />} onClick={() => setConfirmDeleteOpen(true)}>
                Delete
              </Button>
            )}
          </Group>
        </Card>

        <Card withBorder className="ptb-surface" padding="xl">
          <Stack align="center" gap="sm">
            <Title order={1} style={{ fontVariantNumeric: 'tabular-nums', fontSize: '3rem' }}>
              {formatSeconds(displaySeconds)}
            </Title>
            <Group gap="xs">
              <Badge color={selected?.isRunning ? 'ptbSuccess' : 'gray'} variant="filled">
                {selected?.isRunning ? 'Running' : 'Stopped'}
              </Badge>
              <Badge color="ptbInfo" variant="outline">
                {selected?.direction === 'down' ? 'Counting down' : 'Counting up'}
              </Badge>
              <Badge color="ptbSecondary" variant="outline">
                {selected?.name ?? selectedName}
              </Badge>
            </Group>
            {selected?.targetUtc && (
              <Text size="sm" c="dimmed">
                {new Date(selected.targetUtc).getTime() <= nowMs ? 'Ended' : 'Ends'} {formatTarget(selected.targetUtc)}
              </Text>
            )}
          </Stack>
        </Card>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Title order={5}>Setup</Title>
            <Text size="xs" c="dimmed">
              Choose the direction and starting value, then apply it to the overlay without starting the countdown. Enter seconds (90) or hh:mm:ss (00:01:30).
            </Text>
            <Group align="flex-end" wrap="wrap" gap="sm">
              <Select
                label="Direction"
                data={[
                  { value: 'up', label: 'Count up' },
                  { value: 'down', label: 'Count down' },
                ]}
                value={direction}
                onChange={(v) => v && setDirectionOverride(v)}
                w={{ base: '100%', sm: 160 }}
              />
              <TextInput
                label="Starting time"
                value={startingTime}
                onChange={(e) => setStartingTime(e.currentTarget.value)}
                w={{ base: '100%', sm: 200 }}
              />
              <Button
                color="ptbInfo"
                leftSection={<Save size={14} />}
                loading={configureMutation.isPending}
                onClick={() => configureMutation.mutate()}
              >
                Apply (don&apos;t start)
              </Button>
            </Group>
          </Stack>
        </Card>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Title order={5}>Count down to a date and time</Title>
            <Text size="xs" c="dimmed">
              Starts right away and reaches zero at the time you choose, in this device&apos;s time zone. It keeps going if the bot restarts.
            </Text>
            <Group align="flex-end" wrap="wrap" gap="sm">
              <TextInput
                label="Date and time"
                type="datetime-local"
                value={targetTime}
                onChange={(e) => setTargetTime(e.currentTarget.value)}
                w={{ base: '100%', sm: 240 }}
              />
              <Button
                color="ptbSuccess"
                leftSection={<CalendarClock size={14} />}
                disabled={!targetTime}
                loading={countDownToMutation.isPending}
                onClick={() => countDownToMutation.mutate(new Date(targetTime))}
              >
                Start countdown
              </Button>
            </Group>
          </Stack>
        </Card>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Title order={5}>Playback</Title>
            <Group gap="sm" wrap="wrap">
              <Button
                color="ptbSuccess"
                leftSection={<Play size={14} />}
                disabled={selected?.isRunning || actionMutation.isPending}
                onClick={() => actionMutation.mutate(() => startStreamTimer(activeTimerName, direction))}
              >
                Start
              </Button>
              <Button
                color="ptbError"
                leftSection={<Square size={14} />}
                disabled={!selected?.isRunning || actionMutation.isPending}
                onClick={() => actionMutation.mutate(() => stopStreamTimer(activeTimerName))}
              >
                Stop
              </Button>
              <Button
                variant="outline"
                color="ptbWarning"
                leftSection={<RotateCcw size={14} />}
                disabled={actionMutation.isPending}
                onClick={() => actionMutation.mutate(() => resetStreamTimer(activeTimerName))}
              >
                Reset to zero
              </Button>
            </Group>
          </Stack>
        </Card>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Title order={5}>Adjust Time</Title>
            <Text size="xs" c="dimmed">
              Enter seconds (90) or hh:mm:ss (00:01:30).
            </Text>
            <Group align="flex-end" wrap="wrap" gap="sm">
              <TextInput
                label="Amount"
                value={amount}
                onChange={(e) => setAmount(e.currentTarget.value)}
                w={{ base: '100%', sm: 180 }}
              />
              <Button
                leftSection={<Plus size={14} />}
                disabled={actionMutation.isPending}
                onClick={() => actionMutation.mutate(() => adjustStreamTimer(activeTimerName, 'add', { amount }))}
              >
                Add
              </Button>
              <Button
                color="ptbSecondary"
                leftSection={<Minus size={14} />}
                disabled={actionMutation.isPending}
                onClick={() => actionMutation.mutate(() => adjustStreamTimer(activeTimerName, 'remove', { amount }))}
              >
                Remove
              </Button>
              <Button
                variant="outline"
                color="ptbInfo"
                leftSection={<Pencil size={14} />}
                disabled={actionMutation.isPending}
                onClick={() => actionMutation.mutate(() => adjustStreamTimer(activeTimerName, 'set', { amount }))}
              >
                Set to
              </Button>
            </Group>

            <Divider color="var(--ptb-divider)" />
            <Text size="xs" fw={600}>
              Quick adjust
            </Text>
            <Group gap="xs" wrap="wrap">
              {QUICK_AMOUNTS.map((q) => (
                <Button
                  key={`add-${q.label}`}
                  size="compact-xs"
                  variant="outline"
                  disabled={actionMutation.isPending}
                  onClick={() => actionMutation.mutate(() => adjustStreamTimer(activeTimerName, 'add', { seconds: q.seconds }))}
                >
                  +{q.label}
                </Button>
              ))}
              {QUICK_AMOUNTS.map((q) => (
                <Button
                  key={`rem-${q.label}`}
                  size="compact-xs"
                  variant="outline"
                  color="ptbSecondary"
                  disabled={actionMutation.isPending}
                  onClick={() => actionMutation.mutate(() => adjustStreamTimer(activeTimerName, 'remove', { seconds: q.seconds }))}
                >
                  -{q.label}
                </Button>
              ))}
            </Group>
          </Stack>
        </Card>
      </Stack>

      <EditorModal
        opened={newTimerOpen}
        title="Create New Timer"
        size="md"
        pending={createMutation.isPending}
        submitLabel="Create"
        validationError={!newTimerName.trim() ? 'A timer name is required.' : null}
        onClose={() => setNewTimerOpen(false)}
        onSubmit={() => createMutation.mutate(newTimerName.trim())}
      >
        <Stack gap="md">
          <TextInput
            label="Timer Name"
            placeholder="e.g. Subathon, Break, Speedrun"
            value={newTimerName}
            onChange={(e) => setNewTimerName(e.currentTarget.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && newTimerName.trim() && !createMutation.isPending) {
                createMutation.mutate(newTimerName.trim());
              }
            }}
          />
        </Stack>
      </EditorModal>

      <ConfirmDialog
        opened={confirmDeleteOpen}
        title="Delete Timer"
        message={<>Are you sure you want to delete <strong>{activeTimerName}</strong>? Any overlays using this timer will no longer update.</>}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => deleteMutation.mutate(activeTimerName)}
        onClose={() => setConfirmDeleteOpen(false)}
      />
    </Container>
  );
}
