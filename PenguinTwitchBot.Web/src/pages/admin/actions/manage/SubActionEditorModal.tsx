import {
  Accordion,
  Alert,
  Autocomplete,
  Badge,
  Box,
  Button,
  Divider,
  Group,
  Loader,
  Modal,
  NumberInput,
  ScrollArea,
  Select,
  Stack,
  Switch,
  Text,
  Textarea,
  TextInput,
  UnstyledButton,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useQuery } from '@tanstack/react-query';
import {
  ArrowLeft,
  Brain,
  ChevronRight,
  Code,
  Film,
  Fish,
  Gamepad2,
  GitBranch,
  Info,
  MessageSquare,
  Search,
  Sparkles,
  Ticket,
  Timer,
  Users,
  Video,
  X,
} from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import {
  fetchAvailableVariables,
  fetchSubActionCatalog,
  fetchSubActionSchema,
  type ActionsWorkspaceBootstrapDto,
  type SaveSubActionPayload,
  type SaveTriggerPayload,
  type SubActionCatalogItemDto,
  type SubActionCategoryDto,
  type SubActionUIFieldDto,
} from '../../../../api/actionsAdminApi';
import { AlertSubActionEditor, type AlertSubActionValues } from './AlertSubActionEditor';
import { PlaySoundSubActionEditor } from './PlaySoundSubActionEditor';
import { QueryErrorAlert } from '../../../../components/QueryErrorAlert';

type WizardStep = 'SelectCategory' | 'SelectSubAction' | 'Configure';

function mapAlertColor(severity?: string | null): string {
  switch ((severity ?? '').toLowerCase()) {
    case 'warning':
      return 'ptbWarning';
    case 'error':
      return 'ptbError';
    case 'success':
      return 'ptbSuccess';
    default:
      return 'ptbInfo';
  }
}

function getCategoryVisual(categoryId: string): { icon: React.ReactNode; color: string } {
  switch (categoryId) {
    case 'chat-media':
      return { icon: <MessageSquare size={18} />, color: 'var(--mantine-color-ptbPrimary-filled)' };
    case 'fishing':
      return { icon: <Fish size={18} />, color: 'var(--mantine-color-ptbInfo-filled)' };
    case 'logic-flow':
      return { icon: <GitBranch size={18} />, color: 'var(--mantine-color-ptbSecondary-filled)' };
    case 'obs':
      return { icon: <Video size={18} />, color: 'var(--mantine-color-ptbWarning-filled)' };
    case 'overlay-timer':
      return { icon: <Timer size={18} />, color: 'var(--mantine-color-ptbSuccess-filled)' };
    case 'credits':
      return { icon: <Film size={18} />, color: 'var(--mantine-color-ptbWarning-filled)' };
    case 'points-rewards':
      return { icon: <Sparkles size={18} />, color: 'var(--mantine-color-ptbWarning-filled)' };
    case 'raffles':
      return { icon: <Ticket size={18} />, color: 'var(--mantine-color-ptbPrimary-filled)' };
    case 'twitch-viewers':
      return { icon: <Users size={18} />, color: 'var(--mantine-color-ptbInfo-filled)' };
    case 'variables-utilities':
      return { icon: <Code size={18} />, color: 'var(--ptb-text-primary)' };
    case 'ai':
      return { icon: <Brain size={18} />, color: 'var(--mantine-color-ptbSecondary-filled)' };
    case 'minigames':
      return { icon: <Gamepad2 size={18} />, color: 'var(--mantine-color-ptbSuccess-filled)' };
    default:
      return { icon: <Code size={18} />, color: 'var(--mantine-color-ptbPrimary-filled)' };
  }
}

function getCategoryDisplayName(item: SubActionCatalogItemDto, category: SubActionCategoryDto): string {
  const name = item.displayName;
  const prefix = `${category.name} - `;
  if (name.toLowerCase().startsWith(prefix.toLowerCase())) {
    return name.slice(prefix.length);
  }
  if (category.id === 'obs' && name.toLowerCase().startsWith('obs - ')) {
    return name.slice('OBS - '.length);
  }
  return name;
}

function startsWithVowelSound(text: string): boolean {
  if (!text) return false;
  return ['A', 'E', 'I', 'O', 'U'].includes(text[0].toUpperCase());
}

