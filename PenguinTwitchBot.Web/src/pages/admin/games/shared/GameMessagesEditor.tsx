import { Accordion, ActionIcon, Grid, Paper, Stack, Text, TextInput, Tooltip } from '@mantine/core';
import { RotateCcw } from 'lucide-react';

export interface GameMessageField<T> {
  key: keyof T & string;
  label: string;
  description?: string;
  spanSm?: number;
}

interface GameMessagesEditorProps<T> {
  title: string;
  messages: T;
  defaultMessages: T;
  sections: { value: string; title: string; fields: GameMessageField<T>[] }[];
  defaultOpen: string[];
  onChange: (next: T) => void;
}

export function GameMessagesEditor<T extends { [K in keyof T]: string }>({
  title,
  messages,
  defaultMessages,
  sections,
  defaultOpen,
  onChange,
}: GameMessagesEditorProps<T>) {
  const updateField = (key: keyof T, value: string) => onChange({ ...messages, [key]: value });

  return (
    <Paper withBorder p="md" radius="sm" className="ptb-surface">
      <Stack gap="sm">
        <div>
          <Text fw={600} size="lg">
            {title}
          </Text>
          <Text size="sm" c="dimmed">
            Customize any message used in Twitch chat and on the stream overlay. Clear a field to disable the message or click the restore icon to revert to its default.
          </Text>
        </div>

        <Accordion multiple variant="separated" defaultValue={defaultOpen}>
          {sections.map((section) => (
            <Accordion.Item key={section.value} value={section.value}>
              <Accordion.Control>{section.title}</Accordion.Control>
              <Accordion.Panel>
                <Grid gap="sm">
                  {section.fields.map((field) => (
                    <Grid.Col key={field.key} span={{ base: 12, sm: field.spanSm ?? 12 }}>
                      <TextInput
                        label={field.label}
                        description={field.description}
                        value={messages[field.key] ?? ''}
                        onChange={(e) => updateField(field.key, e.currentTarget.value)}
                        rightSection={
                          <Tooltip label="Reset to default">
                            <ActionIcon
                              variant="subtle"
                              color="gray"
                              aria-label={`Reset ${field.label} to default`}
                              onClick={() => updateField(field.key, defaultMessages[field.key] ?? '')}
                            >
                              <RotateCcw size={16} />
                            </ActionIcon>
                          </Tooltip>
                        }
                      />
                    </Grid.Col>
                  ))}
                </Grid>
              </Accordion.Panel>
            </Accordion.Item>
          ))}
        </Accordion>
      </Stack>
    </Paper>
  );
}
