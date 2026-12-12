import {
  ActionIcon,
  Alert,
  Autocomplete,
  Badge,
  Button,
  Card,
  Container,
  Divider,
  Grid,
  Group,
  Paper,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Text,
  Textarea,
  TextInput,
  Title,
  Tooltip,
  UnstyledButton,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, ChevronDown, ChevronRight, Folder, KeyRound, Play, Plus, Save, Search, Trash2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import {
  createKeyword,
  deleteKeyword,
  fetchCommandPointTypes,
  fetchKeywordLinkedActions,
  fetchKeywordsAdmin,
  updateKeyword,
  type KeywordAdminDto,
} from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { BaseCommandFields, DEFAULT_BASE_COMMAND_FIELDS } from './BaseCommandFields';
import { HelpButton } from '../../../components/help/HelpButton';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { useDeepLink } from '../../../hooks/useDeepLink';

type KeywordDraft = Omit<KeywordAdminDto, 'id'> & { id?: string };

const EMPTY_KW: KeywordDraft = {
  commandName: '',
  response: '',
  isRegex: false,
  isCaseSensitive: false,
  ...DEFAULT_BASE_COMMAND_FIELDS,
};

export function KeywordsPage() {
  return (
    <AdminAccessGuard>
      <KeywordsContent />
    </AdminAccessGuard>
  );
}

function KeywordsContent() {
  const queryClient = useQueryClient();
  const [searchParams, setSearchParams] = useSearchParams();
  const initialId = searchParams.get('keywordId');

  const [search, setSearch] = useState('');
  const [categoryFilter, setCategoryFilter] = useState<string | null>(null);
  const [expandedCategories, setExpandedCategories] = useState<Record<string, boolean>>({});
  const [selectedId, setSelectedId] = useState<string | null>(initialId);
  const [isNew, setIsNew] = useState(false);
  const [draft, setDraft] = useState<KeywordDraft | null>(null);
  const [confirmDeleteOpen, setConfirmDeleteOpen] = useState(false);

  const [testMessage, setTestMessage] = useState('');
  const [testResult, setTestResult] = useState<boolean | null>(null);
  const [testError, setTestError] = useState<string | null>(null);

  const query = useQuery({
    queryKey: ['admin-keywords'],
    queryFn: ({ signal }) => fetchKeywordsAdmin(signal),
  });
  const pointTypesQuery = useQuery({
    queryKey: ['admin-command-point-types'],
    queryFn: ({ signal }) => fetchCommandPointTypes(signal),
  });

  const keywords = useMemo(() => query.data ?? [], [query.data]);
  const selectedKeyword = useMemo(
    () => (isNew ? null : keywords.find((k) => k.id === selectedId) ?? null),
    [isNew, keywords, selectedId],
  );

  const currentDraft: KeywordDraft | null = isNew
    ? draft
    : draft && draft.id === selectedKeyword?.id
      ? draft
      : selectedKeyword
        ? { ...selectedKeyword }
        : null;

  const linkedActionsQuery = useQuery({
    queryKey: ['admin-keyword-actions', selectedKeyword?.id],
    queryFn: ({ signal }) => fetchKeywordLinkedActions(selectedKeyword!.id, signal),
    enabled: Boolean(selectedKeyword?.id && !isNew),
  });

  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-keywords'] });

  const resetTestState = () => {
    setTestMessage('');
    setTestResult(null);
    setTestError(null);
  };

  useDeepLink('keywordId', true, (id) => {
    if (id === selectedId) return;
    setIsNew(false);
    setSelectedId(id);
    setDraft(null);
    resetTestState();
  });

  const selectKeyword = (k: KeywordAdminDto) => {
    setIsNew(false);
    setSelectedId(k.id);
    setDraft(null);
    resetTestState();
    setSearchParams({ keywordId: k.id }, { replace: true });
  };

  const startNew = () => {
    setIsNew(true);
    setSelectedId(null);
    setDraft({ ...EMPTY_KW });
    resetTestState();
    setSearchParams({}, { replace: true });
  };

  const cancelEdit = () => {
    setIsNew(false);
    setSelectedId(null);
    setDraft(null);
    resetTestState();
    setSearchParams({}, { replace: true });
  };

  const updateDraft = (patch: Partial<KeywordDraft>) => {
    if (!currentDraft) return;
    setDraft({ ...currentDraft, ...patch });
  };

  const runTestMatch = () => {
    if (!currentDraft || !currentDraft.commandName.trim() || !testMessage.trim()) return;
    setTestError(null);
    try {
      if (currentDraft.isRegex) {
        const re = new RegExp(currentDraft.commandName, currentDraft.isCaseSensitive ? '' : 'i');
        setTestResult(re.test(testMessage));
      } else {
        const hay = currentDraft.isCaseSensitive ? testMessage : testMessage.toLowerCase();
        const needle = currentDraft.isCaseSensitive ? currentDraft.commandName : currentDraft.commandName.toLowerCase();
        setTestResult(hay.includes(needle));
      }
    } catch (err) {
      setTestError(err instanceof Error ? `Invalid regex pattern: ${err.message}` : 'Invalid regex pattern.');
      setTestResult(null);
    }
  };

  const saveMutation = useMutation({
    mutationFn: async (kw: KeywordDraft) => {
      if (kw.id) {
        await updateKeyword(kw.id, kw);
      } else {
        await createKeyword(kw);
      }
    },
    onSuccess: (_data, vars) => {
      notifications.show({
        title: 'Saved',
        message: vars.id ? `Keyword '${vars.commandName}' updated successfully.` : `Keyword '${vars.commandName}' created successfully.`,
        color: 'ptbSuccess',
      });
      invalidate();
      cancelEdit();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteKeyword(id),
    onSuccess: () => {
      notifications.show({ title: 'Deleted', message: 'Keyword deleted successfully.', color: 'ptbInfo' });
      setConfirmDeleteOpen(false);
      invalidate();
      cancelEdit();
    },
    onError: (err) => notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const categories = useMemo(
    () => Array.from(new Set(keywords.map((k) => k.category.trim()).filter(Boolean))).sort((a, b) => a.localeCompare(b)),
    [keywords],
  );

  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return keywords.filter((k) => {
      const matchesSearch =
        !term ||
        k.commandName.toLowerCase().includes(term) ||
        k.description.toLowerCase().includes(term) ||
        k.category.toLowerCase().includes(term);
      const matchesCat = !categoryFilter || k.category.trim() === categoryFilter;
      return matchesSearch && matchesCat;
    });
  }, [keywords, search, categoryFilter]);

  const grouped = useMemo(() => {
    const map = new Map<string, KeywordAdminDto[]>();
    for (const k of filtered) {
      const cat = k.category.trim() || 'None';
      const arr = map.get(cat) ?? [];
      arr.push(k);
      map.set(cat, arr);
    }
    return Array.from(map.entries()).sort(([a], [b]) => a.localeCompare(b));
  }, [filtered]);

  const selectedCategory = selectedKeyword ? selectedKeyword.category.trim() || 'None' : null;
  const isCategoryOpen = (cat: string) => {
    if (search.trim() || categoryFilter) return true;
    if (expandedCategories[cat] !== undefined) return expandedCategories[cat];
    return cat === selectedCategory;
  };
  const toggleCategory = (cat: string) => {
    setExpandedCategories((prev) => ({ ...prev, [cat]: !isCategoryOpen(cat) }));
  };

  const canSave = Boolean(
    currentDraft &&
    currentDraft.commandName.trim() &&
    !(currentDraft.cost > 0 && !currentDraft.pointTypeId),
  );
  const saveDisabledReason = !currentDraft
    ? ''
    : !currentDraft.commandName.trim()
      ? 'Keyword/Pattern is required before saving.'
      : currentDraft.cost > 0 && !currentDraft.pointTypeId
        ? 'Point type is required when cost is greater than 0.'
        : '';

  if (query.isLoading) return <Container fluid py="md"><Skeleton height={360} /></Container>;
  if (query.isError) return <Container fluid py="md"><QueryErrorAlert title="Failed to load keywords" error={query.error} onRetry={() => void query.refetch()} /></Container>;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" wrap="wrap">
          <Group gap="xs">
            <KeyRound size={24} color="var(--ptb-primary)" />
            <Stack gap={0}>
              <Title order={2}>Keywords</Title>
              <Text size="xs" c="dimmed">Manage keywords for the bot.</Text>
            </Stack>
            <HelpButton topic="action-keywords" />
          </Group>
        </Group>

        <Grid gap="md" align="stretch">
          {/* Left Panel: Grouped Keywords List */}
          <Grid.Col span={{ base: 12, md: 4 }}>
            <Card withBorder className="ptb-surface" padding="sm" style={{ height: 'calc(100vh - 150px)', minHeight: 540, display: 'flex', flexDirection: 'column' }}>
              <Stack gap="xs" style={{ flex: 1, minHeight: 0 }}>
                <Group justify="space-between" wrap="nowrap">
                  <Text fw={700} size="sm">Keywords ({keywords.length})</Text>
                  <Tooltip label="New Keyword">
                    <ActionIcon variant="filled" size="sm" onClick={startNew} aria-label="New Keyword">
                      <Plus size={14} />
                    </ActionIcon>
                  </Tooltip>
                </Group>

                <TextInput
                  size="xs"
                  placeholder="Search keywords"
                  leftSection={<Search size={14} />}
                  value={search}
                  onChange={(e) => setSearch(e.currentTarget.value)}
                />

                <Select
                  size="xs"
                  placeholder="All Categories"
                  clearable
                  data={categories}
                  value={categoryFilter}
                  onChange={setCategoryFilter}
                />

                <Divider />

                <Stack gap={4} style={{ flex: 1, overflowY: 'auto', minHeight: 0 }}>
                  {grouped.length === 0 ? (
                    <Text size="xs" c="dimmed" ta="center" py="md">No keywords found</Text>
                  ) : (
                    grouped.map(([cat, items]) => {
                      const open = isCategoryOpen(cat);
                      return (
                        <Stack key={cat} gap={2}>
                          <UnstyledButton
                            onClick={() => toggleCategory(cat)}
                            style={{
                              padding: '6px 8px',
                              borderRadius: 6,
                              background: 'rgba(255,255,255,0.03)',
                            }}
                          >
                            <Group justify="space-between" wrap="nowrap">
                              <Group gap={6} wrap="nowrap">
                                {open ? <ChevronDown size={14} /> : <ChevronRight size={14} />}
                                <Folder size={13} color="var(--ptb-primary)" />
                                <Text size="xs" fw={600} lineClamp={1}>{cat}</Text>
                              </Group>
                              <Badge size="xs" variant="light">{items.length}</Badge>
                            </Group>
                          </UnstyledButton>

                          {open && (
                            <Stack gap={2} pl="sm">
                              {items.map((k) => {
                                const isSelected = !isNew && selectedId === k.id;
                                return (
                                  <UnstyledButton
                                    key={k.id}
                                    onClick={() => selectKeyword(k)}
                                    style={{
                                      padding: '6px 8px',
                                      borderRadius: 6,
                                      border: isSelected ? '1px solid var(--ptb-primary)' : '1px solid transparent',
                                      background: isSelected ? 'rgba(0, 212, 255, 0.08)' : 'transparent',
                                    }}
                                  >
                                    <Stack gap={3}>
                                      <Text size="sm" fw={600} lineClamp={1}>{k.commandName}</Text>
                                      <Group gap={4}>
                                        <Badge size="xs" color={k.disabled ? 'ptbError' : 'ptbSuccess'}>
                                          {k.disabled ? 'Disabled' : 'Enabled'}
                                        </Badge>
                                        {k.isRegex && (
                                          <Badge size="xs" color="ptbInfo">Regex</Badge>
                                        )}
                                      </Group>
                                    </Stack>
                                  </UnstyledButton>
                                );
                              })}
                            </Stack>
                          )}
                        </Stack>
                      );
                    })
                  )}
                </Stack>
              </Stack>
            </Card>
          </Grid.Col>

          {/* Right Panel: Triggered Actions + Inline Keyword Editor */}
          <Grid.Col span={{ base: 12, md: 8 }}>
            <Card withBorder className="ptb-surface" padding="md" style={{ height: 'calc(100vh - 150px)', minHeight: 540, overflowY: 'auto' }}>
              {!currentDraft ? (
                <Stack align="center" justify="center" h="100%" gap="xs">
                  <KeyRound size={42} color="var(--ptb-text-secondary)" />
                  <Text size="md" fw={600} c="dimmed">Select a keyword to view details</Text>
                  <Text size="xs" c="dimmed">Or create a new keyword to get started</Text>
                </Stack>
              ) : (
                <Stack gap="md">
                  {/* Actions Triggered by This Keyword */}
                  {!isNew && selectedKeyword && (
                    <>
                      <Paper withBorder p="md" radius="sm">
                        <Stack gap="xs">
                          <Group gap="xs">
                            <Play size={16} color="var(--ptb-primary)" />
                            <Text fw={700} size="md">Actions Triggered by This Keyword</Text>
                          </Group>

                          {linkedActionsQuery.isLoading ? (
                            <Skeleton height={48} />
                          ) : linkedActionsQuery.isError && !linkedActionsQuery.data ? (
                            <QueryErrorAlert title="Failed to load triggered actions" error={linkedActionsQuery.error} onRetry={() => void linkedActionsQuery.refetch()} />
                          ) : (linkedActionsQuery.data?.length ?? 0) === 0 ? (
                            <Alert color="ptbInfo" variant="light">
                              This keyword does not trigger any actions yet. You can associate actions with this keyword by adding Keyword triggers in{' '}
                              <Link to="/actions/manage">Action Management</Link>.
                            </Alert>
                          ) : (
                            <Stack gap="xs">
                              {linkedActionsQuery.data!.map((action) => (
                                <Paper key={action.id} withBorder p="xs" radius="xs">
                                  <Group justify="space-between" wrap="wrap" gap="xs">
                                    <Stack gap={0}>
                                      <Link
                                        to={`/actions/manage?actionId=${encodeURIComponent(action.id)}`}
                                        style={{ color: 'var(--ptb-primary)', fontWeight: 600, textDecoration: 'none' }}
                                      >
                                        {action.name}
                                      </Link>
                                      {action.group && (
                                        <Text size="xs" c="dimmed">Group: {action.group}</Text>
                                      )}
                                    </Stack>
                                    <Group gap="xs">
                                      <Badge size="xs" color={action.enabled ? 'ptbSuccess' : 'ptbError'}>
                                        {action.enabled ? 'Enabled' : 'Disabled'}
                                      </Badge>
                                      <Badge size="xs" color="ptbInfo" variant="light">
                                        {action.subActionCount} SubActions
                                      </Badge>
                                    </Group>
                                  </Group>
                                </Paper>
                              ))}
                            </Stack>
                          )}
                        </Stack>
                      </Paper>
                      <Divider />
                    </>
                  )}

                  {/* Inline Keyword Editor */}
                  <Paper withBorder p="md" radius="sm">
                    <Stack gap="md">
                      <Stack gap={4}>
                        <Group justify="space-between" wrap="wrap" gap="xs">
                          <Title order={4}>
                            {isNew ? 'New Keyword' : `Edit Keyword: ${currentDraft.commandName}`}
                          </Title>
                          <Group gap="xs">
                            <Button
                              size="xs"
                              leftSection={<Save size={14} />}
                              loading={saveMutation.isPending}
                              disabled={!canSave}
                              onClick={() => saveMutation.mutate(currentDraft)}
                            >
                              Save
                            </Button>
                            {!isNew && selectedKeyword && (
                              <Button
                                size="xs"
                                color="ptbError"
                                leftSection={<Trash2 size={14} />}
                                onClick={() => setConfirmDeleteOpen(true)}
                              >
                                Delete
                              </Button>
                            )}
                            <Button size="xs" variant="default" onClick={cancelEdit}>
                              Cancel
                            </Button>
                          </Group>
                        </Group>
                        {!canSave && saveDisabledReason && (
                          <Text size="xs" c="red">{saveDisabledReason}</Text>
                        )}
                      </Stack>

                      <Divider />

                      {/* Basic Information */}
                      <Stack gap="xs">
                        <Text fw={700} size="sm" c="var(--ptb-primary)">Basic Information</Text>
                        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                          <TextInput
                            label="Keyword/Pattern"
                            description={currentDraft.isRegex ? 'Regex pattern' : 'Text to match'}
                            inputWrapperOrder={['label', 'input', 'description', 'error']}
                            required
                            value={currentDraft.commandName}
                            error={!currentDraft.commandName.trim() ? 'Keyword/Pattern is required.' : undefined}
                            onChange={(e) => updateDraft({ commandName: e.currentTarget.value })}
                          />
                          <Autocomplete
                            label="Category"
                            inputWrapperOrder={['label', 'input', 'description', 'error']}
                            placeholder="Select or type a category"
                            data={categories}
                            value={currentDraft.category}
                            onChange={(v) => updateDraft({ category: v })}
                          />
                        </SimpleGrid>
                        <Textarea
                          label="Description"
                          minRows={3}
                          autosize
                          value={currentDraft.description}
                          onChange={(e) => updateDraft({ description: e.currentTarget.value })}
                        />
                      </Stack>

                      {/* Matching Options */}
                      <Stack gap="xs">
                        <Text fw={700} size="sm" c="var(--ptb-primary)">Matching Options</Text>
                        <Divider />
                        <Group gap="lg" wrap="wrap">
                          <Switch
                            label="Is Regex"
                            color="cyan"
                            checked={currentDraft.isRegex}
                            onChange={(e) => updateDraft({ isRegex: e.currentTarget.checked })}
                          />
                          <Switch
                            label="Case Sensitive"
                            color="cyan"
                            checked={currentDraft.isCaseSensitive}
                            onChange={(e) => updateDraft({ isCaseSensitive: e.currentTarget.checked })}
                          />
                        </Group>
                      </Stack>

                      <BaseCommandFields
                        value={currentDraft}
                        onChange={(patch) => updateDraft(patch)}
                        pointTypes={pointTypesQuery.data ?? []}
                        requirePointTypeWhenCostPositive
                      />

                      {/* Test Keyword */}
                      <Stack gap="xs">
                        <Text fw={700} size="sm" c="var(--ptb-primary)">Test Keyword</Text>
                        <Divider />
                        <Paper withBorder p="sm" radius="sm">
                          <Stack gap="xs">
                            <Textarea
                              label="Test Message"
                              placeholder="Enter a test message to check if it matches"
                              minRows={2}
                              autosize
                              value={testMessage}
                              onChange={(e) => setTestMessage(e.currentTarget.value)}
                            />
                            <Group justify="space-between" wrap="wrap">
                              <Button
                                size="xs"
                                color="cyan"
                                leftSection={<Play size={14} />}
                                disabled={!currentDraft.commandName.trim() || !testMessage.trim()}
                                onClick={runTestMatch}
                              >
                                Test Match
                              </Button>
                              {testResult !== null && (
                                <Badge color={testResult ? 'ptbSuccess' : 'gray'} size="md">
                                  {testResult ? '[OK] Match!' : '[X] No Match'}
                                </Badge>
                              )}
                            </Group>
                            {testError && (
                              <Alert color="ptbError" icon={<AlertCircle size={16} />}>
                                {testError}
                              </Alert>
                            )}
                          </Stack>
                        </Paper>
                      </Stack>
                    </Stack>
                  </Paper>
                </Stack>
              )}
            </Card>
          </Grid.Col>
        </Grid>
      </Stack>

      <ConfirmDialog
        opened={confirmDeleteOpen}
        title="Delete Keyword"
        message={<>Are you sure you want to delete the keyword <strong>{selectedKeyword?.commandName}</strong>? This cannot be undone.</>}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => selectedKeyword && deleteMutation.mutate(selectedKeyword.id)}
        onClose={() => setConfirmDeleteOpen(false)}
      />
    </Container>
  );
}
