import {
  ActionIcon,
  Badge,
  Box,
  Button,
  Card,
  Container,
  Divider,
  Grid,
  Group,
  NumberInput,
  Select,
  Skeleton,
  Stack,
  Table,
  Tabs,
  Text,
  Textarea,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Copy,
  Download,
  ExternalLink,
  Eye,
  EyeOff,
  Film,
  Pause,
  Play,
  Plus,
  RefreshCw,
  RotateCcw,
  Save,
  Square,
  Star,
  Trash2,
  Upload,
} from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import {
  addManualCreditEvent,
  cloneCreditProfile,
  cloneCreditTheme,
  createCreditTheme,
  controlCreditsRoll,
  createCreditProfile,
  createCreditsCheckpoint,
  deleteCreditEvent,
  deleteCreditProfile,
  deleteCreditTheme,
  fetchCreditEvents,
  fetchCreditsAdminState,
  exportCreditsJson,
  importCreditProfile,
  importCreditTheme,
  resetCreditTheme,
  saveCreditProfile,
  saveCreditsRetention,
  saveCreditTheme,
  setCreditEventHidden,
} from '../../../api/overlayApi';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { PageHeader } from '../../../components/PageHeader';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { CreditsProfileEditor } from './credits/CreditsProfileEditor';
import { CreditsThemeEditor } from './credits/CreditsThemeEditor';
import {
  DEFAULT_PROFILE_CONFIG,
  normalizeProfileConfig,
  normalizeThemeConfig,
  type CreditsProfileConfig,
  type CreditsThemeConfig,
} from './credits/creditsTypes';
import { EditorModal } from '../../../components/EditorModal';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';

const MANUAL_EVENT_TYPES = [
  'Manual',
  'Subscribe',
  'Resubscribe',
  'SubGift',
  'Cheer',
  'IncomingRaid',
  'Follow',
  'ChannelPointRedeem',
  'CharityDonation',
];

