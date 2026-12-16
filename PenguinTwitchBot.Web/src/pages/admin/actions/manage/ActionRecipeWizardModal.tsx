import {
  Alert,
  Badge,
  Button,
  Card,
  Divider,
  Group,
  Modal,
  Progress,
  ScrollArea,
  SimpleGrid,
  Skeleton,
  Stack,
  Text,
  TextInput,
  UnstyledButton,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery } from '@tanstack/react-query';
import { ArrowLeft, Search, Sparkles } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  createActionFromRecipe,
  fetchActionRecipes,
  fetchRecipeChannelPointRewards,
  fetchRecipeWizardContext,
  fetchStarterPacks,
  STARTER_PACKS_KEY,
  type ActionDetailDto,
  type ActionRecipeDto,
  type ActionsWorkspaceBootstrapDto,
  type StarterPackDto,
} from '../../../../api/actionsAdminApi';
import { QueryErrorAlert } from '../../../../components/QueryErrorAlert';
import { StarterPackForm } from './StarterPackForm';
import { RecipeConfigureStep } from './recipeWizard/RecipeConfigureStep';
import { RecipeReviewStep } from './recipeWizard/RecipeReviewStep';
import { buildCreateRequest, createDraft, validateDraft, type RecipeDraft } from './recipeWizard/recipeWizardModel';

interface ActionRecipeWizardModalProps {
  opened: boolean;
  bootstrap: ActionsWorkspaceBootstrapDto;
  initialRecipeId?: string | null;
  onClose: () => void;
  onCreated: (created: ActionDetailDto) => void;
  onPackCreated: () => void;
}

const STEP_TITLES = ['1. Choose a recipe', '2. Configure', '3. Review'];

