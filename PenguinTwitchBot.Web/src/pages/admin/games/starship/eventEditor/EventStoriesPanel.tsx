import {
  Accordion,
  Badge,
  Divider,
  Group,
  Paper,
  SimpleGrid,
  Stack,
  Text,
  Textarea,
  TextInput,
  Tooltip,
} from '@mantine/core';
import {
  STARSHIP_STORY_TOKENS,
} from '../StarshipEventTemplates';
import { type StarshipEventEditor } from './useStarshipEventEditor';

export function EventStoriesPanel({ editor }: { editor: StarshipEventEditor }) {
  const {
    draft: editorDraft,
    updateDraft,
    effectiveProfile,
  } = editor;

  if (!editorDraft) return null;
  const draft = editorDraft;

  return (
    <Stack gap="sm">
      <Paper withBorder p="xs" radius="sm">
        <Group gap={6} wrap="wrap">
          <Text size="xs" fw={600}>Story Tokens:</Text>
          {STARSHIP_STORY_TOKENS.map((t) => (
            <Tooltip key={t.token} label={t.help}>
              <Badge size="xs" variant="light" ff="monospace">
                {t.token}
              </Badge>
            </Tooltip>
          ))}
        </Group>
      </Paper>

      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
        <Textarea
          label="Success Story"
          minRows={3}
          maxLength={1000}
          value={draft.successStory}
          onChange={(e) => {
            const val = e.currentTarget.value;
            updateDraft((cur) => ({ ...cur, successStory: val }));
          }}
        />
        <Textarea
          label="Failure Story"
          minRows={3}
          maxLength={1000}
          value={draft.failureStory}
          onChange={(e) => {
            const val = e.currentTarget.value;
            updateDraft((cur) => ({ ...cur, failureStory: val }));
          }}
        />
      </SimpleGrid>

      <Accordion variant="separated">
        <Accordion.Item value="graduated">
          <Accordion.Control>
            <Text size="xs" fw={600}>
              Optional Graduated Outcome Stories (Crit Success / Partial / Neutral / Crit Failure)
            </Text>
          </Accordion.Control>
          <Accordion.Panel>
            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
              <Textarea
                size="xs"
                label="Critical Success Story"
                minRows={2}
                maxLength={1000}
                value={draft.criticalSuccessStory ?? ''}
                onChange={(e) => {
                  const val = e.currentTarget.value;
                  updateDraft((cur) => ({ ...cur, criticalSuccessStory: val }));
                }}
              />
              <Textarea
                size="xs"
                label="Partial Success Story"
                minRows={2}
                maxLength={1000}
                value={draft.partialSuccessStory ?? ''}
                onChange={(e) => {
                  const val = e.currentTarget.value;
                  updateDraft((cur) => ({ ...cur, partialSuccessStory: val }));
                }}
              />
              <Textarea
                size="xs"
                label="Neutral Story"
                minRows={2}
                maxLength={1000}
                value={draft.neutralStory ?? ''}
                onChange={(e) => {
                  const val = e.currentTarget.value;
                  updateDraft((cur) => ({ ...cur, neutralStory: val }));
                }}
              />
              <Textarea
                size="xs"
                label="Critical Failure Story"
                minRows={2}
                maxLength={1000}
                value={draft.criticalFailureStory ?? ''}
                onChange={(e) => {
                  const val = e.currentTarget.value;
                  updateDraft((cur) => ({ ...cur, criticalFailureStory: val }));
                }}
              />
            </SimpleGrid>
          </Accordion.Panel>
        </Accordion.Item>
      </Accordion>

      {effectiveProfile && effectiveProfile.tiers.length > 0 && (
        <>
          <Divider label="Loot Wording by Rarity Tier ({loot})" labelPosition="left" />
          <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
            {effectiveProfile.tiers.map((tier) => (
              <TextInput
                key={tier.id || tier.name}
                size="xs"
                label={`${tier.name} Loot Wording`}
                maxLength={160}
                value={draft.lootByTier?.[tier.name] ?? ''}
                onChange={(e) => {
                  const val = e.currentTarget.value;
                  updateDraft((cur) => ({
                    ...cur,
                    lootByTier: { ...(cur.lootByTier ?? {}), [tier.name]: val },
                  }));
                }}
              />
            ))}
          </SimpleGrid>
        </>
      )}
    </Stack>
  );
}
