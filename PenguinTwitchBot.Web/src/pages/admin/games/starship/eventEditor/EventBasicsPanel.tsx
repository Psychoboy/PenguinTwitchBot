import {
  Button,
  Checkbox,
  Divider,
  Group,
  NumberInput,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Text,
  Textarea,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { MediaUrlPicker } from '../../../../../components/MediaUrlPicker';
import { DropGameSoundEditor } from '../../shared/DropGameSoundEditor';
import {
  makeUniqueEventId,
  STARSHIP_STORY_TOKENS,
} from '../StarshipEventTemplates';
import { type StarshipEventEditor } from './useStarshipEventEditor';

export function EventBasicsPanel({ editor }: { editor: StarshipEventEditor }) {
  const {
    settings,
    metadata,
    draft: editorDraft,
    originalId,
    autoSlug,
    setAutoSlug,
    subjectNamesText,
    setSubjectNamesText,
    editorSessionId,
    setPreviewResult,
    editorDraftRevRef,
    previewSeqRef,
    parseSubjectNames,
    isStructural,
    updateDraft,
    allRoutes,
    allSectors,
  } = editor;

  if (!editorDraft) return null;
  const draft = editorDraft;

  return (
    <Stack gap="sm">
      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
        <TextInput
          label="Title"
          required
          maxLength={100}
          value={draft.title}
          onChange={(e) => {
            const title = e.currentTarget.value;
            updateDraft((cur) => ({
              ...cur,
              title,
              eventType:
                !originalId && autoSlug
                  ? makeUniqueEventId(
                      title,
                      settings.eventCatalog.map((ev) => ev.eventType),
                    )
                  : cur.eventType,
            }));
          }}
        />
        <TextInput
          label="Event ID (slug)"
          description={
            originalId
              ? 'Existing event IDs cannot be changed.'
              : 'Auto-generated from title; customize if desired.'
          }
          disabled={Boolean(originalId)}
          maxLength={80}
          value={draft.eventType}
          onChange={(e) => {
            setAutoSlug(false);
            const val = e.currentTarget.value;
            updateDraft((cur) => ({ ...cur, eventType: val }));
          }}
        />
      </SimpleGrid>

      <Textarea
        label="Description"
        description="Shown to viewers when the event opens. Supports tokens like {subject} and {sector}."
        minRows={2}
        maxLength={1000}
        value={draft.description}
        onChange={(e) => {
          const val = e.currentTarget.value;
          updateDraft((cur) => ({ ...cur, description: val }));
        }}
      />

      <Group gap={6} wrap="wrap">
        <Text size="xs" c="dimmed">Insert token into description:</Text>
        {STARSHIP_STORY_TOKENS.map((t) => (
          <Tooltip key={t.token} label={t.help}>
            <Button
              size="compact-xs"
              variant="light"
              onClick={() =>
                updateDraft((cur) => ({
                  ...cur,
                  description: `${cur.description}${cur.description && !cur.description.endsWith(' ') ? ' ' : ''}${t.token}`,
                }))
              }
            >
              {t.token}
            </Button>
          </Tooltip>
        ))}
      </Group>

      {!isStructural && (
        <>
          <Divider />
          <Group gap="md" align="flex-end" wrap="wrap">
            <Switch
              label="Enabled in Random Pool"
              checked={draft.enabled}
              onChange={(e) => {
                const checked = e.currentTarget.checked;
                updateDraft((cur) => ({ ...cur, enabled: checked }));
              }}
            />
            <NumberInput
              size="xs"
              label="Selection Weight (1-10)"
              description="Higher weight appears more often"
              inputWrapperOrder={['label', 'description', 'input', 'error']}
              min={1}
              max={10}
              allowDecimal={false}
              value={draft.weight}
              onChange={(v) =>
                typeof v === 'number' && updateDraft((cur) => ({ ...cur, weight: v }))
              }
              w={170}
            />
          </Group>

          <div>
            <Text size="xs" fw={600} mb={4}>
              Allowed Routes (leave all unchecked for any route)
            </Text>
            <Group gap="sm" wrap="wrap">
              {allRoutes.map((route) => (
                <Checkbox
                  key={route}
                  size="xs"
                  label={route}
                  checked={draft.allowedRoutes.some(
                    (r) => r.toLowerCase() === route.toLowerCase(),
                  )}
                  onChange={(e) => {
                    const checked = e.currentTarget.checked;
                    updateDraft((cur) => ({
                      ...cur,
                      allowedRoutes: checked
                        ? [...cur.allowedRoutes, route]
                        : cur.allowedRoutes.filter(
                            (r) => r.toLowerCase() !== route.toLowerCase(),
                          ),
                    }));
                  }}
                />
              ))}
            </Group>
          </div>

          <div>
            <Text size="xs" fw={600} mb={4}>
              Allowed Sectors (leave all unchecked for any sector)
            </Text>
            <Group gap="sm" wrap="wrap">
              {allSectors.map((sector) => (
                <Checkbox
                  key={sector}
                  size="xs"
                  label={sector}
                  checked={draft.allowedSectors.some(
                    (s) => s.toLowerCase() === sector.toLowerCase(),
                  )}
                  onChange={(e) => {
                    const checked = e.currentTarget.checked;
                    updateDraft((cur) => ({
                      ...cur,
                      allowedSectors: checked
                        ? [...cur.allowedSectors, sector]
                        : cur.allowedSectors.filter(
                            (s) => s.toLowerCase() !== sector.toLowerCase(),
                          ),
                    }));
                  }}
                />
              ))}
            </Group>
          </div>
        </>
      )}

      <Divider label="Visuals & Audio Cue" labelPosition="left" />

      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
        <Select
          size="xs"
          label="Subject Style"
          allowDeselect={false}
          data={metadata.subjectStyles.map((s) => ({
            value: s,
            label: s || 'Default',
          }))}
          value={draft.subjectStyle}
          onChange={(v) =>
            v !== null && updateDraft((cur) => ({ ...cur, subjectStyle: v }))
          }
        />
        <Select
          size="xs"
          label="Object Art"
          allowDeselect={false}
          data={metadata.objectKinds.map((k) => ({
            value: k,
            label: k || 'Ship fallback',
          }))}
          value={draft.objectKind}
          onChange={(v) =>
            v !== null && updateDraft((cur) => ({ ...cur, objectKind: v }))
          }
        />
      </SimpleGrid>

      <Textarea
        size="xs"
        label="Custom Subject Names (one per line, optional)"
        minRows={2}
        value={subjectNamesText}
        onChange={(e) => {
          const raw = e.currentTarget.value;
          editorDraftRevRef.current += 1;
          setSubjectNamesText(raw);
          previewSeqRef.current += 1;
          setPreviewResult(null);
        }}
        onBlur={() => {
          const list = parseSubjectNames(subjectNamesText);
          setSubjectNamesText(list.join('\n'));
          updateDraft((cur) => ({ ...cur, subjectNames: list }));
        }}
      />

      <MediaUrlPicker
        label="Event Images (optional)"
        kind="image"
        allowMultiple
        value={draft.images.join(', ')}
        entityKey={`starship-event-img-${editorSessionId}`}
        onChange={(val) =>
          updateDraft((cur) => ({
            ...cur,
            images: val
              .split(',')
              .map((s) => s.trim())
              .filter(Boolean),
          }))
        }
      />

      <DropGameSoundEditor
        title="Event Open Cue"
        isThemeOverride
        soundOverride={draft.openSound}
        onSoundOverrideChange={(next) =>
          updateDraft((cur) => ({ ...cur, openSound: next }))
        }
        overrideLabel="Event Cue"
        inheritLabel="Inherit Event-Type Default"
        customLabel="Custom Cue"
        muteLabel="Mute This Event"
        fallbackInfo="Uses this event type's default cue configured in Appearance & Audio."
        entityKey={`starship-event-cue-${editorSessionId}`}
      />
    </Stack>
  );
}
