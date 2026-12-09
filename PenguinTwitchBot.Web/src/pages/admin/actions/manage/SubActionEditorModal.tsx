import {
  Alert,
  Autocomplete,
  Button,
  Group,
  Loader,
  Modal,
  NumberInput,
  Select,
  Stack,
  Switch,
  Text,
  Textarea,
  TextInput,
} from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { Info } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  fetchSubActionSchema,
  type ActionsWorkspaceBootstrapDto,
  type SaveSubActionPayload,
  type SubActionUIFieldDto,
} from '../../../../api/actionsAdminApi';

function categorizeSubAction(type: string): string {
  if (type.startsWith('Obs')) return 'OBS Studio';
  if (type.startsWith('Fishing')) return 'Fishing & Tournaments';
  if (type.startsWith('Raffle')) return 'Raffles';
  if (
    type.startsWith('Starship') ||
    type.startsWith('Parachute') ||
    type.startsWith('Plinko') ||
    type.startsWith('Balloon') ||
    type.startsWith('Curling') ||
    type.startsWith('Golf') ||
    type.startsWith('Racing') ||
    type.startsWith('UfoClaw') ||
    type.includes('DropGame')
  ) {
    return 'Minigames';
  }
  if (
    type.startsWith('OverlayTimer') ||
    type.startsWith('Credits') ||
    type === 'Fireworks' ||
    type === 'Alert' ||
    type === 'PlaySound' ||
    type.startsWith('Tts')
  ) {
    return 'Alerts, Audio & Overlays';
  }
  if (
    ['SendMessage', 'ReplyToMessage', 'Followage', 'Uptime', 'WatchTime', 'CurrentTime', 'GiveawayPrize'].includes(type)
  ) {
    return 'Chat & Messaging';
  }
  if (
    [
      'SetVariable',
      'SetGlobalVariable',
      'GetGlobalVariable',
      'LogicIfElse',
      'Delay',
      'Break',
      'RandomInt',
      'ForEachViewer',
      'SelectRandomViewers',
      'ExecuteAction',
    ].includes(type)
  ) {
    return 'Logic, Variables & Flow';
  }
  if (
    ['GiftPoints', 'CheckPoints', 'ManagePoints', 'ExecutePointCommand', 'MultiCounter', 'MultiCounterAlert', 'ResetCooldowns'].includes(
      type,
    )
  ) {
    return 'Points, Counters & Cooldowns';
  }
  return 'Commands & Integrations';
}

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

interface SubActionEditorModalProps {
  opened: boolean;
  initial?: SaveSubActionPayload | null;
  bootstrap: ActionsWorkspaceBootstrapDto;
  onClose: () => void;
  onSave: (payload: SaveSubActionPayload) => void;
}

