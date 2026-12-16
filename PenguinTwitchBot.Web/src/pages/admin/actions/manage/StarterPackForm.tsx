import { Alert, Badge, Button, Card, Checkbox, Collapse, Group, NumberInput, Select, SimpleGrid, Stack, Text, Textarea, TextInput } from '@mantine/core';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { ArrowLeft, Check, ChevronDown, ChevronUp } from 'lucide-react';
import { useState } from 'react';
import {
  createStarterPack,
  STARTER_PACKS_KEY,
  type StarterPackDto,
  type StarterPackItemDto,
  type StarterPackItemResultDto,
} from '../../../../api/actionsAdminApi';

type Field = StarterPackItemDto['fields'][number];
type Values = Record<string, string>;

interface StarterPackFormProps {
  pack: StarterPackDto;
  onCreated: () => void;
  onDone: () => void;
  onBack?: () => void;
}

const isFilled = (item: StarterPackItemDto, values: Values) => item.fields.every((field) => values[field.key]?.trim());

const initialValues = (item: StarterPackItemDto): Values => ({
  ActionName: item.actionName,
  ...Object.fromEntries(item.fields.map((field) => [field.key, field.value])),
});

export function StarterPackForm({ pack, onCreated, onDone, onBack }: StarterPackFormProps) {
  const queryClient = useQueryClient();
  const [values, setValues] = useState(() => Object.fromEntries(pack.items.map((item) => [item.id, initialValues(item)])));
  const [selected, setSelected] = useState(
    () => new Set(pack.items.filter((item) => !item.alreadyAdded && isFilled(item, initialValues(item))).map((item) => item.id)),
  );
  const [expanded, setExpanded] = useState<Set<string>>(() => new Set());
  const [results, setResults] = useState<Record<string, StarterPackItemResultDto>>({});

  const isCreated = (id: string) => results[id]?.status === 'Created';
  const toCreate = pack.items.filter((item) => selected.has(item.id) && !isCreated(item.id));
  const createdCount = pack.items.filter((item) => isCreated(item.id)).length;

  const mutation = useMutation({
    mutationFn: () => createStarterPack(pack.id, toCreate.map((item) => ({ itemId: item.id, values: values[item.id] }))),
    onSuccess: ({ items }) => {
      setResults((previous) => ({ ...previous, ...Object.fromEntries(items.map((result) => [result.itemId, result])) }));
      const needsAttention = items.filter((result) => result.status === 'NeedsChanges' || result.status === 'Failed');
      setExpanded((previous) => new Set([...previous, ...needsAttention.map((result) => result.itemId)]));
      if (items.some((result) => result.status === 'Created')) {
        void queryClient.invalidateQueries({ queryKey: STARTER_PACKS_KEY });
        onCreated();
      }
    },
  });

  const toggle = (set: Set<string>, id: string, on: boolean) => {
    const next = new Set(set);
    if (on) next.add(id);
    else next.delete(id);
    return next;
  };

  const changeValue = (item: StarterPackItemDto, key: string, value: string) => {
    const wasFilled = isFilled(item, values[item.id]);
    const next = { ...values[item.id], [key]: value };
    setValues((previous) => ({ ...previous, [item.id]: next }));
    if (isFilled(item, next) !== wasFilled) setSelected((previous) => toggle(previous, item.id, !wasFilled));
  };

  const problems = toCreate.filter((item) => ['NeedsChanges', 'Failed'].includes(results[item.id]?.status)).length;
  const finished = createdCount > 0 && toCreate.length === 0;

  return (
    <Stack gap="sm">
      <Text size="sm" c="dimmed">
        {pack.description} Untick what you don't want. You can change or delete everything later under Actions.
      </Text>

      {pack.items.map((item) => (
        <StarterPackItemCard
          key={item.id}
          item={item}
          values={values[item.id]}
          result={selected.has(item.id) ? results[item.id] : undefined}
          selected={selected.has(item.id)}
          expanded={expanded.has(item.id)}
          disabled={mutation.isPending}
          onSelect={(on) => setSelected((previous) => toggle(previous, item.id, on))}
          onExpand={(on) => setExpanded((previous) => toggle(previous, item.id, on))}
          onChange={(key, value) => changeValue(item, key, value)}
        />
      ))}

      {mutation.isError && (
        <Alert color="ptbError">{mutation.error instanceof Error ? mutation.error.message : 'Could not create the starter pack.'}</Alert>
      )}
      {problems > 0 && !mutation.isPending && (
        <Alert color="ptbWarning">
          {createdCount > 0
            ? 'Some items were created and some were not. Fix the ones with a message in red, then try again.'
            : 'Nothing was created yet. Fix the items with a message in red, then try again.'}
        </Alert>
      )}
      {finished && <Alert color="ptbSuccess" icon={<Check size={16} />}>Done. These are ready to use now.</Alert>}

      <Group justify="space-between">
        {onBack ? (
          <Button variant="subtle" leftSection={<ArrowLeft size={14} />} disabled={mutation.isPending} onClick={onBack}>
            Back to all recipes
          </Button>
        ) : (
          <span />
        )}
        {finished ? (
          <Button onClick={onDone}>Done</Button>
        ) : (
          <Button loading={mutation.isPending} disabled={toCreate.length === 0} onClick={() => mutation.mutate()}>
            {problems > 0 ? 'Try again' : 'Create'}
          </Button>
        )}
      </Group>
    </Stack>
  );
}

