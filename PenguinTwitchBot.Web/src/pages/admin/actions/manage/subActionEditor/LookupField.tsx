import { Autocomplete, UnstyledButton, type ComboboxItem } from '@mantine/core';
import { X } from 'lucide-react';
import { useMemo, useState, type Ref } from 'react';

interface LookupFieldProps {
  label: string;
  description?: string;
  required?: boolean;
  options: { value: string; label: string }[];
  value: string;
  onChange: (value: string, isOption: boolean) => void;
  onFocus?: () => void;
  ref?: Ref<HTMLInputElement>;
}

/** Picks from a list or accepts typed text. Shows an option's name while storing its value. */
export function LookupField({ label, description, required, options, value, onChange, onFocus, ref }: LookupFieldProps) {
  // Text being typed stays as typed, even while it happens to match a stored value
  const [typed, setTyped] = useState<string | null>(null);

  const { nameByValue, valueByName } = useMemo(() => {
    const names = new Map<string, string>();
    const values = new Map<string, string>();
    for (const option of options) {
      if (names.has(option.value)) continue;
      const name = values.has(option.label) ? `${option.label} (${option.value})` : option.label;
      names.set(option.value, name);
      values.set(name, option.value);
    }
    return { nameByValue: names, valueByName: values };
  }, [options]);

  return (
    <Autocomplete
      ref={ref}
      label={label}
      description={description}
      required={required}
      limit={200}
      data={Array.from(valueByName.keys())}
      filter={({ options: items, search, limit }) => {
        const all = items as ComboboxItem[];
        const term = search.trim().toLowerCase();
        if (!term || valueByName.has(search) || nameByValue.has(search)) return all.slice(0, limit);
        return all
          .filter((o) => o.value.toLowerCase().includes(term) || (valueByName.get(o.value) ?? '').toLowerCase().includes(term))
          .slice(0, limit);
      }}
      value={typed ?? nameByValue.get(value) ?? value}
      onChange={(text) => {
        setTyped(text);
        const next = valueByName.get(text) ?? text;
        onChange(next, nameByValue.has(next));
      }}
      onFocus={onFocus}
      onBlur={() => setTyped(null)}
      rightSection={
        value ? (
          <UnstyledButton
            onClick={() => {
              setTyped(null);
              onChange('', true);
            }}
            aria-label={`Clear ${label}`}
          >
            <X size={14} />
          </UnstyledButton>
        ) : null
      }
    />
  );
}