export function ActionRecipeWizardModal({ opened, bootstrap, initialRecipeId, onClose, onCreated, onPackCreated }: ActionRecipeWizardModalProps) {
  const [search, setSearch] = useState('');
  const [step, setStep] = useState(0);
  const [pack, setPack] = useState<StarterPackDto | null>(null);
  const [recipe, setRecipe] = useState<ActionRecipeDto | null>(null);
  const [draft, setDraft] = useState<RecipeDraft | null>(null);
  const [appliedRecipeId, setAppliedRecipeId] = useState<string | null>(null);

  const recipesQuery = useQuery({ queryKey: ['admin-action-recipes'], queryFn: ({ signal }) => fetchActionRecipes(signal), enabled: opened });
  const packsQuery = useQuery({ queryKey: STARTER_PACKS_KEY, queryFn: ({ signal }) => fetchStarterPacks(signal), enabled: opened });
  const contextQuery = useQuery({ queryKey: ['admin-recipe-context'], queryFn: ({ signal }) => fetchRecipeWizardContext(signal), enabled: opened });
  const rewardsQuery = useQuery({
    queryKey: ['admin-recipe-channel-point-rewards'],
    queryFn: ({ signal }) => fetchRecipeChannelPointRewards(signal),
    enabled: opened && recipe?.kind === 'ChannelPoint',
  });

  const selectRecipe = (r: ActionRecipeDto) => {
    setRecipe(r);
    setDraft(createDraft(r, contextQuery.data));
    setStep(1);
  };

  if (opened && initialRecipeId && appliedRecipeId !== initialRecipeId && recipesQuery.data && contextQuery.data) {
    setAppliedRecipeId(initialRecipeId);
    const match = recipesQuery.data.find((r) => r.id.toLowerCase() === initialRecipeId.toLowerCase());
    if (match) selectRecipe(match);
  }

  const reset = () => {
    setStep(0);
    setPack(null);
    setRecipe(null);
    setDraft(null);
    setSearch('');
  };

  const createMutation = useMutation({
    mutationFn: () => createActionFromRecipe(recipe!.id, buildCreateRequest(recipe!, draft!)),
    onSuccess: (result) => {
      notifications.show({ title: 'Recipe Created', message: result.message, color: 'ptbSuccess' });
      for (const warning of result.warnings) notifications.show({ title: 'Warning', message: warning, color: 'ptbWarning' });
      reset();
      onCreated(result.action);
    },
  });

  const validationError = useMemo(
    () => (recipe && draft ? validateDraft(recipe, draft, { context: contextQuery.data, rewards: rewardsQuery.data }) : null),
    [recipe, draft, contextQuery.data, rewardsQuery.data],
  );

  const groupedRecipes = useMemo(() => {
    const term = search.trim().toLowerCase();
    const map = new Map<string, ActionRecipeDto[]>();
    for (const r of recipesQuery.data ?? []) {
      if (term && !`${r.title} ${r.category} ${r.description}`.toLowerCase().includes(term)) continue;
      const cat = r.category || 'General';
      map.set(cat, [...(map.get(cat) ?? []), r]);
    }
    return Array.from(map.entries());
  }, [recipesQuery.data, search]);

  const pending = createMutation.isPending;
  const close = () => {
    if (pending) return;
    reset();
    setAppliedRecipeId(null);
    createMutation.reset();
    onClose();
  };
  const loadError = recipesQuery.isError && !recipesQuery.data ? recipesQuery : contextQuery.isError && !contextQuery.data ? contextQuery : null;

  return (
    <Modal
      opened={opened}
      onClose={close}
      closeOnClickOutside={!pending}
      closeOnEscape={!pending}
      withCloseButton={!pending}
      centered
      size="xl"
      title={
        <Group gap="xs">
          <Sparkles size={18} color="var(--ptb-primary)" />
          <Text fw={600}>{pack ? `Starter pack: ${pack.title}` : recipe ? `Recipe: ${recipe.title}` : 'Action Recipe Wizard'}</Text>
        </Group>
      }
    >
      {pack ? (
        <StarterPackForm pack={pack} onCreated={onPackCreated} onBack={reset} onDone={close} />
      ) : (
      <Stack gap="sm">
        <Progress value={((step + 1) / 3) * 100} size="xs" />
        <Text fw={600} size="sm">{STEP_TITLES[step]}</Text>

        {loadError ? (
          <QueryErrorAlert title="Failed to load recipe data" error={loadError.error} onRetry={() => void loadError.refetch()} />
        ) : recipesQuery.isLoading || contextQuery.isLoading ? (
          <Skeleton height={240} />
        ) : step === 0 || !recipe || !draft || !contextQuery.data ? (
          <Stack gap="sm">
            <Text size="xs" c="dimmed">Choose a guided recipe to automatically scaffold actions, commands, timers, or raffles.</Text>
            <TextInput
              size="xs"
              placeholder="Search recipes by name, category, or description..."
              leftSection={<Search size={14} />}
              value={search}
              onChange={(e) => setSearch(e.currentTarget.value)}
            />
            <ScrollArea.Autosize mah={460}>
              <Stack gap="md">
                {!search.trim() && packsQuery.data && packsQuery.data.length > 0 && (
                  <Stack gap="xs">
                    <Text fw={700} size="xs" tt="uppercase" c="var(--ptb-primary)">Starter packs</Text>
                    <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="xs">
                      {packsQuery.data.map((p) => (
                        <UnstyledButton key={p.id} onClick={() => setPack(p)}>
                          <Card withBorder padding="sm" className="ptb-surface" h="100%">
                            <Text fw={600} size="sm">{p.title}</Text>
                            <Text size="xs" c="dimmed">{p.description}</Text>
                          </Card>
                        </UnstyledButton>
                      ))}
                    </SimpleGrid>
                  </Stack>
                )}
                {groupedRecipes.map(([category, items]) => (
                  <Stack key={category} gap="xs">
                    <Group gap="xs">
                      <Text fw={700} size="xs" tt="uppercase" c="var(--ptb-primary)">{category}</Text>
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
          </Stack>
        ) : (
          <Stack gap="sm">
            <Group justify="space-between">
              <Text size="xs" c="dimmed" style={{ flex: 1 }}>{recipe.description}</Text>
              <Badge color="ptbInfo" variant="light">{recipe.category}</Badge>
            </Group>
            <Divider />
            <fieldset disabled={pending} style={{ border: 0, padding: 0, margin: 0, minWidth: 0 }}>
              {step === 1 ? (
                <RecipeConfigureStep
                  recipe={recipe}
                  draft={draft}
                  context={contextQuery.data}
                  bootstrap={bootstrap}
                  onChange={(patch) => setDraft((prev) => (prev ? { ...prev, ...patch } : prev))}
                />
              ) : (
                <RecipeReviewStep recipe={recipe} draft={draft} context={contextQuery.data} busy={pending} />
              )}
            </fieldset>
            {(validationError || createMutation.isError) && (
              <Alert color={createMutation.isError ? 'ptbError' : 'ptbWarning'} variant="light">
                {createMutation.isError
                  ? createMutation.error instanceof Error ? createMutation.error.message : 'Error creating action from recipe'
                  : validationError}
              </Alert>
            )}
            <Group justify="space-between" pt="xs">
              <Button
                variant="subtle"
                leftSection={<ArrowLeft size={14} />}
                disabled={pending}
                onClick={() => {
                  createMutation.reset();
                  if (step === 1) reset();
                  else setStep(1);
                }}
              >
                {step === 1 ? 'Back to all recipes' : 'Back'}
              </Button>
              <Group gap="xs">
                <Button variant="default" disabled={pending} onClick={close}>Cancel</Button>
                {step === 1 ? (
                  <Button disabled={Boolean(validationError)} onClick={() => setStep(2)}>Next</Button>
                ) : (
                  <Button loading={pending} disabled={Boolean(validationError)} onClick={() => createMutation.mutate()}>
                    Create action
                  </Button>
                )}
              </Group>
            </Group>
          </Stack>
        )}
      </Stack>
      )}
    </Modal>
  );
}