function getMinigameSortOrder(type: string): number {
  if (['ParachuteDrop', 'PlinkoDrop', 'BalloonAscent', 'CurlingSlide', 'GolfPutt', 'RacingJoin'].includes(type)) {
    return 0;
  }
  if (['ParachuteDroplets', 'ParachuteRockets', 'BalloonHazards'].includes(type)) {
    return 1;
  }
  if (
    [
      'ParachuteStartSession',
      'PlinkoStartSession',
      'BalloonStartSession',
      'CurlingStartSession',
      'GolfStartSession',
      'RacingStartSession',
      'StarshipStartExpedition',
    ].includes(type)
  ) {
    return 2;
  }
  if (
    [
      'ParachuteStopSession',
      'PlinkoStopSession',
      'BalloonStopSession',
      'CurlingStopSession',
      'GolfStopSession',
      'RacingStopSession',
      'StarshipStopExpedition',
      'StopDropGameSession',
    ].includes(type)
  ) {
    return 3;
  }
  return 4;
}

interface SubActionEditorModalProps {
  opened: boolean;
  initial?: SaveSubActionPayload | null;
  bootstrap?: ActionsWorkspaceBootstrapDto;
  actionId?: string | null;
  isCatchSubAction?: boolean;
  triggers?: SaveTriggerPayload[];
  previousSubActions?: SaveSubActionPayload[];
  onClose: () => void;
  onSave: (payload: SaveSubActionPayload) => void;
}

