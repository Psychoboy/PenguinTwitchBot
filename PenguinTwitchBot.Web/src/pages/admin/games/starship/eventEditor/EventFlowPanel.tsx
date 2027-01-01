import {
  ActionIcon,
  Badge,
  Button,
  Checkbox,
  Group,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Stack,
  Table,
  Text,
  Textarea,
  TextInput,
} from '@mantine/core';
import {
  ArrowDown,
  ArrowRight,
  ArrowUp,
  Edit,
  GitBranch,
  GripVertical,
  Plus,
  Trash2,
} from 'lucide-react';
import {
  type StarshipEventStepType,
} from '../../../../../api/starshipApi';
import { StarshipShipEffectEditor, StarshipShipUpgradeEditor } from '../StarshipShipControls';
import { describeChoiceQuick, type StarshipEventEditor } from './useStarshipEventEditor';

export function EventFlowPanel({ editor }: { editor: StarshipEventEditor }) {
  const {
    metadata,
    draft: editorDraft,
    setSelectedStepId,
    selectedChoiceIdx,
    setSelectedChoiceIdx,
    newStepType,
    setNewStepType,
    isStructural,
    isGraph,
    currentStep,
    activeChoices,
    updateDraft,
    updateCurrentStep,
    setActiveChoices,
    choiceDrag,
    convertToMultiStep,
    addStep,
    removeStep,
    renameStep,
    addChoice,
    selectedChoice,
    updateSelectedChoice,
    allRoutes,
  } = editor;

  if (!editorDraft) return null;
  const draft = editorDraft;

  return (
    <Stack gap="md">
      {!isGraph && !isStructural && (
        <Paper withBorder p="sm" radius="sm">
          <Group justify="space-between" align="center" wrap="wrap" gap="xs">
            <div>
              <Text fw={700} size="sm">Flat Choice Event</Text>
              <Text size="xs" c="dimmed">
                This event uses single-step flat choices. Convert to a multi-step flow to add branching Vote, Automatic, and End steps.
              </Text>
            </div>
            <Button
              size="xs"
              variant="light"
              leftSection={<GitBranch size={13} />}
              onClick={convertToMultiStep}
            >
              Convert to Multi-Step Flow
            </Button>
          </Group>
          {activeChoices.length > 0 && (
            <Select
              mt="sm"
              size="xs"
              label="No-Vote Default Choice"
              allowDeselect={false}
              data={activeChoices.map((c) => ({
                value: c.choiceId,
                label: c.label || c.choiceId,
              }))}
              value={draft.defaultChoiceId || null}
              onChange={(v) =>
                v && updateDraft((cur) => ({ ...cur, defaultChoiceId: v }))
              }
              style={{ maxWidth: 280 }}
            />
          )}
        </Paper>
      )}
      {isGraph && (
        <Paper withBorder p="sm" radius="sm">
          <Stack gap="sm">
            <Group justify="space-between" align="center" wrap="wrap" gap="xs">
              <div>
                <Text fw={700} size="sm">Event Flow Map</Text>
                <Text size="xs" c="dimmed">
                  Click any step pill below to edit its prompt, choices, or ending. Up to {metadata.maximumTotalSteps} steps.
                </Text>
              </div>
              <Group gap="xs" wrap="wrap">
                <Select
                  size="xs"
                  allowDeselect={false}
                  data={[
                    { value: 'Vote', label: 'Vote Step' },
                    { value: 'Automatic', label: 'Automatic Step' },
                    { value: 'End', label: 'End Step' },
                  ]}
                  value={newStepType}
                  onChange={(v) => v && setNewStepType(v as StarshipEventStepType)}
                  w={140}
                />
                <Button
                  size="xs"
                  variant="light"
                  leftSection={<Plus size={13} />}
                  disabled={draft.steps.length >= metadata.maximumTotalSteps}
                  onClick={addStep}
                >
                  Add Step
                </Button>
              </Group>
            </Group>

            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
              <Select
                size="xs"
                label="Start Step"
                allowDeselect={false}
                data={draft.steps.map((s) => ({
                  value: s.stepId,
                  label: `${s.stepId} (${s.type})`,
                }))}
                value={draft.startStepId || null}
                onChange={(v) =>
                  v && updateDraft((cur) => ({ ...cur, startStepId: v }))
                }
              />
              <NumberInput
                size="xs"
                label="Default Supplies Cost per Step"
                min={0}
                max={100}
                allowDecimal={false}
                value={draft.defaultStepSuppliesCost}
                onChange={(v) =>
                  typeof v === 'number' &&
                  updateDraft((cur) => ({ ...cur, defaultStepSuppliesCost: v }))
                }
              />
            </SimpleGrid>

            {/* Visual Step Pills */}
            <Group gap="xs" wrap="wrap">
              {draft.steps.map((step) => {
                const selected = step.stepId === currentStep?.stepId;
                const isStart = draft.startStepId === step.stepId;
                const targets =
                  step.type === 'Vote'
                    ? step.choices.map((c) => `${c.label} -> ${c.nextStepId || '?'}`).join(' | ')
                    : step.type === 'Automatic'
                      ? `-> ${step.nextStepId || '?'}`
                      : step.fixedOutcome || 'Resolves';
                return (
                  <Button
                    key={step.stepId}
                    size="xs"
                    variant={selected ? 'filled' : 'outline'}
                    color={
                      step.type === 'End'
                        ? 'ptbSuccess'
                        : step.type === 'Automatic'
                          ? 'ptbInfo'
                          : 'ptbPrimary'
                    }
                    onClick={() => {
                      setSelectedStepId(step.stepId);
                      setSelectedChoiceIdx(0);
                    }}
                  >
                    {isStart ? '[Start] ' : ''}
                    {step.stepId} ({step.type})
                    <Text span size="10px" ml={6} opacity={0.85}>
                      {targets.slice(0, 36)}
                    </Text>
                  </Button>
                );
              })}
            </Group>

            {currentStep && (
              <Paper withBorder p="sm" radius="sm">
                <Stack gap="xs">
                  <Group justify="space-between" align="center">
                    <Text fw={700} size="xs">
                      Step Settings: {currentStep.stepId}
                    </Text>
                    <Button
                      size="compact-xs"
                      variant="subtle"
                      color="ptbError"
                      leftSection={<Trash2 size={12} />}
                      disabled={draft.steps.length <= 1}
                      onClick={() => removeStep(currentStep.stepId)}
                    >
                      Delete Step
                    </Button>
                  </Group>

                  <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="xs">
                    <TextInput
                      size="xs"
                      label="Step ID"
                      maxLength={40}
                      defaultValue={currentStep.stepId}
                      key={`step-id-${currentStep.stepId}`}
                      onBlur={(e) => renameStep(currentStep.stepId, e.currentTarget.value)}
                    />
                    <Select
                      size="xs"
                      label="Step Type"
                      allowDeselect={false}
                      data={[
                        { value: 'Vote', label: 'Vote' },
                        { value: 'Automatic', label: 'Automatic' },
                        { value: 'End', label: 'End' },
                      ]}
                      value={currentStep.type}
                      onChange={(v) => {
                        if (!v || v === currentStep.type) return;
                        const nextType = v as StarshipEventStepType;
                        const fallbackTarget =
                          draft.steps.find((st) => st.stepId !== currentStep.stepId && st.type === 'End')?.stepId ??
                          draft.steps.find((st) => st.stepId !== currentStep.stepId)?.stepId ??
                          '';
                        updateCurrentStep((s) => {
                          if (nextType === 'Vote') {
                            const choices =
                              s.choices.length >= 2
                                ? s.choices
                                : [
                                    {
                                      choiceId: 'choice-1',
                                      label: 'Option 1',
                                      story: '{crew} takes action.',
                                      hint: '',
                                      successChanceModifierPercent: 0,
                                      rewardMultiplierPercent: 100,
                                      riskMultiplierPercent: 100,
                                      revealsRarity: false,
                                      endsWithoutReward: false,
                                      continuesEvent: false,
                                      grantsFlag: '',
                                      nextStepId: fallbackTarget,
                                    },
                                    {
                                      choiceId: 'choice-2',
                                      label: 'Option 2',
                                      story: '{crew} chooses an alternate path.',
                                      hint: '',
                                      successChanceModifierPercent: 0,
                                      rewardMultiplierPercent: 100,
                                      riskMultiplierPercent: 100,
                                      revealsRarity: false,
                                      endsWithoutReward: false,
                                      continuesEvent: false,
                                      grantsFlag: '',
                                      nextStepId: fallbackTarget,
                                    },
                                  ];
                            return {
                              ...s,
                              type: 'Vote',
                              choices,
                              defaultChoiceId: s.defaultChoiceId || choices[0].choiceId,
                              nextStepId: null,
                              fixedOutcome: null,
                              targetRoute: null,
                              completesVoyageEarly: false,
                            };
                          }
                          if (nextType === 'Automatic') {
                            return {
                              ...s,
                              type: 'Automatic',
                              choices: [],
                              defaultChoiceId: '',
                              nextStepId: s.nextStepId || fallbackTarget,
                              fixedOutcome: null,
                              targetRoute: null,
                              completesVoyageEarly: false,
                            };
                          }
                          return {
                            ...s,
                            type: 'End',
                            choices: [],
                            defaultChoiceId: '',
                            nextStepId: null,
                          };
                        });
                        setSelectedChoiceIdx(0);
                      }}
                    />
                    <NumberInput
                      size="xs"
                      label="Supplies Cost Override"
                      placeholder="Inherit default"
                      min={0}
                      max={100}
                      allowDecimal={false}
                      value={currentStep.suppliesCostOverride ?? ''}
                      onChange={(v) =>
                        updateCurrentStep((s) => ({
                          ...s,
                          suppliesCostOverride: typeof v === 'number' ? v : null,
                        }))
                      }
                    />
                  </SimpleGrid>

                  <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
                    <Textarea
                      size="xs"
                      label="Step Prompt"
                      minRows={2}
                      maxLength={1000}
                      value={currentStep.prompt}
                      onChange={(e) => {
                        const val = e.currentTarget.value;
                        updateCurrentStep((s) => ({ ...s, prompt: val }));
                      }}
                    />
                    <Textarea
                      size="xs"
                      label="Step Narrative (optional)"
                      minRows={2}
                      maxLength={1000}
                      value={currentStep.narrative ?? ''}
                      onChange={(e) => {
                        const val = e.currentTarget.value;
                        updateCurrentStep((s) => ({ ...s, narrative: val }));
                      }}
                    />
                  </SimpleGrid>

                  {currentStep.type === 'Vote' && (
                    <Select
                      size="xs"
                      label="No-Vote Default Choice"
                      allowDeselect={false}
                      data={currentStep.choices.map((c) => ({
                        value: c.choiceId,
                        label: c.label || c.choiceId,
                      }))}
                      value={currentStep.defaultChoiceId || null}
                      onChange={(v) =>
                        v && updateCurrentStep((s) => ({ ...s, defaultChoiceId: v }))
                      }
                      style={{ maxWidth: 280 }}
                    />
                  )}

                  {currentStep.type === 'Automatic' && (
                    <Select
                      size="xs"
                      label="Next Step"
                      allowDeselect={false}
                      data={draft.steps
                        .filter((s) => s.stepId !== currentStep.stepId)
                        .map((s) => ({
                          value: s.stepId,
                          label: `${s.stepId} (${s.type})`,
                        }))}
                      value={currentStep.nextStepId || null}
                      onChange={(v) =>
                        v && updateCurrentStep((s) => ({ ...s, nextStepId: v }))
                      }
                      style={{ maxWidth: 280 }}
                    />
                  )}

                  {currentStep.type === 'End' && (
                    <Stack gap="xs">
                      <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="xs">
                        <Select
                          size="xs"
                          label="Fixed Outcome"
                          allowDeselect={false}
                          data={[
                            { value: '', label: 'Roll normally' },
                            ...metadata.allOutcomes.map((o) => ({ value: o, label: o })),
                          ]}
                          value={currentStep.fixedOutcome ?? ''}
                          onChange={(v) =>
                            updateCurrentStep((s) => ({
                              ...s,
                              fixedOutcome: v || null,
                            }))
                          }
                        />
                        <NumberInput
                          size="xs"
                          label="Reward Multiplier Override (%)"
                          placeholder="Accumulated"
                          min={0}
                          max={500}
                          allowDecimal={false}
                          value={currentStep.rewardMultiplierOverridePercent ?? ''}
                          onChange={(v) =>
                            updateCurrentStep((s) => ({
                              ...s,
                              rewardMultiplierOverridePercent:
                                typeof v === 'number' ? v : null,
                            }))
                          }
                        />
                        <NumberInput
                          size="xs"
                          label="Loss Multiplier Override (%)"
                          placeholder="Accumulated"
                          min={0}
                          max={500}
                          allowDecimal={false}
                          value={currentStep.riskMultiplierOverridePercent ?? ''}
                          onChange={(v) =>
                            updateCurrentStep((s) => ({
                              ...s,
                              riskMultiplierOverridePercent:
                                typeof v === 'number' ? v : null,
                            }))
                          }
                        />
                      </SimpleGrid>

                      <Group gap="md" align="flex-end" wrap="wrap">
                        <Select
                          size="xs"
                          label="Transition to Route"
                          allowDeselect={false}
                          data={[
                            { value: '', label: 'Keep current route' },
                            ...allRoutes.map((r) => ({ value: r, label: r })),
                          ]}
                          value={currentStep.targetRoute ?? ''}
                          onChange={(v) =>
                            updateCurrentStep((s) => ({ ...s, targetRoute: v || null }))
                          }
                          style={{ minWidth: 200 }}
                        />
                        <Checkbox
                          size="xs"
                          label="Completes Voyage Early (Shortcut Home)"
                          checked={currentStep.completesVoyageEarly}
                          onChange={(e) => {
                            const checked = e.currentTarget.checked;
                            updateCurrentStep((s) => ({
                              ...s,
                              completesVoyageEarly: checked,
                            }));
                          }}
                        />
                      </Group>

                      <StarshipShipEffectEditor
                        label="End Step Ship Effect"
                        value={currentStep.shipEffectOverride}
                        onChange={(eff) =>
                          updateCurrentStep((s) => ({ ...s, shipEffectOverride: eff }))
                        }
                      />
                      <StarshipShipUpgradeEditor
                        label="at This Ending"
                        value={currentStep.grantedUpgrade}
                        onChange={(upg) =>
                          updateCurrentStep((s) => ({ ...s, grantedUpgrade: upg }))
                        }
                      />
                    </Stack>
                  )}
                </Stack>
              </Paper>
            )}
          </Stack>
        </Paper>
      )}

      {/* Choices Table & Inline Choice Editor */}
      {(!isGraph || currentStep?.type === 'Vote') && (
        <Stack gap="sm">
          <Group justify="space-between" align="center">
            <Text fw={700} size="sm">
              Choices{isGraph && currentStep ? ` in "${currentStep.stepId}"` : ''}
            </Text>
            {!isStructural && (
              <Button
                size="xs"
                variant="light"
                leftSection={<Plus size={13} />}
                disabled={activeChoices.length >= metadata.maximumChoices}
                onClick={addChoice}
              >
                Add Choice
              </Button>
            )}
          </Group>

          <Table.ScrollContainer minWidth={560}>
            <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  {!isStructural && <Table.Th w={30} />}
                  <Table.Th w={36}>#</Table.Th>
                  <Table.Th>Choice</Table.Th>
                  <Table.Th>Effects & Target</Table.Th>
                  <Table.Th ta="right" w={120}>Actions</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {activeChoices.map((choice, idx) => {
                  const isDef = isGraph
                    ? currentStep?.defaultChoiceId === choice.choiceId
                    : draft.defaultChoiceId === choice.choiceId;
                  const isSel = idx === selectedChoiceIdx;
                  return (
                    <Table.Tr
                      key={`${choice.choiceId}-${idx}`}
                      {...choiceDrag.getItemProps(idx)}
                      style={
                        isSel
                          ? {
                              backgroundColor:
                                'color-mix(in srgb, var(--ptb-primary) 12%, transparent)',
                            }
                          : undefined
                      }
                    >
                      {!isStructural && (
                        <Table.Td>
                          <span
                            {...choiceDrag.getHandleProps(idx)}
                            style={{ cursor: 'grab', display: 'inline-flex' }}
                          >
                            <GripVertical size={14} />
                          </span>
                        </Table.Td>
                      )}
                      <Table.Td>{idx + 1}</Table.Td>
                      <Table.Td>
                        <Group gap={6}>
                          <Text size="xs" fw={600}>{choice.label}</Text>
                          {isDef && (
                            <Badge size="xs" variant="light" color="ptbPrimary">
                              default
                            </Badge>
                          )}
                        </Group>
                      </Table.Td>
                      <Table.Td>
                        <Group gap={6} wrap="wrap">
                          <Text size="xs" c="dimmed">{describeChoiceQuick(choice)}</Text>
                          {isGraph && choice.nextStepId && (
                            <Badge
                              size="xs"
                              variant="outline"
                              leftSection={<ArrowRight size={10} />}
                            >
                              {choice.nextStepId}
                            </Badge>
                          )}
                        </Group>
                      </Table.Td>
                      <Table.Td ta="right">
                        <Group gap={4} justify="flex-end" wrap="nowrap">
                          <ActionIcon
                            size="sm"
                            variant={isSel ? 'filled' : 'subtle'}
                            aria-label={`Edit choice ${idx + 1}`}
                            onClick={() => setSelectedChoiceIdx(idx)}
                          >
                            <Edit size={13} />
                          </ActionIcon>
                          {!isStructural && (
                            <>
                              <ActionIcon
                                size="sm"
                                variant="subtle"
                                disabled={idx === 0}
                                aria-label="Move choice up"
                                onClick={() => {
                                  const next = [...activeChoices];
                                  [next[idx - 1], next[idx]] = [next[idx], next[idx - 1]];
                                  setActiveChoices(next);
                                  setSelectedChoiceIdx(idx - 1);
                                }}
                              >
                                <ArrowUp size={13} />
                              </ActionIcon>
                              <ActionIcon
                                size="sm"
                                variant="subtle"
                                disabled={idx === activeChoices.length - 1}
                                aria-label="Move choice down"
                                onClick={() => {
                                  const next = [...activeChoices];
                                  [next[idx + 1], next[idx]] = [next[idx], next[idx + 1]];
                                  setActiveChoices(next);
                                  setSelectedChoiceIdx(idx + 1);
                                }}
                              >
                                <ArrowDown size={13} />
                              </ActionIcon>
                              <ActionIcon
                                size="sm"
                                variant="subtle"
                                color="ptbError"
                                disabled={activeChoices.length <= 2}
                                aria-label="Remove choice"
                                onClick={() => {
                                  const removed = activeChoices[idx];
                                  const nextList = activeChoices.filter((_, i) => i !== idx);
                                  if (isGraph && currentStep) {
                                    updateCurrentStep((step) => ({
                                      ...step,
                                      choices: nextList,
                                      defaultChoiceId:
                                        step.defaultChoiceId === removed?.choiceId
                                          ? nextList[0]?.choiceId ?? ''
                                          : step.defaultChoiceId,
                                    }));
                                  } else {
                                    updateDraft((cur) => ({
                                      ...cur,
                                      choices: nextList,
                                      defaultChoiceId:
                                        cur.defaultChoiceId === removed?.choiceId
                                          ? nextList[0]?.choiceId ?? ''
                                          : cur.defaultChoiceId,
                                    }));
                                  }
                                  setSelectedChoiceIdx((prev) =>
                                    prev > idx
                                      ? prev - 1
                                      : Math.min(prev, Math.max(0, nextList.length - 1)),
                                  );
                                }}
                              >
                                <Trash2 size={13} />
                              </ActionIcon>
                            </>
                          )}
                        </Group>
                      </Table.Td>
                    </Table.Tr>
                  );
                })}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>

          {selectedChoice && (
            <Paper withBorder p="sm" radius="sm">
              <Stack gap="sm">
                <Text fw={700} size="xs">
                  Editing Choice #{selectedChoiceIdx + 1}: {selectedChoice.label}
                </Text>
                <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="xs">
                  <TextInput
                    size="xs"
                    label="Choice ID"
                    disabled={isStructural}
                    maxLength={40}
                    value={selectedChoice.choiceId}
                    onChange={(e) => {
                      const nextId = e.currentTarget.value;
                      const prevId = selectedChoice.choiceId;
                      if (isGraph && currentStep) {
                        updateCurrentStep((step) => ({
                          ...step,
                          choices: step.choices.map((c, i) =>
                            i === selectedChoiceIdx ? { ...c, choiceId: nextId } : c,
                          ),
                          defaultChoiceId:
                            step.defaultChoiceId === prevId ? nextId : step.defaultChoiceId,
                        }));
                      } else {
                        updateDraft((cur) => ({
                          ...cur,
                          choices: cur.choices.map((c, i) =>
                            i === selectedChoiceIdx ? { ...c, choiceId: nextId } : c,
                          ),
                          defaultChoiceId:
                            cur.defaultChoiceId === prevId ? nextId : cur.defaultChoiceId,
                        }));
                      }
                    }}
                  />
                  <TextInput
                    size="xs"
                    label="Choice Label"
                    maxLength={80}
                    value={selectedChoice.label}
                    onChange={(e) =>
                      updateSelectedChoice({ label: e.currentTarget.value })
                    }
                  />
                  {isGraph && (
                    <Select
                      size="xs"
                      label="Next Step"
                      allowDeselect={false}
                      data={draft.steps
                        .filter((s) => s.stepId !== currentStep?.stepId)
                        .map((s) => ({
                          value: s.stepId,
                          label: `${s.stepId} (${s.type})`,
                        }))}
                      value={selectedChoice.nextStepId || null}
                      onChange={(v) => updateSelectedChoice({ nextStepId: v })}
                    />
                  )}
                </SimpleGrid>

                <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
                  <Textarea
                    size="xs"
                    label="Choice Story"
                    minRows={2}
                    maxLength={1000}
                    value={selectedChoice.story}
                    onChange={(e) =>
                      updateSelectedChoice({ story: e.currentTarget.value })
                    }
                  />
                  <TextInput
                    size="xs"
                    label="Choice Hint (shown to voters)"
                    placeholder="Leave empty for an automatic hint"
                    maxLength={160}
                    value={selectedChoice.hint}
                    onChange={(e) =>
                      updateSelectedChoice({ hint: e.currentTarget.value })
                    }
                  />
                </SimpleGrid>

                {!isStructural && (
                  <>
                    <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="xs">
                      <NumberInput
                        size="xs"
                        label="Success Modifier (%)"
                        min={-50}
                        max={50}
                        allowDecimal={false}
                        value={selectedChoice.successChanceModifierPercent}
                        onChange={(v) =>
                          typeof v === 'number' &&
                          updateSelectedChoice({ successChanceModifierPercent: v })
                        }
                      />
                      <NumberInput
                        size="xs"
                        label="Reward Multiplier (%)"
                        min={10}
                        max={300}
                        allowDecimal={false}
                        value={selectedChoice.rewardMultiplierPercent}
                        onChange={(v) =>
                          typeof v === 'number' &&
                          updateSelectedChoice({ rewardMultiplierPercent: v })
                        }
                      />
                      <NumberInput
                        size="xs"
                        label="Loss Multiplier (%)"
                        min={0}
                        max={300}
                        allowDecimal={false}
                        value={selectedChoice.riskMultiplierPercent}
                        onChange={(v) =>
                          typeof v === 'number' &&
                          updateSelectedChoice({ riskMultiplierPercent: v })
                        }
                      />
                    </SimpleGrid>

                    <Group gap="md" wrap="wrap">
                      <Checkbox
                        size="xs"
                        label="Reveals Rarity"
                        checked={selectedChoice.revealsRarity}
                        onChange={(e) =>
                          updateSelectedChoice({
                            revealsRarity: e.currentTarget.checked,
                          })
                        }
                      />
                      <Checkbox
                        size="xs"
                        label="Ends Without Reward"
                        checked={selectedChoice.endsWithoutReward}
                        onChange={(e) =>
                          updateSelectedChoice({
                            endsWithoutReward: e.currentTarget.checked,
                          })
                        }
                      />
                      {!isGraph && (
                        <Checkbox
                          size="xs"
                          label="Continues Event"
                          checked={selectedChoice.continuesEvent}
                          onChange={(e) =>
                            updateSelectedChoice({
                              continuesEvent: e.currentTarget.checked,
                            })
                          }
                        />
                      )}
                    </Group>

                    <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
                      <Select
                        size="xs"
                        label="Target Route (optional)"
                        allowDeselect={false}
                        data={[
                          { value: '', label: 'Keep current route' },
                          ...allRoutes.map((r) => ({ value: r, label: r })),
                        ]}
                        value={selectedChoice.targetRoute ?? ''}
                        onChange={(v) =>
                          updateSelectedChoice({ targetRoute: v || null })
                        }
                      />
                      {!isGraph && (
                        <TextInput
                          size="xs"
                          label="Granted Flag (legacy)"
                          maxLength={40}
                          value={selectedChoice.grantsFlag}
                          onChange={(e) =>
                            updateSelectedChoice({ grantsFlag: e.currentTarget.value })
                          }
                        />
                      )}
                    </SimpleGrid>

                    <StarshipShipEffectEditor
                      label="Choice Ship Effect"
                      allowCost
                      value={selectedChoice.shipEffect}
                      onChange={(eff) => updateSelectedChoice({ shipEffect: eff })}
                    />
                    <StarshipShipUpgradeEditor
                      label="When Chosen"
                      value={selectedChoice.grantedUpgrade}
                      onChange={(upg) => updateSelectedChoice({ grantedUpgrade: upg })}
                    />
                  </>
                )}
              </Stack>
            </Paper>
          )}
        </Stack>
      )}
    </Stack>
  );
}
