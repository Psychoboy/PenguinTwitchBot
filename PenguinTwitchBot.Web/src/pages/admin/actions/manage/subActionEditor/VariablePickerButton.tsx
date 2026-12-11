import { Button, Popover, ScrollArea, Stack, Text, TextInput, UnstyledButton } from '@mantine/core';
import { Braces, Search } from 'lucide-react';
import { useMemo, useState } from 'react';
import type { AvailableVariableDto } from '../../../../../api/actionsAdminApi';

export function variableToken(name: string): string {
  if (name === '$math') return '$math()$';
  return name.startsWith('$') ? name : `%${name}%`;
}

interface VariablePickerButtonProps {
  variables: AvailableVariableDto[];
  fieldLabel: string;
  onPick: (token: string) => void;
}

export function VariablePickerButton({ variables, fieldLabel, onPick }: VariablePickerButtonProps) {
  const [opened, setOpened] = useState(false);
  const [search, setSearch] = useState('');

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    if (!q) return variables;
    return variables.filter(
      (v) => v.name.toLowerCase().includes(q) || v.description.toLowerCase().includes(q) || v.category.toLowerCase().includes(q),
    );
  }, [search, variables]);

  if (variables.length === 0) return null;

  return (
    <Popover opened={opened} onChange={setOpened} position="bottom-start" width={340} shadow="md" trapFocus>
      <Popover.Target>
        <Button
          size="compact-xs"
          variant="subtle"
          leftSection={<Braces size={12} />}
          onClick={() => setOpened((o) => !o)}
          aria-label={`Insert variable into ${fieldLabel}`}
        >
          Insert variable
        </Button>
      </Popover.Target>
      <Popover.Dropdown p="xs">
        <Stack gap="xs">
          <TextInput
            size="xs"
            placeholder="Search variables..."
            leftSection={<Search size={12} />}
            value={search}
            onChange={(e) => setSearch(e.currentTarget.value)}
            data-autofocus
          />
          <ScrollArea.Autosize mah={240} offsetScrollbars>
            <Stack gap={2}>
              {filtered.length === 0 && (
                <Text size="xs" c="dimmed">
                  No variables match.
                </Text>
              )}
              {filtered.map((v) => (
                <UnstyledButton
                  key={`${v.category}-${v.name}`}
                  p={6}
                  style={{ borderRadius: 4 }}
                  className="ptb-hover-row"
                  onClick={() => {
                    onPick(variableToken(v.name));
                    setOpened(false);
                    setSearch('');
                  }}
                >
                  <Text size="xs" fw={600} ff="monospace">
                    {variableToken(v.name)}
                  </Text>
                  <Text size="xs" c="dimmed" lineClamp={2}>
                    {v.description}
                    {v.exampleValue ? ` (e.g. ${v.exampleValue})` : ''}
                  </Text>
                </UnstyledButton>
              ))}
            </Stack>
          </ScrollArea.Autosize>
        </Stack>
      </Popover.Dropdown>
    </Popover>
  );
}