export function SubActionEditorModal({
  opened,
  initial,
  actionId,
  isCatchSubAction = false,
  triggers,
  previousSubActions,
  onClose,
  onSave,
}: SubActionEditorModalProps) {
  const isEditMode = Boolean(initial);
  const [step, setStep] = useState<WizardStep>(isEditMode ? 'Configure' : 'SelectCategory');
  const [previousStep, setPreviousStep] = useState<WizardStep>('SelectCategory');
  const [selectedCategory, setSelectedCategory] = useState<SubActionCategoryDto | null>(null);
  const [selectedMinigameGroup, setSelectedMinigameGroup] = useState<string | null>(null);
  const [searchText, setSearchText] = useState('');

  const [subActionType, setSubActionType] = useState(initial?.subActionType ?? '');
  const [text, setText] = useState(initial?.text ?? '');
  const [enabled, setEnabled] = useState(initial?.enabled ?? true);
  const [values, setValues] = useState<Record<string, unknown>>(() => {
    const base = initial?.properties ? { ...initial.properties } : {};
    if (initial?.text && base.Text === undefined && base.Message === undefined) {
      base.Text = initial.text;
    }
    if (initial) {
      base.Enabled = initial.enabled;
    }
    return base;
  });
  const [schemaDepRevision, setSchemaDepRevision] = useState(0);
  const [validationError, setValidationError] = useState<string | null>(null);
  const debounceTimerRef = useRef<number | null>(null);
  const valuesRef = useRef<Record<string, unknown>>(values);

  useEffect(() => {
    valuesRef.current = values;
  }, [values]);

  useEffect(() => {
    return () => {
      if (debounceTimerRef.current !== null) {
        window.clearTimeout(debounceTimerRef.current);
      }
    };
  }, []);

  const catalogQuery = useQuery({
    queryKey: ['admin-subaction-catalog'],
    queryFn: ({ signal }) => fetchSubActionCatalog(signal),
    enabled: opened,
    staleTime: 60_000,
  });

  // Do not pass AbortSignal to POST queries so HTTP/1.1 bodies are not aborted mid-flight in Kestrel.
  // Keeping previous data for the same subActionType keeps inputs mounted and focused while enhanced fields (e.g. OBS scenes/sources) refresh.
  const schemaQuery = useQuery({
    queryKey: ['admin-subaction-schema', subActionType, schemaDepRevision],
    queryFn: () => fetchSubActionSchema(subActionType, valuesRef.current),
    enabled: opened && step === 'Configure' && Boolean(subActionType),
    placeholderData: (prev) => (prev?.subActionType === subActionType ? prev : undefined),
  });

  const variablesSignature = useMemo(
    () =>
      JSON.stringify({
        triggers: (triggers ?? []).map((t) => [t.type, t.name, t.configuration, t.enabled, t.commandId, t.defaultCommandId, t.keywordId, t.timerGroupId]),
        prev: (previousSubActions ?? []).map((s) => [s.subActionType, s.text, s.enabled, s.properties]),
      }),
    [triggers, previousSubActions],
  );

  const variablesQuery = useQuery({
    queryKey: ['admin-subaction-variables', actionId ?? null, isCatchSubAction, variablesSignature],
    queryFn: () => fetchAvailableVariables(actionId ?? null, isCatchSubAction, triggers, previousSubActions),
    enabled: opened && step === 'Configure',
    staleTime: 0,
  });

  const mergedValues = useMemo(() => {
    const serverDefaults = schemaQuery.data?.values ?? {};
    return { ...serverDefaults, ...values };
  }, [schemaQuery.data?.values, values]);

  const fields = useMemo(() => schemaQuery.data?.fields ?? [], [schemaQuery.data?.fields]);
  const hasEnabledField = useMemo(
    () => fields.some((f) => f.propertyName.toLowerCase() === 'enabled'),
    [fields],
  );

  const dependsOnSet = useMemo(() => {
    const set = new Set<string>();
    for (const f of fields) {
      for (const dep of f.dependsOn ?? []) {
        set.add(dep);
      }
    }
    return set;
  }, [fields]);

  const catalogItems = useMemo(() => catalogQuery.data?.items ?? [], [catalogQuery.data?.items]);
  const categories = useMemo(() => catalogQuery.data?.categories ?? [], [catalogQuery.data?.categories]);
  const minigameGroups = useMemo(() => catalogQuery.data?.minigameGroups ?? [], [catalogQuery.data?.minigameGroups]);
  const ufoClawPresets = useMemo(() => catalogQuery.data?.ufoClawPresets ?? [], [catalogQuery.data?.ufoClawPresets]);

  const categoryByName = useMemo(() => {
    const map = new Map<string, SubActionCategoryDto>();
    for (const c of categories) {
      map.set(c.name.toLowerCase(), c);
    }
    return map;
  }, [categories]);

  const searchResults = useMemo(() => {
    const q = searchText.trim().toLowerCase();
    if (!q) return [];
    return catalogItems
      .filter((item) => item.isAvailable && !item.isHiddenFromPicker)
      .filter(
        (item) =>
          item.displayName.toLowerCase().includes(q) ||
          item.description.toLowerCase().includes(q) ||
          item.category.toLowerCase().includes(q) ||
          (item.minigameGroup ?? '').toLowerCase().includes(q),
      )
      .sort((a, b) => a.displayName.localeCompare(b.displayName));
  }, [catalogItems, searchText]);

  const categoryItems = useMemo(() => {
    if (!selectedCategory) return [];
    return catalogItems
      .filter(
        (item) =>
          item.isAvailable &&
          !item.isHiddenFromPicker &&
          item.category.toLowerCase() === selectedCategory.name.toLowerCase(),
      )
      .sort((a, b) =>
        getCategoryDisplayName(a, selectedCategory).localeCompare(getCategoryDisplayName(b, selectedCategory)),
      );
  }, [catalogItems, selectedCategory]);

  const minigameGroupItems = useMemo(() => {
    if (!selectedMinigameGroup) return [];
    return catalogItems
      .filter(
        (item) =>
          item.isAvailable &&
          !item.isHiddenFromPicker &&
          item.category.toLowerCase() === 'minigames' &&
          item.minigameGroup === selectedMinigameGroup,
      )
      .sort((a, b) => {
        const diff = getMinigameSortOrder(a.type) - getMinigameSortOrder(b.type);
        return diff !== 0 ? diff : a.displayName.localeCompare(b.displayName);
      });
  }, [catalogItems, selectedMinigameGroup]);

  const currentCatalogItem = useMemo(
    () => catalogItems.find((i) => i.type.toLowerCase() === subActionType.toLowerCase()) ?? null,
    [catalogItems, subActionType],
  );

  const currentCategoryVisual = useMemo(() => {
    if (selectedCategory) return getCategoryVisual(selectedCategory.id);
    if (currentCatalogItem) {
      const cat = categoryByName.get(currentCatalogItem.category.toLowerCase());
      if (cat) return getCategoryVisual(cat.id);
    }
    return getCategoryVisual('');
  }, [categoryByName, currentCatalogItem, selectedCategory]);

  const handleSelectCategory = (cat: SubActionCategoryDto) => {
    setSelectedCategory(cat);
    setSelectedMinigameGroup(null);
    setPreviousStep('SelectCategory');
    setStep('SelectSubAction');
  };

  const scheduleSchemaRefresh = (immediate: boolean) => {
    if (debounceTimerRef.current !== null) {
      window.clearTimeout(debounceTimerRef.current);
      debounceTimerRef.current = null;
    }
    if (immediate) {
      setSchemaDepRevision((r) => r + 1);
    } else {
      debounceTimerRef.current = window.setTimeout(() => {
        debounceTimerRef.current = null;
        setSchemaDepRevision((r) => r + 1);
      }, 250);
    }
  };

  const handleSelectType = (type: string, initialProps: Record<string, unknown> = {}) => {
    setSubActionType(type);
    valuesRef.current = initialProps;
    setValues(initialProps);
    setText('');
    setEnabled(initial?.enabled ?? true);
    setValidationError(null);
    setPreviousStep(step);
    setStep('Configure');
    scheduleSchemaRefresh(true);
  };

  const handleGoBack = () => {
    if (step === 'Configure') {
      setValidationError(null);
      setStep(previousStep);
      return;
    }
    if (step === 'SelectSubAction') {
      if (selectedCategory?.id === 'minigames' && selectedMinigameGroup) {
        setSelectedMinigameGroup(null);
      } else {
        setStep('SelectCategory');
      }
    }
  };

  const updateFieldValue = (propName: string, nextVal: unknown, refreshImmediate = false) => {
    const nextValues = { ...valuesRef.current, [propName]: nextVal };
    valuesRef.current = nextValues;
    setValues(nextValues);
    setValidationError(null);
    if (propName === 'Enabled') {
      setEnabled(Boolean(nextVal));
    }
    if (propName === 'Text' || propName === 'Message' || propName === 'File') {
      setText(nextVal == null ? '' : String(nextVal));
    }
    scheduleSchemaRefresh(refreshImmediate || propName === 'OBSConnectionId' || dependsOnSet.has(propName));
  };

  const updateMultipleValues = (patch: Record<string, unknown>) => {
    const nextValues = { ...valuesRef.current, ...patch };
    valuesRef.current = nextValues;
    setValues(nextValues);
    setValidationError(null);
    if ('Enabled' in patch) {
      setEnabled(Boolean(patch.Enabled));
    }
    if (typeof patch.Text === 'string') {
      setText(patch.Text);
    }
  };

  const effectiveSubActionType = schemaQuery.data?.subActionType ?? subActionType;
  const displayName =
    schemaQuery.data?.displayName ?? currentCatalogItem?.displayName ?? effectiveSubActionType;

  // Compute client-side quick check for PlaySound / Alert plus server-side validationError
  const localValidationError = useMemo(() => {
    if (validationError) return validationError;
    if (effectiveSubActionType === 'PlaySound') {
      const f = String(mergedValues.File ?? '');
      if (!f.trim()) return 'Please select a sound file.';
      return null;
    }
    if (effectiveSubActionType === 'Alert') {
      const t = String(mergedValues.Text ?? '');
      const f = String(mergedValues.File ?? '');
      const a = String(mergedValues.AudioFile ?? '');
      if (!t.trim() && !f.trim() && !a.trim()) return 'Alert requires text, a media file, or an audio file.';
      return null;
    }
    return schemaQuery.data?.validationError ?? null;
  }, [effectiveSubActionType, mergedValues.AudioFile, mergedValues.File, mergedValues.Text, schemaQuery.data?.validationError, validationError]);

  const handleSubmit = () => {
    if (localValidationError) return;
    const finalEnabled = enabled;
    const finalProps: Record<string, unknown> = { ...mergedValues, Enabled: finalEnabled };
    const summaryText =
      typeof finalProps.Message === 'string' && finalProps.Message
        ? finalProps.Message
        : typeof finalProps.Text === 'string' && finalProps.Text
          ? finalProps.Text
          : typeof finalProps.File === 'string' && finalProps.File
            ? finalProps.File
            : text;

    onSave({
      id: initial?.id ?? null,
      index: initial?.index ?? 0,
      subActionType: effectiveSubActionType,
      text: summaryText,
      enabled: finalEnabled,
      properties:
        fields.length > 0 || effectiveSubActionType === 'PlaySound' || effectiveSubActionType === 'Alert'
          ? finalProps
          : initial?.properties ?? null,
      trueSubActions: initial?.trueSubActions ?? null,
      falseSubActions: initial?.falseSubActions ?? null,
    });
  };

  const renderField = (field: SubActionUIFieldDto) => {
    const rawVal = mergedValues[field.propertyName] ?? field.defaultValue ?? '';

    if (field.fieldType === 'Info') {
      return (
        <Alert
          key={field.propertyName || field.label}
          color={mapAlertColor(field.severity)}
          variant="light"
          icon={<Info size={16} />}
        >
          <Text size="xs" fw={600}>
            {field.label}
          </Text>
          {field.helperText && <Text size="xs">{field.helperText}</Text>}
        </Alert>
      );
    }

    if (field.fieldType === 'Switch') {
      const checked = rawVal === true || String(rawVal).toLowerCase() === 'true';
      return (
        <Switch
          key={field.propertyName}
          label={field.label}
          description={field.helperText ?? undefined}
          checked={checked}
          onChange={(e) => updateFieldValue(field.propertyName, e.currentTarget.checked, true)}
        />
      );
    }

    if (field.fieldType === 'Number' || field.fieldType === 'Float') {
      const numVal =
        typeof rawVal === 'number' ? rawVal : rawVal === '' || rawVal == null ? '' : Number(rawVal);
      return (
        <NumberInput
          key={field.propertyName}
          label={field.label}
          description={field.helperText ?? undefined}
          required={field.required}
          allowDecimal={field.fieldType === 'Float'}
          min={typeof field.min === 'number' ? field.min : undefined}
          max={typeof field.max === 'number' ? field.max : undefined}
          step={typeof field.step === 'number' ? field.step : undefined}
          value={Number.isNaN(numVal) ? '' : numVal}
          onChange={(v) =>
            updateFieldValue(field.propertyName, v === '' ? (field.clearable ? null : 0) : v)
          }
        />
      );
    }

    if (field.fieldType === 'Select') {
      const optionItems: { value: string; label: string }[] = field.selectOptions?.length
        ? field.selectOptions.map((o) => ({ value: o.value, label: o.name }))
        : (field.options ?? []).map((o) => ({ value: o, label: o }));

      const strVal = rawVal == null ? '' : String(rawVal);
      if (field.allowCustomValue) {
        const labelByValue = new Map<string, string>();
        for (const o of optionItems) {
          if (!labelByValue.has(o.value)) {
            labelByValue.set(o.value, o.label);
          }
        }
        const uniqueValues = Array.from(labelByValue.keys());
        return (
          <Autocomplete
            key={field.propertyName}
            label={field.label}
            description={field.helperText ?? undefined}
            required={field.required}
            limit={200}
            data={uniqueValues}
            renderOption={({ option }) => {
              const display = labelByValue.get(option.value);
              return display && display !== option.value ? (
                <Text size="sm">{display}</Text>
              ) : (
                <Text size="sm">{option.value}</Text>
              );
            }}
            value={strVal}
            rightSection={
              strVal ? (
                <UnstyledButton
                  onClick={() => updateFieldValue(field.propertyName, '', true)}
                  aria-label={`Clear ${field.label}`}
                >
                  <X size={14} />
                </UnstyledButton>
              ) : null
            }
            onChange={(v) => updateFieldValue(field.propertyName, v, labelByValue.has(v))}
          />
        );
      }

      if (strVal && !optionItems.some((o) => o.value === strVal)) {
        optionItems.unshift({ value: strVal, label: strVal });
      }

      const selectValue = optionItems.some((o) => o.value === strVal) ? strVal : strVal || null;
      return (
        <Select
          key={field.propertyName}
          label={field.label}
          description={field.helperText ?? undefined}
          required={field.required}
          searchable
          clearable={field.clearable || !field.required}
          data={optionItems}
          value={selectValue}
          onChange={(v) => updateFieldValue(field.propertyName, v ?? '', true)}
        />
      );
    }

    if (field.fieldType === 'TextArea') {
      return (
        <Textarea
          key={field.propertyName}
          label={field.label}
          description={field.helperText ?? undefined}
          required={field.required}
          rows={field.lines ?? 3}
          value={rawVal == null ? '' : String(rawVal)}
          onChange={(e) => updateFieldValue(field.propertyName, e.currentTarget.value)}
        />
      );
    }

    return (
      <TextInput
        key={field.propertyName}
        label={field.label}
        description={field.helperText ?? undefined}
        required={field.required}
        value={rawVal == null ? '' : String(rawVal)}
        onChange={(e) => updateFieldValue(field.propertyName, e.currentTarget.value)}
      />
    );
  };

  const parsedAlertVolume =
    typeof mergedValues.Volume === 'number' && Number.isFinite(mergedValues.Volume)
      ? mergedValues.Volume
      : mergedValues.Volume !== '' && mergedValues.Volume != null && Number.isFinite(Number(mergedValues.Volume))
        ? Number(mergedValues.Volume)
        : 0.8;

  const alertValues: AlertSubActionValues = {
    Text: String(mergedValues.Text ?? ''),
    File: String(mergedValues.File ?? ''),
    AudioFile: String(mergedValues.AudioFile ?? ''),
    Duration: typeof mergedValues.Duration === 'number' ? mergedValues.Duration : Number(mergedValues.Duration ?? 5) || 5,
    Volume: parsedAlertVolume,
    CSS: String(mergedValues.CSS ?? ''),
    AlertChannel: String(mergedValues.AlertChannel ?? ''),
    Enabled: mergedValues.Enabled === undefined ? enabled : Boolean(mergedValues.Enabled),
  };

  const variables = variablesQuery.data ?? [];

  const formatVariableToken = (name: string) => {
    if (name === '$math') return '$math()$';
    return name.startsWith('$') ? name : `%${name}%`;
  };

  const copyVariableToken = async (name: string) => {
    const token = formatVariableToken(name);
    try {
      await navigator.clipboard.writeText(token);
      notifications.show({ color: 'ptbSuccess', message: `Copied ${token}` });
    } catch {
      notifications.show({ color: 'ptbInfo', message: token });
    }
  };

  const listRowStyle: React.CSSProperties = {
    width: '100%',
    padding: '10px 12px',
    borderRadius: 6,
    cursor: 'pointer',
  };

  return (
    <Modal
      opened={opened}
      onClose={onClose}
      title={isEditMode ? 'Edit SubAction' : 'Add SubAction'}
      centered
      size="lg"
    >
      <Stack gap="md">
        {step === 'SelectCategory' && (
          <Stack gap="sm">
            <div>
              <Text size="lg" fw={600}>
                Select SubAction Type
              </Text>
              <Text size="sm" c="dimmed">
                Choose a category or search for an action
              </Text>
            </div>

            <TextInput
              placeholder="Search subactions..."
              leftSection={<Search size={16} />}
              rightSection={
                searchText ? (
                  <UnstyledButton onClick={() => setSearchText('')} aria-label="Clear search">
                    <X size={14} />
                  </UnstyledButton>
                ) : null
              }
              value={searchText}
              onChange={(e) => setSearchText(e.currentTarget.value)}
            />

            {catalogQuery.isError && !catalogQuery.data ? (
              <QueryErrorAlert
                title="Could not load sub-actions"
                error={catalogQuery.error}
                onRetry={() => void catalogQuery.refetch()}
              />
            ) : catalogQuery.isLoading ? (
              <Group justify="center" py="lg">
                <Loader size="sm" />
                <Text size="sm" c="dimmed">
                  Loading sub-actions...
                </Text>
              </Group>
            ) : (
              <ScrollArea.Autosize mah={420} offsetScrollbars>
                <Stack gap={0}>
                  {!searchText.trim() ? (
                    categories.map((cat) => {
                      const vis = getCategoryVisual(cat.id);
                      return (
                        <Box key={cat.id}>
                          <UnstyledButton
                            style={listRowStyle}
                            className="ptb-hover-row"
                            onClick={() => handleSelectCategory(cat)}
                          >
                            <Group justify="space-between" wrap="nowrap">
                              <Group gap="sm" wrap="nowrap">
                                <Box style={{ color: vis.color, display: 'flex' }}>{vis.icon}</Box>
                                <div>
                                  <Text size="sm" fw={600}>
                                    {cat.name}
                                  </Text>
                                  <Text size="xs" c="dimmed">
                                    {cat.description}
                                  </Text>
                                </div>
                              </Group>
                              <ChevronRight size={16} />
                            </Group>
                          </UnstyledButton>
                          <Divider />
                        </Box>
                      );
                    })
                  ) : searchResults.length === 0 ? (
                    <Text size="sm" c="dimmed" ta="center" py="lg">
                      No sub-actions match "{searchText.trim()}".
                    </Text>
                  ) : (
                    searchResults.map((item) => {
                      const cat = categoryByName.get(item.category.toLowerCase());
                      const vis = getCategoryVisual(cat?.id ?? '');
                      return (
                        <Box key={item.type}>
                          <UnstyledButton
                            style={listRowStyle}
                            className="ptb-hover-row"
                            onClick={() => handleSelectType(item.type)}
                          >
                            <Group gap="sm" wrap="nowrap">
                              <Box style={{ color: vis.color, display: 'flex' }}>{vis.icon}</Box>
                              <div style={{ flex: 1 }}>
                                <Group gap="xs" wrap="wrap">
                                  <Text size="sm" fw={600}>
                                    {item.displayName}
                                  </Text>
                                  <Badge size="xs" variant="outline">
                                    {item.category}
                                  </Badge>
                                </Group>
                                <Text size="xs" c="dimmed">
                                  {item.description}
                                </Text>
                              </div>
                            </Group>
                          </UnstyledButton>
                          <Divider />
                        </Box>
                      );
                    })
                  )}
                </Stack>
              </ScrollArea.Autosize>
            )}
          </Stack>
        )}

        {step === 'SelectSubAction' && selectedCategory && (
          <Stack gap="sm">
            {selectedCategory.id === 'minigames' ? (
              !selectedMinigameGroup ? (
                <>
                  <Text size="sm" fw={600}>
                    Minigames - Select a minigame to configure:
                  </Text>
                  <ScrollArea.Autosize mah={440} offsetScrollbars>
                    <Stack gap={0}>
                      {minigameGroups.map((group) => (
                        <Box key={group.groupKey}>
                          <UnstyledButton
                            style={listRowStyle}
                            className="ptb-hover-row"
                            onClick={() => setSelectedMinigameGroup(group.groupKey)}
                          >
                            <Group justify="space-between" wrap="nowrap">
                              <Group gap="sm" wrap="nowrap">
                                <Box style={{ color: 'var(--mantine-color-ptbSuccess-filled)', display: 'flex' }}>
                                  <Gamepad2 size={18} />
                                </Box>
                                <div>
                                  <Text size="sm" fw={600}>
                                    {group.title}
                                  </Text>
                                  <Text size="xs" c="dimmed">
                                    {group.description}
                                  </Text>
                                </div>
                              </Group>
                              <ChevronRight size={16} />
                            </Group>
                          </UnstyledButton>
                          <Divider />
                        </Box>
                      ))}
                    </Stack>
                  </ScrollArea.Autosize>
                </>
              ) : selectedMinigameGroup === 'UFO Claw Machine' ? (
                <>
                  <Text size="sm" fw={600}>
                    {selectedMinigameGroup} Actions - Select an operation:
                  </Text>
                  <ScrollArea.Autosize mah={440} offsetScrollbars>
                    <Stack gap={0}>
                      {ufoClawPresets.map((preset) => (
                        <Box key={preset.operation}>
                          <UnstyledButton
                            style={listRowStyle}
                            className="ptb-hover-row"
                            onClick={() =>
                              handleSelectType('UfoClawControl', { Operation: preset.operation })
                            }
                          >
                            <Group gap="sm" wrap="nowrap">
                              <Box style={{ color: 'var(--mantine-color-ptbInfo-filled)', display: 'flex' }}>
                                <Gamepad2 size={18} />
                              </Box>
                              <div>
                                <Text size="sm" fw={600}>
                                  {preset.title}
                                </Text>
                                <Text size="xs" c="dimmed">
                                  {preset.description}
                                </Text>
                              </div>
                            </Group>
                          </UnstyledButton>
                          <Divider />
                        </Box>
                      ))}
                    </Stack>
                  </ScrollArea.Autosize>
                </>
              ) : (
                <>
                  <Text size="sm" fw={600}>
                    {selectedMinigameGroup} Actions - Select a sub-action:
                  </Text>
                  <ScrollArea.Autosize mah={440} offsetScrollbars>
                    <Stack gap={0}>
                      {minigameGroupItems.map((item) => (
                        <Box key={item.type}>
                          <UnstyledButton
                            style={listRowStyle}
                            className="ptb-hover-row"
                            onClick={() => handleSelectType(item.type)}
                          >
                            <Group gap="sm" wrap="nowrap">
                              <Box style={{ color: 'var(--mantine-color-ptbSuccess-filled)', display: 'flex' }}>
                                <Gamepad2 size={18} />
                              </Box>
                              <div>
                                <Text size="sm" fw={600}>
                                  {item.displayName}
                                </Text>
                                <Text size="xs" c="dimmed">
                                  {item.description}
                                </Text>
                              </div>
                            </Group>
                          </UnstyledButton>
                          <Divider />
                        </Box>
                      ))}
                    </Stack>
                  </ScrollArea.Autosize>
                </>
              )
            ) : (
              <>
                <div>
                  <Group gap="xs">
                    <Box style={{ color: getCategoryVisual(selectedCategory.id).color, display: 'flex' }}>
                      {getCategoryVisual(selectedCategory.id).icon}
                    </Box>
                    <Text size="lg" fw={600}>
                      {selectedCategory.name} Actions
                    </Text>
                  </Group>
                  <Text size="sm" c="dimmed">
                    Select {startsWithVowelSound(selectedCategory.name) ? 'an' : 'a'}{' '}
                    {selectedCategory.name} action type
                  </Text>
                </div>

                <ScrollArea.Autosize mah={420} offsetScrollbars>
                  <Stack gap={0}>
                    {categoryItems.map((item) => {
                      const vis = getCategoryVisual(selectedCategory.id);
                      return (
                        <Box key={item.type}>
                          <UnstyledButton
                            style={listRowStyle}
                            className="ptb-hover-row"
                            onClick={() => handleSelectType(item.type)}
                          >
                            <Group gap="sm" wrap="nowrap">
                              <Box style={{ color: vis.color, display: 'flex' }}>{vis.icon}</Box>
                              <div>
                                <Text size="sm" fw={600}>
                                  {getCategoryDisplayName(item, selectedCategory)}
                                </Text>
                                <Text size="xs" c="dimmed">
                                  {item.description}
                                </Text>
                              </div>
                            </Group>
                          </UnstyledButton>
                          <Divider />
                        </Box>
                      );
                    })}
                  </Stack>
                </ScrollArea.Autosize>
              </>
            )}
          </Stack>
        )}

        {step === 'Configure' && (
          <Stack gap="sm">
            <Group gap="xs">
              <Box style={{ color: currentCategoryVisual.color, display: 'flex' }}>
                {currentCategoryVisual.icon}
              </Box>
              <Text size="lg" fw={600}>
                Configure {displayName}
              </Text>
              {schemaQuery.isFetching && !schemaQuery.isLoading && <Loader size={14} />}
            </Group>

            {localValidationError && (
              <Alert color="ptbError" variant="light">
                {localValidationError}
              </Alert>
            )}

            {effectiveSubActionType === 'PlaySound' ? (
              <PlaySoundSubActionEditor
                file={String(mergedValues.File ?? '')}
                enabled={mergedValues.Enabled === undefined ? enabled : Boolean(mergedValues.Enabled)}
                onFileChange={(f) => updateFieldValue('File', f)}
                onEnabledChange={(en) => updateFieldValue('Enabled', en)}
              />
            ) : effectiveSubActionType === 'Alert' ? (
              <AlertSubActionEditor
                values={alertValues}
                onChange={(patch) => updateMultipleValues(patch as Record<string, unknown>)}
              />
            ) : schemaQuery.isError && !schemaQuery.data ? (
              <QueryErrorAlert
                title="Could not load sub-action fields"
                error={schemaQuery.error}
                onRetry={() => void schemaQuery.refetch()}
              />
            ) : schemaQuery.isLoading ? (
              <Group justify="center" py="md">
                <Loader size="sm" />
                <Text size="xs" c="dimmed">
                  Loading sub-action fields...
                </Text>
              </Group>
            ) : fields.length > 0 ? (
              <Stack gap="sm">
                {fields.map(renderField)}
                {!hasEnabledField && (
                  <Switch
                    label="Enabled"
                    color="ptbSuccess"
                    checked={enabled}
                    onChange={(e) => setEnabled(e.currentTarget.checked)}
                  />
                )}
              </Stack>
            ) : (
              <Stack gap="sm">
                <Textarea
                  label="Text/Value"
                  rows={3}
                  value={text}
                  onChange={(e) => setText(e.currentTarget.value)}
                />
                <Switch
                  label="Enabled"
                  color="ptbSuccess"
                  checked={enabled}
                  onChange={(e) => setEnabled(e.currentTarget.checked)}
                />
              </Stack>
            )}

            {variables.length > 0 && (
              <Accordion variant="contained" radius="md" mt="xs">
                <Accordion.Item value="variables">
                  <Accordion.Control icon={<Code size={16} />}>
                    Available Variables ({variables.length})
                  </Accordion.Control>
                  <Accordion.Panel>
                    <ScrollArea.Autosize mah={200} offsetScrollbars>
                      <Group gap={6} wrap="wrap">
                        {variables.map((v) => (
                          <Badge
                            key={`${v.category}-${v.name}`}
                            variant="outline"
                            style={{ cursor: 'pointer' }}
                            title={`${v.description}${v.exampleValue ? ` (e.g. ${v.exampleValue})` : ''}`}
                            onClick={() => void copyVariableToken(v.name)}
                          >
                            {formatVariableToken(v.name)}
                          </Badge>
                        ))}
                      </Group>
                    </ScrollArea.Autosize>
                  </Accordion.Panel>
                </Accordion.Item>
              </Accordion>
            )}
          </Stack>
        )}

        <Group justify="space-between" pt="xs">
          <div>
            {step !== 'SelectCategory' && (
              <Button variant="subtle" leftSection={<ArrowLeft size={14} />} onClick={handleGoBack}>
                Back
              </Button>
            )}
          </div>
          <Group gap="xs">
            <Button variant="default" onClick={onClose}>
              Cancel
            </Button>
            {step === 'Configure' && (
              <Button
                onClick={handleSubmit}
                disabled={schemaQuery.isLoading || (schemaQuery.isError && !schemaQuery.data) || Boolean(localValidationError)}
              >
                {isEditMode ? 'Update SubAction' : 'Add SubAction'}
              </Button>
            )}
          </Group>
        </Group>
      </Stack>
    </Modal>
  );
}
