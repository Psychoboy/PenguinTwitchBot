import { Checkbox, Divider, NumberInput, Paper, SimpleGrid, Stack, Switch, Text, TextInput } from '@mantine/core';
import type {
  StarshipShipEffectDto,
  StarshipShipSystemsSettingsDto,
  StarshipShipUpgradeDto,
} from '../../../../api/starshipApi';

interface ShipEffectEditorProps {
  label: string;
  value?: StarshipShipEffectDto | null;
  fallback?: StarshipShipEffectDto | null;
  allowCost?: boolean;
  onChange: (next: StarshipShipEffectDto | null) => void;
}

export function StarshipShipEffectEditor({
  label,
  value,
  fallback,
  allowCost = false,
  onChange,
}: ShipEffectEditorProps) {
  const enabled = value != null;
  return (
    <Paper withBorder p="xs" radius="sm">
      <Stack gap="xs">
        <Checkbox
          size="xs"
          label={`Override ${label}`}
          checked={enabled}
          onChange={(e) => {
            if (e.currentTarget.checked) {
              onChange(
                value ??
                  fallback ?? {
                    hullDelta: 0,
                    suppliesDelta: 0,
                    suppliesCost: 0,
                  },
              );
            } else {
              onChange(null);
            }
          }}
        />
        {value ? (
          <SimpleGrid cols={{ base: 1, sm: allowCost ? 3 : 2 }} spacing="xs">
            <NumberInput
              size="xs"
              label="Hull Delta"
              description="One-time repair (+) or damage (-)"
              min={-100}
              max={100}
              allowDecimal={false}
              value={value.hullDelta}
              onChange={(v) => typeof v === 'number' && onChange({ ...value, hullDelta: v })}
            />
            <NumberInput
              size="xs"
              label="Supplies Delta"
              description="One-time gain (+) or loss (-)"
              min={-100}
              max={100}
              allowDecimal={false}
              value={value.suppliesDelta}
              onChange={(v) => typeof v === 'number' && onChange({ ...value, suppliesDelta: v })}
            />
            {allowCost && (
              <NumberInput
                size="xs"
                label="Supplies Cost"
                description="Spent immediately when chosen"
                min={0}
                max={100}
                allowDecimal={false}
                value={value.suppliesCost}
                onChange={(v) => typeof v === 'number' && onChange({ ...value, suppliesCost: v })}
              />
            )}
          </SimpleGrid>
        ) : (
          <Text size="xs" c="dimmed">
            Default: hull {fallback?.hullDelta ?? 0}, supplies {fallback?.suppliesDelta ?? 0}
          </Text>
        )}
      </Stack>
    </Paper>
  );
}

interface ShipUpgradeEditorProps {
  label: string;
  value?: StarshipShipUpgradeDto | null;
  onChange: (next: StarshipShipUpgradeDto | null) => void;
}

