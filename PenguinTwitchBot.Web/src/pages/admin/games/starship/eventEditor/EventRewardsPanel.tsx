import {
  Accordion,
  Button,
  Divider,
  Group,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Stack,
  Text,
} from '@mantine/core';
import {
  Plus,
} from 'lucide-react';
import {
  type StarshipRewardProfileDto,
} from '../../../../../api/starshipApi';
import { StarshipRewardProfileEditor } from '../StarshipRewardProfilesTab';
import { StarshipShipEffectEditor, StarshipShipUpgradeEditor } from '../StarshipShipControls';
import { type StarshipEventEditor } from './useStarshipEventEditor';

export function EventRewardsPanel({ editor }: { editor: StarshipEventEditor }) {
  const {
    settings,
    metadata,
    pointTypes,
    actions,
    draft: editorDraft,
    ownedProfile,
    setOwnedProfile,
    setPreviewResult,
    editorDraftRevRef,
    previewSeqRef,
    activeOwnedProfile,
    updateDraft,
  } = editor;

  if (!editorDraft) return null;
  const draft = editorDraft;

  return (
    <Stack gap="md">
      <Group align="flex-end" gap="sm" wrap="wrap">
        <Select
          size="xs"
          label="Reward Profile"
          allowDeselect={false}
          data={[
            { value: '', label: 'No rewards' },
            ...settings.rewardProfiles.map((p) => ({ value: p.id, label: p.name })),
            ...(ownedProfile
              ? [{ value: ownedProfile.id, label: `${ownedProfile.name} (new)` }]
              : []),
          ]}
          value={draft.rewardProfileId ?? ''}
          onChange={(v) =>
            updateDraft((cur) => ({ ...cur, rewardProfileId: v ?? '' }))
          }
          style={{ flex: 1, minWidth: 220 }}
        />
        <Button
          size="xs"
          variant="light"
          leftSection={<Plus size={13} />}
          disabled={Boolean(ownedProfile)}
          onClick={() => {
            const suffix = Date.now().toString(36);
            const slugBudget = Math.max(1, 80 - 6 - suffix.length - 1);
            const safeSlug = (draft.eventType || 'event')
              .slice(0, slugBudget)
              .replace(/-+$/, '');
            const nameBudget = 80 - ' Rewards'.length;
            const safeTitle = (draft.title.trim() || 'Event').slice(0, nameBudget);
            const created: StarshipRewardProfileDto = {
              id: `event-${safeSlug || 'custom'}-${suffix}`,
              name: `${safeTitle} Rewards`,
              eventType: '',
              enabled: true,
              successChancePercent: 70,
              tiers: [
                {
                  id: 'common',
                  name: 'Common',
                  weight: 1,
                  color: '#2ec4b6',
                  enabled: true,
                  rewards: [],
                  actions: [],
                },
              ],
              failureActions: [],
              caps: [],
              lossRules: [],
            };
            setOwnedProfile(created);
            updateDraft((cur) => ({ ...cur, rewardProfileId: created.id }));
          }}
        >
          Create Event Reward Profile
        </Button>
      </Group>

      {activeOwnedProfile && (
        <Paper withBorder p="sm" radius="sm">
          <StarshipRewardProfileEditor
            profile={activeOwnedProfile}
            pointTypes={pointTypes}
            actions={actions}
            onChange={(next) => {
              editorDraftRevRef.current += 1;
              previewSeqRef.current += 1;
              setOwnedProfile(next);
              setPreviewResult(null);
            }}
          />
        </Paper>
      )}

      <Divider label="Optional Odds Overrides (leave blank to inherit)" labelPosition="left" />
      <SimpleGrid cols={{ base: 1, sm: 2, md: 4 }} spacing="xs">
        <NumberInput
          size="xs"
          label="Success Chance (%)"
          placeholder="Default"
          min={0}
          max={100}
          allowDecimal={false}
          value={draft.successChancePercent ?? ''}
          onChange={(v) =>
            updateDraft((cur) => ({
              ...cur,
              successChancePercent: typeof v === 'number' ? v : null,
            }))
          }
        />
        <NumberInput
          size="xs"
          label="Crit Success Share (%)"
          placeholder="Ship default"
          min={0}
          max={100}
          allowDecimal={false}
          value={draft.criticalSuccessSharePercent ?? ''}
          onChange={(v) =>
            updateDraft((cur) => ({
              ...cur,
              criticalSuccessSharePercent: typeof v === 'number' ? v : null,
            }))
          }
        />
        <NumberInput
          size="xs"
          label="Partial Success Band (pp)"
          placeholder="Ship default"
          min={0}
          max={100}
          allowDecimal={false}
          value={draft.partialSuccessBandPercent ?? ''}
          onChange={(v) =>
            updateDraft((cur) => ({
              ...cur,
              partialSuccessBandPercent: typeof v === 'number' ? v : null,
            }))
          }
        />
        <NumberInput
          size="xs"
          label="Crit Failure Share (%)"
          placeholder="Ship default"
          min={0}
          max={100}
          allowDecimal={false}
          value={draft.criticalFailureSharePercent ?? ''}
          onChange={(v) =>
            updateDraft((cur) => ({
              ...cur,
              criticalFailureSharePercent: typeof v === 'number' ? v : null,
            }))
          }
        />
      </SimpleGrid>

      <Divider label="Immediate Ship Resource Changes (One-Time Hull & Supplies)" labelPosition="left" />
      <Stack gap="xs">
        <StarshipShipEffectEditor
          label="Success Ship Effect"
          value={draft.shipSuccessEffect}
          onChange={(eff) => updateDraft((cur) => ({ ...cur, shipSuccessEffect: eff }))}
        />
        <StarshipShipEffectEditor
          label="Failure Ship Effect"
          value={draft.shipFailureEffect}
          fallback={metadata.defaultShipFailureEffects[draft.eventType]}
          onChange={(eff) => updateDraft((cur) => ({ ...cur, shipFailureEffect: eff }))}
        />
        <Accordion variant="separated">
          <Accordion.Item value="grad-effects">
            <Accordion.Control>
              <Text size="xs" fw={600}>
                Graduated Outcome Ship Effects (Crit Success / Partial / Crit Failure)
              </Text>
            </Accordion.Control>
            <Accordion.Panel>
              <Stack gap="xs">
                <StarshipShipEffectEditor
                  label="Critical Success Ship Effect"
                  value={draft.shipCriticalSuccessEffect}
                  onChange={(eff) =>
                    updateDraft((cur) => ({ ...cur, shipCriticalSuccessEffect: eff }))
                  }
                />
                <StarshipShipEffectEditor
                  label="Partial Success Ship Effect"
                  value={draft.shipPartialSuccessEffect}
                  onChange={(eff) =>
                    updateDraft((cur) => ({ ...cur, shipPartialSuccessEffect: eff }))
                  }
                />
                <StarshipShipEffectEditor
                  label="Critical Failure Ship Effect"
                  value={draft.shipCriticalFailureEffect}
                  onChange={(eff) =>
                    updateDraft((cur) => ({ ...cur, shipCriticalFailureEffect: eff }))
                  }
                />
              </Stack>
            </Accordion.Panel>
          </Accordion.Item>
        </Accordion>
      </Stack>

      <Divider label="Persistent Voyage Ship Upgrade" labelPosition="left" />
      <StarshipShipUpgradeEditor
        label="on Critical Success"
        value={draft.criticalSuccessUpgrade}
        onChange={(upg) =>
          updateDraft((cur) => ({ ...cur, criticalSuccessUpgrade: upg }))
        }
      />
    </Stack>
  );
}
