import {
  Accordion,
  ActionIcon,
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Divider,
  Grid,
  Group,
  Modal,
  NumberInput,
  Skeleton,
  Stack,
  Table,
  Text,
  Textarea,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertCircle,
  Copy,
  Disc3,
  ExternalLink,
  Eye,
  EyeOff,
  Lock,
  Pencil,
  Play,
  Plus,
  RotateCw,
  Save,
  Shuffle,
  Trash2,
  Users,
} from 'lucide-react';
import { useState } from 'react';
import {
  createWheel,
  deleteWheel,
  fetchWheelsState,
  hideOverlayWheel,
  showPreviewWheel,
  showSavedWheel,
  spinOverlayWheel,
  triggerViewerWheelAction,
  updateWheel,
  type SaveWheelSlicePayload,
  type WheelDto,
} from '../../../api/liveToolsApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';

export function WheelSpinPage() {
  return (
    <AdminAccessGuard>
      <WheelSpinContent />
    </AdminAccessGuard>
  );
}

function WheelSpinContent() {
  const queryClient = useQueryClient();
  const [editingId, setEditingId] = useState<string | null>(null);
  const [name, setName] = useState('');
  const [winningMessage, setWinningMessage] = useState('');
  const [slices, setSlices] = useState<SaveWheelSlicePayload[]>([]);
  const [sliceLabel, setSliceLabel] = useState('');
  const [sliceWeight, setSliceWeight] = useState<number>(1);
  const [bulkText, setBulkText] = useState('');
  const [confirmDelete, setConfirmDelete] = useState<WheelDto | null>(null);

  const query = useQuery({
    queryKey: ['wheels-state'],
    queryFn: ({ signal }) => fetchWheelsState(signal),
  });

  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['wheels-state'] });

  const resetForm = () => {
    setEditingId(null);
    setName('');
    setWinningMessage('');
    setSlices([]);
    setSliceLabel('');
    setSliceWeight(1);
    setBulkText('');
  };

  const saveMutation = useMutation({
    mutationFn: () => {
      const payload = { name: name.trim(), winningMessage: winningMessage.trim(), properties: slices };
      return editingId ? updateWheel(editingId, payload) : createWheel(payload);
    },
    onSuccess: () => {
      notifications.show({ title: 'Wheel Saved', message: `Saved wheel '${name.trim()}'.`, color: 'ptbSuccess' });
      resetForm();
      invalidate();
    },
    onError: (err) => {
      notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteWheel(id),
    onSuccess: () => {
      setConfirmDelete(null);
      notifications.show({ title: 'Wheel Deleted', message: 'Wheel removed.', color: 'ptbInfo' });
      invalidate();
    },
    onError: (err) => {
      notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
    },
  });

  const overlayMutation = useMutation({
    mutationFn: async (fn: () => Promise<void>) => fn(),
    onError: (err) => {
      notifications.show({ title: 'Overlay Action Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
    },
  });

  if (query.isLoading) {
    return (
      <Container fluid py="md">
        <Skeleton height={320} />
      </Container>
    );
  }

  if (query.isError || !query.data) {
    return (
      <Container fluid py="md">
        <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load Wheel Spins">
          {query.error instanceof Error ? query.error.message : 'Unexpected error'}
        </Alert>
      </Container>
    );
  }

  const data = query.data;
  const enabled = data.featureEnabled;
  const fullOverlayUrl = `${window.location.origin}${data.overlayUrl}`;

  const addSingleSlice = () => {
    if (!sliceLabel.trim()) return;
    setSlices((prev) => [...prev, { label: sliceLabel.trim(), weight: Math.max(0.1, sliceWeight || 1) }]);
    setSliceLabel('');
    setSliceWeight(1);
  };

  const addBulkSlices = () => {
    const added = bulkText
      .split('\n')
      .map((line) => line.trim())
      .filter(Boolean)
      .map((label) => ({ label, weight: 1 }));
    if (added.length > 0) {
      setSlices((prev) => [...prev, ...added]);
      setBulkText('');
    }
  };

  const shuffleSlices = () => {
    setSlices((prev) => {
      const next = [...prev];
      for (let i = next.length - 1; i > 0; i -= 1) {
        const j = Math.floor(Math.random() * (i + 1));
        [next[i], next[j]] = [next[j], next[i]];
      }
      return next;
    });
  };

  const loadForEdit = (w: WheelDto) => {
    setEditingId(w.id);
    setName(w.name);
    setWinningMessage(w.winningMessage);
    setSlices(w.properties.map((p) => ({ id: p.id, label: p.label, weight: p.weight })));
  };

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-start" wrap="wrap" gap="sm">
          <Stack gap={2}>
            <Group gap="xs">
              <Disc3 size={26} color="var(--ptb-primary)" />
              <Title order={2}>Wheel Spins</Title>
              <Badge color="ptbPrimary" variant="light">
                {data.wheels.length} {data.wheels.length === 1 ? 'Wheel' : 'Wheels'}
              </Badge>
            </Group>
            <Text size="xs" c="dimmed">
              Manage interactive prize wheels and live viewer name wheels displayed on your stream overlay.
            </Text>
          </Stack>
          <Group gap="xs" wrap="wrap">
            <Button
              component="a"
              href={data.overlayUrl}
              target="_blank"
              rel="noreferrer"
              size="xs"
              variant="outline"
              leftSection={<ExternalLink size={14} />}
            >
              Open Overlay
            </Button>
            <Button
              size="xs"
              variant="outline"
              leftSection={<Copy size={14} />}
              onClick={async () => {
                try {
                  await navigator.clipboard.writeText(fullOverlayUrl);
                  notifications.show({ title: 'Copied', message: 'OBS URL copied to clipboard.', color: 'ptbInfo' });
                } catch {
                  notifications.show({ title: 'OBS URL', message: fullOverlayUrl, color: 'ptbInfo' });
                }
              }}
            >
              Copy OBS URL
            </Button>
          </Group>
        </Group>

        {!enabled && (
          <Alert color="ptbWarning">
            Wheel Spin is currently disabled. Controls are inactive until the feature is enabled in Bot Settings.
          </Alert>
        )}

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="xs">
            <Group gap="xs">
              <Users size={18} color="var(--ptb-primary)" />
              <Title order={5}>Viewer Name Wheel Controls</Title>
            </Group>
            <Text size="xs" c="dimmed">
              Allows viewers to enter in chat while open, then displays and spins the viewer roster live on stream.
            </Text>
            <Group gap="xs" wrap="wrap" pt={4}>
              <Button size="xs" disabled={!enabled} onClick={() => overlayMutation.mutate(() => triggerViewerWheelAction('open'))}>
                Open Viewer Wheel
              </Button>
              <Button size="xs" color="ptbSuccess" leftSection={<Eye size={14} />} disabled={!enabled} onClick={() => overlayMutation.mutate(() => triggerViewerWheelAction('show'))}>
                Show Viewer Wheel
              </Button>
              <Button size="xs" color="ptbInfo" leftSection={<RotateCw size={14} />} disabled={!enabled} onClick={() => overlayMutation.mutate(() => triggerViewerWheelAction('spin'))}>
                Spin Viewer Wheel
              </Button>
              <Button size="xs" color="ptbWarning" leftSection={<Lock size={14} />} disabled={!enabled} onClick={() => overlayMutation.mutate(() => triggerViewerWheelAction('close'))}>
                Close Viewer Wheel
              </Button>
              <Button size="xs" color="ptbError" leftSection={<EyeOff size={14} />} disabled={!enabled} onClick={() => overlayMutation.mutate(hideOverlayWheel)}>
                Hide Overlay Wheel
              </Button>
            </Group>
          </Stack>
        </Card>

        <Grid gap="md">
          <Grid.Col span={{ base: 12, lg: 7 }}>
            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Title order={5}>Saved Wheels</Title>
                {data.wheels.length === 0 ? (
                  <Text size="sm" c="dimmed">
                    No wheels yet. Create one on the right with a name, winning message, and slices.
                  </Text>
                ) : (
                  <Table.ScrollContainer minWidth={480}>
                    <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                      <Table.Thead>
                        <Table.Tr>
                          <Table.Th>ID</Table.Th>
                          <Table.Th>Name</Table.Th>
                          <Table.Th>Slices</Table.Th>
                          <Table.Th ta="right">Actions</Table.Th>
                        </Table.Tr>
                      </Table.Thead>
                      <Table.Tbody>
                        {data.wheels.map((w) => (
                          <Table.Tr key={w.id}>
                            <Table.Td>
                              <Text size="10px" ff="monospace" c="dimmed">{w.id}</Text>
                            </Table.Td>
                            <Table.Td>
                              <Text size="xs" fw={600}>{w.name}</Text>
                              {w.winningMessage && <Text size="10px" c="dimmed">{w.winningMessage}</Text>}
                            </Table.Td>
                            <Table.Td>
                              <Badge size="xs" variant="light">
                                {w.properties.length} {w.properties.length === 1 ? 'slice' : 'slices'}
                              </Badge>
                            </Table.Td>
                            <Table.Td>
                              <Group gap={4} justify="flex-end" wrap="nowrap">
                                <Tooltip label="Show on Overlay">
                                  <ActionIcon
                                    size="sm"
                                    variant="subtle"
                                    color="ptbPrimary"
                                    disabled={!enabled}
                                    onClick={() => overlayMutation.mutate(() => showSavedWheel(w.id))}
                                    aria-label={`Show ${w.name}`}
                                  >
                                    <Eye size={14} />
                                  </ActionIcon>
                                </Tooltip>
                                <Tooltip label="Spin on Overlay">
                                  <ActionIcon
                                    size="sm"
                                    variant="subtle"
                                    color="ptbSuccess"
                                    disabled={!enabled}
                                    onClick={() => overlayMutation.mutate(spinOverlayWheel)}
                                    aria-label={`Spin ${w.name}`}
                                  >
                                    <Play size={14} />
                                  </ActionIcon>
                                </Tooltip>
                                <Tooltip label="Edit Wheel">
                                  <ActionIcon size="sm" variant="subtle" onClick={() => loadForEdit(w)} aria-label={`Edit ${w.name}`}>
                                    <Pencil size={14} />
                                  </ActionIcon>
                                </Tooltip>
                                <Tooltip label="Delete Wheel">
                                  <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => setConfirmDelete(w)} aria-label={`Delete ${w.name}`}>
                                    <Trash2 size={14} />
                                  </ActionIcon>
                                </Tooltip>
                              </Group>
                            </Table.Td>
                          </Table.Tr>
                        ))}
                      </Table.Tbody>
                    </Table>
                  </Table.ScrollContainer>
                )}
              </Stack>
            </Card>
          </Grid.Col>

          <Grid.Col span={{ base: 12, lg: 5 }}>
            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Group justify="space-between" align="center">
                  <Title order={5}>{editingId ? `Editing: ${name}` : 'Create Wheel'}</Title>
                  {editingId && (
                    <Button size="compact-xs" variant="subtle" onClick={resetForm}>
                      New Wheel
                    </Button>
                  )}
                </Group>

                <TextInput label="Wheel Name" required value={name} onChange={(e) => setName(e.currentTarget.value)} />
                <TextInput
                  label="Winning Message"
                  required
                  description="Supports {WheelSpinResult} placeholder."
                  value={winningMessage}
                  onChange={(e) => setWinningMessage(e.currentTarget.value)}
                />

                <Group gap="xs" wrap="wrap">
                  <Button
                    size="compact-xs"
                    variant="outline"
                    leftSection={<Eye size={12} />}
                    disabled={!enabled}
                    onClick={() =>
                      overlayMutation.mutate(() =>
                        showPreviewWheel({ name, winningMessage, properties: slices })
                      )
                    }
                  >
                    Show
                  </Button>
                  <Button size="compact-xs" variant="outline" color="ptbSuccess" leftSection={<Play size={12} />} disabled={!enabled} onClick={() => overlayMutation.mutate(spinOverlayWheel)}>
                    Spin
                  </Button>
                  <Button size="compact-xs" variant="outline" leftSection={<Shuffle size={12} />} onClick={shuffleSlices}>
                    Shuffle
                  </Button>
                  <Button size="compact-xs" variant="outline" color="ptbError" leftSection={<EyeOff size={12} />} disabled={!enabled} onClick={() => overlayMutation.mutate(hideOverlayWheel)}>
                    Hide
                  </Button>
                </Group>

                <Divider color="var(--ptb-divider)" />
                <Text size="xs" fw={600}>Wheel Slices ({slices.length})</Text>

                <Group align="flex-end" gap="xs" wrap="nowrap">
                  <TextInput
                    size="xs"
                    style={{ flex: 1 }}
                    label="Slice Label"
                    value={sliceLabel}
                    onChange={(e) => setSliceLabel(e.currentTarget.value)}
                    onKeyDown={(e) => {
                      if (e.key === 'Enter') {
                        e.preventDefault();
                        addSingleSlice();
                      }
                    }}
                  />
                  <NumberInput
                    size="xs"
                    label="Weight"
                    min={1}
                    value={sliceWeight}
                    onChange={(v) => setSliceWeight(typeof v === 'number' ? v : 1)}
                    w={80}
                  />
                  <ActionIcon variant="filled" size="md" onClick={addSingleSlice} aria-label="Add slice">
                    <Plus size={14} />
                  </ActionIcon>
                </Group>

                <Accordion variant="contained">
                  <Accordion.Item value="bulk">
                    <Accordion.Control>
                      <Text size="xs">Bulk Add Slices</Text>
                    </Accordion.Control>
                    <Accordion.Panel>
                      <Stack gap="xs">
                        <Textarea
                          size="xs"
                          minRows={3}
                          placeholder="One slice label per line"
                          value={bulkText}
                          onChange={(e) => setBulkText(e.currentTarget.value)}
                        />
                        <Button size="xs" onClick={addBulkSlices} disabled={!bulkText.trim()}>
                          Add Slices
                        </Button>
                      </Stack>
                    </Accordion.Panel>
                  </Accordion.Item>
                </Accordion>

                {slices.length > 0 && (
                  <Table.ScrollContainer minWidth={260} mah={220} style={{ overflowY: 'auto' }}>
                    <Table striped verticalSpacing={4} className="ptb-table">
                      <Table.Thead>
                        <Table.Tr>
                          <Table.Th>Label</Table.Th>
                          <Table.Th>Weight</Table.Th>
                          <Table.Th ta="right" />
                        </Table.Tr>
                      </Table.Thead>
                      <Table.Tbody>
                        {slices.map((s, idx) => (
                          <Table.Tr key={`${s.label}-${idx}`}>
                            <Table.Td><Text size="xs">{s.label}</Text></Table.Td>
                            <Table.Td><Text size="xs">{s.weight}</Text></Table.Td>
                            <Table.Td ta="right">
                              <ActionIcon
                                size="xs"
                                variant="subtle"
                                color="ptbError"
                                onClick={() => setSlices((prev) => prev.filter((_, i) => i !== idx))}
                                aria-label={`Remove slice ${s.label}`}
                              >
                                <Trash2 size={12} />
                              </ActionIcon>
                            </Table.Td>
                          </Table.Tr>
                        ))}
                      </Table.Tbody>
                    </Table>
                  </Table.ScrollContainer>
                )}

                <Button
                  fullWidth
                  leftSection={<Save size={14} />}
                  loading={saveMutation.isPending}
                  disabled={!name.trim() || !winningMessage.trim()}
                  onClick={() => saveMutation.mutate()}
                >
                  Save Wheel
                </Button>
              </Stack>
            </Card>
          </Grid.Col>
        </Grid>
      </Stack>

      <Modal opened={Boolean(confirmDelete)} onClose={() => setConfirmDelete(null)} title="Delete Wheel" centered>
        {confirmDelete && (
          <Stack gap="md">
            <Text size="sm">
              Delete <strong>{confirmDelete.name}</strong>? Deleting cannot be undone.
            </Text>
            <Group justify="flex-end">
              <Button variant="default" onClick={() => setConfirmDelete(null)}>Cancel</Button>
              <Button color="ptbError" loading={deleteMutation.isPending} onClick={() => deleteMutation.mutate(confirmDelete.id)}>
                Delete
              </Button>
            </Group>
          </Stack>
        )}
      </Modal>
    </Container>
  );
}
