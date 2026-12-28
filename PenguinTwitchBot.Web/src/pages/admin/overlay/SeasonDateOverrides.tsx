import { ActionIcon, Button, Group, NumberInput, Paper, Select, Stack, Text } from '@mantine/core';
import { Plus, Trash2 } from 'lucide-react';
import { useState } from 'react';
import { SEASON_OPTIONS, type EmoteSeasonDateDto } from '../../../api/emoteEffectsApi';
import { MediaUrlPicker } from '../../../components/MediaUrlPicker';

const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'].map((label, i) => ({
  value: String(i + 1),
  label,
}));
const DAYS_IN_MONTH = [31, 29, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31];
const DECORATIONS = SEASON_OPTIONS.filter((o) => o.value !== 'auto');

function DayPicker({ label, month, day, onChange }: { label: string; month: number; day: number; onChange: (month: number, day: number) => void }) {
  const max = DAYS_IN_MONTH[month - 1] ?? 31;
  return (
    <Group gap={4} align="flex-end" wrap="nowrap">
      <Select w={90} label={label} data={MONTHS} value={String(month)} allowDeselect={false} onChange={(v) => v && onChange(Number(v), Math.min(day, DAYS_IN_MONTH[Number(v) - 1]))} />
      <NumberInput w={70} allowDecimal={false} aria-label={`${label} day`} min={1} max={max} value={day} onChange={(v) => onChange(month, typeof v === 'number' ? Math.min(Math.max(1, Math.round(v)), max) : 1)} />
    </Group>
  );
}

let nextRowId = 0;
const newRowId = () => `date-override-${nextRowId++}`;

export function SeasonDateOverrides({ value, onChange }: { value: EmoteSeasonDateDto[]; onChange: (next: EmoteSeasonDateDto[]) => void }) {
  const [ids, setIds] = useState<string[]>(() => value.map(newRowId));
  // Rows get stable keys so removing one never hands its picker (or an upload in progress) to another row.
  const rowIds = ids.length === value.length ? ids : value.map((_, i) => `date-override-loaded-${i}`);
  const update = (id: string, patch: Partial<EmoteSeasonDateDto>) =>
    onChange(value.map((row, i) => (rowIds[i] === id ? { ...row, ...patch } : row)));
  const add = () => {
    const today = new Date();
    const month = today.getMonth() + 1;
    const day = today.getDate();
    setIds([...rowIds, newRowId()]);
    onChange([...value, { startMonth: month, startDay: day, endMonth: month, endDay: day, season: 'birthday', customImage: '' }]);
  };
  const remove = (id: string) => {
    setIds(rowIds.filter((rowId) => rowId !== id));
    onChange(value.filter((_, i) => rowIds[i] !== id));
  };

  return (
    <Stack gap="xs">
      <div>
        <Text size="sm" fw={600}>Date overrides</Text>
        <Text size="xs" c="dimmed">
          Used by Auto every year on these dates, ahead of the built-in seasons. The first match wins. A range can wrap past New Year.
        </Text>
      </div>
      {value.map((row, index) => {
        const id = rowIds[index];
        return (
          <Paper key={id} withBorder p="xs" radius="sm">
            <Stack gap="xs">
              <Group gap="md" align="flex-end" wrap="wrap">
                <DayPicker label="From" month={row.startMonth} day={row.startDay} onChange={(m, d) => update(id, { startMonth: m, startDay: d })} />
                <DayPicker label="To" month={row.endMonth} day={row.endDay} onChange={(m, d) => update(id, { endMonth: m, endDay: d })} />
                <Select w={220} label="Decoration" data={DECORATIONS} value={row.season} allowDeselect={false} onChange={(v) => v && update(id, { season: v })} />
                <ActionIcon variant="subtle" color="ptbError" aria-label="Remove date override" onClick={() => remove(id)}>
                  <Trash2 size={16} />
                </ActionIcon>
              </Group>
              {row.season === 'custom' && (
                <MediaUrlPicker label="Image for these dates" value={row.customImage} onChange={(v) => update(id, { customImage: v })} entityKey={id} required />
              )}
            </Stack>
          </Paper>
        );
      })}
      <Group>
        <Button size="xs" variant="light" leftSection={<Plus size={13} />} onClick={add} disabled={value.length >= 50}>
          Add date override
        </Button>
      </Group>
    </Stack>
  );
}
