import {
  Alert,
  Badge,
  Button,
  Card,
  Divider,
  Group,
  Modal,
  ScrollArea,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Text,
  Textarea,
  TextInput,
  UnstyledButton,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery } from '@tanstack/react-query';
import { AlertCircle, ArrowLeft, Search, Sparkles } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  createActionFromRecipe,
  fetchActionRecipes,
  type ActionDetailDto,
  type ActionRecipeDto,
} from '../../../../api/actionsAdminApi';
import { MediaUrlPicker } from '../../../../components/MediaUrlPicker';

interface ActionRecipeWizardModalProps {
  opened: boolean;
  queueNames: string[];
  onClose: () => void;
  onCreated: (created: ActionDetailDto) => void;
}

export function ActionRecipeWizardModal({
  opened,
  queueNames,
  onClose,
  onCreated,
}: ActionRecipeWizardModalProps) {
  const [search, setSearch] = useState('');
  const [selectedRecipe, setSelectedRecipe] = useState<ActionRecipeDto | null>(null);
  const [actionName, setActionName] = useState('');
  const [groupName, setGroupName] = useState('');
  const [queueName, setQueueName] = useState('default');
  const [commandName, setCommandName] = useState('');
  const [paramValues, setParamValues] = useState<Record<string, string>>({});

  const recipesQuery = useQuery({
    queryKey: ['admin-action-recipes'],
    queryFn: ({ signal }) => fetchActionRecipes(signal),
    enabled: opened,
  });

  const createMutation = useMutation({
    mutationFn: () =>
      createActionFromRecipe(selectedRecipe!.id, {
        actionName: actionName.trim() || selectedRecipe!.title,
        groupName: groupName.trim(),
        queueName,
        commandName: commandName.trim(),
        parameters: paramValues,
      }),
    onSuccess: (created) => {
      notifications.show({
        title: 'Recipe Created',
        message: `Created '${created.name}' from recipe '${selectedRecipe?.title}'.`,
        color: 'ptbSuccess',
      });
      setSelectedRecipe(null);
      onCreated(created);
    },
    onError: (err) =>
      notifications.show({
        title: 'Recipe Creation Failed',
        message: err instanceof Error ? err.message : 'Error creating action from recipe',
        color: 'ptbError',
      }),
  });

  const selectRecipe = (r: ActionRecipeDto) => {
    setSelectedRecipe(r);
    setActionName(r.title);
    setGroupName(r.suggestedGroupName ?? '');
    setQueueName(r.recommendedQueueName && queueNames.includes(r.recommendedQueueName) ? r.recommendedQueueName : (queueNames[0] ?? 'default'));
    setCommandName('');
    const defaults: Record<string, string> = {};
    for (const p of r.parameters) {
      defaults[p.key] = p.defaultValue ?? '';
    }
    setParamValues(defaults);
  };

  const groupedRecipes = useMemo(() => {
    const term = search.trim().toLowerCase();
    const list = (recipesQuery.data ?? []).filter(
      (r) =>
        !term ||
        r.title.toLowerCase().includes(term) ||
        r.category.toLowerCase().includes(term) ||
        r.description.toLowerCase().includes(term),
    );
    const map = new Map<string, ActionRecipeDto[]>();
    for (const r of list) {
      const cat = r.category || 'General';
      const arr = map.get(cat) ?? [];
      arr.push(r);
      map.set(cat, arr);
    }
    return Array.from(map.entries());
  }, [recipesQuery.data, search]);

  const missingRequired = useMemo(() => {
    if (!selectedRecipe) return true;
    if (selectedRecipe.requiresCommand && !commandName.trim()) return true;
    return selectedRecipe.parameters.some((p) => p.required && !(paramValues[p.key] ?? '').trim());
  }, [selectedRecipe, commandName, paramValues]);

  return (
    <Modal
      closeOnClickOutside={!createMutation.isPending}
      closeOnEscape={!createMutation.isPending}
      withCloseButton={!createMutation.isPending}
      opened={opened}
      onClose={() => {
        setSelectedRecipe(null);
        onClose();
      }}
      title={
        <Group gap="xs">
          <Sparkles size={18} color="var(--ptb-primary)" />
          <Text fw={600}>
            {selectedRecipe ? `Recipe: ${selectedRecipe.title}` : 'Action Recipe Wizard'}
          </Text>
        </Group>
      }
      centered
      size="xl"
    >
      {!selectedRecipe ? (
        <Stack gap="sm">
          <Text size="xs" c="dimmed">
            Choose a guided recipe to automatically scaffold actions, commands, timers, or raffles.
          </Text>
          <TextInput
            size="xs"
            placeholder="Search recipes by name, category, or description..."
            leftSection={<Search size={14} />}
            value={search}
            onChange={(e) => setSearch(e.currentTarget.value)}
          />

          {recipesQuery.isLoading ? (
            <Skeleton height={240} />
          ) : recipesQuery.isError ? (
            <Alert color="ptbError" icon={<AlertCircle size={16} />}>
              {recipesQuery.error instanceof Error ? recipesQuery.error.message : 'Failed to load recipes'}
            </Alert>
          ) : (
            <ScrollArea.Autosize mah={460}>
              <Stack gap="md">
                {groupedRecipes.map(([category, items]) => (
                  <Stack key={category} gap="xs">
                    <Group gap="xs">
                      <Text fw={700} size="xs" tt="uppercase" c="var(--ptb-primary)">
                        {category}
                      </Text>
                      <Badge size="xs" variant="light">{items.length}</Badge>
                    </Group>
                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
                      {items.map((r) => (
                        <UnstyledButton key={r.id} onClick={() => selectRecipe(r)}>
                          <Card withBorder padding="sm" className="ptb-surface" h="100%">
                            <Stack gap={4}>
                              <Group justify="space-between" align="flex-start">
                                <Text fw={600} size="sm">{r.title}</Text>
                                {r.requiresCommand && <Badge size="xs" variant="light" color="ptbInfo">!cmd</Badge>}
                              </Group>
                              <Text size="xs" c="dimmed">{r.description}</Text>
                            </Stack>
                          </Card>
                        </UnstyledButton>
                      ))}
                    </SimpleGrid>
                  </Stack>
                ))}
              </Stack>
            </ScrollArea.Autosize>
          )}
        </Stack>
      ) : (
        <Stack gap="sm">
          <Group justify="space-between">
            <Button
              size="xs"
              variant="subtle"
              leftSection={<ArrowLeft size={14} />}
              onClick={() => setSelectedRecipe(null)}
            >
              Back to all recipes
            </Button>
            <Badge color="ptbInfo" variant="light">{selectedRecipe.category}</Badge>
          </Group>

          <Text size="xs" c="dimmed">{selectedRecipe.description}</Text>
          <Divider />

          <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
            <TextInput
              label="Action Name"
              required
              value={actionName}
              onChange={(e) => setActionName(e.currentTarget.value)}
            />
            <TextInput
              label="Group"
              placeholder="e.g. Chat Commands"
              value={groupName}
              onChange={(e) => setGroupName(e.currentTarget.value)}
            />
            <Select
              label="Queue"
              data={queueNames.length > 0 ? queueNames : ['default']}
              value={queueName}
              onChange={(v) => v && setQueueName(v)}
            />
            {selectedRecipe.requiresCommand && (
              <TextInput
                label="Chat Command Trigger"
                description="Without the ! prefix"
                required
                placeholder="e.g. discord"
                value={commandName}
                onChange={(e) => setCommandName(e.currentTarget.value)}
              />
            )}
          </SimpleGrid>

          {selectedRecipe.parameters.length > 0 && (
            <>
              <Divider label="Recipe Parameters" labelPosition="left" />
              <Stack gap="xs">
                {selectedRecipe.parameters.map((p) => {
                  const isSoundParam =
                    p.key.toLowerCase() === 'soundfile' ||
                    p.key.toLowerCase() === 'audiofile' ||
                    (p.key.toLowerCase() === 'file' && selectedRecipe.id.toLowerCase().includes('sound'));
                  if (isSoundParam) {
                    return (
                      <MediaUrlPicker
                        key={p.key}
                        label={p.label}
                        helperText={p.helperText || undefined}
                        required={p.required}
                        kind="audio"
                        showPreview={false}
                        value={paramValues[p.key] ?? ''}
                        onChange={(v) => setParamValues((prev) => ({ ...prev, [p.key]: v }))}
                      />
                    );
                  }
                  return p.type === 'Multiline' ? (
                    <Textarea
                      key={p.key}
                      label={p.label}
                      description={p.helperText || undefined}
                      required={p.required}
                      minRows={3}
                      autosize
                      value={paramValues[p.key] ?? ''}
                      onChange={(e) => setParamValues((prev) => ({ ...prev, [p.key]: e.currentTarget.value }))}
                    />
                  ) : (
                    <TextInput
                      key={p.key}
                      label={p.label}
                      description={p.helperText || undefined}
                      required={p.required}
                      value={paramValues[p.key] ?? ''}
                      onChange={(e) => setParamValues((prev) => ({ ...prev, [p.key]: e.currentTarget.value }))}
                    />
                  );
                })}
              </Stack>
            </>
          )}

          <Group justify="flex-end" pt="xs">
            <Button variant="default" onClick={() => setSelectedRecipe(null)}>Back</Button>
            <Button
              loading={createMutation.isPending}
              disabled={missingRequired}
              onClick={() => createMutation.mutate()}
            >
              Create from Recipe
            </Button>
          </Group>
        </Stack>
      )}
    </Modal>
  );
}