interface CreditsDeleteTarget {
  kind: 'profile' | 'theme' | 'event';
  id: string;
  name: string;
}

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
  const [profileConfigDraft, setProfileConfigDraft] = useState<{ id: string; rev: number; config: CreditsProfileConfig } | null>(null);
  const [themeConfigDraft, setThemeConfigDraft] = useState<{ id: string; rev: number; config: CreditsThemeConfig } | null>(null);
  const [previewSampleMode, setPreviewSampleMode] = useState<'fake' | 'db' | 'off'>('fake');
  const [previewSpeed, setPreviewSpeed] = useState<number>(1);
  const [previewNonce, setPreviewNonce] = useState(0);
  const [profileNameDraft, setProfileNameDraft] = useState<{ id: string; name: string } | null>(null);
  const [newProfileOpen, setNewProfileOpen] = useState(false);
  const [newProfileName, setNewProfileName] = useState('');
  const [newThemeOpen, setNewThemeOpen] = useState(false);
  const [newThemeName, setNewThemeName] = useState('');
  const [manualOpen, setManualOpen] = useState(false);
  const [confirmDelete, setConfirmDelete] = useState<CreditsDeleteTarget | null>(null);
  const [confirmResetTheme, setConfirmResetTheme] = useState<{ id: string; name: string } | null>(null);
  const [manualEventType, setManualEventType] = useState('Manual');
  const [manualUser, setManualUser] = useState('');
  const [manualDisplayName, setManualDisplayName] = useState('');
  const [manualDetail, setManualDetail] = useState('');
  const [manualAmount, setManualAmount] = useState<number>(1);
  const [hoursBack, setHoursBack] = useState('24');
  const [eventTypeFilter, setEventTypeFilter] = useState<string | null>(null);
  const [retentionDraft, setRetentionDraft] = useState<number | null>(null);
  const [importKind, setImportKind] = useState<'profile' | 'theme' | null>(null);
  const [importJson, setImportJson] = useState('');

  const stateQuery = useQuery({
    queryKey: ['admin-credits-state'],
    queryFn: ({ signal }) => fetchCreditsAdminState(signal),
  });

  const eventsQuery = useQuery({
    queryKey: ['admin-credits-events', hoursBack],
    queryFn: ({ signal }) => fetchCreditEvents(Number(hoursBack) || 24, signal),
  });

  const invalidateState = () => void queryClient.invalidateQueries({ queryKey: ['admin-credits-state'] });
  const invalidateEvents = () => void queryClient.invalidateQueries({ queryKey: ['admin-credits-events'] });

  const profiles = useMemo(() => stateQuery.data?.profiles ?? [], [stateQuery.data?.profiles]);
  const themes = useMemo(() => stateQuery.data?.themes ?? [], [stateQuery.data?.themes]);

  const activeProfile =
    profiles.find((p) => p.id === selectedProfileId) ??
    profiles.find((p) => p.isDefault) ??
    profiles[0] ??
    null;

  const activeTheme =
    themes.find((t) => t.id === selectedThemeId) ??
    themes[0] ??
    null;

  const currentProfileConfig = useMemo<CreditsProfileConfig | null>(() => {
    if (!activeProfile) return null;
    if (profileConfigDraft && profileConfigDraft.id === activeProfile.id) return profileConfigDraft.config;
    return normalizeProfileConfig(activeProfile.config);
  }, [activeProfile, profileConfigDraft]);

  const currentThemeConfig = useMemo<CreditsThemeConfig | null>(() => {
    if (!activeTheme) return null;
    if (themeConfigDraft && themeConfigDraft.id === activeTheme.id) return themeConfigDraft.config;
    return normalizeThemeConfig(activeTheme.config);
  }, [activeTheme, themeConfigDraft]);

  const profileDraftRef = useRef(profileConfigDraft);
  const themeDraftRef = useRef(themeConfigDraft);
  useEffect(() => {
    profileDraftRef.current = profileConfigDraft;
    themeDraftRef.current = themeConfigDraft;
  }, [profileConfigDraft, themeConfigDraft]);

  const saveProfileMutation = useMutation({
    mutationFn: (args: {
      id: string;
      rev: number | null;
      name: string;
      themeId?: string | null;
      isDefault: boolean;
      config: Record<string, unknown>;
    }) =>
      saveCreditProfile(args.id, {
        name: args.name,
        themeId: args.themeId ?? null,
        isDefault: args.isDefault,
        config: args.config,
      }),
    onSuccess: (_data, vars) => {
      if (
        vars.rev !== null &&
        profileDraftRef.current?.id === vars.id &&
        profileDraftRef.current.rev === vars.rev
      ) {
        setProfileConfigDraft(null);
      }
      setPreviewNonce((n) => n + 1);
      notifications.show({ title: 'Saved', message: 'Credits profile saved.', color: 'ptbSuccess' });
      invalidateState();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const createProfileMutation = useMutation({
    mutationFn: (name: string) =>
      createCreditProfile({
        name,
        themeId: activeTheme?.id ?? null,
        isDefault: false,
        config: DEFAULT_PROFILE_CONFIG as unknown as Record<string, unknown>,
      }),
    onSuccess: (created) => {
      setNewProfileOpen(false);
      setNewProfileName('');
      setProfileConfigDraft(null);
      setSelectedProfileId(created.id);
      notifications.show({ title: 'Profile Created', message: `Created '${created.name}'.`, color: 'ptbSuccess' });
      invalidateState();
    },
  });

  const cloneProfileMutation = useMutation({
    mutationFn: ({ id, name }: { id: string; name: string }) => cloneCreditProfile(id, `${name} (Copy)`),
    onSuccess: (copy) => {
      setProfileConfigDraft(null);
      setSelectedProfileId(copy.id);
      notifications.show({ title: 'Cloned', message: `Created '${copy.name}'.`, color: 'ptbSuccess' });
      invalidateState();
    },
  });

  const saveThemeMutation = useMutation({
    mutationFn: (args: { id: string; rev: number | null; name: string; description?: string | null; config: Record<string, unknown> }) =>
      saveCreditTheme(args.id, { name: args.name, description: args.description, config: args.config }),
    onSuccess: (_data, vars) => {
      if (
        vars.rev !== null &&
        themeDraftRef.current?.id === vars.id &&
        themeDraftRef.current.rev === vars.rev
      ) {
        setThemeConfigDraft(null);
      }
      setPreviewNonce((n) => n + 1);
      notifications.show({ title: 'Theme Saved', message: 'Credits theme updated.', color: 'ptbSuccess' });
      invalidateState();
    },
    onError: (err) => notifications.show({ title: 'Theme Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const createThemeMutation = useMutation({
    mutationFn: async (name: string) => {
      if (!currentThemeConfig) throw new Error('No theme styling available to copy.');
      const created = await createCreditTheme({
        name,
        description: 'Custom credits theme',
        config: currentThemeConfig as unknown as Record<string, unknown>,
      });
      if (!activeProfile) return { created, assignedTo: null as string | null, assignError: null as string | null };
      try {
        const fresh = (await fetchCreditsAdminState()).profiles.find((p) => p.id === activeProfile.id);
        if (!fresh) throw new Error('The selected profile no longer exists.');
        await saveCreditProfile(fresh.id, {
          name: fresh.name,
          themeId: created.id,
          isDefault: fresh.isDefault,
          config: fresh.config,
        });
        return { created, assignedTo: fresh.name, assignError: null };
      } catch (err) {
        return { created, assignedTo: null, assignError: err instanceof Error ? err.message : 'Error' };
      }
    },
    onSuccess: ({ created, assignedTo, assignError }) => {
      setNewThemeOpen(false);
      setNewThemeName('');
      setThemeConfigDraft(null);
      setSelectedThemeId(created.id);
      setPreviewNonce((n) => n + 1);
      notifications.show(
        assignError
          ? {
              title: 'Theme Created, Not Assigned',
              message: `Created '${created.name}', but assigning it failed (${assignError}). Pick it under Active Theme for This Profile.`,
              color: 'ptbWarning',
            }
          : {
              title: 'Theme Created',
              message: assignedTo ? `Created '${created.name}' and assigned it to '${assignedTo}'.` : `Created '${created.name}'.`,
              color: 'ptbSuccess',
            }
      );
      invalidateState();
    },
    onError: (err) => {
      notifications.show({ title: 'Theme Create Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' });
      invalidateState();
    },
  });

  const cloneThemeMutation = useMutation({
    mutationFn: ({ id, name }: { id: string; name: string }) => cloneCreditTheme(id, `${name} (Copy)`),
    onSuccess: (copy) => {
      setThemeConfigDraft(null);
      setSelectedThemeId(copy.id);
      notifications.show({ title: 'Theme Cloned', message: `Created '${copy.name}'.`, color: 'ptbSuccess' });
      invalidateState();
    },
  });

  const controlMutation = useMutation({
    mutationFn: ({ action, sampleMode }: { action: 'play' | 'toggle-pause' | 'stop' | 'restart'; sampleMode?: string }) =>
      controlCreditsRoll(action, { profileName: activeProfile?.name, sampleMode }),
    onSuccess: (_d, vars) => {
      notifications.show({ title: 'Control Sent', message: `Credits '${vars.action}' signal sent to overlay.`, color: 'ptbInfo' });
    },
    onError: (err) => notifications.show({ title: 'Control Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const manualEntryMutation = useMutation({
    mutationFn: () =>
      addManualCreditEvent({
        username: manualUser.trim(),
        displayName: manualDisplayName.trim() || manualUser.trim(),
        eventType: manualEventType,
        detail: manualDetail.trim() || undefined,
        amount: manualAmount,
      }),
    onSuccess: () => {
      setManualOpen(false);
      setManualUser('');
      setManualDisplayName('');
      setManualDetail('');
      setManualAmount(1);
      notifications.show({ title: 'Added', message: 'Manual credit entry recorded.', color: 'ptbSuccess' });
      invalidateEvents();
    },
    onError: (err) => notifications.show({ title: 'Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const toggleHideMutation = useMutation({
    mutationFn: ({ id, hidden }: { id: string; hidden: boolean }) => setCreditEventHidden(id, hidden),
    onSuccess: () => invalidateEvents(),
  });

  const deleteMutation = useMutation({
    mutationFn: ({ kind, id }: CreditsDeleteTarget) =>
      kind === 'profile' ? deleteCreditProfile(id) : kind === 'theme' ? deleteCreditTheme(id) : deleteCreditEvent(id),
    onSuccess: (_d, { kind }) => {
      setConfirmDelete(null);
      notifications.show({ title: 'Deleted', message: `Credits ${kind} deleted.`, color: 'ptbInfo' });
      if (kind === 'event') {
        invalidateEvents();
        return;
      }
      if (kind === 'profile') {
        setProfileConfigDraft(null);
        setSelectedProfileId(null);
      } else {
        setThemeConfigDraft(null);
        setSelectedThemeId(null);
      }
      invalidateState();
    },
    onError: (err) => notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const checkpointMutation = useMutation({
    mutationFn: () => createCreditsCheckpoint(undefined, activeProfile?.name),
    onSuccess: () => {
      notifications.show({ title: 'Checkpoint Marked', message: 'Manual credits checkpoint recorded.', color: 'ptbSuccess' });
      invalidateState();
    },
    onError: (err) => notifications.show({ title: 'Checkpoint Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const retentionMutation = useMutation({
    mutationFn: (days: number) => saveCreditsRetention(days),
    onSuccess: () => {
      setRetentionDraft(null);
      notifications.show({ title: 'Saved', message: 'Event retention updated.', color: 'ptbSuccess' });
      invalidateState();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const resetThemeMutation = useMutation({
    mutationFn: (id: string) => resetCreditTheme(id),
    onSuccess: () => {
      setConfirmResetTheme(null);
      setThemeConfigDraft(null);
      setPreviewNonce((n) => n + 1);
      notifications.show({ title: 'Reset', message: 'Built-in theme restored to defaults.', color: 'ptbInfo' });
      invalidateState();
    },
    onError: (err) => notifications.show({ title: 'Reset Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const importMutation = useMutation({
    mutationFn: async ({ kind, json }: { kind: 'profile' | 'theme'; json: string }) =>
      kind === 'profile' ? importCreditProfile(json) : importCreditTheme(json),
    onSuccess: (created, { kind }) => {
      setImportKind(null);
      setImportJson('');
      if (kind === 'profile') {
        setProfileConfigDraft(null);
        setSelectedProfileId(created.id);
      } else {
        setThemeConfigDraft(null);
        setSelectedThemeId(created.id);
      }
      notifications.show({ title: 'Imported', message: `Imported ${kind} '${created.name}'.`, color: 'ptbSuccess' });
      invalidateState();
    },
    onError: (err) => notifications.show({ title: 'Import Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const exportMutation = useMutation({
    mutationFn: async ({ kind, id }: { kind: 'profile' | 'theme'; id: string }) => {
      const json = await exportCreditsJson(kind, id);
      await navigator.clipboard.writeText(json);
    },
    onSuccess: (_, { kind }) =>
      notifications.show({ title: 'Copied', message: `${kind === 'profile' ? 'Profile' : 'Theme'} JSON copied to clipboard.`, color: 'ptbInfo' }),
    onError: (err) => notifications.show({ title: 'Export Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  if (stateQuery.isLoading) {
    return (
      <Container fluid py="sm">
        <Skeleton height={360} />
      </Container>
    );
  }
  if (!stateQuery.data) {
    return (
      <Container fluid py="sm">
        <QueryErrorAlert title="Unable to load Stream Credits" error={stateQuery.error} onRetry={() => void stateQuery.refetch()} />
      </Container>
    );
  }

  const state = stateQuery.data;
  const activeProfileName =
    activeProfile && profileNameDraft?.id === activeProfile.id
      ? profileNameDraft.name
      : (activeProfile?.name ?? '');
  const activeProfileThemeName =
    themes.find((t) => t.id === activeProfile?.themeId)?.name ?? activeTheme?.name ?? 'Default';
  const creditsUrl = activeProfile
    ? `${window.location.origin}/credits.html?key=${encodeURIComponent(state.overlayKey)}&profile=${encodeURIComponent(activeProfile.name)}`
    : '';
  const previewUrl = creditsUrl
    ? `${creditsUrl}&sample=${encodeURIComponent(previewSampleMode)}&autostart=true&muted=1&speed=${previewSpeed}&v=${previewNonce}`
    : '';

  return (
    <Container fluid py="sm">
      <Stack gap="sm">
        {/* Top Title + OBS URL */}
        <PageHeader
          icon={Film}
          title="Stream Credits"
          helpTopic="credits"
          actions={creditsUrl && (
              <Group gap="xs" wrap="wrap">
                <Button
                  size="sm"
                  variant="outline"
                  leftSection={<Copy size={13} />}
                  onClick={() => {
                    void navigator.clipboard.writeText(creditsUrl);
                    notifications.show({ title: 'Copied', message: 'Credits OBS URL copied.', color: 'ptbInfo' });
                  }}
                >
                  Copy OBS URL
                </Button>
                <Button size="sm" variant="outline" component="a" href={creditsUrl} target="_blank" rightSection={<ExternalLink size={13} />}>
                  Open Standalone
                </Button>
              </Group>
            )}
        />

        {/* Profile Selector + Live OBS Controls Bar (matching Blazor) */}
        <Card withBorder className="ptb-surface" padding="sm">
          <Stack gap="xs">
            <Group gap="xs" align="flex-end" wrap="wrap">
              <Select
                size="xs"
                label="Active Credits Profile"
                w={220}
                data={profiles.map((p) => ({ value: p.id, label: p.isDefault ? `${p.name} (Default)` : p.name }))}
                value={activeProfile?.id ?? null}
                onChange={(v) => {
                  if (!v) return;
                  setSelectedProfileId(v);
                  setProfileConfigDraft(null);
                  setProfileNameDraft(null);
                }}
              />
              {activeProfile && currentProfileConfig && (
                <>
                  <TextInput
                    size="xs"
                    label="Profile Name"
                    w={200}
                    value={activeProfileName}
                    onChange={(e) => setProfileNameDraft({ id: activeProfile.id, name: e.currentTarget.value })}
                  />
                  <Button
                    size="xs"
                    leftSection={<Save size={13} />}
                    loading={saveProfileMutation.isPending}
                    onClick={() =>
                      saveProfileMutation.mutate({
                        id: activeProfile.id,
                        rev: profileConfigDraft?.id === activeProfile.id ? profileConfigDraft.rev : null,
                        name: activeProfileName.trim() || activeProfile.name,
                        themeId: activeProfile.themeId ?? null,
                        isDefault: activeProfile.isDefault,
                        config: currentProfileConfig as unknown as Record<string, unknown>,
                      })
                    }
                  >
                    Save Profile
                  </Button>
                  {!activeProfile.isDefault && (
                    <Button
                      size="xs"
                      variant="light"
                      leftSection={<Star size={13} />}
                      loading={saveProfileMutation.isPending}
                      onClick={() =>
                        saveProfileMutation.mutate({
                          id: activeProfile.id,
                          rev: profileConfigDraft?.id === activeProfile.id ? profileConfigDraft.rev : null,
                          name: activeProfileName.trim() || activeProfile.name,
                          themeId: activeProfile.themeId ?? null,
                          isDefault: true,
                          config: currentProfileConfig as unknown as Record<string, unknown>,
                        })
                      }
                    >
                      Set Default
                    </Button>
                  )}
                </>
              )}
              <Button size="xs" variant="outline" leftSection={<Plus size={13} />} onClick={() => setNewProfileOpen(true)}>
                New
              </Button>
              {activeProfile && (
                <>
                  <Button size="xs" variant="outline" leftSection={<Copy size={13} />} onClick={() => cloneProfileMutation.mutate({ id: activeProfile.id, name: activeProfile.name })}>
                    Clone
                  </Button>
                  <Button
                    size="xs"
                    variant="subtle"
                    color="ptbError"
                    leftSection={<Trash2 size={13} />}
                    disabled={activeProfile.isDefault}
                    onClick={() => setConfirmDelete({ kind: 'profile', id: activeProfile.id, name: activeProfile.name })}
                  >
                    Delete
                  </Button>
                  <Button
                    size="xs"
                    variant="subtle"
                    leftSection={<Download size={13} />}
                    loading={exportMutation.isPending && exportMutation.variables?.kind === 'profile'}
                    onClick={() => exportMutation.mutate({ kind: 'profile', id: activeProfile.id })}
                  >
                    Export
                  </Button>
                </>
              )}
              <Button size="xs" variant="subtle" leftSection={<Upload size={13} />} onClick={() => setImportKind('profile')}>
                Import
              </Button>
            </Group>

            <Divider />

            <Group justify="space-between" align="center" wrap="wrap" gap="xs">
              <Group gap="xs" wrap="wrap">
                <Text size="xs" fw={600} c="dimmed">Live OBS Overlay:</Text>
                <Button size="compact-xs" color="ptbSuccess" leftSection={<Play size={12} />} loading={controlMutation.isPending} onClick={() => controlMutation.mutate({ action: 'play', sampleMode: 'off' })}>
                  Roll Live
                </Button>
                <Button size="compact-xs" variant="outline" color="ptbWarning" onClick={() => controlMutation.mutate({ action: 'play', sampleMode: 'fake' })}>
                  Test Roll (Fake)
                </Button>
                <Button size="compact-xs" variant="outline" color="ptbInfo" onClick={() => controlMutation.mutate({ action: 'play', sampleMode: 'db' })}>
                  Test Roll (DB Viewers)
                </Button>
                <Button size="compact-xs" variant="light" leftSection={<Pause size={12} />} onClick={() => controlMutation.mutate({ action: 'toggle-pause' })}>
                  Pause / Resume
                </Button>
                <Button size="compact-xs" variant="outline" leftSection={<RotateCcw size={12} />} onClick={() => controlMutation.mutate({ action: 'restart' })}>
                  Restart
                </Button>
                <Button size="compact-xs" variant="outline" color="ptbError" leftSection={<Square size={12} />} onClick={() => controlMutation.mutate({ action: 'stop' })}>
                  Stop / Hide
                </Button>
              </Group>
              <Text size="11px" c="dimmed">
                Theme: <strong>{activeProfileThemeName}</strong>
              </Text>
            </Group>
          </Stack>
        </Card>

        {/* Side-by-Side Split Workspace: Left Editor (7 cols) | Right Live Preview (5 cols) */}
        <Grid gap="md" align="flex-start">
          <Grid.Col span={{ base: 12, xl: 7 }}>
            <Card withBorder className="ptb-surface" padding="md">
              <Tabs defaultValue="profile">
                <Tabs.List mb="md">
                  <Tabs.Tab value="profile">Profile &amp; Sections ({currentProfileConfig?.sections.length ?? 0})</Tabs.Tab>
                  <Tabs.Tab value="themes">Themes &amp; Styling ({themes.length})</Tabs.Tab>
                  <Tabs.Tab value="events">Events &amp; Sessions</Tabs.Tab>
                </Tabs.List>

                {/* Profile & Sections Tab */}
                <Tabs.Panel value="profile">
                  {activeProfile && currentProfileConfig && (
                    <Stack gap="sm">
                      <Select
                        size="xs"
                        label="Active Theme for This Profile"
                        data={themes.map((t) => ({ value: t.id, label: `${t.name}${t.isBuiltIn ? ' (Built-in)' : ''}` }))}
                        value={activeProfile.themeId ?? null}
                        onChange={(v) =>
                          saveProfileMutation.mutate({
                            id: activeProfile.id,
                            rev: null,
                            name: activeProfileName.trim() || activeProfile.name,
                            themeId: v,
                            isDefault: activeProfile.isDefault,
                            config: currentProfileConfig as unknown as Record<string, unknown>,
                          })
                        }
                      />

                      <CreditsProfileEditor
                        profileId={activeProfile.id}
                        config={currentProfileConfig}
                        sessions={state.sessions}
                        onMarkCheckpoint={() => checkpointMutation.mutate()}
                        markingCheckpoint={checkpointMutation.isPending}
                        onChange={(next) =>
                          setProfileConfigDraft((prev) => ({
                            id: activeProfile.id,
                            rev: prev?.id === activeProfile.id ? prev.rev + 1 : 1,
                            config: next,
                          }))
                        }
                      />
                    </Stack>
                  )}
                </Tabs.Panel>

                {/* Themes & Styling Tab */}
                <Tabs.Panel value="themes">
                  <Stack gap="md">
                    <Group justify="space-between" align="flex-end" wrap="wrap" gap="xs">
                      <Select
                        size="xs"
                        label="Select Theme to Inspect / Edit"
                        w={260}
                        data={themes.map((t) => ({ value: t.id, label: `${t.name}${t.isBuiltIn ? ' (Built-in)' : ''}` }))}
                        value={activeTheme?.id ?? null}
                        onChange={(v) => {
                          if (!v) return;
                          setSelectedThemeId(v);
                          setThemeConfigDraft(null);
                        }}
                      />
                      <Group gap="xs" wrap="wrap">
                        <Button size="xs" variant="outline" leftSection={<Plus size={13} />} onClick={() => {
                            setNewThemeName(activeTheme ? `${activeTheme.name} (Custom)` : '');
                            setNewThemeOpen(true);
                          }}>
                          New Theme
                        </Button>
                        {activeTheme && (
                          <Button
                            size="xs"
                            variant="subtle"
                            leftSection={<Download size={13} />}
                            loading={exportMutation.isPending && exportMutation.variables?.kind === 'theme'}
                            onClick={() => exportMutation.mutate({ kind: 'theme', id: activeTheme.id })}
                          >
                            Export
                          </Button>
                        )}
                        <Button size="xs" variant="subtle" leftSection={<Upload size={13} />} onClick={() => setImportKind('theme')}>
                          Import
                        </Button>
                        {activeTheme && currentThemeConfig && !activeTheme.isBuiltIn && (
                          <>
                            <Button
                              size="xs"
                              leftSection={<Save size={13} />}
                              loading={saveThemeMutation.isPending}
                              onClick={() =>
                                saveThemeMutation.mutate({
                                  id: activeTheme.id,
                                  rev: themeConfigDraft?.id === activeTheme.id ? themeConfigDraft.rev : null,
                                  name: activeTheme.name,
                                  description: activeTheme.description,
                                  config: currentThemeConfig as unknown as Record<string, unknown>,
                                })
                              }
                            >
                              Save Theme
                            </Button>
                            <Button size="xs" variant="subtle" color="ptbError" leftSection={<Trash2 size={13} />} onClick={() => setConfirmDelete({ kind: 'theme', id: activeTheme.id, name: activeTheme.name })}>
                              Delete
                            </Button>
                          </>
                        )}
                        {activeTheme?.isBuiltIn && (
                          <>
                            <Button
                              size="xs"
                              variant="outline"
                              leftSection={<RotateCcw size={13} />}
                              onClick={() => setConfirmResetTheme({ id: activeTheme.id, name: activeTheme.name })}
                            >
                              Reset Default
                            </Button>
                            <Button size="xs" variant="light" leftSection={<Copy size={13} />} onClick={() => cloneThemeMutation.mutate({ id: activeTheme.id, name: activeTheme.name })}>
                              Clone to Customize
                            </Button>
                          </>
                        )}
                      </Group>
                    </Group>

                    {activeTheme && currentThemeConfig && (
                      <CreditsThemeEditor
                        themeId={activeTheme.id}
                        config={currentThemeConfig}
                        readOnly={activeTheme.isBuiltIn}
                        onChange={(next) =>
                          setThemeConfigDraft((prev) => ({
                            id: activeTheme.id,
                            rev: prev?.id === activeTheme.id ? prev.rev + 1 : 1,
                            config: next,
                          }))
                        }
                      />
                    )}
                  </Stack>
                </Tabs.Panel>

                {/* Events & Sessions Tab */}
                <Tabs.Panel value="events">
                  <Stack gap="md">
                    <Group justify="space-between" align="flex-end" wrap="wrap" gap="sm">
                      <Group gap="xs" align="flex-end" wrap="wrap">
                        <NumberInput
                          size="xs"
                          label="Event Retention (days)"
                          min={1}
                          max={3650}
                          allowDecimal={false}
                          w={150}
                          value={retentionDraft ?? state.retentionDays}
                          onChange={(v) => setRetentionDraft(typeof v === 'number' ? v : state.retentionDays)}
                        />
                        <Button
                          size="xs"
                          leftSection={<Save size={13} />}
                          loading={retentionMutation.isPending}
                          onClick={() => retentionMutation.mutate(retentionDraft ?? state.retentionDays)}
                        >
                          Save
                        </Button>
                      </Group>
                      <Button size="xs" variant="light" loading={checkpointMutation.isPending} onClick={() => checkpointMutation.mutate()}>
                        Mark Checkpoint Now
                      </Button>
                    </Group>

                    <Divider />

                    <Group justify="space-between" wrap="wrap">
                      <Group gap="xs" wrap="wrap">
                        <Select
                          size="xs"
                          w={135}
                          data={[
                            { value: '6', label: 'Last 6 hours' },
                            { value: '24', label: 'Last 24 hours' },
                            { value: '168', label: 'Last 7 days' },
                          ]}
                          value={hoursBack}
                          onChange={(v) => v && setHoursBack(v)}
                        />
                        <Select
                          size="xs"
                          w={160}
                          clearable
                          placeholder="All event types"
                          data={Array.from(new Set((eventsQuery.data ?? []).map((e) => e.eventType))).sort()}
                          value={eventTypeFilter}
                          onChange={setEventTypeFilter}
                        />
                        <Badge color="ptbInfo" variant="light">
                          {(eventsQuery.data ?? []).filter((e) => !eventTypeFilter || e.eventType === eventTypeFilter).length} events
                        </Badge>
                      </Group>
                      <Group gap="xs">
                        <ActionIcon variant="subtle" onClick={() => void eventsQuery.refetch()} aria-label="Refresh events">
                          <RefreshCw size={15} />
                        </ActionIcon>
                        <Button size="xs" leftSection={<Plus size={14} />} onClick={() => setManualOpen(true)}>
                          Add Manual Entry
                        </Button>
                      </Group>
                    </Group>

                    {eventsQuery.isLoading ? (
                      <Skeleton height={160} />
                    ) : eventsQuery.isError && !eventsQuery.data ? (
                      <QueryErrorAlert title="Could not load credit events" error={eventsQuery.error} onRetry={() => void eventsQuery.refetch()} />
                    ) : (eventsQuery.data ?? []).filter((e) => !eventTypeFilter || e.eventType === eventTypeFilter).length === 0 ? (
                      <Text size="sm" c="dimmed">No credit events in this time window.</Text>
                    ) : (
                      <Table.ScrollContainer minWidth={520}>
                        <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                          <Table.Thead>
                            <Table.Tr>
                              <Table.Th>Type</Table.Th>
                              <Table.Th>User</Table.Th>
                              <Table.Th>Amount</Table.Th>
                              <Table.Th>Detail</Table.Th>
                              <Table.Th ta="right">Actions</Table.Th>
                            </Table.Tr>
                          </Table.Thead>
                          <Table.Tbody>
                            {(eventsQuery.data ?? [])
                              .filter((e) => !eventTypeFilter || e.eventType === eventTypeFilter)
                              .map((ev) => (
                                <Table.Tr key={ev.id} style={{ opacity: ev.isHidden ? 0.45 : 1 }}>
                                  <Table.Td><Badge size="xs" variant="outline">{ev.eventType}</Badge></Table.Td>
                                  <Table.Td><Text size="xs" fw={600}>{ev.displayName || ev.username}</Text></Table.Td>
                                  <Table.Td><Text size="xs">{ev.amount}</Text></Table.Td>
                                  <Table.Td><Text size="xs" c="dimmed">{ev.detail || '-'}</Text></Table.Td>
                                  <Table.Td ta="right">
                                    <Group gap={4} justify="flex-end">
                                      <ActionIcon size="sm" variant="subtle" onClick={() => toggleHideMutation.mutate({ id: ev.id, hidden: !ev.isHidden })} aria-label={ev.isHidden ? 'Show event' : 'Hide event'}>
                                        {ev.isHidden ? <Eye size={14} /> : <EyeOff size={14} />}
                                      </ActionIcon>
                                      <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => setConfirmDelete({ kind: 'event', id: ev.id, name: `${ev.eventType} from ${ev.displayName || ev.username}` })} aria-label="Delete event">
                                        <Trash2 size={14} />
                                      </ActionIcon>
                                    </Group>
                                  </Table.Td>
                                </Table.Tr>
                              ))}
                          </Table.Tbody>
                        </Table>
                      </Table.ScrollContainer>
                    )}

                    <Divider />
                    <Text fw={600} size="sm">Recent Stream Sessions ({state.sessions.length})</Text>
                    {state.sessions.length === 0 ? (
                      <Text size="xs" c="dimmed">No recorded stream sessions yet.</Text>
                    ) : (
                      <Table.ScrollContainer minWidth={440}>
                        <Table striped verticalSpacing="xs" className="ptb-table">
                          <Table.Thead>
                            <Table.Tr>
                              <Table.Th>Started</Table.Th>
                              <Table.Th>Ended</Table.Th>
                              <Table.Th>Label</Table.Th>
                            </Table.Tr>
                          </Table.Thead>
                          <Table.Tbody>
                            {state.sessions.map((s) => (
                              <Table.Tr key={s.id}>
                                <Table.Td><Text size="xs">{new Date(s.startedAtUtc).toLocaleString()}</Text></Table.Td>
                                <Table.Td><Text size="xs">{s.endedAtUtc ? new Date(s.endedAtUtc).toLocaleString() : 'Active'}</Text></Table.Td>
                                <Table.Td><Text size="xs" c="dimmed">{s.label || '-'}</Text></Table.Td>
                              </Table.Tr>
                            ))}
                          </Table.Tbody>
                        </Table>
                      </Table.ScrollContainer>
                    )}
                  </Stack>
                </Tabs.Panel>
              </Tabs>
            </Card>
          </Grid.Col>

          {/* Always-Visible Sticky Live Preview Panel */}
          <Grid.Col span={{ base: 12, xl: 5 }} style={{ position: 'sticky', top: 72 }}>
            <Card withBorder className="ptb-surface" padding="sm">
              <Stack gap="xs">
                <Group justify="space-between" align="flex-end" wrap="wrap" gap="xs">
                  <Text fw={700} size="sm">Live Preview</Text>
                  <Select
                    size="xs"
                    label="Preview Data Mode"
                    style={{ flex: 1, minWidth: 180 }}
                    data={[
                      { value: 'fake', label: 'Fake Sample Data' },
                      { value: 'db', label: 'Database Viewers' },
                      { value: 'off', label: 'Live Captured Events' },
                    ]}
                    value={previewSampleMode}
                    onChange={(v) => v && setPreviewSampleMode(v as 'fake' | 'db' | 'off')}
                  />
                </Group>

                <Group gap={6} wrap="wrap">
                  <Button size="compact-xs" leftSection={<Play size={12} />} onClick={() => setPreviewNonce((n) => n + 1)}>
                    Play / Restart
                  </Button>
                  {([0.5, 1, 2, 4] as const).map((sp) => (
                    <Button
                      key={sp}
                      size="compact-xs"
                      variant={previewSpeed === sp ? 'filled' : 'outline'}
                      onClick={() => setPreviewSpeed(sp)}
                    >
                      {sp}x
                    </Button>
                  ))}
                  <Tooltip label="Reload preview">
                    <ActionIcon size="sm" variant="subtle" onClick={() => setPreviewNonce((n) => n + 1)} aria-label="Reload preview">
                      <RefreshCw size={14} />
                    </ActionIcon>
                  </Tooltip>
                </Group>

                {previewUrl ? (
                  <Box
                    style={{
                      border: '1px solid var(--ptb-divider)',
                      borderRadius: 6,
                      overflow: 'hidden',
                      background: '#05080f',
                      aspectRatio: '16 / 9',
                      width: '100%',
                    }}
                  >
                    <iframe
                      key={previewUrl}
                      src={previewUrl}
                      title="Stream Credits Live Preview"
                      style={{ width: '100%', height: '100%', border: 'none', display: 'block' }}
                    />
                  </Box>
                ) : (
                  <Text size="sm" c="dimmed">Select a profile to preview.</Text>
                )}

                <Text size="11px" c="dimmed">
                  Save your Profile or Theme changes to update the live preview. Background audio is muted inside the preview box.
                </Text>
              </Stack>
            </Card>
          </Grid.Col>
        </Grid>
      </Stack>

      <EditorModal
        opened={newProfileOpen}
        title="Create Credits Profile"
        size="md"
        pending={createProfileMutation.isPending}
        submitLabel="Create"
        validationError={!newProfileName.trim() ? 'A profile name is required.' : null}
        onClose={() => setNewProfileOpen(false)}
        onSubmit={() => createProfileMutation.mutate(newProfileName.trim())}
      >
        <Stack gap="md">
          <TextInput label="Profile Name" required value={newProfileName} onChange={(e) => setNewProfileName(e.currentTarget.value)} />
        </Stack>
      </EditorModal>

      <EditorModal
        opened={newThemeOpen}
        title="Create Credits Theme"
        size="md"
        pending={createThemeMutation.isPending}
        submitLabel="Create"
        validationError={!newThemeName.trim() ? 'A theme name is required.' : null}
        onClose={() => setNewThemeOpen(false)}
        onSubmit={() => createThemeMutation.mutate(newThemeName.trim())}
      >
        <Stack gap="md">
          <Text size="sm" c="dimmed">Creates a theme from the current styling, including unsaved edits, and assigns it to the selected profile.</Text>
          <TextInput label="Theme Name" required value={newThemeName} onChange={(e) => setNewThemeName(e.currentTarget.value)} />
        </Stack>
      </EditorModal>

      <EditorModal
        opened={importKind !== null}
        title={`Import Credits ${importKind === 'theme' ? 'Theme' : 'Profile'} JSON`}
        size="lg"
        pending={importMutation.isPending}
        submitLabel="Import"
        validationError={!importJson.trim() ? `Paste the ${importKind ?? 'profile'} JSON to import.` : null}
        onClose={() => setImportKind(null)}
        onSubmit={() => importKind && importMutation.mutate({ kind: importKind, json: importJson })}
      >
        <Stack gap="md">
          <Textarea
            label={importKind === 'theme' ? 'Theme JSON' : 'Profile JSON'}
            minRows={6}
            autosize
            styles={{ input: { fontFamily: 'monospace', fontSize: 12 } }}
            value={importJson}
            onChange={(e) => setImportJson(e.currentTarget.value)}
          />
        </Stack>
      </EditorModal>

      <EditorModal
        opened={manualOpen}
        title="Add Manual Credit Entry"
        size="md"
        pending={manualEntryMutation.isPending}
        submitLabel="Add Entry"
        validationError={!manualUser.trim() ? 'A username is required.' : null}
        onClose={() => setManualOpen(false)}
        onSubmit={() => manualEntryMutation.mutate()}
      >
        <Stack gap="sm">
          <Select label="Event Type" data={MANUAL_EVENT_TYPES} value={manualEventType} onChange={(v) => v && setManualEventType(v)} />
          <TextInput label="Username" required value={manualUser} onChange={(e) => setManualUser(e.currentTarget.value)} />
          <TextInput label="Display Name (optional)" value={manualDisplayName} onChange={(e) => setManualDisplayName(e.currentTarget.value)} />
          <TextInput label="Detail / Role" value={manualDetail} onChange={(e) => setManualDetail(e.currentTarget.value)} />
          <NumberInput label="Amount" value={manualAmount} onChange={(v) => setManualAmount(typeof v === 'number' ? v : 1)} />
        </Stack>
      </EditorModal>

      <ConfirmDialog
        opened={confirmDelete !== null}
        title="Delete from Credits?"
        message={<>Delete the {confirmDelete?.kind} <strong>{confirmDelete?.name}</strong>? This cannot be undone.</>}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => confirmDelete && deleteMutation.mutate(confirmDelete)}
        onClose={() => setConfirmDelete(null)}
      />

      <ConfirmDialog
        opened={confirmResetTheme !== null}
        title="Reset Theme?"
        message={<>Put <strong>{confirmResetTheme?.name}</strong> back to how it came with the bot? Your changes to it are lost.</>}
        confirmLabel="Reset"
        pending={resetThemeMutation.isPending}
        onConfirm={() => confirmResetTheme && resetThemeMutation.mutate(confirmResetTheme.id)}
        onClose={() => setConfirmResetTheme(null)}
      />
    </Container>
  );
}