interface StarterPackItemCardProps {
  item: StarterPackItemDto;
  values: Values;
  result?: StarterPackItemResultDto;
  selected: boolean;
  expanded: boolean;
  disabled: boolean;
  onSelect: (selected: boolean) => void;
  onExpand: (expanded: boolean) => void;
  onChange: (key: string, value: string) => void;
}

function StarterPackItemCard({ item, values, result, selected, expanded, disabled, onSelect, onExpand, onChange }: StarterPackItemCardProps) {
  const created = result?.status === 'Created';
  const onlyTheStreamerKnows = item.fields.filter((field) => !field.value);
  const changeable = item.fields.filter((field) => field.value);
  const commands = item.fields.filter((field) => field.type === 'Command').map((field) => `!${values[field.key].trim().replace(/^!+/, '')}`);
  const inputProps = (field: Field) => ({ field, value: values[field.key], disabled: disabled || created, onChange: (value: string) => onChange(field.key, value) });

  return (
    <Card withBorder padding="sm" className="ptb-surface">
      <Stack gap="xs">
        <Group justify="space-between" wrap="nowrap" align="flex-start">
          <Checkbox
            checked={created || selected}
            disabled={disabled || created || !isFilled(item, values)}
            onChange={(event) => onSelect(event.currentTarget.checked)}
            label={item.title}
            description={item.description}
          />
          <Group gap={4} justify="flex-end">
            {commands.map((command) => (
              <Badge key={command} variant="light" tt="none">{command}</Badge>
            ))}
            {created ? (
              <Badge color="ptbSuccess">Created</Badge>
            ) : (
              item.alreadyAdded && <Badge color="gray" variant="light">Already added</Badge>
            )}
          </Group>
        </Group>

        {onlyTheStreamerKnows.map((field) => (
          <FieldInput key={field.key} {...inputProps(field)} />
        ))}

        {!created && (
          <Button
            variant="subtle"
            size="compact-xs"
            style={{ alignSelf: 'flex-start' }}
            aria-expanded={expanded}
            aria-label={`Change the details of ${item.title}`}
            rightSection={expanded ? <ChevronUp size={12} /> : <ChevronDown size={12} />}
            onClick={() => onExpand(!expanded)}
          >
            Change the details
          </Button>
        )}
        <Collapse expanded={expanded && !created}>
          <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
            <TextInput
              size="xs"
              label="Name"
              description="What it's called on the Actions page."
              value={values.ActionName}
              disabled={disabled}
              onChange={(event) => onChange('ActionName', event.currentTarget.value)}
            />
            {changeable.map((field) => (
              <FieldInput key={field.key} {...inputProps(field)} />
            ))}
          </SimpleGrid>
        </Collapse>

        {result && !created && (
          <Text size="xs" c={result.status === 'NotCreated' ? 'dimmed' : 'ptbError'}>{result.message}</Text>
        )}
        {result?.warnings.map((warning) => (
          <Text key={warning} size="xs" c="ptbWarning">{warning}</Text>
        ))}
      </Stack>
    </Card>
  );
}

function FieldInput({ field, value, disabled, onChange }: { field: Field; value: string; disabled: boolean; onChange: (value: string) => void }) {
  const common = { size: 'xs', label: field.label, description: field.helperText || undefined, placeholder: field.placeholder || undefined, disabled } as const;
  switch (field.type) {
    case 'Multiline':
      return <Textarea {...common} autosize minRows={2} value={value} onChange={(event) => onChange(event.currentTarget.value)} />;
    case 'Number':
      return <NumberInput {...common} min={1} allowDecimal={false} value={value} onChange={(next) => onChange(String(next))} />;
    case 'PointType':
      return <Select {...common} data={[...field.options]} allowDeselect={false} value={value} onChange={(next) => next && onChange(next)} />;
    default:
      return (
        <TextInput
          {...common}
          leftSection={field.type === 'Command' ? '!' : undefined}
          value={value}
          onChange={(event) => onChange(event.currentTarget.value)}
        />
      );
  }
}