export function StarshipShipUpgradeEditor({ label, value, onChange }: ShipUpgradeEditorProps) {
  return (
    <Paper withBorder p="xs" radius="sm">
      <Stack gap="xs">
        <Checkbox
          size="xs"
          label={`Grant Persistent Voyage Upgrade ${label}`}
          checked={value != null}
          onChange={(e) => {
            if (e.currentTarget.checked) {
              onChange(
                value ?? {
                  id: `ship-upgrade-${Date.now().toString(36)}`,
                  name: 'Salvaged Upgrade',
                  successChanceBonusPercent: 0,
                  travelSuppliesDiscount: 0,
                  hullDamageReductionPercent: 15,
                  pointLossReductionPercent: 0,
                  rewardBonusPercent: 0,
                },
              );
            } else {
              onChange(null);
            }
          }}
        />
        {value && (
          <>
            <Text size="xs" c="dimmed">
              Remains active on the ship for the rest of the voyage (unlike Hull/Supplies Delta, which is one-time).
            </Text>
            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
              <TextInput
                size="xs"
                label="Upgrade ID (slug)"
                maxLength={40}
                value={value.id}
                onChange={(e) => onChange({ ...value, id: e.currentTarget.value })}
              />
              <TextInput
                size="xs"
                label="Upgrade Name"
                maxLength={80}
                value={value.name}
                onChange={(e) => onChange({ ...value, name: e.currentTarget.value })}
              />
            </SimpleGrid>
            <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="xs">
              <NumberInput
                size="xs"
                label="Success Bonus (+%)"
                description="Added to future rolls"
                min={0}
                max={50}
                allowDecimal={false}
                value={value.successChanceBonusPercent}
                onChange={(v) =>
                  typeof v === 'number' && onChange({ ...value, successChanceBonusPercent: v })
                }
              />
              <NumberInput
                size="xs"
                label="Supplies Discount (-/leg)"
                description="Reduces per-leg supplies"
                min={0}
                max={50}
                allowDecimal={false}
                value={value.travelSuppliesDiscount}
                onChange={(v) =>
                  typeof v === 'number' && onChange({ ...value, travelSuppliesDiscount: v })
                }
              />
              <NumberInput
                size="xs"
                label="Hull Damage Reduction (-%)"
                description="Reduces hull damage"
                min={0}
                max={100}
                allowDecimal={false}
                value={value.hullDamageReductionPercent}
                onChange={(v) =>
                  typeof v === 'number' && onChange({ ...value, hullDamageReductionPercent: v })
                }
              />
            </SimpleGrid>
            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
              <NumberInput
                size="xs"
                label="Unbanked Point Loss Reduction (-%)"
                description="Reduces point loss on failures"
                min={0}
                max={100}
                allowDecimal={false}
                value={value.pointLossReductionPercent}
                onChange={(v) =>
                  typeof v === 'number' && onChange({ ...value, pointLossReductionPercent: v })
                }
              />
              <NumberInput
                size="xs"
                label="Point Reward Bonus (+%)"
                description="Boosts points on successes"
                min={0}
                max={200}
                allowDecimal={false}
                value={value.rewardBonusPercent}
                onChange={(v) =>
                  typeof v === 'number' && onChange({ ...value, rewardBonusPercent: v })
                }
              />
            </SimpleGrid>
          </>
        )}
      </Stack>
    </Paper>
  );
}

interface ShipSettingsEditorProps {
  settings: StarshipShipSystemsSettingsDto;
  onChange: (patch: Partial<StarshipShipSystemsSettingsDto>) => void;
}