export function SubActionEditorModal({
  opened,
  initial,
  bootstrap,
  onClose,
  onSave,
}: SubActionEditorModalProps) {
  const [subActionType, setSubActionType] = useState(initial?.subActionType ?? 'SendMessage');
  const [text, setText] = useState(initial?.text ?? '');
  const [enabled, setEnabled] = useState(initial?.enabled ?? true);
  const [values, setValues] = useState<Record<string, unknown>>(() => {
    const base = initial?.properties ? { ...initial.properties } : {};
    if (initial?.text && base.Text === undefined && base.Message === undefined) {
      base.Text = initial.text;
    }
    return base;
  });
  const [schemaDepRevision, setSchemaDepRevision] = useState(0);

  const schemaQuery = useQuery({
    queryKey: ['admin-subaction-schema', subActionType, schemaDepRevision],
    queryFn: ({ signal }) => fetchSubActionSchema(subActionType, values, signal),
    enabled: opened && Boolean(subActionType),
  });

  const mergedValues = useMemo(() => {
    const serverDefaults = schemaQuery.data?.values ?? {};
    return { ...serverDefaults, ...values };
  }, [schemaQuery.data?.values, values]);

  const fields = useMemo(() => schemaQuery.data?.fields ?? [], [schemaQuery.data?.fields]);
  const dependsOnSet = useMemo(() => {
    const set = new Set<string>();
    for (const f of fields) {
      for (const dep of f.dependsOn ?? []) {
        set.add(dep);
      }
    }
    return set;
  }, [fields]);

  const selectData = useMemo(() => {
    const grouped = new Map<string, string[]>();
    for (const t of bootstrap.subActionTypes) {
      const cat = categorizeSubAction(t);
      const list = grouped.get(cat) ?? [];
      list.push(t);
      grouped.set(cat, list);
    }
    return Array.from(grouped.entries()).map(([group, items]) => ({ group, items }));
  }, [bootstrap.subActionTypes]);

  const handleTypeChange = (nextType: string | null) => {
    if (!nextType || nextType === subActionType) return;
    setSubActionType(nextType);
    setValues({});
    setText('');
    setSchemaDepRevision((r) => r + 1);
  };

  const updateFieldValue = (propName: string, nextVal: unknown) => {
    setValues((prev) => ({ ...prev, [propName]: nextVal }));
    if (propName === 'Text' || propName === 'Message' || propName === 'File') {
      setText(nextVal == null ? '' : String(nextVal));
    }
    if (dependsOnSet.has(propName)) {
      setSchemaDepRevision((r) => r + 1);
    }
  };

  const handleSubmit = () => {
    const finalProps: Record<string, unknown> = { ...mergedValues, Enabled: enabled };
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
      subActionType,
      text: summaryText,
      enabled,
      properties: fields.length > 0 ? finalProps : initial?.properties ?? null,
    });
  };

  const renderField = (field: SubActionUIFieldDto) => {
    const rawVal = mergedValues[field.propertyName] ?? field.defaultValue ?? '';

    if (field.fieldType === 'Info') {
      return (
        <Alert key={field.propertyName || field.label} color={mapAlertColor(field.severity)} variant="light" icon={<Info size={16} />}>
          <Text size="xs" fw={600}>{field.label}</Text>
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
          onChange={(e) => updateFieldValue(field.propertyName, e.currentTarget.checked)}
        />
      );
    }

    if (field.fieldType === 'Number' || field.fieldType === 'Float') {
      const numVal = typeof rawVal === 'number' ? rawVal : rawVal === '' || rawVal == null ? '' : Number(rawVal);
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
          onChange={(v) => updateFieldValue(field.propertyName, v === '' ? (field.clearable ? null : 0) : v)}
        />
      );
    }

    if (field.fieldType === 'Select') {
      const optionItems: { value: string; label: string }[] = field.selectOptions?.length
        ? field.selectOptions.map((o) => ({ value: o.value, label: o.name }))
        : (field.options ?? []).map((o) => ({ value: o, label: o }));

      const strVal = rawVal == null ? '' : String(rawVal);
      if (field.allowCustomValue) {
        return (
          <Autocomplete
            key={field.propertyName}
            label={field.label}
            description={field.helperText ?? undefined}
            required={field.required}
            data={Array.from(new Set(optionItems.map((o) => o.value)))}
            value={strVal}
            onChange={(v) => updateFieldValue(field.propertyName, v)}
          />
        );
      }

      if (strVal && !optionItems.some((o) => o.value === strVal)) {
        optionItems.unshift({ value: strVal, label: strVal });
      }

      return (
        <Select
          key={field.propertyName}
          label={field.label}
          description={field.helperText ?? undefined}
          required={field.required}
          searchable
          clearable={field.clearable || !field.required}
          data={optionItems}
          value={strVal || null}
          onChange={(v) => updateFieldValue(field.propertyName, v ?? '')}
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
          minRows={field.lines ?? 3}
          autosize
          maxRows={12}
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

  return (
    <Modal opened={opened} onClose={onClose} title={initial ? `Edit Sub-Action: ${subActionType}` : 'Add Sub-Action'} centered size="lg">
      <Stack gap="sm">
        <Select
          label="Sub-Action Type"
          searchable
          data={selectData}
          value={subActionType}
          onChange={handleTypeChange}
        />

        {schemaQuery.isLoading ? (
          <Group justify="center" py="md">
            <Loader size="sm" />
            <Text size="xs" c="dimmed">Loading sub-action fields...</Text>
          </Group>
        ) : fields.length > 0 ? (
          <Stack gap="sm">{fields.map(renderField)}</Stack>
        ) : (
          <Textarea
            label="Sub-Action Payload / Text"
            description="Supports variables like %user%, %rawInput%, and %counter%."
            minRows={4}
            autosize
            maxRows={14}
            value={text}
            onChange={(e) => setText(e.currentTarget.value)}
          />
        )}

        <Switch label="Enabled" checked={enabled} onChange={(e) => setEnabled(e.currentTarget.checked)} />

        <Text size="xs" c="dimmed">
          Tip: You can drag and drop sub-actions in the list to change execution order.
        </Text>

        <Group justify="flex-end" pt="xs">
          <Button variant="default" onClick={onClose}>Cancel</Button>
          <Button onClick={handleSubmit}>{initial ? 'Update Sub-Action' : 'Add Sub-Action'}</Button>
        </Group>
      </Stack>
    </Modal>
  );
}
