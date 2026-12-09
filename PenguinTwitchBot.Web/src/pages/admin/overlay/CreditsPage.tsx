import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Group,
  Modal,
  NumberInput,
  Select,
  Skeleton,
  Stack,
  Table,
  Tabs,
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
  Download,
  ExternalLink,
  Eye,
  EyeOff,
  Film,
  Flag,
  Pause,
  Play,
  Plus,
  RotateCcw,
  Save,
  Square,
  Trash2,
  Upload,
} from 'lucide-react';
import { useState } from 'react';
import {
  addManualCreditEvent,
  cloneCreditProfile,
  cloneCreditTheme,
  controlCreditsRoll,
  createCreditsCheckpoint,
  deleteCreditEvent,
  deleteCreditProfile,
  deleteCreditTheme,
  fetchCreditEvents,
  fetchCreditsAdminState,
  importCreditProfile,
  resetCreditTheme,
  saveCreditProfile,
  saveCreditsRetention,
  saveCreditTheme,
  setCreditEventHidden,
} from '../../../api/overlayApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';

export function CreditsPage() {
  return (
    <AdminAccessGuard>
      <CreditsContent />
    </AdminAccessGuard>
  );
}

function CreditsContent() {
  const queryClient = useQueryClient();
  const [selectedProfileId, setSelectedProfileId] = useState<string | null>(null);
  const [selectedThemeId, setSelectedThemeId] = useState<string | null>(null);
  const [profileJsonDraft, setProfileJsonDraft] = useState<{ id: string; rev: number; value: string } | null>(null);
  const [themeJsonDraft, setThemeJsonDraft] = useState<{ id: string; rev: number; value: string } | null>(null);
  const [retentionDraft, setRetentionDraft] = useState<number | null>(null);
  const [eventHours, setEventHours] = useState(24);
  const [manualUser, setManualUser] = useState('');
  const [manualDetail, setManualDetail] = useState('');
  const [manualAmount, setManualAmount] = useState(0);
  const [importOpen, setImportOpen] = useState(false);
  const [importJson, setImportJson] = useState('');

  const stateQuery = useQuery({
    queryKey: ['credits-admin-state'],
    queryFn: ({ signal }) => fetchCreditsAdminState(signal),
  });

  const eventsQuery = useQuery({
    queryKey: ['credits-admin-events', eventHours],
    queryFn: ({ signal }) => fetchCreditEvents(eventHours, signal),
  });

  const invalidateState = () => void queryClient.invalidateQueries({ queryKey: ['credits-admin-state'] });
  const invalidateEvents = () => void queryClient.invalidateQueries({ queryKey: ['credits-admin-events'] });

  const runSafe = async (title: string, fn: () => Promise<void>) => {
    try {
      await fn();
    } catch (err) {
      notifications.show({
        title,
        message: err instanceof Error ? err.message : 'Unexpected error',
        color: 'ptbError',
      });
    }
  };

  const controlMutation = useMutation({
    mutationFn: ({ action, profileName, sampleMode }: { action: 'play' | 'stop' | 'toggle-pause' | 'restart'; profileName?: string; sampleMode?: string }) =>
      controlCreditsRoll(action, { profileName, sampleMode }),
    onSuccess: (_d, v) => notifications.show({ title: 'Credits', message: `Sent ${v.action} command to overlay.`, color: 'ptbSuccess' }),
    onError: (err) => notifications.show({ title: 'Action Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const saveProfileMutation = useMutation({
    mutationFn: ({ id, name, themeId, isDefault, json }: { id: string; rev?: number; name: string; themeId?: string | null; isDefault: boolean; json: string }) =>
      saveCreditProfile(id, { name, themeId, isDefault, config: JSON.parse(json) as Record<string, unknown> }),
    onSuccess: (_saved, vars) => {
      setProfileJsonDraft((prev) => (prev && prev.id === vars.id && prev.rev === vars.rev ? null : prev));
      notifications.show({ title: 'Saved', message: 'Credits profile saved.', color: 'ptbSuccess' });
      invalidateState();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Invalid JSON or save error.', color: 'ptbError' }),
  });

  const saveThemeMutation = useMutation({
    mutationFn: ({ id, name, description, json }: { id: string; rev?: number; name: string; description?: string | null; json: string }) =>
      saveCreditTheme(id, { name, description, config: JSON.parse(json) as Record<string, unknown> }),
    onSuccess: (_saved, vars) => {
      setThemeJsonDraft((prev) => (prev && prev.id === vars.id && prev.rev === vars.rev ? null : prev));
      notifications.show({ title: 'Saved', message: 'Credits theme saved.', color: 'ptbSuccess' });
      invalidateState();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Invalid JSON or save error.', color: 'ptbError' }),
  });

  const addEventMutation = useMutation({
    mutationFn: () =>
      addManualCreditEvent({
        username: manualUser.trim(),
        displayName: manualUser.trim(),
        amount: manualAmount,
        detail: manualDetail.trim() || null,
        eventType: 'manual',
      }),
    onSuccess: () => {
      setManualUser('');
      setManualDetail('');
      setManualAmount(0);
      notifications.show({ title: 'Added', message: 'Manual credit entry added.', color: 'ptbSuccess' });
      invalidateEvents();
    },
    onError: (err) => notifications.show({ title: 'Add Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const importMutation = useMutation({
    mutationFn: () => importCreditProfile(importJson),
    onSuccess: (created) => {
      setImportOpen(false);
      setImportJson('');
      setSelectedProfileId(created.id);
      notifications.show({ title: 'Imported', message: `Imported profile '${created.name}'.`, color: 'ptbSuccess' });
      invalidateState();
    },
    onError: (err) => notifications.show({ title: 'Import Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  if (stateQuery.isLoading) {
    return (
      <Container size="xl" py="md">
        <Skeleton height={340} />
      </Container>
    );
  }

  if (stateQuery.isError || !stateQuery.data) {
    return (
      <Container size="xl" py="md">
        <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load Stream Credits">
          {stateQuery.error instanceof Error ? stateQuery.error.message : 'Unexpected error'}
        </Alert>
      </Container>
    );
  }

  const data = stateQuery.data;
  const activeProfile =
    data.profiles.find((p) => p.id === selectedProfileId) ??
    data.profiles.find((p) => p.isDefault) ??
    data.profiles[0] ??
    null;
  const activeTheme = data.themes.find((t) => t.id === selectedThemeId) ?? data.themes[0] ?? null;

  const overlayUrl = activeProfile
    ? `${window.location.origin}/credits.html?profile=${encodeURIComponent(activeProfile.name)}&key=${encodeURIComponent(data.overlayKey)}`
    : '';

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="center" wrap="wrap" gap="sm">
          <Group gap="xs">
            <Film size={26} color="var(--ptb-primary)" />
            <Title order={2}>Stream Credits</Title>
          </Group>
          <Group gap="xs" wrap="wrap">
            {activeProfile && (
              <>
                <Button size="xs" color="ptbSuccess" leftSection={<Play size={14} />} onClick={() => controlMutation.mutate({ action: 'play', profileName: activeProfile.name })}>
                  Roll Credits
                </Button>
                <Button size="xs" variant="outline" leftSection={<Play size={14} />} onClick={() => controlMutation.mutate({ action: 'play', profileName: activeProfile.name, sampleMode: 'fake' })}>
                  Test Sample Roll
                </Button>
                <Button size="xs" variant="outline" leftSection={<Pause size={14} />} onClick={() => controlMutation.mutate({ action: 'toggle-pause', profileName: activeProfile.name })}>
                  Pause / Resume
                </Button>
                <Button size="xs" variant="outline" color="ptbError" leftSection={<Square size={14} />} onClick={() => controlMutation.mutate({ action: 'stop', profileName: activeProfile.name })}>
                  Stop
                </Button>
                <Button
                  size="xs"
                  variant="outline"
                  leftSection={<Copy size={14} />}
                  onClick={async () => {
                    await navigator.clipboard.writeText(overlayUrl);
                    notifications.show({ title: 'Copied', message: 'Credits OBS URL copied.', color: 'ptbInfo' });
                  }}
                >
                  Copy OBS URL
                </Button>
                <Button component="a" href={overlayUrl} target="_blank" rel="noreferrer" size="xs" variant="outline" leftSection={<ExternalLink size={14} />}>
                  Open Overlay
                </Button>
              </>
            )}
          </Group>
        </Group>

        <Tabs defaultValue="profiles">
          <Tabs.List>
            <Tabs.Tab value="profiles">Profiles ({data.profiles.length})</Tabs.Tab>
            <Tabs.Tab value="themes">Themes ({data.themes.length})</Tabs.Tab>
            <Tabs.Tab value="events">Events & Manual Entries</Tabs.Tab>
            <Tabs.Tab value="sessions">Sessions & Retention</Tabs.Tab>
          </Tabs.List>

          <Tabs.Panel value="profiles" pt="md">
            <Stack gap="md">
              <Card withBorder className="ptb-surface" padding="md">
                <Stack gap="sm">
                  <Group align="flex-end" wrap="wrap" gap="sm">
                    <Select
                      label="Profile"
                      data={data.profiles.map((p) => ({ value: p.id, label: `${p.name}${p.isDefault ? ' (Default)' : ''}` }))}
                      value={activeProfile?.id ?? null}
                      onChange={(v) => {
                        setSelectedProfileId(v);
                        setProfileJsonDraft(null);
                      }}
                      w={240}
                    />
                    <Button size="xs" variant="outline" leftSection={<Upload size={14} />} onClick={() => setImportOpen(true)}>
                      Import JSON
                    </Button>
                    {activeProfile && (
                      <>
                        <Button
                          size="xs"
                          variant="outline"
                          component="a"
                          href={`/api/credits/export/profile/${activeProfile.id}`}
                          target="_blank"
                          leftSection={<Download size={14} />}
                        >
                          Export JSON
                        </Button>
                        <Button
                          size="xs"
                          variant="outline"
                          onClick={() =>
                            void runSafe('Clone Failed', async () => {
                              const cloned = await cloneCreditProfile(activeProfile.id, `${activeProfile.name} (Copy)`);
                              setSelectedProfileId(cloned.id);
                              invalidateState();
                            })
                          }
                        >
                          Clone
                        </Button>
                        {!activeProfile.isDefault && (
                          <Button
                            size="xs"
                            variant="outline"
                            color="ptbWarning"
                            loading={saveProfileMutation.isPending}
                            onClick={() => {
                              const currentDraft = profileJsonDraft?.id === activeProfile.id ? profileJsonDraft : null;
                              saveProfileMutation.mutate({
                                id: activeProfile.id,
                                rev: currentDraft?.rev,
                                name: activeProfile.name,
                                themeId: activeProfile.themeId,
                                isDefault: true,
                                json: currentDraft?.value ?? JSON.stringify(activeProfile.config, null, 2),
                              });
                            }}
                          >
                            Set Default
                          </Button>
                        )}
                        {!activeProfile.isDefault && (
                          <Button
                            size="xs"
                            color="ptbError"
                            variant="outline"
                            onClick={() =>
                              void runSafe('Delete Failed', async () => {
                                await deleteCreditProfile(activeProfile.id);
                                setSelectedProfileId(null);
                                setProfileJsonDraft(null);
                                invalidateState();
                              })
                            }
                          >
                            Delete
                          </Button>
                        )}
                      </>
                    )}
                  </Group>

                  {activeProfile && (
                    <>
                      <Select
                        label="Assigned Theme"
                        data={data.themes.map((t) => ({ value: t.id, label: t.name }))}
                        value={activeProfile.themeId ?? null}
                        onChange={(themeId) => {
                          const currentDraft = profileJsonDraft?.id === activeProfile.id ? profileJsonDraft : null;
                          saveProfileMutation.mutate({
                            id: activeProfile.id,
                            rev: currentDraft?.rev,
                            name: activeProfile.name,
                            themeId,
                            isDefault: activeProfile.isDefault,
                            json: currentDraft?.value ?? JSON.stringify(activeProfile.config, null, 2),
                          });
                        }}
                        w={260}
                      />
                      <Textarea
                        label="Profile Configuration (JSON)"
                        minRows={12}
                        autosize
                        maxRows={24}
                        styles={{ input: { fontFamily: 'monospace', fontSize: 12 } }}
                        value={
                          profileJsonDraft?.id === activeProfile.id
                            ? profileJsonDraft.value
                            : JSON.stringify(activeProfile.config, null, 2)
                        }
                        onChange={(e) => {
                          const nextVal = e.currentTarget.value;
                          setProfileJsonDraft((prev) => ({
                            id: activeProfile.id,
                            rev: prev && prev.id === activeProfile.id ? prev.rev + 1 : 1,
                            value: nextVal,
                          }));
                        }}
                      />
                      <Group>
                        <Button
                          leftSection={<Save size={14} />}
                          loading={saveProfileMutation.isPending}
                          onClick={() => {
                            const currentDraft = profileJsonDraft?.id === activeProfile.id ? profileJsonDraft : null;
                            saveProfileMutation.mutate({
                              id: activeProfile.id,
                              rev: currentDraft?.rev,
                              name: activeProfile.name,
                              themeId: activeProfile.themeId,
                              isDefault: activeProfile.isDefault,
                              json: currentDraft?.value ?? JSON.stringify(activeProfile.config, null, 2),
                            });
                          }}
                        >
                          Save Profile
                        </Button>
                      </Group>
                    </>
                  )}
                </Stack>
              </Card>
            </Stack>
          </Tabs.Panel>

          <Tabs.Panel value="themes" pt="md">
            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Group align="flex-end" wrap="wrap" gap="sm">
                  <Select
                    label="Theme"
                    data={data.themes.map((t) => ({ value: t.id, label: `${t.name}${t.isBuiltIn ? ' (Built-in)' : ''}` }))}
                    value={activeTheme?.id ?? null}
                    onChange={(v) => {
                      setSelectedThemeId(v);
                      setThemeJsonDraft(null);
                    }}
                    w={260}
                  />
                  {activeTheme && (
                    <>
                      <Button
                        size="xs"
                        variant="outline"
                        onClick={() =>
                          void runSafe('Clone Failed', async () => {
                            const cloned = await cloneCreditTheme(activeTheme.id, `${activeTheme.name} (Copy)`);
                            setSelectedThemeId(cloned.id);
                            invalidateState();
                          })
                        }
                      >
                        Clone
                      </Button>
                      {activeTheme.isBuiltIn ? (
                        <Button
                          size="xs"
                          variant="outline"
                          color="ptbWarning"
                          leftSection={<RotateCcw size={14} />}
                          onClick={() =>
                            void runSafe('Reset Failed', async () => {
                              await resetCreditTheme(activeTheme.id);
                              setThemeJsonDraft(null);
                              invalidateState();
                            })
                          }
                        >
                          Reset Built-in
                        </Button>
                      ) : (
                        <Button
                          size="xs"
                          variant="outline"
                          color="ptbError"
                          onClick={() =>
                            void runSafe('Delete Failed', async () => {
                              await deleteCreditTheme(activeTheme.id);
                              setSelectedThemeId(null);
                              invalidateState();
                            })
                          }
                        >
                          Delete
                        </Button>
                      )}
                    </>
                  )}
                </Group>

                {activeTheme && (
                  <>
                    <Textarea
                      label="Theme Configuration (JSON)"
                      minRows={12}
                      autosize
                      maxRows={24}
                      styles={{ input: { fontFamily: 'monospace', fontSize: 12 } }}
                      value={
                        themeJsonDraft?.id === activeTheme.id
                          ? themeJsonDraft.value
                          : JSON.stringify(activeTheme.config, null, 2)
                      }
                      onChange={(e) => {
                        const nextVal = e.currentTarget.value;
                        setThemeJsonDraft((prev) => ({
                          id: activeTheme.id,
                          rev: prev && prev.id === activeTheme.id ? prev.rev + 1 : 1,
                          value: nextVal,
                        }));
                      }}
                    />
                    <Group>
                      <Button
                        leftSection={<Save size={14} />}
                        loading={saveThemeMutation.isPending}
                        onClick={() => {
                          const currentDraft = themeJsonDraft?.id === activeTheme.id ? themeJsonDraft : null;
                          saveThemeMutation.mutate({
                            id: activeTheme.id,
                            rev: currentDraft?.rev,
                            name: activeTheme.name,
                            description: activeTheme.description,
                            json: currentDraft?.value ?? JSON.stringify(activeTheme.config, null, 2),
                          });
                        }}
                      >
                        Save Theme
                      </Button>
                    </Group>
                  </>
                )}
              </Stack>
            </Card>
          </Tabs.Panel>

          <Tabs.Panel value="events" pt="md">
            <Stack gap="md">
              <Card withBorder className="ptb-surface" padding="md">
                <Stack gap="sm">
                  <Title order={5}>Add Manual Entry</Title>
                  <Group align="flex-end" wrap="wrap" gap="sm">
                    <TextInput size="xs" label="Username" value={manualUser} onChange={(e) => setManualUser(e.currentTarget.value)} />
                    <TextInput size="xs" label="Detail / Role" value={manualDetail} onChange={(e) => setManualDetail(e.currentTarget.value)} />
                    <NumberInput size="xs" label="Amount" value={manualAmount} onChange={(v) => setManualAmount(typeof v === 'number' ? v : 0)} w={110} />
                    <Button size="xs" leftSection={<Plus size={14} />} loading={addEventMutation.isPending} disabled={!manualUser.trim()} onClick={() => addEventMutation.mutate()}>
                      Add Entry
                    </Button>
                  </Group>
                </Stack>
              </Card>

              <Card withBorder className="ptb-surface" padding="md">
                <Stack gap="sm">
                  <Group justify="space-between" align="center">
                    <Title order={5}>Recorded Events</Title>
                    <Select
                      size="xs"
                      data={[
                        { value: '6', label: 'Last 6 hours' },
                        { value: '24', label: 'Last 24 hours' },
                        { value: '168', label: 'Last 7 days' },
                      ]}
                      value={String(eventHours)}
                      onChange={(v) => v && setEventHours(Number(v))}
                      w={150}
                    />
                  </Group>

                  {eventsQuery.isLoading ? (
                    <Skeleton height={160} />
                  ) : eventsQuery.isError ? (
                    <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load credit events">
                      <Group justify="space-between" align="center" wrap="wrap" gap="xs">
                        <Text size="xs">
                          {eventsQuery.error instanceof Error ? eventsQuery.error.message : 'Unexpected error'}
                        </Text>
                        <Button size="compact-xs" variant="outline" onClick={() => void eventsQuery.refetch()}>
                          Retry
                        </Button>
                      </Group>
                    </Alert>
                  ) : (eventsQuery.data ?? []).length === 0 ? (
                    <Text size="sm" c="dimmed">No credit events in this time window.</Text>
                  ) : (
                    <Table.ScrollContainer minWidth={560}>
                      <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                        <Table.Thead>
                          <Table.Tr>
                            <Table.Th>Type</Table.Th>
                            <Table.Th>User</Table.Th>
                            <Table.Th>Detail</Table.Th>
                            <Table.Th>Time</Table.Th>
                            <Table.Th ta="right">Actions</Table.Th>
                          </Table.Tr>
                        </Table.Thead>
                        <Table.Tbody>
                          {(eventsQuery.data ?? []).map((ev) => (
                            <Table.Tr key={ev.id} style={{ opacity: ev.isHidden ? 0.5 : 1 }}>
                              <Table.Td><Badge size="xs" variant="light">{ev.eventType}</Badge></Table.Td>
                              <Table.Td><Text size="xs" fw={600}>{ev.displayName || ev.username}</Text></Table.Td>
                              <Table.Td><Text size="xs">{ev.detail || (ev.amount ? String(ev.amount) : '-')}</Text></Table.Td>
                              <Table.Td><Text size="xs" c="dimmed">{new Date(ev.occurredAtUtc).toLocaleString()}</Text></Table.Td>
                              <Table.Td ta="right">
                                <Group gap={4} justify="flex-end">
                                  <Tooltip label={ev.isHidden ? 'Show in credits' : 'Hide from credits'}>
                                    <ActionIcon
                                      size="sm"
                                      variant="subtle"
                                      onClick={() =>
                                        void runSafe('Update Failed', async () => {
                                          await setCreditEventHidden(ev.id, !ev.isHidden);
                                          invalidateEvents();
                                        })
                                      }
                                      aria-label={`Toggle visibility for ${ev.username}`}
                                    >
                                      {ev.isHidden ? <Eye size={14} /> : <EyeOff size={14} />}
                                    </ActionIcon>
                                  </Tooltip>
                                  <Tooltip label="Delete event">
                                    <ActionIcon
                                      size="sm"
                                      variant="subtle"
                                      color="ptbError"
                                      onClick={() =>
                                        void runSafe('Delete Failed', async () => {
                                          await deleteCreditEvent(ev.id);
                                          invalidateEvents();
                                        })
                                      }
                                      aria-label={`Delete event for ${ev.username}`}
                                    >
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
            </Stack>
          </Tabs.Panel>

          <Tabs.Panel value="sessions" pt="md">
            <Stack gap="md">
              <Card withBorder className="ptb-surface" padding="md">
                <Group align="flex-end" wrap="wrap" gap="sm">
                  <NumberInput
                    label="Event Retention (Days)"
                    min={1}
                    max={3650}
                    allowDecimal={false}
                    value={retentionDraft ?? data.retentionDays}
                    onChange={(v) => setRetentionDraft(typeof v === 'number' ? Math.trunc(v) : data.retentionDays)}
                    w={200}
                  />
                  <Button
                    size="xs"
                    leftSection={<Save size={14} />}
                    onClick={() =>
                      void runSafe('Save Failed', async () => {
                        await saveCreditsRetention(retentionDraft ?? data.retentionDays);
                        setRetentionDraft(null);
                        notifications.show({ title: 'Saved', message: 'Retention days updated.', color: 'ptbSuccess' });
                        invalidateState();
                      })
                    }
                  >
                    Save Retention
                  </Button>
                  <Button
                    size="xs"
                    variant="outline"
                    leftSection={<Flag size={14} />}
                    onClick={() =>
                      void runSafe('Checkpoint Failed', async () => {
                        await createCreditsCheckpoint('Manual checkpoint', activeProfile?.name);
                        notifications.show({ title: 'Checkpoint Created', message: 'Marked manual stream checkpoint.', color: 'ptbSuccess' });
                        invalidateState();
                      })
                    }
                  >
                    Mark Manual Checkpoint
                  </Button>
                </Group>
              </Card>

              <Card withBorder className="ptb-surface" padding="md">
                <Stack gap="xs">
                  <Title order={5}>Recent Sessions ({data.sessions.length})</Title>
                  {data.sessions.length === 0 ? (
                    <Text size="sm" c="dimmed">No recorded stream sessions yet.</Text>
                  ) : (
                    <Table striped verticalSpacing="xs" className="ptb-table">
                      <Table.Thead>
                        <Table.Tr>
                          <Table.Th>Started</Table.Th>
                          <Table.Th>Ended</Table.Th>
                          <Table.Th>Title</Table.Th>
                        </Table.Tr>
                      </Table.Thead>
                      <Table.Tbody>
                        {data.sessions.map((s) => (
                          <Table.Tr key={s.id}>
                            <Table.Td><Text size="xs">{new Date(s.startedAtUtc).toLocaleString()}</Text></Table.Td>
                            <Table.Td><Text size="xs">{s.endedAtUtc ? new Date(s.endedAtUtc).toLocaleString() : 'Active'}</Text></Table.Td>
                            <Table.Td><Text size="xs">{s.label || '-'}</Text></Table.Td>
                          </Table.Tr>
                        ))}
                      </Table.Tbody>
                    </Table>
                  )}
                </Stack>
              </Card>
            </Stack>
          </Tabs.Panel>
        </Tabs>
      </Stack>

      <Modal opened={importOpen} onClose={() => setImportOpen(false)} title="Import Credits Profile JSON" centered size="lg">
        <Stack gap="md">
          <Textarea
            minRows={8}
            placeholder="Paste exported profile JSON..."
            value={importJson}
            onChange={(e) => setImportJson(e.currentTarget.value)}
          />
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setImportOpen(false)}>Cancel</Button>
            <Button loading={importMutation.isPending} disabled={!importJson.trim()} onClick={() => importMutation.mutate()}>
              Import
            </Button>
          </Group>
        </Stack>
      </Modal>
    </Container>
  );
}