export function StarshipShipSettingsEditor({ settings, onChange }: ShipSettingsEditorProps) {
  return (
    <Stack gap="sm">
      <div>
        <Text fw={700} size="sm">
          Ship Systems
        </Text>
        <Text size="xs" c="dimmed">
          Default voyages start at 80 Hull and 55 Supplies. Station repair restores up to Maximum Hull.
        </Text>
      </div>

      <Switch
        label="Enable Hull & Supplies"
        checked={settings.enabled}
        onChange={(e) => onChange({ enabled: e.currentTarget.checked })}
      />

      {settings.enabled && (
        <>
          <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
            <NumberInput
              label="Maximum Hull"
              min={1}
              max={100}
              allowDecimal={false}
              value={settings.maximumHull}
              onChange={(v) => typeof v === 'number' && onChange({ maximumHull: v })}
              onBlur={() => {
                if (settings.startingHull > settings.maximumHull) {
                  onChange({ startingHull: settings.maximumHull });
                }
              }}
            />
            <NumberInput
              label="Starting Hull"
              min={1}
              max={settings.maximumHull}
              allowDecimal={false}
              value={settings.startingHull}
              onChange={(v) => typeof v === 'number' && onChange({ startingHull: v })}
            />
            <NumberInput
              label="Starting Supplies"
              min={0}
              max={100}
              allowDecimal={false}
              value={settings.startingSupplies}
              onChange={(v) => typeof v === 'number' && onChange({ startingSupplies: v })}
            />
            <NumberInput
              label="Travel Supplies Per Leg"
              min={0}
              max={100}
              allowDecimal={false}
              value={settings.travelSuppliesCost}
              onChange={(v) => typeof v === 'number' && onChange({ travelSuppliesCost: v })}
            />
            <NumberInput
              label="Empty-Supplies Success Penalty (pp)"
              min={0}
              max={100}
              allowDecimal={false}
              value={settings.emptySuppliesSuccessPenaltyPercent}
              onChange={(v) =>
                typeof v === 'number' && onChange({ emptySuppliesSuccessPenaltyPercent: v })
              }
            />
            <NumberInput
              label="Station Supplies Restored"
              min={0}
              max={100}
              allowDecimal={false}
              value={settings.stationResupplyAmount}
              onChange={(v) => typeof v === 'number' && onChange({ stationResupplyAmount: v })}
            />
            <NumberInput
              label="Hull Repaired at a Station"
              min={0}
              max={100}
              allowDecimal={false}
              value={settings.stationRepairAmount}
              onChange={(v) => typeof v === 'number' && onChange({ stationRepairAmount: v })}
            />
            <NumberInput
              label="Repair Supplies Cost"
              min={0}
              max={100}
              allowDecimal={false}
              value={settings.stationRepairSuppliesCost}
              onChange={(v) => typeof v === 'number' && onChange({ stationRepairSuppliesCost: v })}
            />
            <NumberInput
              label="Continue Success Bonus (pp)"
              min={0}
              max={100}
              allowDecimal={false}
              value={settings.continueSuccessBonusPercent}
              onChange={(v) =>
                typeof v === 'number' && onChange({ continueSuccessBonusPercent: v })
              }
            />
            <NumberInput
              label="Default Event Success Chance (%)"
              min={0}
              max={100}
              allowDecimal={false}
              value={settings.defaultEventSuccessChancePercent}
              onChange={(v) =>
                typeof v === 'number' && onChange({ defaultEventSuccessChancePercent: v })
              }
            />
          </SimpleGrid>

          <Divider />

          <div>
            <Text fw={600} size="sm">
              Graduated Event Outcomes
            </Text>
            <Text size="xs" c="dimmed">
              Adds Critical Success, Partial Success (glancing blow), and Critical Failure alongside standard Success and Failure.
            </Text>
          </div>

          <Switch
            label="Enable Graduated Outcomes"
            checked={settings.enableGraduatedOutcomes}
            onChange={(e) => onChange({ enableGraduatedOutcomes: e.currentTarget.checked })}
          />

          {settings.enableGraduatedOutcomes && (
            <Stack gap="sm">
              <Switch
                label="Critical Success Boosts Rarity Tier (+1)"
                checked={settings.criticalSuccessBoostsRarity}
                onChange={(e) => onChange({ criticalSuccessBoostsRarity: e.currentTarget.checked })}
              />
              <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                <NumberInput
                  label="Critical Success Share (% of success band)"
                  min={0}
                  max={100}
                  allowDecimal={false}
                  value={settings.criticalSuccessSharePercent}
                  onChange={(v) =>
                    typeof v === 'number' && onChange({ criticalSuccessSharePercent: v })
                  }
                />
                <NumberInput
                  label="Critical Success Reward Multiplier (%)"
                  min={0}
                  max={500}
                  allowDecimal={false}
                  value={settings.criticalSuccessRewardMultiplierPercent}
                  onChange={(v) =>
                    typeof v === 'number' &&
                    onChange({ criticalSuccessRewardMultiplierPercent: v })
                  }
                />
              </SimpleGrid>
              <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
                <NumberInput
                  label="Partial Success Band (pp)"
                  min={0}
                  max={100}
                  allowDecimal={false}
                  value={settings.partialSuccessBandPercent}
                  onChange={(v) =>
                    typeof v === 'number' && onChange({ partialSuccessBandPercent: v })
                  }
                />
                <NumberInput
                  label="Partial Success Reward (%)"
                  min={0}
                  max={500}
                  allowDecimal={false}
                  value={settings.partialSuccessRewardPercent}
                  onChange={(v) =>
                    typeof v === 'number' && onChange({ partialSuccessRewardPercent: v })
                  }
                />
                <NumberInput
                  label="Partial Success Penalty (%)"
                  min={0}
                  max={500}
                  allowDecimal={false}
                  value={settings.partialSuccessPenaltyPercent}
                  onChange={(v) =>
                    typeof v === 'number' && onChange({ partialSuccessPenaltyPercent: v })
                  }
                />
              </SimpleGrid>
              <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                <NumberInput
                  label="Critical Failure Share (% of failure band)"
                  min={0}
                  max={100}
                  allowDecimal={false}
                  value={settings.criticalFailureSharePercent}
                  onChange={(v) =>
                    typeof v === 'number' && onChange({ criticalFailureSharePercent: v })
                  }
                />
                <NumberInput
                  label="Critical Failure Penalty Multiplier (%)"
                  min={0}
                  max={500}
                  allowDecimal={false}
                  value={settings.criticalFailurePenaltyMultiplierPercent}
                  onChange={(v) =>
                    typeof v === 'number' &&
                    onChange({ criticalFailurePenaltyMultiplierPercent: v })
                  }
                />
              </SimpleGrid>
            </Stack>
          )}
        </>
      )}
    </Stack>
  );
}
