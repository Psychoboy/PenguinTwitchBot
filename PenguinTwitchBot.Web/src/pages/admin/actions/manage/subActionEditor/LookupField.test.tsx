import { MantineProvider } from '@mantine/core';
import { fireEvent, render, screen } from '@testing-library/react';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { LookupField } from './LookupField';

const options = [
  { value: 'id-1', label: 'General' },
  { value: 'id-2', label: 'Rare' },
  { value: 'id-3', label: 'Rare' },
  { value: 'fish', label: '!cast (Default)' },
];

function renderField(initial: string) {
  const onChange = vi.fn();
  function Harness() {
    const [value, setValue] = useState(initial);
    return (
      <LookupField
        label="Prize Set"
        options={options}
        value={value}
        onChange={(v, isOption) => {
          setValue(v);
          onChange(v, isOption);
        }}
      />
    );
  }
  render(<MantineProvider><Harness /></MantineProvider>);
  const input = screen.getAllByLabelText('Prize Set').find((el) => el.tagName === 'INPUT') as HTMLInputElement;
  return { input, onChange };
}

describe('LookupField', () => {
  it('shows the name of the saved value and lists every option', () => {
    const { input } = renderField('id-1');
    expect(input.value).toBe('General');
    fireEvent.click(input);
    expect(screen.getAllByRole('option', { hidden: true })).toHaveLength(4);
  });

  it('stores the value of the chosen option, even when names repeat', () => {
    const { input, onChange } = renderField('');
    fireEvent.click(input);
    fireEvent.click(screen.getByRole('option', { name: 'Rare (id-3)', hidden: true }));
    expect(onChange).toHaveBeenLastCalledWith('id-3', true);
    expect(input.value).toBe('Rare (id-3)');
  });

  it('leaves typed text alone until the field loses focus', () => {
    const { input, onChange } = renderField('');
    fireEvent.change(input, { target: { value: 'fish' } });
    expect(input.value).toBe('fish');
    fireEvent.blur(input);
    expect(input.value).toBe('!cast (Default)');
    fireEvent.change(input, { target: { value: '%prizeSet%' } });
    expect(onChange).toHaveBeenLastCalledWith('%prizeSet%', false);
    fireEvent.blur(input);
    expect(input.value).toBe('%prizeSet%');
  });

  it('clears the value', () => {
    const { input, onChange } = renderField('id-1');
    fireEvent.click(screen.getByRole('button', { name: 'Clear Prize Set' }));
    expect(onChange).toHaveBeenLastCalledWith('', true);
    expect(input.value).toBe('');
  });
});
